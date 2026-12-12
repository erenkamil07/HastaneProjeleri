import { useState } from 'react'
import { api, sayi, tarih, yuzde } from '../api'
import { XYGrafik, YatayCubuk } from '../grafik'
import { useVeri } from '../ortak'

interface Kirilim { boyut: string; deger: string; sira: number; randevu: number; gelmedi: number; oran: number }
interface Izleme {
  haftaBasi: string; modelAd: string; randevu: number; ortTahmin: number; gercekOran: number; brier: number; hatirlatilan: number
  mudahalesizN: number; mudahalesizTahmin: number | null; mudahalesizGercek: number | null
}
interface Grup { boyut: string; grup: string; randevu: number; ortTahmin: number; gercekOran: number; fark: number }
interface Mudahale { bantSira: number; riskBandi: string; mudahale: string; randevu: number; erkenIptal: number; sonuclanan: number; beklenenOran: number | null; gercekOran: number | null; onlenenTahmini: number | null }
interface Kayip { ay: string; poliklinik: string; sonuclanan: number; gelmedi: number; kayipHekimSaat: number; ekRandevuGelen: number; erkenIptal: number }

const boyutSirasi = ['Poliklinik', 'Bekleme süresi', 'Gün', 'Saat', 'Yaş', 'Kanal']

export default function Raporlar() {
  const [gun, setGun] = useState(90)
  const kir = useVeri(() => api<Kirilim[]>(`/api/raporlar/kirilim?gun=${gun}`), [gun])
  const izl = useVeri(() => api<Izleme[]>('/api/raporlar/izleme?hafta=12'))
  const grp = useVeri(() => api<Grup[]>('/api/raporlar/grup-kalibrasyon?gun=56'))
  const mud = useVeri(() => api<Mudahale[]>('/api/raporlar/mudahale?gun=56'))
  const kay = useVeri(() => api<Kayip[]>('/api/raporlar/kayip-kapasite?ay=6'))
  const hata = kir.hata ?? izl.hata ?? grp.hata ?? mud.hata ?? kay.hata
  const genel = kir.veri?.find((k) => k.boyut === 'Genel')
  const iz = izl.veri ?? []
  const x = (s: string) => new Date(s).getTime()

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Raporlar</h1>
          <p>SQL Server: rapor.vw_RandevuDetay görünümü ve saklı yordamlar (GROUPING SETS ile kırılım, haftalık izleme, grup kalibrasyonu, müdahale etkisi, kayıp kapasite).</p>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      <div className="kart">
        <h2>Model izleme: tahmin ve gerçekleşen (haftalık)</h2>
        <p className="soluk kucuk-metin">
          Her randevunun sonucu belli olmadan önce kaydedilen tahmini, gerçekleşenle karşılaştırılır. Hatırlatma yapılan randevularda tahmin
          "müdahale olmasaydı" senaryosudur; bu yüzden kalibrasyon hatırlatma yapılmayan randevularda ölçülür. Tüm randevulardaki fark müdahalenin etkisidir.
        </p>
        {iz.length > 0 && (
          <XYGrafik aciklama="Haftalık ortalama tahmin ve gerçekleşen gelmeme oranı"
            seriler={[
              { ad: 'Tahmin (müdahalesiz)', renk: 'var(--seri-1)', kesikli: true, noktalar: iz.filter((r) => r.mudahalesizTahmin != null).map((r) => ({ x: x(r.haftaBasi), y: r.mudahalesizTahmin!, etiket: `${tarih(r.haftaBasi)} haftası · ${r.modelAd}` })) },
              { ad: 'Gerçek (müdahalesiz)', renk: 'var(--seri-1)', noktalar: iz.filter((r) => r.mudahalesizGercek != null).map((r) => ({ x: x(r.haftaBasi), y: r.mudahalesizGercek!, etiket: `${tarih(r.haftaBasi)} haftası · ${r.modelAd}` })) },
              { ad: 'Tahmin (tümü)', renk: 'var(--seri-2)', kesikli: true, noktalar: iz.map((r) => ({ x: x(r.haftaBasi), y: r.ortTahmin, etiket: `${tarih(r.haftaBasi)} haftası · ${r.modelAd}` })) },
              { ad: 'Gerçek (tümü)', renk: 'var(--seri-2)', noktalar: iz.map((r) => ({ x: x(r.haftaBasi), y: r.gercekOran, etiket: `${tarih(r.haftaBasi)} haftası · ${r.modelAd}` })) },
            ]}
            xAlan={[x(iz[0].haftaBasi), x(iz[iz.length - 1].haftaBasi)]} yAlan={[0, 0.3]}
            xIsaretleri={iz.filter((_, i) => i % 2 === 0).map((r) => x(r.haftaBasi))}
            xBicim={(v) => new Date(v).toLocaleDateString('tr-TR', { day: '2-digit', month: '2-digit' })} yBicim={(v) => yuzde(v)}
            xEtiket="Hafta başı" yEtiket="Gelmeme oranı" yukseklik={280} genislik={1000} yBolum={6} />
        )}
        <details>
          <summary className="kucuk-metin">Tablo görünümü</summary>
          <table className="kompakt">
            <thead><tr><th>Hafta</th><th>Model</th><th className="sayi">Randevu</th><th className="sayi">Tahmin</th><th className="sayi">Gerçek</th><th className="sayi">Brier</th><th className="sayi">Hatırlatılan</th><th className="sayi">Müdahalesiz tahmin / gerçek</th></tr></thead>
            <tbody>{iz.map((r) => (
              <tr key={r.haftaBasi + r.modelAd}><td>{tarih(r.haftaBasi)}</td><td className="mono">{r.modelAd}</td><td className="sayi">{r.randevu}</td>
                <td className="sayi">{yuzde(r.ortTahmin, 1)}</td><td className="sayi">{yuzde(r.gercekOran, 1)}</td><td className="sayi">{sayi(r.brier, 4)}</td>
                <td className="sayi">{r.hatirlatilan}</td><td className="sayi">{yuzde(r.mudahalesizTahmin, 1)} / {yuzde(r.mudahalesizGercek, 1)}</td></tr>
            ))}</tbody>
          </table>
        </details>
      </div>

      <div className="kart">
        <div className="kart-baslik">
          <h2>Gelmeme oranı kırılımları {genel && <span className="soluk kucuk-metin">· genel {yuzde(genel.oran, 1)} ({sayi(genel.randevu)} randevu)</span>}</h2>
          <select value={gun} onChange={(e) => setGun(Number(e.target.value))}>
            <option value={30}>Son 30 gün</option><option value={90}>Son 90 gün</option><option value={180}>Son 180 gün</option>
          </select>
        </div>
        <div className="kucuk-coklu">
          {boyutSirasi.map((b) => {
            const satirlar = (kir.veri ?? []).filter((k) => k.boyut === b).sort((p, q) => p.sira - q.sira || p.deger.localeCompare(q.deger, 'tr'))
            if (!satirlar.length) return null
            return (
              <div key={b}>
                <h3>{b}</h3>
                <YatayCubuk satirlar={satirlar.map((s) => ({ ad: s.deger, deger: s.oran, alt: `${s.gelmedi}/${s.randevu} randevu` }))}
                  referans={genel?.oran} refEtiket="genel" bicim={(v) => yuzde(v, 1)} />
              </div>
            )
          })}
        </div>
      </div>

      <div className="izgara-2">
        <div className="kart">
          <h2>Grup bazında kalibrasyon (son 8 hafta)</h2>
          <p className="soluk kucuk-metin">Adalet denetimi: model cinsiyeti kullanmıyor; yine de her grupta tahmin gerçekleşene yakın olmalı. Büyük fark bir grubun sistematik olarak fazla/az riskli gösterildiğini söyler.</p>
          <table className="kompakt">
            <thead><tr><th>Boyut</th><th>Grup</th><th className="sayi">Randevu</th><th className="sayi">Tahmin</th><th className="sayi">Gerçek</th><th className="sayi">Fark</th></tr></thead>
            <tbody>{(grp.veri ?? []).map((g) => (
              <tr key={g.boyut + g.grup}><td className="soluk">{g.boyut}</td><td>{g.grup}</td><td className="sayi">{g.randevu}</td>
                <td className="sayi">{yuzde(g.ortTahmin, 1)}</td><td className="sayi">{yuzde(g.gercekOran, 1)}</td>
                <td className={`sayi ${Math.abs(g.fark) >= 0.03 ? 'hata-metin' : ''}`}>{g.fark > 0 ? '+' : ''}{sayi(g.fark * 100, 1)} puan</td></tr>
            ))}</tbody>
          </table>
        </div>
        <div className="kart">
          <h2>Hatırlatmanın etkisi (son 8 hafta, gözlemsel)</h2>
          <p className="soluk kucuk-metin">Beklenen: modelin müdahalesiz tahmini. Gerçek: gelmeme oranı. "Önlenen" = Σ tahmin − gerçek gelmeyen. Randomize değildir; kabaca bir ölçüdür.</p>
          <table className="kompakt">
            <thead><tr><th>Risk</th><th>Müdahale</th><th className="sayi">Randevu</th><th className="sayi">Erken iptal</th><th className="sayi">Beklenen</th><th className="sayi">Gerçek</th><th className="sayi">Önlenen</th></tr></thead>
            <tbody>{(mud.veri ?? []).map((m, i) => (
              <tr key={i}><td>{m.riskBandi}</td><td className="kucuk-metin">{m.mudahale}</td><td className="sayi">{m.randevu}</td><td className="sayi">{m.erkenIptal || ''}</td>
                <td className="sayi">{yuzde(m.beklenenOran, 1)}</td><td className="sayi">{yuzde(m.gercekOran, 1)}</td><td className="sayi">{m.onlenenTahmini == null ? '' : sayi(m.onlenenTahmini, 1)}</td></tr>
            ))}</tbody>
          </table>
        </div>
      </div>

      <div className="kart">
        <h2>Kayıp kapasite (aylık)</h2>
        <table className="kompakt">
          <thead><tr><th>Ay</th><th>Poliklinik</th><th className="sayi">Sonuçlanan</th><th className="sayi">Gelmedi</th><th className="sayi">Oran</th><th className="sayi">Kayıp hekim-saat</th><th className="sayi">Ek randevuyla gelen</th><th className="sayi">Hatırlatmada erken iptal</th></tr></thead>
          <tbody>{(kay.veri ?? []).map((k) => (
            <tr key={k.ay + k.poliklinik}><td className="mono">{k.ay}</td><td>{k.poliklinik}</td><td className="sayi">{k.sonuclanan}</td><td className="sayi">{k.gelmedi}</td>
              <td className="sayi">{yuzde(k.sonuclanan ? k.gelmedi / k.sonuclanan : null, 1)}</td><td className="sayi">{sayi(k.kayipHekimSaat, 1)}</td>
              <td className="sayi">{k.ekRandevuGelen}</td><td className="sayi">{k.erkenIptal}</td></tr>
          ))}</tbody>
        </table>
      </div>
    </div>
  )
}
