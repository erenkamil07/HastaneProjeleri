import { useEffect, useState } from 'react'
import type { Rol } from './api'
import { api, cikisYap, oturumAl, oturumDinle } from './api'
import { useAralik } from './ortak'
import Giris from './sayfalar/Giris'
import NumuneKabul from './sayfalar/NumuneKabul'
import IsListesi from './sayfalar/IsListesi'
import NumuneDetay from './sayfalar/NumuneDetay'
import PanikTakip from './sayfalar/PanikTakip'
import CihazMonitoru from './sayfalar/CihazMonitoru'
import Raporlar from './sayfalar/Raporlar'

// Menü sunucudaki politikalarla aynı rolleri izler; asıl kontrol API'dedir.
const menu: { yol: string; ad: string; roller: Rol[] }[] = [
  { yol: '/kabul', ad: 'Numune Kabul', roller: ['Kabul', 'Uzman'] },
  { yol: '/numuneler', ad: 'İş Listesi', roller: ['Kabul', 'Teknisyen', 'Uzman'] },
  { yol: '/panik', ad: 'Panik Değerler', roller: ['Teknisyen', 'Uzman'] },
  { yol: '/cihazlar', ad: 'Cihaz Monitörü', roller: ['Teknisyen', 'Uzman'] },
  { yol: '/raporlar', ad: 'Raporlar (TAT)', roller: ['Uzman'] },
]
const rolAdi: Record<Rol, string> = { Kabul: 'Numune kabul', Teknisyen: 'Laboratuvar teknisyeni', Uzman: 'Laboratuvar uzmanı' }

const hashYolu = () => window.location.hash.replace(/^#/, '')
export const git = (yol: string) => { window.location.hash = yol }

export default function App() {
  const [yol, setYol] = useState(hashYolu())
  const [oturum, setOturum] = useState(oturumAl())
  const [panikSayisi, setPanikSayisi] = useState(0)

  useEffect(() => oturumDinle(() => setOturum(oturumAl())), [])
  useEffect(() => {
    const dinle = () => setYol(hashYolu())
    window.addEventListener('hashchange', dinle)
    return () => window.removeEventListener('hashchange', dinle)
  }, [])

  // Bildirilmemiş panik değer sayacı: menüde kırmızı rozet. Teknisyen/uzman için 5 sn'de bir.
  const panikGorur = oturum?.rol === 'Teknisyen' || oturum?.rol === 'Uzman'
  const panikYenile = () => {
    if (panikGorur) api<unknown[]>('/api/panik/bekleyen').then((l) => setPanikSayisi(l.length)).catch(() => {})
  }
  useEffect(panikYenile, [panikGorur])
  useAralik(panikYenile, 5000)

  if (!oturum) return <Giris />

  const izinli = menu.filter((m) => m.roller.includes(oturum.rol))
  const etkin = izinli.find((m) => yol === m.yol || yol.startsWith(m.yol + '/')) ? yol : izinli[0].yol
  if (etkin !== yol) window.history.replaceState(null, '', `#${etkin}`)

  const numuneId = /^\/numuneler\/(\d+)$/.exec(etkin)?.[1]
  let sayfa
  if (numuneId) sayfa = <NumuneDetay id={Number(numuneId)} />
  else if (etkin === '/numuneler') sayfa = <IsListesi />
  else if (etkin === '/panik') sayfa = <PanikTakip />
  else if (etkin === '/cihazlar') sayfa = <CihazMonitoru />
  else if (etkin === '/raporlar') sayfa = <Raporlar />
  else sayfa = <NumuneKabul />

  return (
    <div className="uygulama">
      <aside className="yan-menu">
        <div className="logo">
          <img src="/favicon.svg" width={28} height={28} alt="" />
          <div>MiniLBYS<small>Laboratuvar bilgi yönetim simülatörü</small></div>
        </div>
        <nav>
          {izinli.map((m) => (
            <a key={m.yol} href={`#${m.yol}`} className={etkin.startsWith(m.yol) ? 'aktif' : ''}>
              {m.ad}
              {m.yol === '/panik' && panikSayisi > 0 && <span className="rozet kirmizi" style={{ marginLeft: 8 }}>{panikSayisi}</span>}
            </a>
          ))}
        </nav>
        <div className="alt kullanici-kutu">
          <strong>{oturum.adSoyad}</strong>
          <span>{rolAdi[oturum.rol]} · <span className="mono">{oturum.kullaniciAdi}</span></span>
          <button className="kucuk ikincil" onClick={() => { cikisYap(); git('') }}>Çıkış yap</button>
        </div>
      </aside>
      <main className="icerik">
        <div className="simulasyon-bandi">
          SİMÜLASYON · Hastalar ve sonuçlar sentetiktir. Cihazlar yerel sanal analizörlerdir (ASTM E1381/E1394 ve HL7 v2.5 / MLLP).
          Referans ve panik aralıkları temsilidir; klinik karar için kullanılamaz.
        </div>
        {sayfa}
      </main>
    </div>
  )
}
