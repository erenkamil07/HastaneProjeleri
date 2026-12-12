import { useEffect, useState } from 'react'
import type { Rol } from './api'
import { cikisYap, oturumAl, oturumDinle } from './api'
import Giris from './sayfalar/Giris'
import HastaKabul from './sayfalar/HastaKabul'
import Poliklinik from './sayfalar/Poliklinik'
import Muayene from './sayfalar/Muayene'
import KesintiRiski from './sayfalar/KesintiRiski'
import ENabizKuyrugu from './sayfalar/ENabizKuyrugu'
import YoneticiPaneli from './sayfalar/YoneticiPaneli'
import DenetimLogu from './sayfalar/DenetimLogu'

// Menü sunucudaki yetki politikalarının aynısını izler; asıl kontrol API'dedir, menü yalnızca kolaylık.
const menu: { yol: string; ad: string; roller: Rol[] }[] = [
  { yol: '/kabul', ad: 'Hasta Kabul', roller: ['Sekreter', 'Yonetici'] },
  { yol: '/poliklinik', ad: 'Poliklinik', roller: ['Hekim', 'Faturaci', 'Yonetici'] },
  { yol: '/fatura', ad: 'Fatura Ön Denetimi', roller: ['Faturaci', 'Yonetici'] },
  { yol: '/enabiz', ad: 'e-Nabız Kuyruğu', roller: ['Yonetici'] },
  { yol: '/panel', ad: 'Yönetici Paneli', roller: ['Yonetici'] },
  { yol: '/denetim', ad: 'Denetim Logu', roller: ['Yonetici'] },
]

const rolAdi: Record<Rol, string> = { Sekreter: 'Hasta kabul', Hekim: 'Hekim', Faturaci: 'Faturacı', Yonetici: 'Yönetici' }

function hashYolu() {
  return window.location.hash.replace(/^#/, '')
}

export function git(yol: string) {
  window.location.hash = yol
}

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
  // İzin verilmeyen bir adrese elle gidilirse rolün ilk ekranına dön.
  const etkin = izinli.find((m) => yol === m.yol || yol.startsWith(m.yol + '/')) ? yol : izinli[0].yol
  // Adres çubuğu gösterilen sayfayla tutarlı kalsın (geçmişe yeni kayıt eklemeden).
  if (etkin !== yol) window.history.replaceState(null, '', `#${etkin}`)

  const muayeneId = /^\/poliklinik\/(\d+)$/.exec(etkin)?.[1]
  let sayfa
  if (muayeneId) sayfa = <Muayene id={Number(muayeneId)} />
  else if (etkin === '/poliklinik') sayfa = <Poliklinik />
  else if (etkin === '/fatura') sayfa = <KesintiRiski />
  else if (etkin === '/enabiz') sayfa = <ENabizKuyrugu />
  else if (etkin === '/panel') sayfa = <YoneticiPaneli />
  else if (etkin === '/denetim') sayfa = <DenetimLogu />
  else sayfa = <HastaKabul />

  return (
    <div className="uygulama">
      <aside className="yan-menu">
        <div className="logo">
          <img src="/favicon.svg" width={28} height={28} alt="" />
          <div>MiniHBYS<small>Hastane bilgi yönetim simülatörü</small></div>
        </div>
        <nav>
          {izinli.map((m) => (
            <a key={m.yol} href={`#${m.yol}`} className={etkin.startsWith(m.yol) ? 'aktif' : ''}>{m.ad}</a>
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
          SİMÜLASYON · Tüm hasta verileri sentetiktir. MEDULA ve e-Nabız bağlantıları yerel mock servislerdir; SUT kodları ve fiyatları temsilidir.
        </div>
        {sayfa}
      </main>
    </div>
  )
}
