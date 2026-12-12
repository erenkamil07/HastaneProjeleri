import { useState } from 'react'
import type { IslemSonucu, Malzeme } from '../api'
import { ApiHatasi, api, gsCevir, gsGoster, tarih } from '../api'
import { Skt, kalanGunHesapla, useBildirim, useVeri } from '../ortak'

interface Cozulmus {
  gtin: string; seriNo?: string; skt?: string; lotNo?: string; insanOkunur: string
  malzeme?: { id: number; ad: string; birim: string; itsTakipli: boolean }; kayit?: { durum: string }
}
interface Kalem { anahtar: string; karekod?: string; cozum?: Cozulmus; hata?: string; malzemeId?: number; malzemeAdi?: string; lotNo?: string; skt?: string; miktar: number }

export default function MalKabul() {
  const { veri: malzemeler } = useVeri(() => api<Malzeme[]>('/api/malzemeler'))
  const { goster, eleman } = useBildirim()
  const [belgeNo, setBelgeNo] = useState(`IRS-${new Date().toISOString().slice(2, 10).replaceAll('-', '')}-001`)
  const [tedarikci, setTedarikci] = useState('Örnek Ecza Deposu A.Ş.')
  const [okutma, setOkutma] = useState('')
  const [kalemler, setKalemler] = useState<Kalem[]>([])
  const [kisaMiat, setKisaMiat] = useState<string[]>()
  const [gerekce, setGerekce] = useState('')
  const [hata, setHata] = useState<string>()

  async function okut(ham: string) {
    const metin = gsCevir(ham.trim())
    if (!metin) return
    const anahtar = `${Date.now()}-${Math.random()}`
    try {
      const c = await api<Cozulmus>('/api/karekod/coz', { method: 'POST', body: { metin } })
      setKalemler((l) => {
        let h: string | undefined
        if (!c.malzeme) h = `GTIN ${c.gtin} malzeme kartlarında yok.`
        else if (c.kayit) h = `Bu kutu daha önce kabul edilmiş (${c.kayit.durum}).`
        else if (c.seriNo && l.some((k) => k.cozum?.gtin === c.gtin && k.cozum.seriNo === c.seriNo)) h = 'Aynı kutu bu listede zaten var.'
        else if (!c.skt || !c.lotNo) h = 'SKT veya lot yok.'
        return [{ anahtar, karekod: metin, cozum: c, hata: h, miktar: 1 }, ...l]
      })
    } catch (e) {
      setKalemler((l) => [{ anahtar, karekod: metin, hata: (e as Error).message, miktar: 1 }, ...l])
    }
  }

  async function kabulEt() {
    setHata(undefined)
    const gecerli = kalemler.filter((k) => !k.hata)
    try {
      const s = await api<IslemSonucu>('/api/mal-kabul', { method: 'POST', body: {
        belgeNo, tedarikci, kisaMiadGerekcesi: gerekce || null,
        kalemler: gecerli.map((k) => k.karekod ? { karekod: k.karekod } : { malzemeId: k.malzemeId, lotNo: k.lotNo, skt: k.skt, miktar: k.miktar }),
      } })
      goster(s.mesaj)
      setKalemler([]); setKisaMiat(undefined); setGerekce('')
      setBelgeNo((b) => b.replace(/(\d+)$/, (n) => String(Number(n) + 1).padStart(n.length, '0')))
    } catch (e) {
      if (e instanceof ApiHatasi && e.kod === 'KISA_MIAD') setKisaMiat(e.ek as string[])
      else if (e instanceof ApiHatasi && e.kod === 'MUKERRER_KAREKOD') {
        const seriler = new Set(e.ek as string[])
        setKalemler((l) => l.map((k) => (k.cozum?.seriNo && seriler.has(k.cozum.seriNo) ? { ...k, hata: 'Mükerrer: daha önce kabul edilmiş.' } : k)))
        setHata(e.message)
      } else setHata((e as Error).message)
    }
  }

  // Özet: malzeme + lot bazında
  const gruplar = new Map<string, { ad: string; lot: string; skt: string; adet: number }>()
  for (const k of kalemler.filter((k) => !k.hata)) {
    const ad = k.cozum?.malzeme?.ad ?? k.malzemeAdi ?? '?', lot = k.cozum?.lotNo ?? k.lotNo ?? '?', skt = k.cozum?.skt ?? k.skt ?? ''
    const g = gruplar.get(ad + lot) ?? { ad, lot, skt, adet: 0 }
    g.adet += k.miktar
    gruplar.set(ad + lot, g)
  }
  const hataliSayisi = kalemler.filter((k) => k.hata).length

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Mal Kabul</h1>
          <p>Tedarikçiden gelen ürünler ana depoya alınır. İTS takipli ilaçlarda her kutunun karekodu okutulur; GTIN + seri no tekildir.</p>
        </div>
      </div>

      <div className="muayene-duzen">
        <div className="yigin">
          <div className="kart yigin" style={{ gap: 12 }}>
            <div className="form-izgara">
              <label>İrsaliye / fatura no<input value={belgeNo} onChange={(e) => setBelgeNo(e.target.value)} /></label>
              <label>Tedarikçi<input value={tedarikci} onChange={(e) => setTedarikci(e.target.value)} /></label>
            </div>
            <form onSubmit={(e) => { e.preventDefault(); void okut(okutma); setOkutma('') }}>
              <label>Karekod okut (okuyucu Enter gönderir; elle girişte ayırıcı için &lt;GS&gt; yazın)
                <input className="okutma" autoFocus value={okutma} onChange={(e) => setOkutma(e.target.value)}
                  placeholder="01086999910000182112AB34CD<GS>1728013110L2612A" />
              </label>
            </form>
          </div>

          <div className="kart">
            <div className="kart-baslik">
              <h2>Okutulanlar ({kalemler.length - hataliSayisi}{hataliSayisi > 0 && <span className="hata-metin"> · {hataliSayisi} hatalı</span>})</h2>
              {kalemler.length > 0 && <button className="kucuk ikincil" onClick={() => setKalemler([])}>Temizle</button>}
            </div>
            {kalemler.length === 0 ? <div className="bos">Henüz okutma yok.</div> : (
              <table>
                <thead><tr><th>Karekod / kalem</th><th>Malzeme</th><th>Lot</th><th>SKT</th><th>Seri</th><th></th></tr></thead>
                <tbody>
                  {kalemler.map((k) => (
                    <tr key={k.anahtar}>
                      <td className="mono" style={{ maxWidth: 240, wordBreak: 'break-all' }}>{k.cozum?.insanOkunur ?? (k.karekod ? gsGoster(k.karekod) : `${k.miktar} adet (karekodsuz)`)}</td>
                      <td>{k.cozum?.malzeme?.ad ?? k.malzemeAdi ?? '—'}{k.hata && <div className="hata-metin">{k.hata}</div>}</td>
                      <td className="mono">{k.cozum?.lotNo ?? k.lotNo}</td>
                      <td>{(k.cozum?.skt ?? k.skt) && <Skt skt={(k.cozum?.skt ?? k.skt)!} kalanGun={kalanGunHesapla((k.cozum?.skt ?? k.skt)!)} />}</td>
                      <td className="mono">{k.cozum?.seriNo ?? '—'}</td>
                      <td><button className="link" onClick={() => setKalemler((l) => l.filter((x) => x.anahtar !== k.anahtar))}>Sil</button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
        </div>

        <div className="yigin">
          <div className="kart yigin" style={{ gap: 10 }}>
            <h2>Kabul özeti</h2>
            {gruplar.size === 0 ? <span className="soluk">—</span> : [...gruplar.values()].map((g) => (
              <div key={g.ad + g.lot} className="satir" style={{ justifyContent: 'space-between' }}>
                <span>{g.ad}<br /><span className="mono soluk">{g.lot} · SKT {g.skt && tarih(g.skt)}</span></span><b>{g.adet}</b>
              </div>
            ))}
            {kisaMiat && (
              <div className="uyari-kutu sari">
                <b>Kısa miatlı ürün:</b> {kisaMiat.join(', ')}. SKT'sine 90 günden az kalan ürün ancak gerekçeyle kabul edilir.
                <input style={{ width: '100%', marginTop: 6 }} placeholder="Gerekçe (ör. acil ihtiyaç, tedarikçi iade garantisi)" value={gerekce} onChange={(e) => setGerekce(e.target.value)} />
              </div>
            )}
            {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
            <button disabled={gruplar.size === 0 || !belgeNo.trim() || (!!kisaMiat && !gerekce.trim())} onClick={() => void kabulEt()}>
              Ana depoya kabul et
            </button>
            {hataliSayisi > 0 && <span className="soluk kucuk-metin">Hatalı satırlar gönderilmez.</span>}
          </div>
          <KoliSimulasyonu malzemeler={(malzemeler ?? []).filter((m) => m.itsTakipli)} okut={okut} />
          <KarekodsuzKalem malzemeler={(malzemeler ?? []).filter((m) => !m.itsTakipli)}
            ekle={(k) => setKalemler((l) => [{ ...k, anahtar: `${Date.now()}` }, ...l])} />
        </div>
      </div>
      {eleman}
    </div>
  )
}

function KoliSimulasyonu({ malzemeler, okut }: { malzemeler: Malzeme[]; okut: (k: string) => Promise<void> }) {
  const [malzemeId, setMalzemeId] = useState<number>()
  const [adet, setAdet] = useState(5)
  const [sktGun, setSktGun] = useState(540)
  const [koli, setKoli] = useState<{ karekod: string; insanOkunur: string }[]>([])
  return (
    <div className="kart yigin" style={{ gap: 8 }}>
      <h3>Simülasyon: tedarikçi kolisi</h3>
      <span className="soluk kucuk-metin">Okuyucu yerine: yeni seri numaralı kutular üretir. Kutuya tıklamak okutmaktır.</span>
      <select value={malzemeId ?? ''} onChange={(e) => setMalzemeId(Number(e.target.value) || undefined)}>
        <option value="">İlaç seçin…</option>
        {malzemeler.map((m) => <option key={m.id} value={m.id}>{m.ad}</option>)}
      </select>
      <div className="satir">
        <label>Adet<input type="number" min={1} max={50} value={adet} onChange={(e) => setAdet(Number(e.target.value))} style={{ width: 70 }} /></label>
        <label>SKT
          <select value={sktGun} onChange={(e) => setSktGun(Number(e.target.value))}>
            <option value={540}>~18 ay</option><option value={200}>~6 ay</option><option value={60}>~2 ay (kısa miat)</option>
          </select>
        </label>
      </div>
      <div className="satir">
        <button className="kucuk ikincil" disabled={!malzemeId} onClick={async () =>
          setKoli(await api('/api/karekod/sevkiyat', { method: 'POST', body: { malzemeId, adet, sktGun } }))}>Koli üret</button>
        {koli.length > 0 && <button className="kucuk" onClick={async () => { for (const k of koli) await okut(k.karekod); setKoli([]) }}>Tümünü okut ({koli.length})</button>}
      </div>
      <div className="karekod-liste">
        {koli.map((k) => (
          <button key={k.karekod} className="kucuk ikincil" title="Okut" onClick={() => { void okut(k.karekod); setKoli((l) => l.filter((x) => x !== k)) }}>
            {k.insanOkunur}
          </button>
        ))}
      </div>
    </div>
  )
}

function KarekodsuzKalem({ malzemeler, ekle }: { malzemeler: Malzeme[]; ekle: (k: Omit<Kalem, 'anahtar'>) => void }) {
  const [malzemeId, setMalzemeId] = useState<number>()
  const [lot, setLot] = useState('')
  const [skt, setSkt] = useState('')
  const [miktar, setMiktar] = useState(100)
  const m = malzemeler.find((x) => x.id === malzemeId)
  return (
    <div className="kart yigin" style={{ gap: 8 }}>
      <h3>Karekodsuz tıbbi malzeme</h3>
      <select value={malzemeId ?? ''} onChange={(e) => setMalzemeId(Number(e.target.value) || undefined)}>
        <option value="">Malzeme seçin…</option>
        {malzemeler.map((x) => <option key={x.id} value={x.id}>{x.ad}</option>)}
      </select>
      <div className="satir">
        <input placeholder="Lot" value={lot} onChange={(e) => setLot(e.target.value)} style={{ width: 110 }} />
        <input type="date" value={skt} onChange={(e) => setSkt(e.target.value)} />
        <input type="number" min={1} value={miktar} onChange={(e) => setMiktar(Number(e.target.value))} style={{ width: 80 }} />
      </div>
      <button className="kucuk ikincil" disabled={!m || !lot.trim() || !skt || miktar < 1}
        onClick={() => { ekle({ malzemeId, malzemeAdi: m!.ad, lotNo: lot.trim().toUpperCase(), skt, miktar }); setLot('') }}>Listeye ekle</button>
    </div>
  )
}
