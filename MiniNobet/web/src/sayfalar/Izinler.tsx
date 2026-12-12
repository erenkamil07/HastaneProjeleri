import type { IzinTuru, TalepDurumu, Unvan } from '../api'
import { api, izinMetni, oturumAl, talepMetni, tarih, tarihSaat } from '../api'
import { useBildirim, useVeri } from '../ortak'

interface Izin { id: number; adSoyad: string; unvan: Unvan; baslangic: string; bitis: string; tur: IzinTuru; durum: TalepDurumu; aciklama?: string; kararVeren?: string; redNedeni?: string; talepZamani: string }

const gunSayisi = (a: string, b: string) => Math.round((new Date(b).getTime() - new Date(a).getTime()) / 86_400_000) + 1

export default function Izinler() {
  const sorumlu = oturumAl()!.rol === 'Sorumlu'
  const { veri, hata, yenile } = useVeri(() => api<Izin[]>('/api/izinler'))
  const { goster, hata: hataGoster, eleman } = useBildirim()

  async function karar(id: number, onay: boolean) {
    const neden = onay ? undefined : prompt('Ret nedeni')
    if (!onay && !neden) return
    try { goster((await api<{ mesaj: string }>(`/api/izinler/${id}/karar`, { method: 'POST', body: { onay, neden } })).mesaj); await yenile() }
    catch (e) { hataGoster(e) }
  }

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>İzinler</h1>
          <p>Onaylı izin çözücü için sert kuraldır ve kişinin adil payını izinli gün oranında düşürür. Yayındaki çizelgede nöbeti olan güne izin, önce nöbet devredilmeden onaylanamaz.</p>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      <div className="kart">
        <table>
          <thead><tr><th>Hekim</th><th>Tarih</th><th className="sayi">Gün</th><th>Tür</th><th>Talep</th><th>Durum</th><th></th></tr></thead>
          <tbody>
            {(veri ?? []).map((i) => (
              <tr key={i.id}>
                <td><b>{i.adSoyad}</b> <span className="soluk kucuk-metin">{i.unvan}</span></td>
                <td>{tarih(i.baslangic)}{i.bitis !== i.baslangic && ` – ${tarih(i.bitis)}`}</td>
                <td className="sayi">{gunSayisi(i.baslangic, i.bitis)}</td>
                <td>{izinMetni[i.tur]}{i.aciklama && <div className="soluk kucuk-metin">{i.aciklama}</div>}</td>
                <td className="kucuk-metin soluk">{tarihSaat(i.talepZamani)}</td>
                <td><span className={`rozet ${i.durum === 'Onaylandi' ? 'yesil' : i.durum === 'Reddedildi' ? 'kirmizi' : 'sari'}`}>{talepMetni[i.durum]}</span>
                  {i.redNedeni && <div className="soluk kucuk-metin">{i.redNedeni}</div>}</td>
                <td>
                  {sorumlu && i.durum === 'Bekliyor' && (
                    <div className="satir" style={{ flexWrap: 'nowrap' }}>
                      <button className="kucuk" onClick={() => void karar(i.id, true)}>Onayla</button>
                      <button className="kucuk ikincil" onClick={() => void karar(i.id, false)}>Reddet</button>
                    </div>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {eleman}
    </div>
  )
}
