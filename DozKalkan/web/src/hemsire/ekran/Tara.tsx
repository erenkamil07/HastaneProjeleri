import { Baslik } from '../bilesen/temel'
import { Vizor } from '../bilesen/vizor'
import { useDurum } from '../durum'
import { git } from '../rota'

/** Hızlı giriş: önce bileklik, sonra o hastanın zaman çizelgesi. */
export default function Tara() {
  const { paket, etiketler } = useDurum()
  return (
    <>
      <Baslik ust="Hızlı giriş" baslik="Bileklik okut" />
      <div className="govde">
        <Vizor adim="ADIM 0: BİLEKLİK" ipucu="Hastayı bulmak için bilekliği okutun"
          secenekler={(etiketler?.bileklikler ?? []).map((b) => ({ baslik: `${b.adSoyad} · ${b.yatak}`, alt: b.kod, deger: b.kod }))}
          serit={(m) => (m?.startsWith('DKH:') ? [['DKH', m.slice(4)]] : [])}
          onOku={(m) => {
            const h = paket?.hastalar.find((x) => x.bileklikKodu === m.trim())
            if (!h) return m.startsWith('DKH:') ? `Bileklik bu serviste yok: ${m}` : 'Bileklik QR’ı değil (DKH: bekleniyor).'
            setTimeout(() => git(`/hasta/${h.id}`), 200)
            return null
          }} />
      </div>
    </>
  )
}
