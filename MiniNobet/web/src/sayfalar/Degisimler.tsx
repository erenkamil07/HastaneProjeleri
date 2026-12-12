import type { DegisimDurumu, NobetTuru } from '../api'
import { api, degisimMetni, degisimRozet, gunAdi, oturumAl, tarihSaat } from '../api'
import { useBildirim, useVeri } from '../ortak'

interface Degisim {
  id: number; durum: DegisimDurumu; talepZamani: string; yanitZamani?: string; kararZamani?: string; kararVeren?: string; aciklama?: string; redNedeni?: string
  talepEdenId: number; talepEden: string; karsiTarafId: number; karsiTaraf: string
  verilen: { tarih: string; tur: NobetTuru }; alinan?: { tarih: string; tur: NobetTuru }
}

export default function Degisimler() {
  const oturum = oturumAl()!
  const { veri, hata, yenile } = useVeri(() => api<Degisim[]>('/api/degisimler'))
  const { goster, hata: hataGoster, eleman } = useBildirim()

  async function islem(yol: string, govde?: unknown) {
    try { goster((await api<{ mesaj: string }>(yol, { method: 'POST', body: govde })).mesaj); await yenile() } catch (e) { hataGoster(e) }
  }
  const reddet = (yol: string) => { const neden = prompt('Ret nedeni'); if (neden) void islem(yol, { onay: false, neden }) }

  const acik = (veri ?? []).filter((d) => d.durum === 'KarsiTarafBekliyor' || d.durum === 'SorumluBekliyor')
  const kapali = (veri ?? []).filter((d) => !acik.includes(d))

  const satir = (d: Degisim) => (
    <tr key={d.id}>
      <td>
        <b>{d.talepEden}</b> → <b>{d.karsiTaraf}</b>
        {d.aciklama && <div className="soluk kucuk-metin">“{d.aciklama}”</div>}
      </td>
      <td>
        {d.alinan ? <>Takas: {gunAdi(d.verilen.tarih)} ⇄ {gunAdi(d.alinan.tarih)}</> : <>Devir: {gunAdi(d.verilen.tarih)}</>}
        <div className="soluk kucuk-metin">{d.verilen.tur === 'Nobet' ? '24 saat nöbet' : 'icap'}</div>
      </td>
      <td className="kucuk-metin">{tarihSaat(d.talepZamani)}{d.kararZamani && <div className="soluk">karar: {tarihSaat(d.kararZamani)} · {d.kararVeren}</div>}</td>
      <td><span className={`rozet ${degisimRozet[d.durum]}`}>{degisimMetni[d.durum]}</span>{d.redNedeni && <div className="soluk kucuk-metin">{d.redNedeni}</div>}</td>
      <td>
        <div className="satir" style={{ flexWrap: 'nowrap' }}>
          {d.durum === 'KarsiTarafBekliyor' && d.karsiTarafId === oturum.personelId && <>
            <button className="kucuk" onClick={() => void islem(`/api/degisimler/${d.id}/yanit`, { onay: true })}>Kabul et</button>
            <button className="kucuk ikincil" onClick={() => void islem(`/api/degisimler/${d.id}/yanit`, { onay: false })}>Reddet</button>
          </>}
          {d.durum === 'SorumluBekliyor' && oturum.rol === 'Sorumlu' && <>
            <button className="kucuk" onClick={() => void islem(`/api/degisimler/${d.id}/karar`, { onay: true })}>Onayla</button>
            <button className="kucuk ikincil" onClick={() => reddet(`/api/degisimler/${d.id}/karar`)}>Reddet</button>
          </>}
          {acik.includes(d) && d.talepEdenId === oturum.personelId && <button className="kucuk ikincil" onClick={() => void islem(`/api/degisimler/${d.id}/iptal`)}>İptal</button>}
        </div>
      </td>
    </tr>
  )
  const tablo = (l: Degisim[]) => (
    <table>
      <thead><tr><th>Taraflar</th><th>Nöbet</th><th>Talep</th><th>Durum</th><th></th></tr></thead>
      <tbody>{l.map(satir)}</tbody>
    </table>
  )

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Nöbet Değişimleri</h1>
          <p>Akış: talep → karşı tarafın kabulü → sorumlu onayı. Her adımda kurallar yeniden denetlenir; onayda atamalar koşullu güncellenir (bu arada el değiştiren nöbet için onay reddedilir).</p>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      <div className="kart"><h2>Açık talepler</h2>{acik.length ? tablo(acik) : <div className="bos">Açık talep yok.</div>}</div>
      <div className="kart"><h2>Geçmiş</h2>{kapali.length ? tablo(kapali) : <div className="bos">Kayıt yok.</div>}</div>
      {eleman}
    </div>
  )
}
