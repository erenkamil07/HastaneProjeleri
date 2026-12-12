import { useCallback, useEffect, useState } from 'react'
import type { Birim, Ihlal } from './api'
import { ApiHatasi, api, ayAdi, oturumAl } from './api'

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

type Tur = 'yesil' | 'kirmizi' | 'sari' | 'mavi'
export function useBildirim() {
  const [b, setB] = useState<{ mesaj?: string; tur: Tur; ihlal?: Ihlal[] }>({ tur: 'yesil' })
  const kapat = useCallback(() => setB((x) => ({ ...x, mesaj: undefined })), [])
  const goster = useCallback((mesaj: string, tur: Tur = 'yesil', ihlal?: Ihlal[]) => setB({ mesaj, tur, ihlal }), [])
  /** API hatasında kural ihlali listesi varsa onu da gösterir. */
  const hata = useCallback((e: unknown) => {
    const h = e as ApiHatasi
    goster(h.message, 'kirmizi', Array.isArray(h.ek) && typeof (h.ek as Ihlal[])[0] === 'object' ? (h.ek as Ihlal[]) : undefined)
  }, [goster])
  useEffect(() => {
    if (!b.mesaj) return
    const t = setTimeout(kapat, b.ihlal ? 10000 : 6000)
    return () => clearTimeout(t)
  }, [b.mesaj, b.ihlal, kapat])
  return {
    goster, hata,
    eleman: b.mesaj ? (
      <div className={`uyari-kutu ${b.tur} bildirim`} onClick={kapat}>
        {b.mesaj}
        {b.ihlal && b.ihlal.length > 1 && <ul style={{ margin: '6px 0 0', paddingLeft: 18 }}>{b.ihlal.slice(1, 5).map((i, n) => <li key={n}>{i.mesaj}</li>)}</ul>}
      </div>
    ) : null,
  }
}

export function useBirimler() {
  return useVeri(() => api<Birim[]>('/api/birimler')).veri ?? []
}

/** Yönetici tüm birimleri seçebilir; diğer roller yalnızca kendi birimini görür (sunucu da denetler). */
export function BirimSecici({ deger, degistir }: { deger?: number; degistir: (id: number) => void }) {
  const liste = useBirimler()
  const kisitli = oturumAl()?.birimId != null
  useEffect(() => { if (deger == null && liste.length) degistir(liste[0].id) }, [liste, deger, degistir])
  return (
    <select value={deger ?? ''} onChange={(e) => degistir(Number(e.target.value))} disabled={kisitli}>
      {liste.map((b) => <option key={b.id} value={b.id}>{b.ad}</option>)}
    </select>
  )
}

export function AyGezgin({ yil, ay, degistir }: { yil: number; ay: number; degistir: (y: number, a: number) => void }) {
  const kaydir = (n: number) => { const t = new Date(yil, ay - 1 + n, 1); degistir(t.getFullYear(), t.getMonth() + 1) }
  return (
    <div className="ay-gezgin">
      <button className="ikincil kucuk" aria-label="Önceki ay" onClick={() => kaydir(-1)}>‹</button>
      <b>{ayAdi(yil, ay)}</b>
      <button className="ikincil kucuk" aria-label="Sonraki ay" onClick={() => kaydir(1)}>›</button>
    </div>
  )
}

/** Puan sapması: hedefin üstü turuncu (sağa), altı mavi (sola); ±2 puan tam genişlik. Sayı her zaman yanında. */
export function Sapma({ fark }: { fark: number }) {
  const w = Math.min(50, (Math.abs(fark) / 2) * 50)
  return <span className="sapma" title={`${fark > 0 ? '+' : ''}${fark.toFixed(2)} puan`}><i className={fark >= 0 ? 'arti' : 'eksi'} style={{ width: `${w}%` }} /></span>
}
