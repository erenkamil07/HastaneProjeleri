import { useState } from 'react'
import { api, sayi } from '../api'
import { SeviyeRozeti, useVeri } from '../ortak'
import type { Seviye } from '../api'

interface OzetSatir { servis: string; taburcu: number; onayli: number; taslak: number; bekleyen: number; medyanOnaySaat?: number; duzeltmesizOnayYuzde?: number }
interface BulguSatir { kod: string; seviye: Seviye; adet: number; epikriz: number; yuzde: number }
interface DuzenSatir { servis: string; onaylayan: string; onaylanan: number; ortDegisimYuzde: number; enFazlaDegisimYuzde: number; ortSurum: number; duzeltilen: number }

const kodAciklama: Record<string, string> = {
  EKSIK_BOLUM: 'Zorunlu bölüm boş', KAYNAKSIZ_CUMLE: 'Dosyaya dayanmayan cümle', SAYI_DESTEKSIZ: 'Kaynakta olmayan sayısal değer',
  GECERSIZ_KAYNAK: 'Dosyada olmayan kayda atıf', KESIN_TANI_YOK: 'Kesin tanı girilmemiş', TANI_ATLANMIS: 'Kodlu tanı epikrizde yok',
  ANORMAL_LAB_ATLANMIS: 'Anormal son lab anılmamış', ILAC_EKSIK: 'Taburcu ilacı eksik', ILAC_KESILMIS: 'Kesilmiş ilaç taburcu listesinde',
  ICD_ONERI: 'Notta geçen, kodlanmamış tanı', TABURCU_OLMADI: 'Hasta taburcu değil',
}
// Kategorik seriler (doğrulanmış referans paleti): onaylı, taslak; bekleyen nötr gri
const renk = { onayli: 'var(--seri-1)', taslak: 'var(--seri-2)', bekleyen: '#b8c0c5' }

export default function Raporlar() {
  const [gun, setGun] = useState(30)
  const ozet = useVeri(() => api<OzetSatir[]>(`/api/raporlar/ozet?gun=${gun}`), [gun]).veri ?? []
  const bulgu = useVeri(() => api<BulguSatir[]>(`/api/raporlar/bulgular?gun=${gun}`), [gun]).veri ?? []
  const duzen = useVeri(() => api<DuzenSatir[]>(`/api/raporlar/duzenleme?gun=${gun}`), [gun]).veri ?? []
  const top = (f: (o: OzetSatir) => number) => ozet.reduce((a, o) => a + f(o), 0)
  const enCok = Math.max(1, ...bulgu.map((b) => b.adet))

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Kalite raporları</h1>
          <p>SQL Server saklı yordamlarından: epikriz tamamlanma, doğrulama bulguları ve hekim düzenleme yükü.</p>
        </div>
        <select aria-label="Dönem" value={gun} onChange={(e) => setGun(Number(e.target.value))}>
          <option value={7}>Son 7 gün</option><option value={30}>Son 30 gün</option><option value={90}>Son 90 gün</option>
        </select>
      </div>

      <div className="istatistikler">
        <div className="kart istatistik"><span className="deger">{top((o) => o.taburcu)}</span><span className="etiket">Taburcu</span></div>
        <div className="kart istatistik"><span className="deger">%{sayi(100 * top((o) => o.onayli) / Math.max(1, top((o) => o.taburcu)))}</span><span className="etiket">Epikrizi onaylı</span></div>
        <div className="kart istatistik"><span className="deger">{top((o) => o.bekleyen)}</span><span className="etiket">Epikrizi yazılmamış</span></div>
        <div className="kart istatistik"><span className="deger">{sayi(Math.max(0, ...ozet.map((o) => o.medyanOnaySaat ?? 0)), 1)} sa</span><span className="etiket">En yavaş servisin medyan onay süresi</span></div>
      </div>

      <div className="kart">
        <div className="kart-baslik">
          <h2>Servislere göre epikriz durumu</h2>
          <div className="lejant">
            <span style={{ '--r': renk.onayli } as React.CSSProperties}>Onaylı</span>
            <span style={{ '--r': renk.taslak } as React.CSSProperties}>Taslak</span>
            <span style={{ '--r': renk.bekleyen } as React.CSSProperties}>Epikriz yok</span>
          </div>
        </div>
        <table>
          <thead><tr><th>Servis</th><th style={{ width: '35%' }}>Dağılım</th><th className="sayi">Taburcu</th><th className="sayi">Onaylı</th><th className="sayi">Taslak</th><th className="sayi">Yok</th><th className="sayi">Medyan onay (saat)</th><th className="sayi">Düzeltmesiz onay</th></tr></thead>
          <tbody>
            {ozet.map((o) => (
              <tr key={o.servis}>
                <td><b>{o.servis}</b></td>
                <td>
                  <div className="yigin-cubuk" role="img" aria-label={`${o.onayli} onaylı, ${o.taslak} taslak, ${o.bekleyen} yok`}>
                    {(['onayli', 'taslak', 'bekleyen'] as const).filter((k) => o[k] > 0).map((k) => (
                      <i key={k} title={`${o[k]}`} style={{ width: `${(100 * o[k]) / o.taburcu}%`, background: renk[k] }} />
                    ))}
                  </div>
                </td>
                <td className="sayi">{o.taburcu}</td><td className="sayi">{o.onayli}</td><td className="sayi">{o.taslak}</td><td className="sayi">{o.bekleyen}</td>
                <td className="sayi">{sayi(o.medyanOnaySaat, 1)}</td><td className="sayi">%{sayi(o.duzeltmesizOnayYuzde, 0)}</td>
              </tr>
            ))}
            {ozet.length === 0 && <tr><td colSpan={8} className="bos">Bu dönemde taburcu yok.</td></tr>}
          </tbody>
        </table>
        <p className="soluk kucuk-metin" style={{ margin: '8px 0 0' }}>Düzeltmesiz onay: kural taslağı hiç değiştirilmeden onaylanan epikrizlerin oranı. Medyan, taburcudan onaya geçen süredir (PERCENTILE_CONT).</p>
      </div>

      <div className="izgara-2">
        <div className="kart">
          <h2>Aktif sürümlerdeki doğrulama bulguları</h2>
          <table className="kompakt">
            <thead><tr><th>Bulgu</th><th>Seviye</th><th style={{ width: '30%' }}></th><th className="sayi">Adet</th><th className="sayi">Pay</th></tr></thead>
            <tbody>
              {bulgu.map((b) => (
                <tr key={b.kod + b.seviye}>
                  <td>{kodAciklama[b.kod] ?? b.kod}<div className="mono soluk">{b.kod}</div></td>
                  <td><SeviyeRozeti s={b.seviye} /></td>
                  <td><div className="oran-cubuk"><i style={{ width: `${(100 * b.adet) / enCok}%` }} /></div></td>
                  <td className="sayi">{b.adet}</td><td className="sayi">%{sayi(b.yuzde, 1)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <div className="kart">
          <h2>Hekim düzenleme yükü (onaylananlar)</h2>
          <table className="kompakt">
            <thead><tr><th>Servis</th><th>Onaylayan</th><th className="sayi">Onay</th><th className="sayi">Düzeltilen</th><th className="sayi">Ort. sapma</th><th className="sayi">En fazla</th><th className="sayi">Ort. sürüm</th></tr></thead>
            <tbody>
              {duzen.map((d) => (
                <tr key={d.servis + d.onaylayan}>
                  <td>{d.servis}</td><td className="mono">{d.onaylayan}</td><td className="sayi">{d.onaylanan}</td><td className="sayi">{d.duzeltilen}</td>
                  <td className="sayi">%{sayi(d.ortDegisimYuzde, 1)}</td><td className="sayi">%{sayi(d.enFazlaDegisimYuzde, 1)}</td><td className="sayi">{sayi(d.ortSurum, 1)}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <p className="soluk kucuk-metin">Sapma: onaylanan metinde kural taslağına göre eklenen ve silinen cümlelerin oranı. Yüksek sapma, şablonun o serviste yetersiz kaldığını gösterir.</p>
        </div>
      </div>
    </div>
  )
}
