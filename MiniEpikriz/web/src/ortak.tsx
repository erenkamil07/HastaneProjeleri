import { useCallback, useEffect, useState } from 'react'
import type { Bulgu } from './api'
import { ApiHatasi, seviyeMetni, seviyeRozet } from './api'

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
  return { veri, hata, yenile, setVeri }
}

type Tur = 'yesil' | 'kirmizi' | 'sari' | 'mavi'
export function useBildirim() {
  const [b, setB] = useState<{ mesaj?: string; tur: Tur; bulgular?: Bulgu[] }>({ tur: 'yesil' })
  const kapat = useCallback(() => setB((x) => ({ ...x, mesaj: undefined })), [])
  const goster = useCallback((mesaj: string, tur: Tur = 'yesil', bulgular?: Bulgu[]) => setB({ mesaj, tur, bulgular }), [])
  /** API hatasında onay engeli listesi varsa onu da gösterir. */
  const hata = useCallback((e: unknown) => {
    const h = e as ApiHatasi
    goster(h.message, 'kirmizi', Array.isArray(h.ek) ? (h.ek as Bulgu[]) : undefined)
  }, [goster])
  useEffect(() => {
    if (!b.mesaj) return
    const t = setTimeout(kapat, b.bulgular ? 10000 : 6000)
    return () => clearTimeout(t)
  }, [b.mesaj, b.bulgular, kapat])
  return {
    goster, hata,
    eleman: b.mesaj ? (
      <div className={`uyari-kutu ${b.tur} bildirim`} role="status" onClick={kapat}>
        {b.mesaj}
        {b.bulgular && <ul style={{ margin: '6px 0 0', paddingLeft: 18 }}>{b.bulgular.slice(0, 5).map((x, n) => <li key={n}>{x.mesaj}</li>)}</ul>}
      </div>
    ) : null,
  }
}

export const SeviyeRozeti = ({ s }: { s: Bulgu['seviye'] }) => <span className={`rozet ${seviyeRozet[s]}`}>{seviyeMetni[s]}</span>
