import { useState } from 'react'
import type { NumuneDurumu, NumuneListe } from '../api'
import { api, bugunIso, saat, tupAdi } from '../api'
import { git } from '../App'
import { NumuneRozeti, OncelikRozeti, useAralik, useVeri } from '../ortak'

const durumlar: (NumuneDurumu | '')[] = ['', 'Kabul', 'Cihazda', 'Sonuclandi', 'Onaylandi', 'Red']

export default function IsListesi() {
  const [tarih, setTarih] = useState(bugunIso())
  const [durum, setDurum] = useState<NumuneDurumu | ''>('')
  const { veri, hata, yenile } = useVeri(
    () => api<NumuneListe[]>(`/api/numuneler?tarih=${tarih}${durum ? `&durum=${durum}` : ''}`), [tarih, durum])
  useAralik(() => void yenile(), 4000)

  const bekleyen = (veri ?? []).filter((n) => n.durum === 'Sonuclandi').length
  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>İş Listesi</h1>
          <p>Günün numuneleri. Acil numuneler üstte; liste 4 saniyede bir yenilenir.</p>
        </div>
        <div className="satir">
          <input type="date" value={tarih} onChange={(e) => setTarih(e.target.value)} />
          <select value={durum} onChange={(e) => setDurum(e.target.value as NumuneDurumu | '')}>
            {durumlar.map((d) => <option key={d} value={d}>{d === '' ? 'Tüm durumlar' : d}</option>)}
          </select>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      <div className="kart">
        <div className="kart-baslik">
          <h2>{veri?.length ?? 0} numune</h2>
          {bekleyen > 0 && <span className="rozet sari">{bekleyen} numune onay bekliyor</span>}
        </div>
        {veri && veri.length === 0 ? <div className="bos">Bu tarihte numune yok. Numune Kabul ekranından ekleyin.</div> : (
          <table>
            <thead>
              <tr><th>Saat</th><th>Barkod</th><th>Hasta</th><th>Tüp</th><th>Öncelik</th><th>Birim</th><th className="sayi">Sonuç</th><th>Durum</th><th></th></tr>
            </thead>
            <tbody>
              {(veri ?? []).map((n) => (
                <tr key={n.id} className="tiklanir" onClick={() => git(`/numuneler/${n.id}`)}>
                  <td>{saat(n.kabulZamani)}</td>
                  <td className="mono">{n.barkod}</td>
                  <td>{n.hasta}</td>
                  <td className="kucuk-metin">{tupAdi[n.numuneTipi]}</td>
                  <td><OncelikRozeti oncelik={n.oncelik} /></td>
                  <td className="kucuk-metin">{n.isteyenBirim}</td>
                  <td className="sayi">{n.sonucSayisi}/{n.tetkikSayisi}</td>
                  <td><NumuneRozeti durum={n.durum} /></td>
                  <td>
                    {n.bildirilmemisPanik && <span className="rozet kirmizi" title="Klinisyene bildirilmemiş panik değer">⚠ Panik</span>}
                    {!n.bildirilmemisPanik && n.panik && <span className="rozet gri" title="Panik değer bildirildi">Panik ✓</span>}
                    {n.teknikOnayBekleyen > 0 && <span className="rozet sari" style={{ marginLeft: 4 }}>{n.teknikOnayBekleyen} teknik onay</span>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  )
}
