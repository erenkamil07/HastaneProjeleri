import { useState } from 'react'
import type { BasvuruListe, Brans } from '../api'
import { api, bugunIso, guvenceMetni, saat } from '../api'
import { DurumRozeti, ProvizyonRozeti, useVeri } from '../ortak'

export default function Poliklinik() {
  const [tarih, setTarih] = useState(bugunIso())
  const [brans, setBrans] = useState('')
  const { veri: branslar } = useVeri(() => api<Brans[]>('/api/referans/branslar'))
  const { veri, hata, yukleniyor, yenile } = useVeri(
    () => api<BasvuruListe[]>(`/api/basvurular?tarih=${tarih}${brans ? `&brans=${brans}` : ''}`), [tarih, brans])

  const bekleyen = veri?.filter((b) => b.durum === 'Acik').length ?? 0

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Poliklinik</h1>
          <p>Günün başvuruları. Satıra tıklayınca muayene ekranı açılır.</p>
        </div>
        <div className="satir">
          <input type="date" value={tarih} onChange={(e) => setTarih(e.target.value)} />
          <select value={brans} onChange={(e) => setBrans(e.target.value)}>
            <option value="">Tüm branşlar</option>
            {branslar?.map((b) => <option key={b.kod} value={b.kod}>{b.ad}</option>)}
          </select>
          <button className="ikincil" onClick={() => void yenile()}>Yenile</button>
        </div>
      </div>

      <div className="kart">
        <div className="kart-baslik">
          <h2>{veri?.length ?? 0} başvuru</h2>
          <span className="rozet mavi">{bekleyen} hasta bekliyor</span>
        </div>
        {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
        {yukleniyor && !veri ? <div className="bos">Yükleniyor…</div> : veri?.length === 0 ? <div className="bos">Bu tarihte başvuru yok.</div> : (
          <table>
            <thead>
              <tr><th>Saat</th><th>Protokol</th><th>Hasta</th><th>Branş / Hekim</th><th>Güvence</th><th>Provizyon</th><th>Durum</th></tr>
            </thead>
            <tbody>
              {veri?.map((b) => (
                <tr key={b.id} className="tiklanir" onClick={() => { window.location.hash = `/poliklinik/${b.id}` }}>
                  <td>{saat(b.basvuruZamani)}</td>
                  <td className="mono">{b.protokolNo}</td>
                  <td>{b.hastaAdSoyad}<div className="soluk mono">{b.tckn}</div></td>
                  <td>{b.bransAdi}<div className="soluk kucuk-metin">{b.hekimAdi}</div></td>
                  <td>{guvenceMetni[b.guvence]}</td>
                  <td><ProvizyonRozeti durum={b.provizyonDurumu} /></td>
                  <td><DurumRozeti durum={b.durum} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  )
}
