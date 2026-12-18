import { Ikon, type IkonAdi } from '../ikon'
import type { Oturum } from './api'
import { R, TelemetriSeridi } from './bilesen/temel'
import { DurumSaglayici, useDurum } from './durum'
import Hasta from './ekran/Hasta'
import Onay from './ekran/Onay'
import Senkron from './ekran/Senkron'
import Servis from './ekran/Servis'
import Tara from './ekran/Tara'
import Uygula from './ekran/Uygula'
import './hemsire.css'
import { git, useRota } from './rota'

const SEKMELER: { yol: string; ad: string; ikon: IkonAdi }[] = [
  { yol: '/servis', ad: 'Servis', ikon: 'liste' },
  { yol: '/tara', ad: 'Tara', ikon: 'tara' },
  { yol: '/senkron', ad: 'Senkron', ikon: 'senkron' },
  { yol: '/onay', ad: 'Onay QR', ikon: 'qr' },
]

/** Hemşire uygulaması: telefon tarayıcısında açılır, masaüstünde 430 px'lik cihaz çerçevesinde ortalanır. */
export default function HemsireUygulamasi({ oturum, onCikis }: { oturum: Oturum; onCikis: () => void }) {
  return (
    <DurumSaglayici oturum={oturum} onCikis={onCikis}>
      <div className="tel-sahne"><div className="tel"><Ekranlar /></div></div>
    </DurumSaglayici>
  )
}

function Ekranlar() {
  const yol = useRota()
  const [, kok, arg] = yol.split('/')
  const sekmeli = SEKMELER.some((s) => s.yol === `/${kok}`)
  return (
    <>
      <TelemetriSeridi />
      <div style={{ flex: 1, display: 'flex', flexDirection: 'column', minHeight: 0, position: 'relative' }}>
        {kok === 'hasta' ? <Hasta key={arg} id={Number(arg)} />
          : kok === 'uygula' ? <Uygula key={arg} dozId={Number(arg)} />
            : kok === 'tara' ? <Tara />
              : kok === 'senkron' ? <Senkron />
                : kok === 'onay' ? <Onay />
                  : <Servis />}
      </div>
      {sekmeli && <SekmeCubugu aktif={`/${kok}`} />}
    </>
  )
}

function SekmeCubugu({ aktif }: { aktif: string }) {
  const { bekleyen, karantina } = useDurum()
  return (
    <nav className="sekme-cubugu">
      {SEKMELER.map((s) => {
        const sayi = s.yol === '/senkron' ? karantina || bekleyen : 0
        return (
          <button key={s.yol} className={`${aktif === s.yol ? 'aktif' : ''}${s.yol === '/tara' ? ' tara' : ''}`} onClick={() => git(s.yol)} aria-current={aktif === s.yol ? 'page' : undefined}>
            <Ikon ad={s.ikon} boy={22} kalinlik={aktif === s.yol ? 2 : 1.75} />{s.ad}
            {sayi > 0 && <span className="sayi" style={{ background: karantina ? R.engel : R.uyari }}>{sayi}</span>}
          </button>
        )
      })}
    </nav>
  )
}
