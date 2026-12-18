import { useRef, useState, type CSSProperties, type ReactNode } from 'react'
import { Ikon, type IkonAdi } from '../../ikon'
import { useDurum } from '../durum'
import { geri, git } from '../rota'

/** Renkler (hex: saydamlık eklemek için). Tasarım dili: "Klinik Telemetri & Donanım Kilidi". */
export const R = {
  zemin: '#0B0F17', yuzey: '#131A26', yuksek: '#1B2434', cizgi: '#293548', metin: '#F1F5F9', ikincil: '#94A3B8', soluk: '#64748B',
  onay: '#10B981', uyari: '#F59E0B', engel: '#EF4444', imza: '#38BDF8',
} as const

export const ZAMAN_RENK: Record<string, string> = { BEKLIYOR: R.cizgi, ZAMANINDA: R.onay, GEC: R.uyari, KACIRILDI: R.engel, UYGULANDI: R.soluk, IPTAL: R.soluk }
export const ZAMAN_ETIKET: Record<string, string> = { BEKLIYOR: 'BEKLİYOR', ZAMANINDA: 'ZAMANINDA', GEC: 'GEÇ', KACIRILDI: 'KAÇIRILDI', UYGULANDI: 'UYGULANDI', IPTAL: 'İPTAL' }

/** Dokunsal geri bildirim: Android Chrome'da titreşim; desteklemeyen tarayıcıda sessizce geçer. */
const titret = (d: number | number[]) => { try { navigator.vibrate?.(d) } catch { /* desteklenmiyor */ } }
export const dokun = { hafif: () => titret(10), basari: () => titret([20, 40, 30]), uyari: () => titret([40, 60, 40]), hata: () => titret([80, 50, 80, 50, 120]) }

export const mono = (boy = 13, renk: string = R.metin, kalin = false): CSSProperties => ({ fontFamily: 'var(--mono)', fontVariantNumeric: 'tabular-nums', fontSize: boy, color: renk, fontWeight: kalin ? 700 : 400 })
export const yazi = (boy = 15, renk: string = R.metin, agirlik = 400): CSSProperties => ({ fontSize: boy, color: renk, fontWeight: agirlik })
export const etiket = (renk: string = R.ikincil, boy = 11): CSSProperties => ({ fontSize: boy, fontWeight: 600, letterSpacing: '.1em', textTransform: 'uppercase', color: renk })

export function Logo({ boy = 24 }: { boy?: number }) {
  return (
    <span style={{ display: 'inline-flex', alignItems: 'center', gap: 8, fontSize: boy, fontWeight: 600, letterSpacing: -0.4 }}>
      <Ikon ad="kalkan" boy={Math.round(boy * 0.85)} renk={R.imza} />Doz<span style={{ color: R.imza, marginLeft: -8 }}>Kalkan</span>
    </span>
  )
}

/** Her ekranın üstündeki 28 px telemetri şeridi: bağlantı, kuyruk, çakışma. Asla "senkron" yalanı söylemez. */
export function TelemetriSeridi() {
  const { cevrimici, bekleyen, karantina, senkronda, cihaz } = useDurum()
  const renk = cevrimici ? R.onay : R.uyari
  return (
    <button className="t-serit" onClick={() => git('/senkron')} aria-label={`${cevrimici ? 'Çevrimiçi' : 'Çevrimdışı'}, kuyrukta ${bekleyen}, çakışma ${karantina}`}>
      <span style={{ color: renk, fontWeight: 700 }}>
        <span className={`nokta${cevrimici ? '' : ' nabiz'}`} style={{ background: renk }} />
        {cevrimici ? (senkronda ? 'ONLINE · SENKRON…' : 'ONLINE') : 'OFFLINE · YEREL KUYRUK'}
      </span>
      <span style={{ display: 'flex', gap: 10 }}>
        <span>{cihaz}</span>
        <span style={{ color: bekleyen ? R.uyari : undefined, fontWeight: bekleyen ? 700 : 400 }}>KUYRUK: {bekleyen}</span>
        {karantina > 0 && <span className="cakisma">ÇAKIŞMA: {karantina}</span>}
      </span>
    </button>
  )
}

export function Baslik({ ust, baslik, sag, geriVar }: { ust?: string; baslik: string; sag?: ReactNode; geriVar?: boolean }) {
  return (
    <div className="t-baslik">
      {geriVar && <button className="t-geri" onClick={geri} aria-label="Geri"><Ikon ad="geri" boy={22} /></button>}
      <div style={{ flex: 1, minWidth: 0 }}>
        {ust && <div style={etiket()} className="tek-satir">{ust}</div>}
        <h1>{baslik}</h1>
      </div>
      {sag}
    </div>
  )
}

export function Rozet({ metin, renk, dolu }: { metin: string; renk: string; dolu?: boolean }) {
  return (
    <span style={{ border: `1px solid ${renk}`, background: dolu ? renk : 'transparent', borderRadius: 3, padding: '1px 6px', ...etiket(dolu ? R.zemin : renk, 10), letterSpacing: '.08em', whiteSpace: 'nowrap' }}>{metin}</span>
  )
}

/** 56 px tam genişlik eylem butonu. */
export function EylemButonu({ metin, ikon, onClick, renk = R.imza, pasif, ikincil }: {
  metin: string; ikon?: IkonAdi; onClick: () => void; renk?: string; pasif?: boolean; ikincil?: boolean
}) {
  return (
    <button className={`eylem${ikincil ? ' ikincil' : ''}`} disabled={pasif} onClick={() => { dokun.hafif(); onClick() }}
      style={ikincil ? undefined : { borderColor: renk, color: renk, background: renk + '1A' }}>
      {ikon && <Ikon ad={ikon} boy={20} />}<span>{metin}</span>
    </button>
  )
}

/** Basılı tut → işle (650 ms). Yanlışlıkla dokunmayla kayıt açılmaz; bırakılınca dolum geri sarılır. */
export function BasiliTutButonu({ metin, onTamam, renk = R.onay, pasif }: { metin: string; onTamam: () => void; renk?: string; pasif?: boolean }) {
  const [basili, setBasili] = useState(false)
  const zaman = useRef<number | null>(null)
  const dolum = useRef<HTMLSpanElement>(null)
  const ayarla = (oran: number, sure: number) => {
    if (!dolum.current) return
    dolum.current.style.transition = `width ${sure}ms cubic-bezier(0.2, 0.9, 0.3, 1)`
    dolum.current.style.width = `${oran * 100}%`
  }
  const basla = (e: React.PointerEvent) => {
    if (pasif) return
    try { e.currentTarget.setPointerCapture(e.pointerId) } catch { /* yapay olay */ }
    setBasili(true)
    dokun.hafif()
    ayarla(1, 650)
    zaman.current = window.setTimeout(() => { zaman.current = null; dokun.basari(); setBasili(false); ayarla(0, 0); onTamam() }, 650)
  }
  const birak = () => {
    if (zaman.current) { clearTimeout(zaman.current); zaman.current = null }
    setBasili(false)
    ayarla(0, 160)
  }
  return (
    <button className="eylem" disabled={pasif} onPointerDown={basla} onPointerUp={birak} onPointerCancel={birak} onPointerLeave={birak}
      onContextMenu={(e) => e.preventDefault()} aria-description="Kaydetmek için basılı tutun"
      style={{ borderColor: pasif ? R.cizgi : renk, color: pasif ? R.ikincil : renk, background: 'transparent' }}>
      <span className="dolum" ref={dolum} style={{ background: renk + '40' }} />
      <Ikon ad={pasif ? 'kilit' : 'muhur'} boy={20} /><span>{basili ? 'BIRAKMA…' : metin}</span>
    </button>
  )
}

export function Bos({ ikon, metin, alt }: { ikon: IkonAdi; metin: string; alt?: string }) {
  return (
    <div className="t-bos">
      <Ikon ad={ikon} boy={32} renk={R.soluk} />
      <div style={yazi(15, R.ikincil, 500)}>{metin}</div>
      {alt && <div style={{ ...yazi(13, R.soluk), maxWidth: 280 }}>{alt}</div>}
    </div>
  )
}
