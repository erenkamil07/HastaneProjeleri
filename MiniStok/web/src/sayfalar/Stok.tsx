import { useState } from 'react'
import type { IslemSonucu, StokSatiri } from '../api'
import { ApiHatasi, api, rolVar, sayi, tl } from '../api'
import { DepoSecici, Skt, useBildirim, useDepolar, useVeri } from '../ortak'

type Islem = { tur: 'transfer' | 'imha'; satir: StokSatiri }

export default function Stok() {
  const [depoId, setDepoId] = useState<number>()
  const [q, setQ] = useState('')
  const [islem, setIslem] = useState<Islem>()
  const { veri, hata, yenile } = useVeri(() => api<StokSatiri[]>(`/api/stok?${depoId ? `depoId=${depoId}&` : ''}q=${encodeURIComponent(q)}`), [depoId, q])
  const { goster, eleman } = useBildirim()
  const eczaci = rolVar('Eczaci')

  const toplam = (veri ?? []).reduce((t, s) => t + s.deger, 0)
  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Stok</h1>
          <p>Parti (lot) bazında stok, en yakın SKT üstte. Çıkışlarda FEFO sırası uygulanır.</p>
        </div>
        <div className="satir">
          <input placeholder="Malzeme veya lot ara" value={q} onChange={(e) => setQ(e.target.value)} />
          <DepoSecici deger={depoId} degistir={setDepoId} tumu={rolVar('Hemsire') ? undefined : 'Tüm depolar'} />
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      {islem && <IslemPaneli islem={islem} kapat={() => setIslem(undefined)}
        tamam={(m) => { goster(m); setIslem(undefined); void yenile() }} />}
      <div className="kart">
        <div className="kart-baslik"><h2>{veri?.length ?? 0} parti</h2><span className="soluk">Toplam değer: <b>{tl(toplam)}</b></span></div>
        <table>
          <thead>
            <tr><th>Depo</th><th>Malzeme</th><th>Lot</th><th>SKT</th><th className="sayi">Miktar</th><th className="sayi">Değer</th><th></th></tr>
          </thead>
          <tbody>
            {(veri ?? []).map((s) => (
              <tr key={`${s.depoId}-${s.partiId}`}>
                <td>{s.depo}</td>
                <td>
                  {s.malzeme}
                  {s.itsTakipli && <span className="rozet mavi" style={{ marginLeft: 6 }} title="İlaç Takip Sistemi: kutu bazında karekod">İTS</span>}
                  {s.sogukZincir && <span className="rozet mavi" style={{ marginLeft: 4 }} title="2–8 °C">❄ Soğuk zincir</span>}
                </td>
                <td className="mono">{s.lotNo}</td>
                <td><Skt skt={s.skt} kalanGun={s.kalanGun} /></td>
                <td className="sayi">{sayi(s.miktar)} <span className="soluk kucuk-metin">{s.birim}</span></td>
                <td className="sayi">{tl(s.deger)}</td>
                <td>
                  {eczaci && (
                    <div className="satir" style={{ flexWrap: 'nowrap' }}>
                      {s.kalanGun >= 0 && <button className="kucuk ikincil" onClick={() => setIslem({ tur: 'transfer', satir: s })}>Transfer</button>}
                      <button className={`kucuk ${s.kalanGun < 0 ? 'tehlike' : 'ikincil'}`} onClick={() => setIslem({ tur: 'imha', satir: s })}>İmha</button>
                    </div>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {eleman}
    </div>
  )
}

function IslemPaneli({ islem, kapat, tamam }: { islem: Islem; kapat: () => void; tamam: (m: string) => void }) {
  const s = islem.satir
  const depolar = useDepolar().filter((d) => d.id !== s.depoId)
  const [hedef, setHedef] = useState<number>()
  const [miktar, setMiktar] = useState(s.miktar)
  const [gerekce, setGerekce] = useState(s.kalanGun < 0 && islem.tur === 'imha' ? 'Miadı dolmuş ürün imhası' : '')
  const [fefo, setFefo] = useState<string>()
  const [hata, setHata] = useState<string>()

  async function gonder() {
    setHata(undefined)
    try {
      const sonuc = islem.tur === 'transfer'
        ? await api<IslemSonucu>('/api/transfer', { method: 'POST', body: { kaynakDepoId: s.depoId, hedefDepoId: hedef, malzemeId: s.malzemeId, miktar, partiId: s.partiId, gerekce: gerekce || null } })
        : await api<IslemSonucu>('/api/imha', { method: 'POST', body: { depoId: s.depoId, partiId: s.partiId, miktar, gerekce } })
      tamam(sonuc.mesaj)
    } catch (e) {
      if (e instanceof ApiHatasi && e.kod === 'FEFO_UYARI') setFefo(e.message)
      else setHata((e as Error).message)
    }
  }

  return (
    <div className="kart yigin" style={{ gap: 10, borderColor: 'var(--birincil)' }}>
      <div className="kart-baslik" style={{ marginBottom: 0 }}>
        <h2>{islem.tur === 'transfer' ? 'Transfer' : 'İmha'}: {s.malzeme} · lot <span className="mono">{s.lotNo}</span> · {s.depo}</h2>
        <button className="link" onClick={kapat}>Kapat</button>
      </div>
      <div className="form-izgara">
        {islem.tur === 'transfer' && (
          <label>Hedef depo
            <select value={hedef ?? ''} onChange={(e) => setHedef(Number(e.target.value) || undefined)}>
              <option value="">Seçin…</option>
              {depolar.map((d) => <option key={d.id} value={d.id}>{d.ad}</option>)}
            </select>
          </label>
        )}
        <label>Miktar (en çok {s.miktar})<input type="number" min={1} max={s.miktar} value={miktar} onChange={(e) => setMiktar(Number(e.target.value))} /></label>
        <label>{islem.tur === 'imha' ? 'Gerekçe (tutanak)' : 'Gerekçe (FEFO istisnası için)'}
          <input value={gerekce} onChange={(e) => setGerekce(e.target.value)} placeholder={islem.tur === 'imha' ? 'Miat / kırılma / soğuk zincir kırılması…' : 'İsteğe bağlı'} />
        </label>
      </div>
      {islem.tur === 'imha' && s.kalanGun >= 0 && <div className="uyari-kutu sari">Bu partinin miadı dolmamış. Yalnızca hasar, kırılma veya soğuk zincir kırılması gibi gerekçeyle imha edin.</div>}
      {fefo && <div className="uyari-kutu sari"><b>FEFO uyarısı.</b> {fefo} Devam etmek için gerekçe yazıp tekrar gönderin.</div>}
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      <div className="satir">
        <button className={islem.tur === 'imha' ? 'tehlike' : ''} onClick={() => void gonder()}
          disabled={miktar < 1 || miktar > s.miktar || (islem.tur === 'transfer' && !hedef) || (islem.tur === 'imha' && !gerekce.trim()) || (!!fefo && !gerekce.trim())}>
          {islem.tur === 'transfer' ? 'Transfer et' : `İmha et (${tl(miktar * (s.deger / s.miktar))})`}
        </button>
      </div>
    </div>
  )
}
