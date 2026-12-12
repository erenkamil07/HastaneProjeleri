import { useCallback, useEffect, useState } from 'react'
import type { BasvuruDurumu, KuralSeviyesi, PaketDurumu, ProvizyonDurumu } from './api'
import { durumMetni, paketDurumMetni, provizyonMetni } from './api'

/** Basit veri yükleme kancası: { veri, hata, yukleniyor, yenile } */
export function useVeri<T>(yukle: () => Promise<T>, bagimliliklar: unknown[] = []) {
  const [veri, setVeri] = useState<T>()
  const [hata, setHata] = useState<string>()
  const [yukleniyor, setYukleniyor] = useState(true)

  const yenile = useCallback(async () => {
    setYukleniyor(true)
    try {
      setVeri(await yukle())
      setHata(undefined)
    } catch (e) {
      setHata((e as Error).message)
    } finally {
      setYukleniyor(false)
    }
  }, bagimliliklar)

  useEffect(() => { void yenile() }, [yenile])
  return { veri, hata, yukleniyor, yenile, setVeri }
}

export function DurumRozeti({ durum }: { durum: BasvuruDurumu }) {
  const renk = { Acik: 'mavi', MuayeneTamamlandi: 'sari', Faturalandi: 'yesil', Iptal: 'gri' }[durum]
  return <span className={`rozet ${renk}`}>{durumMetni[durum]}</span>
}

export function ProvizyonRozeti({ durum, takipNo }: { durum: ProvizyonDurumu; takipNo?: string }) {
  const renk = { Gerekmiyor: 'gri', Bekliyor: 'mavi', Alindi: 'yesil', Basarisiz: 'kirmizi' }[durum]
  return (
    <span className={`rozet ${renk}`} title={takipNo ? `Takip no: ${takipNo}` : undefined}>
      {provizyonMetni[durum]}{takipNo ? ` · ${takipNo}` : ''}
    </span>
  )
}

export function PaketRozeti({ durum }: { durum: PaketDurumu }) {
  const renk = { Bekliyor: 'mavi', Gonderildi: 'yesil', TekrarDenenecek: 'sari', Basarisiz: 'kirmizi' }[durum]
  return <span className={`rozet ${renk}`}>{paketDurumMetni[durum]}</span>
}

export function SeviyeRozeti({ seviye }: { seviye: KuralSeviyesi }) {
  return seviye === 'Engelleyici'
    ? <span className="rozet kirmizi">Engelleyici</span>
    : <span className="rozet sari">Uyarı</span>
}

export function Bildirim({ mesaj, tur, kapat }: { mesaj?: string; tur: 'yesil' | 'kirmizi' | 'sari' | 'mavi'; kapat: () => void }) {
  useEffect(() => {
    if (!mesaj) return
    const t = setTimeout(kapat, 5000)
    return () => clearTimeout(t)
  }, [mesaj, kapat])
  if (!mesaj) return null
  return <div className={`uyari-kutu ${tur} bildirim`} onClick={kapat}>{mesaj}</div>
}

export function useBildirim() {
  const [b, setB] = useState<{ mesaj?: string; tur: 'yesil' | 'kirmizi' | 'sari' | 'mavi' }>({ tur: 'yesil' })
  const kapat = useCallback(() => setB((x) => ({ ...x, mesaj: undefined })), [])
  const goster = useCallback((mesaj: string, tur: 'yesil' | 'kirmizi' | 'sari' | 'mavi' = 'yesil') => setB({ mesaj, tur }), [])
  return { goster, eleman: <Bildirim mesaj={b.mesaj} tur={b.tur} kapat={kapat} /> }
}
