import { toSVG } from 'bwip-js/browser'
import QRCode from 'qrcode'
import { useEffect, useState } from 'react'
import { api, type Etiketler } from '../api'
import { Ikon } from '../ikon'

// Bileklik QR'ı (DKH:protokol) ve ilaç kutusu GS1 DataMatrix'i. Telefonun kamerası bunları okur.
export default function EtiketSayfasi() {
  const [veri, setVeri] = useState<Etiketler | null>(null)
  const [tur, setTur] = useState<'bileklik' | 'ilac'>('bileklik')
  const [qr, setQr] = useState<Record<string, string>>({})
  useEffect(() => { api<Etiketler>('/api/etiketler').then(setVeri) }, [])
  useEffect(() => {
    if (!veri) return
    Promise.all(veri.bileklikler.map(async (b) => [b.kod, await QRCode.toString(b.kod, { type: 'svg', margin: 0, errorCorrectionLevel: 'M' })] as const))
      .then((l) => setQr(Object.fromEntries(l)))
  }, [veri])

  if (!veri) return <div className="bos">Yükleniyor…</div>
  return (
    <>
      <div className="sayfa-baslik baskida-gizle">
        <div><div className="etiket">A4 · 2 × 4 · kesim payı 6 mm</div><h1>Etiket basımı</h1></div>
        <div style={{ display: 'flex', gap: 10 }}>
          <div className="secenekler">
            <button className={`secenek${tur === 'bileklik' ? ' aktif' : ''}`} onClick={() => setTur('bileklik')}>Hasta bileklikleri · QR</button>
            <button className={`secenek${tur === 'ilac' ? ' aktif' : ''}`} onClick={() => setTur('ilac')}>İlaç kutuları · GS1 DataMatrix</button>
          </div>
          <button className="dugme" onClick={() => print()}><Ikon ad="yazdir" boy={16} />Yazdır</button>
        </div>
      </div>
      <div className="ikincil baskida-gizle" style={{ fontSize: 13 }}>
        Basılan etiketleri telefonun <b>Tara</b> ekranına okutun. İlaç sayfasındaki <b>geri çağrılmış</b> ve <b>miadı geçmiş</b> kutular demo için bilerek eklendi; telefon bunları kilitler.
      </div>
      {tur === 'bileklik' ? (
        sayfala(veri.bileklikler).map((sayfa, n) => <div key={n} className="a4">
          {sayfa.map((b) => (
            <div key={b.kod} className="etiket-kutu">
              <span dangerouslySetInnerHTML={{ __html: qr[b.kod] ?? '' }} />
              <div>
                <div className="ad">{b.adSoyad}</div>
                <div className="m" style={{ marginTop: '2mm' }}>YATAK {b.yatak}<br />PROTOKOL {b.protokolNo}<br />D.T. {b.dogumTarihi.split('-').reverse().join('.')}</div>
                <div className="not">DozKalkan · hasta kimlik bilekliği<br />{b.kod}</div>
              </div>
            </div>
          ))}
        </div>)
      ) : (
        sayfala(veri.ilaclar).map((sayfa, n) => <div key={n} className="a4">
          {sayfa.map((i) => (
            <div key={i.ham} className="etiket-kutu">
              <span dangerouslySetInnerHTML={{ __html: dataMatrix(i.insanOkunur) }} />
              <div>
                <div className="ad" style={{ fontSize: '10.5pt' }}>{i.ilac}</div>
                <div className="m" style={{ marginTop: '1.5mm' }}>{i.insanOkunur.split(/(?=\(\d+\))/).map((p) => <div key={p}>{p}</div>)}</div>
                {i.not !== 'Uygun kutu' && <span className="bayrak">DEMO · {i.not.toLocaleUpperCase('tr-TR')}</span>}
              </div>
            </div>
          ))}
        </div>)
      )}
    </>
  )
}

/** GS1 DataMatrix: insan okunur (AI)değer metninden üretilir; FNC1 ve GS ayırıcılarını bwip-js yerleştirir. */
function dataMatrix(insanOkunur: string) {
  try {
    return toSVG({ bcid: 'gs1datamatrix', text: insanOkunur, scale: 3 })
  } catch (e) {
    return `<div style="color:#b91c1c;font-size:9pt">${(e as Error).message}</div>`
  }
}

const sayfala = <T,>(l: T[]) => Array.from({ length: Math.ceil(l.length / 8) }, (_, i) => l.slice(i * 8, i * 8 + 8))
