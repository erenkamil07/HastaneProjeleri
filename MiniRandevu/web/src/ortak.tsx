import { useCallback, useEffect, useRef, useState } from 'react'
import type { HatirlatmaKaydi, Poliklinik, RiskBandi, Tahmin } from './api'
import { api, bant, bantMetni, oturumAl, sonucMetni, yuzde } from './api'

export function useVeri<T>(yukle: () => Promise<T>, bagimliliklar: unknown[] = []) {
  const [veri, setVeri] = useState<T>()
  const [hata, setHata] = useState<string>()
  const yenile = useCallback(async () => {
    try {
      setVeri(await yukle())
      setHata(undefined)
    } catch (e) {
      setHata((e as Error).message)
    }
  }, bagimliliklar)
  useEffect(() => { void yenile() }, [yenile])
  return { veri, hata, yenile }
}

export function useAralik(fn: () => void, ms: number) {
  const ref = useRef(fn)
  ref.current = fn
  useEffect(() => {
    const t = setInterval(() => { if (!document.hidden) ref.current() }, ms)
    return () => clearInterval(t)
  }, [ms])
}

type Tur = 'yesil' | 'kirmizi' | 'sari' | 'mavi'
export function useBildirim() {
  const [b, setB] = useState<{ mesaj?: string; tur: Tur }>({ tur: 'yesil' })
  const kapat = useCallback(() => setB((x) => ({ ...x, mesaj: undefined })), [])
  const goster = useCallback((mesaj: string, tur: Tur = 'yesil') => setB({ mesaj, tur }), [])
  useEffect(() => {
    if (!b.mesaj) return
    const t = setTimeout(kapat, 6000)
    return () => clearTimeout(t)
  }, [b.mesaj, kapat])
  return { goster, eleman: b.mesaj ? <div className={`uyari-kutu ${b.tur} bildirim`} onClick={kapat}>{b.mesaj}</div> : null }
}

/** Poliklinik listesi; sekreter yalnızca kendi polikliniğini görür (sunucu da filtreler). */
export function usePoliklinikler() {
  return useVeri(() => api<Poliklinik[]>('/api/poliklinikler')).veri ?? []
}

export function PoliklinikSecici({ deger, degistir, tumu }: { deger?: number; degistir: (id?: number) => void; tumu?: string }) {
  const liste = usePoliklinikler()
  const kisitli = oturumAl()?.poliklinikId != null
  useEffect(() => { if (deger == null && !tumu && liste.length) degistir(liste[0].id) }, [liste, deger, tumu, degistir])
  return (
    <select value={deger ?? ''} onChange={(e) => degistir(e.target.value ? Number(e.target.value) : undefined)} disabled={kisitli}>
      {tumu && !kisitli && <option value="">{tumu}</option>}
      {liste.map((p) => <option key={p.id} value={p.id}>{p.ad}</option>)}
    </select>
  )
}

const bantSinif: Record<RiskBandi, string> = { Dusuk: 'dusuk', Orta: 'orta', Yuksek: 'yuksek', CokYuksek: 'cokyuksek' }

/** Risk: çubuk + yüzde + bant adı. Renk tek başına anlam taşımaz (metin her zaman var). */
export function RiskGostergesi({ risk, kompakt }: { risk?: number | null; kompakt?: boolean }) {
  if (risk == null) return <span className="soluk kucuk-metin">—</span>
  const b = bant(risk)
  return (
    <div className={`risk ${bantSinif[b]}`} title={`Gelmeme olasılığı ${yuzde(risk, 1)} · ${bantMetni[b]} risk`}>
      <div className="risk-iz"><div style={{ width: `${Math.min(100, (risk / 0.7) * 100)}%` }} /></div>
      <span className="risk-deger">{yuzde(risk)}</span>
      {!kompakt && <span className="risk-bant">{bantMetni[b]}</span>}
    </div>
  )
}

export function Nedenler({ t }: { t: Tahmin }) {
  return (
    <div className="nedenler">
      {t.artiran.map((n) => <span key={n.ozellik} className="neden arti" title={`logit katkısı +${n.katki.toFixed(2)}`}>▲ {n.metin}</span>)}
      {t.azaltan.map((n) => <span key={n.ozellik} className="neden eksi" title={`logit katkısı ${n.katki.toFixed(2)}`}>▼ {n.metin}</span>)}
    </div>
  )
}

export function HatirlatmaIzi({ liste }: { liste: HatirlatmaKaydi[] }) {
  if (!liste.length) return null
  return (
    <div className="kucuk-metin">
      {liste.map((h, i) => (
        <div key={i} className={h.sonuc === 'Onayladi' ? 'yesil-metin' : h.sonuc === 'IptalEtti' ? 'hata-metin' : 'soluk'}>
          {h.tur === 'Sms' ? 'SMS' : 'Arama'}: {sonucMetni[h.sonuc]}
        </div>
      ))}
    </div>
  )
}

export interface HastaOzet { id: number; adSoyad: string; protokolNo: string; yas: number; ilce: string; mesafeKm: number; telefon: string; toplam: number; gelmedi: number }

/** Ad veya protokol no ile hasta arar; seçince geri çağırır. */
export function HastaSecici({ sec, otomatikOdak }: { sec: (h: HastaOzet) => void; otomatikOdak?: boolean }) {
  const [ara, setAra] = useState('')
  const [liste, setListe] = useState<HastaOzet[]>([])
  useEffect(() => {
    if (ara.trim().length < 2) { setListe([]); return }
    const t = setTimeout(() => { void api<HastaOzet[]>(`/api/hastalar?ara=${encodeURIComponent(ara.trim())}`).then(setListe).catch(() => setListe([])) }, 250)
    return () => clearTimeout(t)
  }, [ara])
  return (
    <div className="hasta-secici">
      <input autoFocus={otomatikOdak} placeholder="Hasta adı veya protokol no (en az 2 harf)" value={ara} onChange={(e) => setAra(e.target.value)} />
      {liste.length > 0 && (
        <div className="hasta-liste">
          {liste.map((h) => (
            <button type="button" key={h.id} className="ikincil" onClick={() => { sec(h); setAra(''); setListe([]) }}>
              <b>{h.adSoyad}</b> <span className="mono soluk">{h.protokolNo}</span>
              <span className="soluk"> · {h.yas} yaş · {h.ilce} · geçmiş {h.toplam} randevu, {h.gelmedi} gelmedi</span>
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
