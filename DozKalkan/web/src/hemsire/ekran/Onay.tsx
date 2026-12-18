import QRCode from 'qrcode'
import { useEffect, useMemo, useState } from 'react'
import { Ikon } from '../../ikon'
import { base64Coz, DILIM_SANIYE, kalanSaniye, uret } from '../alan/onayQr'
import { Baslik, Bos, etiket, mono, R, yazi } from '../bilesen/temel'
import { yakin } from '../depo/yakin'
import { useDurum, useSimdi } from '../durum'

const HALKA = 220
const KALINLIK = 6
const YARICAP = (HALKA - KALINLIK) / 2
const CEVRE = 2 * Math.PI * YARICAP

/**
 * İkinci hemşirenin onay QR'ı: anahtar girişte cihaza iner, QR internetsiz üretilir ve 30 sn'de bir döner.
 * Halka saat yönünde erir; son 5 sn sabit kehribar (yanıp sönmez).
 */
export default function Onay() {
  const { oturum } = useDurum()
  const simdi = useSimdi(250)
  const anahtar = useMemo(() => (oturum.onayAnahtari ? base64Coz(oturum.onayAnahtari) : null), [oturum])
  const metin = anahtar ? uret(anahtar, oturum.id, simdi) : null
  const [svg, setSvg] = useState('')
  const kalan = kalanSaniye(simdi)
  const oran = (kalan - (simdi % 1000) / 1000) / DILIM_SANIYE
  const renk = kalan <= 5 ? R.uyari : R.imza

  useEffect(() => {
    if (!metin) return
    QRCode.toString(metin, { type: 'svg', margin: 0, errorCorrectionLevel: 'M', color: { dark: R.zemin, light: R.metin } }).then(setSvg)
    yakin.yayinla(metin, oturum.adSoyad)
  }, [metin, oturum.adSoyad])

  if (!anahtar || !metin) return <><Baslik baslik="Onay QR" /><Bos ikon="qr" metin="Onay anahtarı yalnızca hemşirelere verilir" /></>
  return (
    <>
      <Baslik ust="Çift onay · ikinci hemşire" baslik="Onay QR’ım" />
      <div className="govde" style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center' }}>
        <div style={{ position: 'relative', width: HALKA, height: HALKA, display: 'grid', placeItems: 'center', flex: 'none' }}>
          <svg width={HALKA} height={HALKA} style={{ position: 'absolute', inset: 0 }} aria-hidden="true">
            <circle cx={HALKA / 2} cy={HALKA / 2} r={YARICAP} stroke={R.cizgi} strokeWidth={KALINLIK} fill="none" />
            <circle cx={HALKA / 2} cy={HALKA / 2} r={YARICAP} stroke={renk} strokeWidth={KALINLIK} fill="none"
              strokeDasharray={`${CEVRE} ${CEVRE}`} strokeDashoffset={CEVRE * (1 - oran)} transform={`rotate(-90 ${HALKA / 2} ${HALKA / 2})`} />
          </svg>
          <div className="qr-zemin" dangerouslySetInnerHTML={{ __html: svg }} role="img" aria-label="Onay QR kodu" />
        </div>
        <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 6, marginTop: 22 }}>
          <div style={{ display: 'flex', alignItems: 'baseline', gap: 14 }}>
            <span style={mono(15, R.metin, true)}>DKO1 · {oturum.id}</span>
            <span style={mono(28, renk, true)}>00:{String(kalan).padStart(2, '0')}</span>
          </div>
          <span style={etiket()}>HMAC-SHA256 · 30S · {oturum.adSoyad}</span>
          <span style={mono(11, R.soluk)}>{metin}</span>
        </div>
      </div>
      <div style={{ display: 'flex', gap: 10, margin: 16, padding: 12, border: `1px solid ${R.cizgi}`, borderRadius: 6, flex: 'none' }}>
        <Ikon ad="kalkan" boy={16} renk={R.soluk} />
        <span style={{ ...yazi(12, R.ikincil), flex: 1, lineHeight: 1.4 }}>
          QR, girişte bu cihaza verilen gizli anahtarla imzalanır; internet gerekmez. Bir dakikadan eski QR (ekran görüntüsü) sunucuda reddedilir.
          Kendi QR’ınızla kendi uygulamanızı onaylayamazsınız.
        </span>
      </div>
    </>
  )
}
