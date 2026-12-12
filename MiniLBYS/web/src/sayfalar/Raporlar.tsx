import { useState } from 'react'
import { api, sayi } from '../api'
import { useVeri } from '../ortak'

interface Genel {
  numuneSayisi: number; redSayisi: number; sonucSayisi: number; otomatikOnayYuzde?: number; panikSayisi?: number
  bildirilmemisPanik?: number; ortPanikBildirimDk?: number; panik30DkIcindeYuzde?: number
}
interface Gunluk { gun: string; numuneSayisi: number; acilNumune: number; sonucSayisi: number; panikSayisi: number }
interface Kural { kuralKodu: string; kural: string; sayi: number }
interface Tat {
  kisaAd: string; oncelik: string; sonucSayisi: number; medyanAnalizDk?: number; medyanToplamDk?: number; p90ToplamDk?: number
  hedefIcindeYuzde?: number; otomatikOnayYuzde?: number
}

export default function Raporlar() {
  const [gun, setGun] = useState(7)
  const ozet = useVeri(() => api<{ genel: Genel; gunluk: Gunluk[]; kurallar: Kural[] }>(`/api/raporlar/ozet?gun=${gun}`), [gun])
  const tat = useVeri(() => api<Tat[]>(`/api/raporlar/tat?gun=${gun}`), [gun])
  const g = ozet.veri?.genel
  const enCok = Math.max(1, ...(ozet.veri?.gunluk ?? []).map((x) => x.sonucSayisi))
  const enCokKural = Math.max(1, ...(ozet.veri?.kurallar ?? []).map((x) => x.sayi))

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Raporlar</h1>
          <p>SQL Server saklı yordamlarından (rapor.sp_TatRaporu, rapor.sp_LaboratuvarOzeti). Süreler medyan ve 90. yüzdelik ile verilir.</p>
        </div>
        <select value={gun} onChange={(e) => setGun(Number(e.target.value))}>
          <option value={1}>Bugün</option><option value={7}>Son 7 gün</option><option value={14}>Son 14 gün</option><option value={30}>Son 30 gün</option>
        </select>
      </div>
      {(ozet.hata || tat.hata) && <div className="uyari-kutu kirmizi">{ozet.hata ?? tat.hata}</div>}

      {g && (
        <div className="istatistikler">
          <Kutu baslik="Numune" deger={sayi(g.numuneSayisi)} alt={`${g.redSayisi} red`} />
          <Kutu baslik="Sonuç" deger={sayi(g.sonucSayisi)} />
          <Kutu baslik="Otomatik onay" deger={`%${sayi(g.otomatikOnayYuzde ?? 0)}`} alt="CLSI AUTO10 kurallarından geçen" />
          <Kutu baslik="Panik değer" deger={sayi(g.panikSayisi ?? 0)} alt={g.bildirilmemisPanik ? `${g.bildirilmemisPanik} bildirilmemiş` : 'hepsi bildirildi'} kirmizi={!!g.bildirilmemisPanik} />
          <Kutu baslik="Panik bildirim süresi" deger={g.ortPanikBildirimDk != null ? `${sayi(g.ortPanikBildirimDk)} dk` : '—'}
            alt={g.panik30DkIcindeYuzde != null ? `%${sayi(g.panik30DkIcindeYuzde)} 30 dk içinde` : undefined} />
        </div>
      )}

      <div className="izgara-2">
        <div className="kart">
          <h2>Günlük iş yükü</h2>
          <div className="sutun-grafik">
            {(ozet.veri?.gunluk ?? []).map((x) => (
              <div key={x.gun} className="sutun" title={`${x.numuneSayisi} numune (${x.acilNumune} acil) · ${x.sonucSayisi} sonuç · ${x.panikSayisi} panik`}>
                <span>{x.sonucSayisi}</span>
                <div style={{ height: `${(x.sonucSayisi / enCok) * 100}%` }} />
                <span>{new Date(x.gun).toLocaleDateString('tr-TR', { day: '2-digit', month: '2-digit' })}</span>
              </div>
            ))}
          </div>
        </div>
        <div className="kart">
          <h2>Otomatik onaydan düşme nedenleri</h2>
          {(ozet.veri?.kurallar ?? []).length === 0 ? <div className="bos">Kayıt yok.</div> : (
            <div className="cubuk-grafik">
              {ozet.veri!.kurallar.map((k) => (
                <div key={k.kural} className="cubuk-satir">
                  <span className="kucuk-metin">{k.kural}</span>
                  <div className="cubuk-iz"><div className="cubuk" style={{ width: `${(k.sayi / enCokKural) * 100}%` }} /></div>
                  <span className="sayi kucuk-metin">{k.sayi}</span>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>

      <div className="kart">
        <h2>Test bazında sonuç süresi (TAT)</h2>
        <p className="soluk kucuk-metin">Hedef: acil 60 dk, rutin 240 dk (kabul → uzman onayı). Analiz süresi kabul → cihaz sonucu.</p>
        <table>
          <thead>
            <tr><th>Test</th><th>Öncelik</th><th className="sayi">Sonuç</th><th className="sayi">Medyan analiz</th><th className="sayi">Medyan toplam</th>
              <th className="sayi">P90 toplam</th><th className="sayi">Hedef içinde</th><th className="sayi">Otomatik onay</th></tr>
          </thead>
          <tbody>
            {(tat.veri ?? []).map((t) => (
              <tr key={t.kisaAd + t.oncelik}>
                <td><b>{t.kisaAd}</b></td>
                <td>{t.oncelik === 'Acil' ? <span className="rozet kirmizi">ACİL</span> : <span className="rozet gri">Rutin</span>}</td>
                <td className="sayi">{t.sonucSayisi}</td>
                <td className="sayi">{dk(t.medyanAnalizDk)}</td>
                <td className="sayi">{dk(t.medyanToplamDk)}</td>
                <td className="sayi">{dk(t.p90ToplamDk)}</td>
                <td className={`sayi ${t.hedefIcindeYuzde != null && t.hedefIcindeYuzde < 90 ? 'sure-kritik' : ''}`}>{t.hedefIcindeYuzde != null ? `%${sayi(t.hedefIcindeYuzde)}` : '—'}</td>
                <td className="sayi">{t.otomatikOnayYuzde != null ? `%${sayi(t.otomatikOnayYuzde)}` : '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}

const dk = (n?: number) => (n == null ? '—' : `${sayi(n, 0)} dk`)

function Kutu({ baslik, deger, alt, kirmizi }: { baslik: string; deger: string; alt?: string; kirmizi?: boolean }) {
  return (
    <div className="kart istatistik">
      <span className="etiket">{baslik}</span>
      <span className={`deger ${kirmizi ? 'deger-panik' : ''}`}>{deger}</span>
      {alt && <span className="etiket">{alt}</span>}
    </div>
  )
}
