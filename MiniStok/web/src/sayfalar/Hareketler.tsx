import { useState } from 'react'
import type { HareketTuru } from '../api'
import { api, hareketMetni, rolVar, tarih, tarihSaat, tl } from '../api'
import { DepoSecici, useVeri } from '../ortak'

interface Hareket {
  id: number; zaman: string; tur: HareketTuru; miktar: number; kullanici: string; belgeNo?: string; hastaProtokol?: string; aciklama?: string
  fefoIhlali: boolean; talepId?: number; kaynak?: string; hedef?: string; malzeme: string; lotNo: string; skt: string; deger: number
}
const renk: Record<HareketTuru, string> = { Giris: 'yesil', Transfer: 'mavi', Sarf: 'gri', Imha: 'kirmizi', Iade: 'sari' }

export default function Hareketler() {
  const [depoId, setDepoId] = useState<number>()
  const [tur, setTur] = useState<HareketTuru | ''>('')
  const { veri, hata } = useVeri(() => api<Hareket[]>(`/api/hareketler?take=200${depoId ? `&depoId=${depoId}` : ''}${tur ? `&tur=${tur}` : ''}`), [depoId, tur])
  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Hareket Defteri</h1>
          <p>Değişmez kayıt: her giriş, transfer, sarf ve imha bir satır. Anlık stok bu defterin özetidir.</p>
        </div>
        <div className="satir">
          <select value={tur} onChange={(e) => setTur(e.target.value as HareketTuru | '')}>
            <option value="">Tüm hareketler</option>
            {(['Giris', 'Transfer', 'Sarf', 'Imha'] as HareketTuru[]).map((t) => <option key={t} value={t}>{hareketMetni[t]}</option>)}
          </select>
          <DepoSecici deger={depoId} degistir={setDepoId} tumu={rolVar('Hemsire') ? undefined : 'Tüm depolar'} />
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      <div className="kart">
        <table>
          <thead><tr><th>Zaman</th><th>Tür</th><th>Malzeme / lot</th><th>Kaynak → hedef</th><th className="sayi">Miktar</th><th className="sayi">Değer</th><th>Kullanıcı</th><th>Belge / hasta / açıklama</th></tr></thead>
          <tbody>
            {(veri ?? []).map((h) => (
              <tr key={h.id}>
                <td className="kucuk-metin">{tarihSaat(h.zaman)}</td>
                <td><span className={`rozet ${renk[h.tur]}`}>{hareketMetni[h.tur]}</span>{h.fefoIhlali && <div><span className="rozet sari" title="Daha erken SKT'li parti varken gerekçeyle çıkış">FEFO istisnası</span></div>}</td>
                <td>{h.malzeme}<div className="mono soluk">{h.lotNo} · SKT {tarih(h.skt)}</div></td>
                <td className="kucuk-metin">{h.kaynak ?? '(tedarikçi)'} → {h.hedef ?? (h.tur === 'Sarf' ? '(hasta)' : h.tur === 'Imha' ? '(imha)' : '—')}</td>
                <td className="sayi">{h.miktar}</td>
                <td className="sayi kucuk-metin">{tl(h.deger)}</td>
                <td className="mono">{h.kullanici}</td>
                <td className="kucuk-metin">
                  {h.belgeNo && <span className="mono">{h.belgeNo} </span>}
                  {h.hastaProtokol && <span>Hasta <span className="mono">{h.hastaProtokol}</span> </span>}
                  {h.talepId && <span className="soluk">Talep #{h.talepId} </span>}
                  {h.aciklama}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
