import { useEffect, useState } from 'react'
import type { Rol } from './api'
import { api, cikisYap, oturumAl, oturumDinle } from './api'
import { useVeri } from './ortak'
import Giris from './sayfalar/Giris'
import CizelgeSayfa from './sayfalar/Cizelge'
import Nobetlerim from './sayfalar/Nobetlerim'
import Degisimler from './sayfalar/Degisimler'
import Izinler from './sayfalar/Izinler'
import Raporlar from './sayfalar/Raporlar'

interface Ozet { bekleyenIzin: number; sorumluOnayiBekleyen: number; yanitimiBekleyen: number }

// Menü sunucudaki politikalarla aynı rolleri izler; asıl kontrol API'dedir.
const menu: { yol: string; ad: string; roller: Rol[]; sayfa: () => React.ReactNode; sayac?: (o: Ozet) => number }[] = [
  { yol: '/nobetlerim', ad: 'Nöbetlerim', roller: ['Personel'], sayfa: () => <Nobetlerim /> },
  { yol: '/cizelge', ad: 'Nöbet Çizelgesi', roller: ['Sorumlu', 'Yonetici', 'Personel'], sayfa: () => <CizelgeSayfa /> },
  { yol: '/degisimler', ad: 'Nöbet Değişimleri', roller: ['Personel', 'Sorumlu', 'Yonetici'], sayfa: () => <Degisimler />,
    sayac: (o) => (oturumAl()?.rol === 'Personel' ? o.yanitimiBekleyen : o.sorumluOnayiBekleyen) },
  { yol: '/izinler', ad: 'İzinler', roller: ['Sorumlu', 'Yonetici'], sayfa: () => <Izinler />, sayac: (o) => o.bekleyenIzin },
  { yol: '/raporlar', ad: 'Raporlar', roller: ['Sorumlu', 'Yonetici'], sayfa: () => <Raporlar /> },
]
const rolAdi: Record<Rol, string> = { Personel: 'Hekim', Sorumlu: 'Birim sorumlusu', Yonetici: 'Yönetici' }

const hashYolu = () => window.location.hash.replace(/^#/, '')
export const git = (yol: string) => { window.location.hash = yol }

export default function App() {
  const [yol, setYol] = useState(hashYolu())
  const [oturum, setOturum] = useState(oturumAl())

  useEffect(() => oturumDinle(() => setOturum(oturumAl())), [])
  useEffect(() => {
    const dinle = () => setYol(hashYolu())
    window.addEventListener('hashchange', dinle)
    return () => window.removeEventListener('hashchange', dinle)
  }, [])

  if (!oturum) return <Giris />
  return <Kabuk yol={yol} />
}

function Kabuk({ yol }: { yol: string }) {
  const oturum = oturumAl()!
  const { veri: ozet } = useVeri(() => api<Ozet>('/api/ozet'), [yol])
  const izinli = menu.filter((m) => m.roller.includes(oturum.rol))
  const etkin = izinli.find((m) => yol === m.yol) ?? izinli[0]
  if (etkin.yol !== yol) window.history.replaceState(null, '', `#${etkin.yol}`)

  return (
    <div className="uygulama">
      <aside className="yan-menu">
        <div className="logo">
          <img src="/favicon.svg" width={28} height={28} alt="" />
          <div>MiniNobet<small>Hekim nöbet çizelgesi</small></div>
        </div>
        <nav>
          {izinli.map((m) => {
            const n = ozet && m.sayac ? m.sayac(ozet) : 0
            return (
              <a key={m.yol} href={`#${m.yol}`} className={etkin.yol === m.yol ? 'aktif' : ''}>
                {m.ad} {n > 0 && <span className="rozet sari" style={{ float: 'right', padding: '0 7px' }}>{n}</span>}
              </a>
            )
          })}
        </nav>
        <div className="alt kullanici-kutu">
          <strong>{oturum.adSoyad}</strong>
          <span>{rolAdi[oturum.rol]} · <span className="mono">{oturum.kullaniciAdi}</span></span>
          <button className="kucuk ikincil" onClick={() => { cikisYap(); git('') }}>Çıkış yap</button>
        </div>
      </aside>
      <main className="icerik">
        <div className="simulasyon-bandi">SİMÜLASYON · Personel, izin ve nöbet verileri sentetiktir.</div>
        <div key={etkin.yol} style={{ display: 'contents' }}>{etkin.sayfa()}</div>
      </main>
    </div>
  )
}
