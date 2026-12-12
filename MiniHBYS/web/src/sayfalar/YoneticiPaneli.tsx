import { useState } from 'react'
import { api, bugunIso, paraBicimi } from '../api'
import { useVeri } from '../ortak'

interface GunlukOzet {
  ozet: { basvuruSayisi: number; tekilHasta: number; bekleyenHasta: number; muayenesiBiten: number; faturalanan: number; provizyonHatasi: number; toplamTutar: number; panikDegerSayisi: number }
  branslar: { bransAdi: string; basvuruSayisi: number; toplamTutar: number }[]
  saatler: { saat: number; basvuruSayisi: number }[]
}
interface TrendSatiri { gun: string; basvuruSayisi: number; faturalananSayisi: number; toplamTutar: number; provizyonHatasi: number }
interface KuyrukSatiri { paketKodu: string; durum: string; paketSayisi: number; ortalamaDeneme: number; ortalamaGecikmeSn?: number }

export default function YoneticiPaneli() {
  const [tarih, setTarih] = useState(bugunIso())
  const gunluk = useVeri(() => api<GunlukOzet>(`/api/raporlar/gunluk-ozet?tarih=${tarih}`), [tarih])
  const trend = useVeri(() => api<TrendSatiri[]>('/api/raporlar/gunluk-trend?gun=14'))
  const kuyruk = useVeri(() => api<KuyrukSatiri[]>('/api/raporlar/enabiz-kuyruk'))

  const o = gunluk.veri?.ozet
  const enCokBrans = Math.max(1, ...(gunluk.veri?.branslar.map((b) => b.basvuruSayisi) ?? [1]))
  const enCokGun = Math.max(1, ...(trend.veri?.map((t) => t.basvuruSayisi) ?? [1]))
  const saatler = Array.from({ length: 11 }, (_, i) => i + 8).map((s) => ({ saat: s, sayi: gunluk.veri?.saatler.find((x) => x.saat === s)?.basvuruSayisi ?? 0 }))
  const enCokSaat = Math.max(1, ...saatler.map((s) => s.sayi))

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Yönetici Paneli</h1>
          <p>Raporlar ayrı <span className="mono">rapor</span> şemasındaki view ve stored procedure'lerden Dapper ile okunur.</p>
        </div>
        <input type="date" value={tarih} onChange={(e) => setTarih(e.target.value)} />
      </div>
      {gunluk.hata && <div className="uyari-kutu kirmizi">{gunluk.hata}</div>}

      {o && (
        <div className="kart istatistikler">
          <div className="istatistik"><span className="deger">{o.basvuruSayisi}</span><span className="etiket">Başvuru ({o.tekilHasta} tekil hasta)</span></div>
          <div className="istatistik"><span className="deger" style={{ color: 'var(--mavi)' }}>{o.bekleyenHasta}</span><span className="etiket">Bekleyen hasta</span></div>
          <div className="istatistik"><span className="deger" style={{ color: 'var(--yesil)' }}>{o.faturalanan}</span><span className="etiket">Faturalanan</span></div>
          <div className="istatistik"><span className="deger">{paraBicimi(o.toplamTutar)}</span><span className="etiket">Hizmet tutarı</span></div>
          <div className="istatistik"><span className="deger" style={{ color: o.provizyonHatasi ? 'var(--kirmizi)' : undefined }}>{o.provizyonHatasi}</span><span className="etiket">Provizyon hatası</span></div>
          <div className="istatistik"><span className="deger" style={{ color: o.panikDegerSayisi ? 'var(--kirmizi)' : undefined }}>{o.panikDegerSayisi}</span><span className="etiket">Panik değer</span></div>
        </div>
      )}

      <div className="izgara-2">
        <div className="kart">
          <h2>Branş dağılımı</h2>
          <div className="cubuk-grafik">
            {gunluk.veri?.branslar.length === 0 && <div className="bos">Veri yok.</div>}
            {gunluk.veri?.branslar.map((b) => (
              <div key={b.bransAdi} className="cubuk-satir">
                <span>{b.bransAdi}</span>
                <div className="cubuk" style={{ width: `${(100 * b.basvuruSayisi) / enCokBrans}%` }} />
                <span className="sayi">{b.basvuruSayisi}</span>
              </div>
            ))}
          </div>
        </div>
        <div className="kart">
          <h2>Saatlik yoğunluk</h2>
          <div className="sutun-grafik">
            {saatler.map((s) => (
              <div key={s.saat} className="sutun" title={`${s.saat}:00 — ${s.sayi} başvuru`}>
                <div style={{ height: `${(100 * s.sayi) / enCokSaat}%` }} />
                <span>{s.saat}</span>
              </div>
            ))}
          </div>
        </div>
      </div>

      <div className="kart">
        <h2>Son 14 gün</h2>
        <div className="sutun-grafik" style={{ height: 160 }}>
          {trend.veri?.map((t) => (
            <div key={t.gun} className="sutun" title={`${new Date(t.gun).toLocaleDateString('tr-TR')} — ${t.basvuruSayisi} başvuru, ${paraBicimi(t.toplamTutar)}`}>
              <div style={{ height: `${(100 * t.basvuruSayisi) / enCokGun}%` }} />
              <span>{new Date(t.gun).toLocaleDateString('tr-TR', { day: '2-digit', month: '2-digit' })}</span>
            </div>
          ))}
        </div>
        <table style={{ marginTop: 12 }}>
          <thead><tr><th>Gün</th><th className="sayi">Başvuru</th><th className="sayi">Faturalanan</th><th className="sayi">Provizyon hatası</th><th className="sayi">Tutar</th></tr></thead>
          <tbody>
            {trend.veri?.slice().reverse().map((t) => (
              <tr key={t.gun}>
                <td>{new Date(t.gun).toLocaleDateString('tr-TR', { weekday: 'short', day: '2-digit', month: '2-digit' })}</td>
                <td className="sayi">{t.basvuruSayisi}</td><td className="sayi">{t.faturalananSayisi}</td>
                <td className="sayi">{t.provizyonHatasi}</td><td className="sayi">{paraBicimi(t.toplamTutar)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="kart">
        <h2>e-Nabız entegrasyon sağlığı</h2>
        <table>
          <thead><tr><th>Paket</th><th>Durum</th><th className="sayi">Adet</th><th className="sayi">Ort. deneme</th><th className="sayi">Ort. gecikme (sn)</th></tr></thead>
          <tbody>
            {kuyruk.veri?.map((k) => (
              <tr key={k.paketKodu + k.durum}>
                <td className="mono">{k.paketKodu}</td><td>{k.durum}</td><td className="sayi">{k.paketSayisi}</td>
                <td className="sayi">{k.ortalamaDeneme}</td><td className="sayi">{k.ortalamaGecikmeSn ?? '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
