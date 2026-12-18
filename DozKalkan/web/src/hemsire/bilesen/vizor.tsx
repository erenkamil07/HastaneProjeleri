import { useEffect, useRef, useState } from 'react'
import { Ikon } from '../../ikon'
import { kv } from '../../profil'
import { okuyucuAl } from './okuyucu'
import { dokun, etiket, mono, R, yazi } from './temel'

export interface SimSecenek { baslik: string; alt: string; deger: string; vurgu?: string }
type KameraDurumu = { tur: 'kapali' } | { tur: 'aciliyor' } | { tur: 'acik' } | { tur: 'yok'; neden: string }

const kameraDesteklenmiyor = (): string | null =>
  !window.isSecureContext ? 'Kamera için HTTPS gerekir (npm run dev:telefon)' : !navigator.mediaDevices?.getUserMedia ? 'Bu tarayıcıda kamera yok' : null

/**
 * Tarama vizörü: arka kamera, %65 maske, 260×156 pencere, köşe braketleri, altta canlı ayrıştırma şeridi. Hatalı
 * okumada braketler 150 ms kehribar titrer. Kamerasız ortam için "Simüle barkod" çekmecesi aynı onOku yolunu kullanır.
 */
export function Vizor({ adim, ipucu, onOku, secenekler, serit }: {
  adim: string
  ipucu: string
  /** Hata mesajı döndürürse okuma reddedilir. */
  onOku: (metin: string) => string | null
  secenekler: SimSecenek[]
  serit: (sonOkuma: string | null) => [string, string][]
}) {
  const [titresim, setTitresim] = useState(false)
  const [hata, setHata] = useState<string | null>(null)
  const [son, setSon] = useState<string | null>(null)
  const [cekmece, setCekmece] = useState(false)
  const [kamera, setKamera] = useState<KameraDurumu>(() => {
    const n = kameraDesteklenmiyor()
    return n ? { tur: 'yok', neden: n } : { tur: 'kapali' }
  })
  const video = useRef<HTMLVideoElement>(null)
  const akis = useRef<MediaStream | null>(null)
  const kilit = useRef<{ metin: string; an: number } | null>(null)
  const okuRef = useRef(onOku)
  okuRef.current = onOku

  const oku = (metin: string) => {
    const an = Date.now()
    if (kilit.current && kilit.current.metin === metin && an - kilit.current.an < 2000) return
    kilit.current = { metin, an }
    setSon(metin)
    const h = okuRef.current(metin)
    setHata(h)
    if (h) {
      dokun.uyari()
      setTitresim(true)
      setTimeout(() => setTitresim(false), 150)
    } else dokun.hafif()
  }
  const okuDis = useRef(oku)
  okuDis.current = oku

  const kameraAc = async () => {
    setKamera({ tur: 'aciliyor' })
    try {
      const s = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 } }, audio: false })
      akis.current = s
      if (video.current) { video.current.srcObject = s; await video.current.play().catch(() => {}) }
      kv.yaz('kamera', '1')
      setKamera({ tur: 'acik' })
    } catch (e) {
      kv.sil('kamera')
      setKamera({ tur: 'yok', neden: (e as Error).name === 'NotAllowedError' ? 'Kamera izni verilmedi' : 'Kamera açılamadı' })
    }
  }

  // Daha önce izin verildiyse kamera kendiliğinden açılır; ekran kapanınca akış durur.
  useEffect(() => {
    if (kamera.tur === 'kapali' && kv.al('kamera') === '1') kameraAc()
    return () => { akis.current?.getTracks().forEach((t) => t.stop()); akis.current = null }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  // Okuma döngüsü: ~6 kare/sn yeter, pil ve işlemciyi yormaz.
  useEffect(() => {
    if (kamera.tur !== 'acik') return
    let bitti = false
    let t = 0
    const dongu = async () => {
      if (bitti) return
      const v = video.current
      if (v && v.readyState >= 2) {
        try {
          const o = await okuyucuAl()
          const sonuc = await o.detect(v)
          if (!bitti && sonuc[0]?.rawValue) okuDis.current(sonuc[0].rawValue)
        } catch { /* kare atlanır */ }
      }
      t = window.setTimeout(dongu, 160)
    }
    dongu()
    return () => { bitti = true; clearTimeout(t) }
  }, [kamera.tur])

  const uyari = titresim || !!hata
  const alanlar = serit(son)

  return (
    <div style={{ display: 'flex', flexDirection: 'column' }}>
      <div className="vizor-adim">
        <span style={mono(12, R.imza, true)}>{adim}</span>
        <span style={yazi(13, R.ikincil)} className="tek-satir">{ipucu}</span>
      </div>
      <div className="sahne">
        <video ref={video} playsInline muted style={{ display: kamera.tur === 'acik' ? 'block' : 'none' }} />
        <div className="maske">
          <div className="m" /><div className="m" /><div className="m" />
          <div className="m" />
          <div className={`pencere${uyari ? ' uyari' : ''}`}>
            <span className="kose su" /><span className="kose sau" /><span className="kose sa" /><span className="kose saa" />
            {kamera.tur === 'acik' && <span className="tarama-cizgisi" />}
            {kamera.tur === 'kapali' && <button className="kamera-btn" onClick={kameraAc}><Ikon ad="kamera" boy={14} /> Kamerayı aç</button>}
            {kamera.tur === 'aciliyor' && <span>Kamera açılıyor…</span>}
            {kamera.tur === 'yok' && <><Ikon ad="tara" boy={28} renk={R.soluk} /><span>{kamera.neden} —<br />SİMÜLE BARKOD ile okutun</span></>}
          </div>
          <div className="m" />
          <div className="m" /><div className="m" /><div className="m" />
        </div>
      </div>
      <div className={`ayristirma${hata ? ' hata' : ''}`}>
        {hata ? <><Ikon ad="ucgen" boy={16} renk={R.uyari} /><span style={{ flex: 1 }}>{hata}</span></>
          : alanlar.length ? alanlar.map(([ai, d]) => <span key={ai}><span style={{ color: R.imza }}>({ai})</span>{d}</span>)
            : <span style={{ color: R.soluk }}>— okuma bekleniyor —</span>}
      </div>
      <button className="sim-btn" onClick={() => setCekmece(true)}><Ikon ad="barkod" boy={16} />Simüle barkod</button>
      {cekmece && <SimCekmece kapat={() => setCekmece(false)} secenekler={secenekler} sec={(d) => { setCekmece(false); setTimeout(() => oku(d), 120) }} />}
    </div>
  )
}

function SimCekmece({ kapat, secenekler, sec }: { kapat: () => void; secenekler: SimSecenek[]; sec: (d: string) => void }) {
  const [elle, setElle] = useState('')
  return (
    <>
      <div className="t-perde" onClick={kapat} />
      <div className="t-cekmece" role="dialog" aria-label="Simüle barkod">
        <div className="tutamac" />
        <div style={{ ...etiket(), padding: '0 16px 6px' }}>Simüle barkod · etiket listesi</div>
        <div style={{ overflowY: 'auto' }}>
          {secenekler.map((o) => (
            <button key={o.deger + o.baslik} className="secenek-satir" onClick={() => sec(o.deger)}>
              <span style={{ flex: 1, minWidth: 0 }}>
                <span style={{ ...yazi(15, R.metin, 500), display: 'block' }} className="tek-satir">{o.baslik}</span>
                <span style={{ ...mono(11, R.ikincil), display: 'block' }} className="tek-satir">{o.alt}</span>
              </span>
              {o.vurgu && <span style={etiket(o.vurgu === 'Uygun kutu' ? R.ikincil : R.uyari, 10)}>{o.vurgu}</span>}
            </button>
          ))}
        </div>
        <form style={{ display: 'flex', alignItems: 'center', gap: 12, margin: '10px 16px 0', border: `1px solid ${R.cizgi}`, borderRadius: 6, padding: '0 12px' }}
          onSubmit={(e) => { e.preventDefault(); if (elle.trim()) sec(elle.trim().replaceAll('<GS>', '\u001d')) }}>
          <input value={elle} onChange={(e) => setElle(e.target.value)} placeholder="Ham metin yapıştır (GS için <GS>)" autoCapitalize="none" autoCorrect="off"
            style={{ ...mono(13), flex: 1, padding: '10px 0', border: 0, background: 'none', outline: 'none', minWidth: 0 }} />
          <button type="submit" style={{ ...etiket(R.imza), border: 0, background: 'none' }}>Okut</button>
        </form>
      </div>
    </>
  )
}
