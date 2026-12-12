import { api, aralik, sayi, saat } from '../api'
import { git } from '../App'
import { BayrakRozeti, useAralik, useBildirim, useVeri } from '../ortak'
import { PanikFormu } from './NumuneDetay'

interface Bekleyen {
  id: number; deger?: number; bayrak: string; alinmaZamani: string; numuneId: number; barkod: string; test: string; birim: string
  panikAlt?: number; panikUst?: number; hasta: string; isteyenBirim: string; bekleyenDakika: number
}

export default function PanikTakip() {
  const { veri, hata, yenile } = useVeri(() => api<Bekleyen[]>('/api/panik/bekleyen'))
  const { goster, eleman } = useBildirim()
  useAralik(() => void yenile(), 5000)

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Panik Değerler</h1>
          <p>Klinisyene henüz bildirilmemiş kritik sonuçlar. Hedef: sonuç çıktıktan sonra 30 dakika içinde, geri okumalı bildirim.</p>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      {veri && veri.length === 0 && <div className="kart bos">Bekleyen panik değer yok. ✓</div>}
      {veri && veri.length > 0 && (
        <div className="kart">
          <table>
            <thead><tr><th>Sonuç saati</th><th>Bekliyor</th><th>Hasta</th><th>Birim</th><th>Test</th><th className="sayi">Değer</th><th>Panik sınırı</th><th>Barkod</th></tr></thead>
            <tbody>
              {veri.map((p) => (
                <tr key={p.id} className="tiklanir" onClick={() => git(`/numuneler/${p.numuneId}`)}>
                  <td>{saat(p.alinmaZamani)}</td>
                  <td className={p.bekleyenDakika > 30 ? 'sure-kritik' : ''}>{p.bekleyenDakika} dk</td>
                  <td>{p.hasta}</td>
                  <td className="kucuk-metin">{p.isteyenBirim}</td>
                  <td>{p.test}</td>
                  <td className="sayi deger-panik">{sayi(p.deger)} <span className="kucuk-metin">{p.birim}</span></td>
                  <td className="kucuk-metin"><BayrakRozeti bayrak={p.bayrak} /> {aralik(p.panikAlt, p.panikUst)} dışı</td>
                  <td className="mono">{p.barkod}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {(veri ?? []).map((p) => (
        <PanikFormu key={p.id} sonucId={p.id} baslik={`${p.hasta} · ${p.test} = ${sayi(p.deger)} ${p.birim}`}
          tamam={() => { goster('Bildirim kaydedildi.'); void yenile() }} hata={(m) => goster(m, 'kirmizi')} />
      ))}
      {eleman}
    </div>
  )
}
