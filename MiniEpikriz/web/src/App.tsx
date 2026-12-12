import { useEffect, useState } from 'react'
import type { Rol } from './api'
import { cikisYap, oturumAl, oturumDinle } from './api'
import Giris from './sayfalar/Giris'
import Yatislar from './sayfalar/Yatislar'
import EpikrizSayfa from './sayfalar/Epikriz'
import Raporlar from './sayfalar/Raporlar'

// Menü sunucudaki politikalarla aynı rolleri izler; asıl kontrol API'dedir.
const menu: { yol: string; ad: string; roller: Rol[] }[] = [
  { yol: '/yatislar', ad: 'Yatışlar ve epikrizler', roller: ['Hekim', 'Asistan', 'Yonetici'] },
  { yol: '/raporlar', ad: 'Kalite raporları', roller: ['Hekim', 'Yonetici'] },
]
const rolAdi: Record<Rol, string> = { Hekim: 'Uzman hekim', Asistan: 'Asistan hekim', Yonetici: 'Kalite birimi' }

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
  const izinli = menu.filter((m) => m.roller.includes(oturum.rol))
  const epikrizId = /^\/epikriz\/(\d+)$/.exec(yol)?.[1]
  const etkin = epikrizId ? menu[0] : izinli.find((m) => yol === m.yol) ?? izinli[0]
  if (!epikrizId && etkin.yol !== yol) window.history.replaceState(null, '', `#${etkin.yol}`)

  return (
    <div className="uygulama">
      <aside className="yan-menu">
        <div className="logo">
          <img src="/favicon.svg" width={28} height={28} alt="" />
          <div>MiniEpikriz<small>Kaynağa bağlı epikriz taslağı</small></div>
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
        <div className="simulasyon-bandi">SİMÜLASYON · Hasta ve klinik veriler sentetiktir. Taslaklar hekim onayı olmadan kullanılmaz.</div>
        {epikrizId ? <EpikrizSayfa key={epikrizId} yatisId={Number(epikrizId)} />
          : etkin.yol === '/raporlar' ? <Raporlar /> : <Yatislar />}
      </main>
    </div>
  )
}
