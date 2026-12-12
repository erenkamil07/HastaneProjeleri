import { useMemo, useState } from 'react'
import type { Kanal, Tahmin } from '../api'
import { api, bant, bantMetni, gunAdi, kanalMetni, saat, yuzde } from '../api'
import type { HastaOzet } from '../ortak'
import { HastaSecici, Nedenler, PoliklinikSecici, useBildirim, useVeri } from '../ortak'

interface Slot { doktorId: number; doktor: string; zaman: string; risk?: number }
interface Cevap {
  hasta: { adSoyad: string; protokolNo: string; yas: number; ilce: string; mesafeKm: number; gecmis: { toplam: number; gelmedi: number; sonGelmedi: boolean } }
  ilkMuayene: boolean; kanal: Kanal; model?: string; aciklama?: Tahmin; slotlar: Slot[]
}

/** Tek tonlu (mavi) sıralı rampa: açık = düşük risk, koyu = yüksek risk. */
const rampa: { ust: number; renk: string; koyu: boolean }[] = [
  { ust: 0.10, renk: '#cce3fd', koyu: false }, { ust: 0.15, renk: '#9dc8f7', koyu: false }, { ust: 0.20, renk: '#6aabf1', koyu: false },
  { ust: 0.25, renk: '#338ced', koyu: true }, { ust: 0.30, renk: '#2370cd', koyu: true }, { ust: 0.40, renk: '#1757ac', koyu: true },
  { ust: 9, renk: '#0e3d7e', koyu: true },
]
const yp = (v: number) => Math.round(v * 100)
const hucreRengi = (p: number) => rampa.find((r) => p < r.ust)!

export default function RandevuVer() {
  const [hasta, setHasta] = useState<HastaOzet>()
  const [pol, setPol] = useState<number>()
  const [kanal, setKanal] = useState<Kanal>('Telefon')
  const [secili, setSecili] = useState<Slot>()
  const [doktor, setDoktor] = useState<number>()
  const { goster, eleman } = useBildirim()
  const { veri, hata, yenile } = useVeri(
    () => (hasta && pol ? api<Cevap>(`/api/bos-slotlar?hastaId=${hasta.id}&poliklinikId=${pol}&kanal=${kanal}&gun=10`) : Promise.resolve(undefined)),
    [hasta, pol, kanal])

  const doktorlar = useMemo(() => [...new Map((veri?.slotlar ?? []).map((s) => [s.doktorId, s.doktor])).entries()], [veri])
  const etkinDoktor = doktor ?? doktorlar[0]?.[0]
  const slotlar = (veri?.slotlar ?? []).filter((s) => s.doktorId === etkinDoktor)
  const gunler = [...new Set(slotlar.map((s) => s.zaman.slice(0, 10)))]
  const saatler = [...new Set(slotlar.map((s) => saat(s.zaman)))].sort()
  const ilk = slotlar[0]
  const enDusuk = slotlar.filter((s) => s.zaman.slice(0, 10) <= (gunler[4] ?? '9')).reduce<Slot | undefined>((m, s) => (!m || (s.risk ?? 1) < (m.risk ?? 1) ? s : m), undefined)

  async function ver() {
    if (!secili || !hasta) return
    try {
      const c = await api<{ mesaj: string }>('/api/randevular', { method: 'POST', body: { hastaId: hasta.id, doktorId: secili.doktorId, zaman: secili.zaman, kanal } })
      goster(c.mesaj); setSecili(undefined); void yenile()
    } catch (e) { goster((e as Error).message, 'kirmizi') }
  }

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Randevu Ver</h1>
          <p>Bankoda/telefonda randevu. Her boş slot için bu hastanın gelmeme olasılığı gösterilir: bekleme süresi, gün ve saat riskin değiştirilebilir kısmıdır.</p>
        </div>
        <PoliklinikSecici deger={pol} degistir={setPol} />
      </div>

      <div className="kart yigin" style={{ gap: 10 }}>
        {hasta ? (
          <div className="satir" style={{ justifyContent: 'space-between' }}>
            <div>
              <b>{hasta.adSoyad}</b> <span className="mono soluk">{hasta.protokolNo}</span>
              <span className="soluk"> · {hasta.yas} yaş · {hasta.ilce} ({hasta.mesafeKm} km) · geçmiş {hasta.toplam} randevu, {hasta.gelmedi} gelmedi</span>
            </div>
            <div className="satir">
              <label style={{ flexDirection: 'row', alignItems: 'center' }}>Kanal
                <select value={kanal} onChange={(e) => setKanal(e.target.value as Kanal)}>
                  {(['Telefon', 'Kontrol', 'Gise'] as Kanal[]).map((k) => <option key={k} value={k}>{kanalMetni[k]}</option>)}
                </select>
              </label>
              <button className="ikincil kucuk" onClick={() => { setHasta(undefined); setSecili(undefined) }}>Başka hasta</button>
            </div>
          </div>
        ) : <HastaSecici otomatikOdak sec={setHasta} />}
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      {veri && (
        <>
          <div className="izgara-2">
            <div className="kart">
              <h2>Bu hasta için risk etkenleri</h2>
              {veri.aciklama ? <Nedenler t={veri.aciklama} /> : <span className="soluk">Aktif model yok.</span>}
              <p className="soluk kucuk-metin" style={{ marginBottom: 0 }}>
                {veri.ilkMuayene ? 'Bu poliklinikte ilk muayene. ' : ''}Model: {veri.model ?? '—'}. Değerler ilk boş slot için; slot değiştikçe gün/saat/bekleme etkisi değişir.
              </p>
            </div>
            <div className="kart yigin" style={{ gap: 8 }}>
              <h2>Öneri</h2>
              {ilk && <SlotSatiri s={ilk} etiket="İlk boş slot" sec={setSecili} />}
              {enDusuk && enDusuk.zaman !== ilk?.zaman && <SlotSatiri s={enDusuk} etiket="Önümüzdeki 5 iş gününde en düşük risk" sec={setSecili} />}
              {secili && (
                <div className="uyari-kutu mavi satir" style={{ justifyContent: 'space-between' }}>
                  <span>{gunAdi(secili.zaman)} <b>{saat(secili.zaman)}</b> · {secili.doktor} · risk {yuzde(secili.risk)}</span>
                  <button onClick={() => void ver()}>Randevuyu ver</button>
                </div>
              )}
            </div>
          </div>

          <div className="kart">
            <div className="kart-baslik">
              <h2>Boş slotlar ve gelmeme riski</h2>
              <div className="satir">
                {doktorlar.map(([id, ad]) => (
                  <button key={id} className={`kucuk ${id === etkinDoktor ? '' : 'ikincil'}`} onClick={() => setDoktor(id)}>{ad}</button>
                ))}
              </div>
            </div>
            <div className="lejant" style={{ marginBottom: 8 }}>
              {rampa.map((r, i) => (
                <span key={r.ust} style={{ '--r': r.renk } as React.CSSProperties}>
                  {i === 0 ? `< %${yp(r.ust)}` : r.ust > 1 ? `≥ %${yp(rampa[i - 1].ust)}` : `%${yp(rampa[i - 1].ust)}–${yp(r.ust)}`}
                </span>
              ))}
              <span className="soluk">· boş hücre: dolu slot</span>
            </div>
            <div style={{ overflowX: 'auto' }}>
              <table className="isi">
                <thead><tr><th>Saat</th>{gunler.map((g) => <th key={g}>{gunAdi(g)}</th>)}</tr></thead>
                <tbody>
                  {saatler.map((st) => (
                    <tr key={st}>
                      <td className="mono">{st}</td>
                      {gunler.map((g) => {
                        const s = slotlar.find((x) => x.zaman.slice(0, 10) === g && saat(x.zaman) === st)
                        if (!s || s.risk == null) return <td key={g} className="dolu" />
                        const r = hucreRengi(s.risk)
                        return (
                          <td key={g}>
                            <button className={`isi-hucre ${secili?.zaman === s.zaman && secili.doktorId === s.doktorId ? 'secili' : ''}`}
                              style={{ background: r.renk, color: r.koyu ? '#fff' : '#0e2a4d' }}
                              title={`${gunAdi(s.zaman)} ${st} · ${s.doktor} · gelmeme riski ${yuzde(s.risk, 1)} (${bantMetni[bant(s.risk)]})`}
                              onClick={() => setSecili(s)}>{yuzde(s.risk)}</button>
                          </td>
                        )
                      })}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}
      {eleman}
    </div>
  )
}

function SlotSatiri({ s, etiket, sec }: { s: Slot; etiket: string; sec: (s: Slot) => void }) {
  return (
    <div className="satir" style={{ justifyContent: 'space-between' }}>
      <span><span className="soluk kucuk-metin">{etiket}:</span> {gunAdi(s.zaman)} <b>{saat(s.zaman)}</b> · {s.doktor} · risk <b>{yuzde(s.risk)}</b></span>
      <button className="kucuk ikincil" onClick={() => sec(s)}>Seç</button>
    </div>
  )
}
