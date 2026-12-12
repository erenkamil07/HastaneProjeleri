import { useState } from 'react'
import type { KuralSeviyesi } from '../api'
import { api, paraBicimi, tarihSaat } from '../api'
import { SeviyeRozeti, useVeri } from '../ortak'

interface Rapor {
  incelenenBasvuru: number
  faturalanabilirBasvuru: number
  engellenenBasvuru: number
  toplamTutar: number
  riskliTutar: number
  kuralBazinda: { kuralKodu: string; kuralAdi: string; seviye: KuralSeviyesi; bulguSayisi: number; basvuruSayisi: number; riskliTutar: number }[]
  enRiskliBasvurular: { id: number; protokolNo: string; basvuruZamani: string; hasta: string; brans: string; riskSkoru: number; toplamTutar: number; riskliTutar: number; kurallar: string[] }[]
}

export default function KesintiRiski() {
  const [gun, setGun] = useState(14)
  const { veri, hata, yenile } = useVeri(() => api<Rapor>(`/api/raporlar/kesinti-riski?gun=${gun}`), [gun])
  const enBuyuk = Math.max(1, ...(veri?.kuralBazinda.map((k) => k.riskliTutar) ?? [1]))

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Fatura Ön Denetimi</h1>
          <p>Muayenesi bitmiş ama faturalanmamış başvurular kural motorundan geçirilir. SGK incelemesinde kesintiye yol açabilecek eksikler faturalamadan önce yakalanır.</p>
        </div>
        <div className="satir">
          <select value={gun} onChange={(e) => setGun(Number(e.target.value))}>
            <option value={7}>Son 7 gün</option><option value={14}>Son 14 gün</option><option value={30}>Son 30 gün</option>
          </select>
          <button className="ikincil" onClick={() => void yenile()}>Yenile</button>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      {veri && (
        <>
          <div className="kart istatistikler">
            <div className="istatistik"><span className="deger">{veri.incelenenBasvuru}</span><span className="etiket">Faturalanmayı bekleyen başvuru</span></div>
            <div className="istatistik"><span className="deger" style={{ color: 'var(--kirmizi)' }}>{veri.engellenenBasvuru}</span><span className="etiket">Engelleyici hatası olan</span></div>
            <div className="istatistik"><span className="deger" style={{ color: 'var(--yesil)' }}>{veri.faturalanabilirBasvuru}</span><span className="etiket">Faturalanabilir</span></div>
            <div className="istatistik"><span className="deger">{paraBicimi(veri.riskliTutar)}</span><span className="etiket">Kesinti riski taşıyan tutar / {paraBicimi(veri.toplamTutar)}</span></div>
          </div>

          <div className="kart">
            <h2>Kural bazında risk</h2>
            {veri.kuralBazinda.length === 0 ? <div className="bos">Bulgu yok.</div> : (
              <table>
                <thead><tr><th>Kural</th><th>Seviye</th><th className="sayi">Başvuru</th><th className="sayi">Bulgu</th><th className="sayi">Riskli tutar</th><th style={{ width: '30%' }}></th></tr></thead>
                <tbody>
                  {veri.kuralBazinda.map((k) => (
                    <tr key={k.kuralKodu}>
                      <td><span className="mono">{k.kuralKodu}</span> {k.kuralAdi}</td>
                      <td><SeviyeRozeti seviye={k.seviye} /></td>
                      <td className="sayi">{k.basvuruSayisi}</td>
                      <td className="sayi">{k.bulguSayisi}</td>
                      <td className="sayi">{paraBicimi(k.riskliTutar)}</td>
                      <td><div className="cubuk-satir" style={{ gridTemplateColumns: '1fr' }}><div className="cubuk" style={{ width: `${(100 * k.riskliTutar) / enBuyuk}%`, background: k.seviye === 'Engelleyici' ? 'var(--kirmizi)' : '#d4a017' }} /></div></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>

          <div className="kart">
            <h2>En riskli başvurular</h2>
            <table>
              <thead><tr><th>Protokol</th><th>Tarih</th><th>Hasta</th><th>Branş</th><th>Kurallar</th><th className="sayi">Skor</th><th className="sayi">Riskli / toplam</th></tr></thead>
              <tbody>
                {veri.enRiskliBasvurular.map((b) => (
                  <tr key={b.id} className="tiklanir" onClick={() => { window.location.hash = `/poliklinik/${b.id}` }}>
                    <td className="mono">{b.protokolNo}</td>
                    <td className="kucuk-metin">{tarihSaat(b.basvuruZamani)}</td>
                    <td>{b.hasta}</td>
                    <td>{b.brans}</td>
                    <td className="mono">{b.kurallar.join(' ')}</td>
                    <td className="sayi"><strong style={{ color: b.riskSkoru >= 60 ? 'var(--kirmizi)' : undefined }}>{b.riskSkoru}</strong></td>
                    <td className="sayi">{paraBicimi(b.riskliTutar)} / {paraBicimi(b.toplamTutar)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  )
}
