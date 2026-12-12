import { useCallback, useEffect, useRef, useState } from 'react'
import type { Depo, RiskSeviyesi, TalepDurumu } from './api'
import { api, kalanGunMetni, oturumAl, riskMetni, sktSinifi, talepDurumMetni, tarih } from './api'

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

/** Depo listesi; hemşire yalnızca kendi servis deposunu görür. */
export function useDepolar() {
  const { veri } = useVeri(() => api<Depo[]>('/api/depolar'))
  const kisit = oturumAl()?.depoId
  return (veri ?? []).filter((d) => kisit == null || d.id === kisit)
}

export function DepoSecici({ deger, degistir, tumu }: { deger?: number; degistir: (id?: number) => void; tumu?: string }) {
  const depolar = useDepolar()
  useEffect(() => { if (deger == null && !tumu && depolar.length) degistir(depolar[0].id) }, [depolar, deger, tumu, degistir])
  return (
    <select value={deger ?? ''} onChange={(e) => degistir(e.target.value ? Number(e.target.value) : undefined)} disabled={depolar.length === 1 && !tumu}>
      {tumu && <option value="">{tumu}</option>}
      {depolar.map((d) => <option key={d.id} value={d.id}>{d.ad}</option>)}
    </select>
  )
}

export function Skt({ skt, kalanGun }: { skt: string; kalanGun: number }) {
  return (
    <span className={`skt ${sktSinifi(kalanGun)}`} title={kalanGunMetni(kalanGun)}>
      {tarih(skt)} <span className="kucuk-metin" style={{ fontWeight: 400 }}>({kalanGunMetni(kalanGun)})</span>
    </span>
  )
}

export function RiskRozeti({ seviye }: { seviye: RiskSeviyesi }) {
  const renk = { Yok: 'yesil', Orta: 'mavi', Yuksek: 'sari', Kritik: 'kirmizi', MiadiGecmis: 'kirmizi' }[seviye]
  return <span className={`rozet ${renk}`}>{riskMetni[seviye]}</span>
}

export function TalepRozeti({ durum }: { durum: TalepDurumu }) {
  const renk = { Bekliyor: 'sari', Karsilandi: 'yesil', KismiKarsilandi: 'mavi', Reddedildi: 'gri' }[durum]
  return <span className={`rozet ${renk}`}>{talepDurumMetni[durum]}</span>
}

export const kalanGunHesapla = (skt: string) => {
  const b = new Date(); b.setHours(0, 0, 0, 0)
  return Math.round((new Date(skt + 'T00:00:00').getTime() - b.getTime()) / 86400000)
}
