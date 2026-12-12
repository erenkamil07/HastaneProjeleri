import { useState } from 'react'
import type { Aksiyon, HatirlatmaKaydi, HatirlatmaSonucu, HatirlatmaTuru, Kanal, Tahmin } from '../api'
import { aksiyonMetni, api, gunAdi, kanalMetni, rolVar, saat, sayi } from '../api'
import { HatirlatmaIzi, Nedenler, PoliklinikSecici, RiskGostergesi, useBildirim, useVeri } from '../ortak'

interface Satir {
  id: number; zaman: string; kanal: Kanal; doktor: string; poliklinik: string
  hasta: { adSoyad: string; protokolNo: string; telefon: string; yas: number }
  tahmin: Tahmin; hatirlatmalar: HatirlatmaKaydi[]; yapildi: boolean
}
interface Cevap { tarih: string; toplamPlanli: number; beklenenGelmeme: number; liste: Satir[] }

const butonlar: Record<Exclude<Aksiyon, 'Yok'>, { tur: HatirlatmaTuru; sonuc: HatirlatmaSonucu; ad: string; sinif?: string }[]> = {
  SmsOnay: [
    { tur: 'Sms', sonuc: 'Gonderildi', ad: 'SMS gönderildi' },
    { tur: 'Sms', sonuc: 'Onayladi', ad: 'Onayladı' },
    { tur: 'Sms', sonuc: 'IptalEtti', ad: 'Gelemeyecek', sinif: 'tehlike' },
  ],
  Arama: [
    { tur: 'Arama', sonuc: 'Onayladi', ad: 'Ulaşıldı · gelecek' },
    { tur: 'Arama', sonuc: 'Ulasilamadi', ad: 'Ulaşılamadı', sinif: 'ikincil' },
    { tur: 'Arama', sonuc: 'IptalEtti', ad: 'Gelemeyecek', sinif: 'tehlike' },
  ],
  AramaVeEk: [],
}
butonlar.AramaVeEk = butonlar.Arama

export default function Hatirlatma() {
  const [pol, setPol] = useState<number>()
  const [gun, setGun] = useState<string>()
  const yonetici = rolVar('Yonetici')
  const { veri, hata, yenile } = useVeri(() => api<Cevap>(`/api/hatirlatma-listesi?${gun ? `tarih=${gun}&` : ''}${pol ? `poliklinikId=${pol}` : ''}`), [gun, pol])
  const { goster, eleman } = useBildirim()
  const yapilan = (veri?.liste ?? []).filter((s) => s.yapildi).length

  async function kaydet(s: Satir, tur: HatirlatmaTuru, sonuc: HatirlatmaSonucu) {
    try {
      const c = await api<{ mesaj: string; slotBosaldi: boolean }>(`/api/randevular/${s.id}/hatirlatma`, { method: 'POST', body: { tur, sonuc, not: null } })
      goster(c.slotBosaldi ? `${c.mesaj} ${saat(s.zaman)} slotu bekleme listesinden doldurulabilir.` : c.mesaj, c.slotBosaldi ? 'sari' : 'yesil')
      void yenile()
    } catch (e) { goster((e as Error).message, 'kirmizi') }
  }

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Hatırlatma Listesi</h1>
          <p>Bir sonraki iş gününün orta ve yüksek riskli randevuları, riske göre sıralı. Orta risk: SMS ile onay; yüksek risk: telefonla arama.</p>
        </div>
        <div className="satir">
          <input type="date" value={gun ?? veri?.tarih ?? ''} onChange={(e) => setGun(e.target.value || undefined)} />
          <PoliklinikSecici deger={pol} degistir={setPol} tumu={yonetici ? 'Tüm poliklinikler' : undefined} />
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      {veri && (
        <div className="istatistikler kart">
          <div className="istatistik"><span className="deger">{gunAdi(veri.tarih)}</span><span className="etiket">hatırlatma günü</span></div>
          <div className="istatistik"><span className="deger">{veri.toplamPlanli}</span><span className="etiket">planlı randevu</span></div>
          <div className="istatistik"><span className="deger">{sayi(veri.beklenenGelmeme, 1)}</span><span className="etiket">beklenen gelmeme</span></div>
          <div className="istatistik"><span className="deger">{veri.liste.length}</span><span className="etiket">listede (≥ %15 risk)</span></div>
          <div className="istatistik"><span className="deger">{yapilan} / {veri.liste.length}</span><span className="etiket">tamamlanan</span></div>
        </div>
      )}
      <div className="kart">
        {veri && veri.liste.length === 0 ? <div className="bos">Bu gün için hatırlatma gerektiren randevu yok.</div> : (
          <table>
            <thead><tr><th style={{ width: 170 }}>Risk</th><th>Hasta</th><th>Randevu</th><th>Neden</th><th>Önerilen</th><th style={{ width: 260 }}>Sonuç</th></tr></thead>
            <tbody>
              {(veri?.liste ?? []).map((s) => (
                <tr key={s.id} className={s.yapildi ? 'tamam' : ''}>
                  <td><RiskGostergesi risk={s.tahmin.risk} /></td>
                  <td>{s.hasta.adSoyad} <span className="soluk kucuk-metin">{s.hasta.yas} yaş</span><div className="mono soluk">{s.hasta.protokolNo} · {s.hasta.telefon}</div></td>
                  <td className="kucuk-metin"><b className="mono">{saat(s.zaman)}</b> {s.doktor}<div className="soluk">{s.poliklinik} · {kanalMetni[s.kanal]}</div></td>
                  <td><Nedenler t={s.tahmin} /></td>
                  <td className="kucuk-metin"><b>{aksiyonMetni[s.tahmin.aksiyon]}</b></td>
                  <td>
                    <HatirlatmaIzi liste={s.hatirlatmalar} />
                    {!s.hatirlatmalar.some((h) => h.sonuc === 'Onayladi' || h.sonuc === 'IptalEtti') && s.tahmin.aksiyon !== 'Yok' && (
                      <div className="satir" style={{ marginTop: 4 }}>
                        {butonlar[s.tahmin.aksiyon].map((b) => (
                          <button key={b.ad} className={`kucuk ${b.sinif ?? ''}`} onClick={() => void kaydet(s, b.tur, b.sonuc)}>{b.ad}</button>
                        ))}
                      </div>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
      {eleman}
    </div>
  )
}
