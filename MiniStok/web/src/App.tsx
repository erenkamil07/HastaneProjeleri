import { useEffect, useState } from 'react'
import type { Rol } from './api'
import { cikisYap, oturumAl, oturumDinle } from './api'
import Giris from './sayfalar/Giris'
import SktRisk from './sayfalar/SktRisk'
import Stok from './sayfalar/Stok'
import MalKabul from './sayfalar/MalKabul'
import Sarf from './sayfalar/Sarf'
import Talepler from './sayfalar/Talepler'
import Hareketler from './sayfalar/Hareketler'
import Raporlar from './sayfalar/Raporlar'

// Menü sunucudaki politikalarla aynı rolleri izler; asıl kontrol API'dedir.
const menu: { yol: string; ad: string; roller: Rol[]; sayfa: () => React.ReactNode }[] = [
  { yol: '/risk', ad: 'SKT Risk Paneli', roller: ['Eczaci', 'Hemsire', 'Yonetici'], sayfa: () => <SktRisk /> },
  { yol: '/stok', ad: 'Stok', roller: ['Eczaci', 'Hemsire', 'Yonetici'], sayfa: () => <Stok /> },
  { yol: '/kabul', ad: 'Mal Kabul', roller: ['Eczaci'], sayfa: () => <MalKabul /> },
  { yol: '/sarf', ad: 'Hastaya Sarf', roller: ['Hemsire', 'Eczaci'], sayfa: () => <Sarf /> },
  { yol: '/talepler', ad: 'Talepler', roller: ['Eczaci', 'Hemsire'], sayfa: () => <Talepler /> },
  { yol: '/hareketler', ad: 'Hareket Defteri', roller: ['Eczaci', 'Hemsire', 'Yonetici'], sayfa: () => <Hareketler /> },
  { yol: '/raporlar', ad: 'Raporlar', roller: ['Eczaci', 'Yonetici'], sayfa: () => <Raporlar /> },
]
const rolAdi: Record<Rol, string> = { Eczaci: 'Eczacı (ana depo)', Hemsire: 'Servis hemşiresi', Yonetici: 'Yönetici' }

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
          <div>MiniStok<small>İlaç ve malzeme SKT / FEFO takibi</small></div>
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
          SİMÜLASYON · Ürünler, GTIN'ler, lotlar ve hareketler sentetiktir; İTS'ye bildirim yapılmaz. Karekodlar GS1 DataMatrix
          içeriğinin metin halidir (01 GTIN · 21 seri · 17 SKT · 10 lot).
        </div>
        {/* key: sayfa değişince durum sıfırlansın */}
        <div key={etkin.yol} style={{ display: 'contents' }}>{etkin.sayfa()}</div>
      </main>
    </div>
  )
}
