import { useCallback, useEffect, useRef, useState } from 'react'
import type { NumuneDurumu, Oncelik, Senaryo, TetkikDurumu } from './api'
import { cihazaYukle, numuneDurumMetni, tetkikDurumMetni } from './api'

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

/** Belirli aralıkla yenileme (cihaz sonuçları arka planda gelir). Sekme gizliyken durur. */
export function useAralik(fn: () => void, ms: number) {
  const ref = useRef(fn)
  ref.current = fn
  useEffect(() => {
    const t = setInterval(() => { if (!document.hidden) ref.current() }, ms)
    return () => clearInterval(t)
  }, [ms])
}

export function NumuneRozeti({ durum }: { durum: NumuneDurumu }) {
  const renk = { Kabul: 'gri', Cihazda: 'mavi', Sonuclandi: 'sari', Onaylandi: 'yesil', Red: 'kirmizi' }[durum]
  return <span className={`rozet ${renk}`}>{numuneDurumMetni[durum]}</span>
}

export function TetkikRozeti({ durum }: { durum: TetkikDurumu }) {
  const renk = { Istendi: 'gri', CihazaGonderildi: 'mavi', SonucGeldi: 'sari', TeknikOnayli: 'mavi', Onaylandi: 'yesil', TekrarIstendi: 'kirmizi' }[durum]
  return <span className={`rozet ${renk}`}>{tetkikDurumMetni[durum]}</span>
}

export const OncelikRozeti = ({ oncelik }: { oncelik: Oncelik }) =>
  oncelik === 'Acil' ? <span className="rozet kirmizi">ACİL</span> : <span className="rozet gri">Rutin</span>

export function BayrakRozeti({ bayrak }: { bayrak: string }) {
  if (bayrak === 'N') return <span className="soluk kucuk-metin">N</span>
  const metin = { L: '↓ Düşük', H: '↑ Yüksek', LL: '⚠ Panik düşük', HH: '⚠ Panik yüksek', A: 'Anormal' }[bayrak] ?? bayrak
  return <span className={`rozet ${bayrak.length === 2 ? 'kirmizi' : 'sari'}`}>{metin}</span>
}

type Tur = 'yesil' | 'kirmizi' | 'sari' | 'mavi'
export function useBildirim() {
  const [b, setB] = useState<{ mesaj?: string; tur: Tur }>({ tur: 'yesil' })
  const kapat = useCallback(() => setB((x) => ({ ...x, mesaj: undefined })), [])
  const goster = useCallback((mesaj: string, tur: Tur = 'yesil') => setB({ mesaj, tur }), [])
  useEffect(() => {
    if (!b.mesaj) return
    const t = setTimeout(kapat, 5000)
    return () => clearTimeout(t)
  }, [b.mesaj, kapat])
  return { goster, eleman: b.mesaj ? <div className={`uyari-kutu ${b.tur} bildirim`} onClick={kapat}>{b.mesaj}</div> : null }
}

const senaryolar: { d: Senaryo; ad: string }[] = [
  { d: 'Rastgele', ad: 'Rastgele (gerçekçi dağılım)' },
  { d: 'Normal', ad: 'Hepsi normal' },
  { d: 'Panik', ad: 'Panik değer' },
  { d: 'Hemoliz', ad: 'Hemolizli numune' },
  { d: 'Yetersiz', ad: 'Yetersiz numune' },
]

/** Numuneyi sanal cihaza yükleme düğmesi (senaryo seçimli). */
export function CihazaYukle({ cihaz, barkod, sonra }: { cihaz: string; barkod: string; sonra?: (m: string, hata?: boolean) => void }) {
  const [senaryo, setSenaryo] = useState<Senaryo>('Rastgele')
  const [bekliyor, setBekliyor] = useState(false)
  return (
    <div className="satir">
      <select value={senaryo} onChange={(e) => setSenaryo(e.target.value as Senaryo)} title="Simülasyon senaryosu">
        {senaryolar.map((s) => <option key={s.d} value={s.d}>{s.ad}</option>)}
      </select>
      <button className="kucuk" disabled={bekliyor} onClick={async () => {
        setBekliyor(true)
        try {
          await cihazaYukle(cihaz, barkod, senaryo)
          sonra?.(`${barkod} → ${cihaz} cihazına yüklendi. Sonuçlar birkaç saniye içinde gelir.`)
        } catch (e) {
          sonra?.(`Simülatöre ulaşılamadı: ${(e as Error).message}`, true)
        } finally {
          setBekliyor(false)
        }
      }}>Cihaza yükle ({cihaz})</button>
    </div>
  )
}
