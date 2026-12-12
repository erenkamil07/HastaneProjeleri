import { useEffect, useState } from 'react'
import type { Rol } from './api'
import { cikisYap, oturumAl, oturumDinle } from './api'
import Giris from './sayfalar/Giris'
import Gunluk from './sayfalar/Gunluk'
import Hatirlatma from './sayfalar/Hatirlatma'
import RandevuVer from './sayfalar/RandevuVer'
import Model from './sayfalar/Model'
import Raporlar from './sayfalar/Raporlar'

// Menü sunucudaki politikalarla aynı rolleri izler; asıl kontrol API'dedir.
const menu: { yol: string; ad: string; roller: Rol[]; sayfa: () => React.ReactNode }[] = [
  { yol: '/gunluk', ad: 'Günlük Liste', roller: ['Sekreter', 'Yonetici'], sayfa: () => <Gunluk /> },
  { yol: '/hatirlatma', ad: 'Hatırlatma Listesi', roller: ['Sekreter', 'Yonetici'], sayfa: () => <Hatirlatma /> },
  { yol: '/randevu-ver', ad: 'Randevu Ver', roller: ['Sekreter', 'Yonetici'], sayfa: () => <RandevuVer /> },
  { yol: '/model', ad: 'Model', roller: ['Yonetici'], sayfa: () => <Model /> },
  { yol: '/raporlar', ad: 'Raporlar', roller: ['Yonetici'], sayfa: () => <Raporlar /> },
]
const rolAdi: Record<Rol, string> = { Sekreter: 'Poliklinik sekreteri', Yonetici: 'Yönetici' }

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

  const izinli = menu.filter((m) => m.roller.includes(oturum.rol))
  const etkin = izinli.find((m) => yol === m.yol) ?? izinli[0]
  if (etkin.yol !== yol) window.history.replaceState(null, '', `#${etkin.yol}`)

  return (
    <div className="uygulama">
      <aside className="yan-menu">
        <div className="logo">
          <img src="/favicon.svg" width={28} height={28} alt="" />
          <div>MiniRandevu<small>Randevuya gelmeme riski</small></div>
        </div>
        <nav>
          {izinli.map((m) => <a key={m.yol} href={`#${m.yol}`} className={etkin.yol === m.yol ? 'aktif' : ''}>{m.ad}</a>)}
        </nav>
        <div className="alt kullanici-kutu">
          <strong>{oturum.adSoyad}</strong>
          <span>{rolAdi[oturum.rol]} · <span className="mono">{oturum.kullaniciAdi}</span></span>
          <button className="kucuk ikincil" onClick={() => { cikisYap(); git('') }}>Çıkış yap</button>
        </div>
      </aside>
      <main className="icerik">
        <div className="simulasyon-bandi">
          SİMÜLASYON · Hastalar, randevular ve sonuçlar sentetiktir. Tahminler yalnız hatırlatma ve ek randevu kararını destekler; hiçbir hastanın randevusu riske göre kısıtlanmaz.
        </div>
        {/* key: sayfa değişince durum sıfırlansın */}
        <div key={etkin.yol} style={{ display: 'contents' }}>{etkin.sayfa()}</div>
      </main>
    </div>
  )
}
