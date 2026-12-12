import { useMemo, useState } from 'react'
import type { Unvan } from '../api'
import { api, ayAdi, oturumAl, sayi, tarih } from '../api'
import { BirimSecici, useVeri } from '../ortak'

interface Yuk { birimId: number; birimKod: string; personelId: number; adSoyad: string; unvan: Unvan; ay: number; cizelgeDurumu: string; puan: number; gorev: number; ozelGun: number; hedef?: number; fark?: number; kumulatifFark?: number }
interface Adalet { birimId: number; birimKod: string; unvan: Unvan; ay: number; kisi: number; ortPuan: number; sapmaStd: number; enBuyukSapma: number; sapanKisi: number; ozelGunAraligi: number }
interface DegisimIst { birimId: number; birimKod: string; ay: number; talep: number; onaylanan: number; reddedilen: number; bekleyen: number; devir: number; takas: number; ortKararSaat?: number }
interface Denetim { kod: string; sert: number | boolean; tarih?: string; adSoyad?: string; aciklama: string }

const ayKisa = (a: number) => new Date(2000, a - 1, 1).toLocaleDateString('tr-TR', { month: 'short' })

export default function Raporlar() {
  const oturum = oturumAl()!
  const simdi = new Date()
  const [yil, setYil] = useState(simdi.getFullYear())
  const [birim, setBirim] = useState<number | undefined>(oturum.birimId)
  const yuk = useVeri(() => api<Yuk[]>(`/api/raporlar/yuk?yil=${yil}`), [yil])
  const adalet = useVeri(() => api<Adalet[]>(`/api/raporlar/adalet?yil=${yil}`), [yil])
  const degisim = useVeri(() => api<DegisimIst[]>(`/api/raporlar/degisim?yil=${yil}`), [yil])
  const [denAy, setDenAy] = useState(simdi.getMonth() + 1)
  const denetim = useVeri(async () => {
    if (!birim) return undefined
    const c = await api<{ cizelge?: { id: number } }>(`/api/cizelge?birimId=${birim}&yil=${yil}&ay=${denAy}`)
    return c.cizelge ? api<Denetim[]>(`/api/raporlar/denetim/${c.cizelge.id}`) : null
  }, [birim, yil, denAy])
  const hata = yuk.hata ?? adalet.hata ?? degisim.hata ?? denetim.hata

  // Kişi başına aylık fark ve yıl içi kümülatif (son kapanmış ay)
  const kisiler = useMemo(() => {
    const m = new Map<number, { ad: string; unvan: Unvan; aylar: Map<number, Yuk>; kum?: number }>()
    for (const r of (yuk.veri ?? []).filter((r) => r.birimId === birim)) {
      const k = m.get(r.personelId) ?? { ad: r.adSoyad, unvan: r.unvan, aylar: new Map<number, Yuk>() }
      k.aylar.set(r.ay, r)
      if (r.kumulatifFark != null) k.kum = r.kumulatifFark
      m.set(r.personelId, k)
    }
    return [...m.entries()].sort((a, b) => (a[1].unvan === b[1].unvan ? (b[1].kum ?? 0) - (a[1].kum ?? 0) : a[1].unvan.localeCompare(b[1].unvan)))
  }, [yuk.veri, birim])
  const aylar = [...new Set((yuk.veri ?? []).filter((r) => r.birimId === birim).map((r) => r.ay))].sort((a, b) => a - b)
  const enBuyuk = Math.max(2, ...kisiler.map(([, k]) => Math.abs(k.kum ?? 0)))

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Raporlar</h1>
          <p>SQL Server: rapor.vw_AtamaDetay görünümü ve saklı yordamlar (yük dağılımı ve kümülatif fark için pencere fonksiyonları, adalet özeti, değişim istatistiği, bağımsız kural denetimi).</p>
        </div>
        <div className="satir">
          <BirimSecici deger={birim} degistir={setBirim} />
          <select value={yil} onChange={(e) => setYil(Number(e.target.value))}>
            {[simdi.getFullYear() - 1, simdi.getFullYear(), simdi.getFullYear() + 1].map((y) => <option key={y}>{y}</option>)}
          </select>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      <div className="kart">
        <h2>Kişi bazında yük: aylık puan ve hedeften fark</h2>
        <p className="soluk kucuk-metin">
          Çizelge üretilirken yük dengelidir; sapma çoğunlukla ay içindeki devirlerden doğar. Ay kapanınca fark “devreden bakiye” olur ve sonraki ayın
          hedefini farkın yarısı kadar düzeltir: fazla tutan sonraki ay daha az nöbet alır. Hedef yalnızca kapanmış aylarda vardır.
        </p>
        <table className="kompakt">
          <thead>
            <tr>
              <th>Hekim</th>
              {aylar.map((a) => <th key={a} className="sayi">{ayKisa(a)} puan (fark)</th>)}
              <th style={{ width: 220 }}>Yıl içi kümülatif fark (kapanmış aylar)</th>
            </tr>
          </thead>
          <tbody>
            {kisiler.map(([id, k]) => (
              <tr key={id}>
                <td>{k.ad} <span className="soluk">{k.unvan === 'Uzman' ? 'uzman' : ''}</span></td>
                {aylar.map((a) => {
                  const r = k.aylar.get(a)
                  return (
                    <td key={a} className="sayi">
                      {r ? sayi(r.puan, 2) : '—'}
                      {r?.fark != null && <span className={Math.abs(r.fark) > 1.5 ? 'hata-metin' : 'soluk'}> ({r.fark > 0 ? '+' : ''}{sayi(r.fark, 2)})</span>}
                    </td>
                  )
                })}
                <td>
                  {k.kum != null && (
                    <div className="satir" style={{ flexWrap: 'nowrap' }}>
                      <div className="iki-yon" style={{ flex: 1 }}>
                        <div className="iy-orta" />
                        <div className={k.kum >= 0 ? 'iy-arti' : 'iy-eksi'} style={{ width: `${(Math.abs(k.kum) / enBuyuk) * 50}%` }} />
                      </div>
                      <span className="mono" style={{ width: 44, textAlign: 'right' }}>{k.kum > 0 ? '+' : ''}{sayi(k.kum, 2)}</span>
                    </div>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        <div className="lejant" style={{ marginTop: 8 }}>
          <span className="seri" style={{ '--r': 'var(--seri-2)' } as React.CSSProperties}>hedefin üstünde (fazla nöbet)</span>
          <span className="seri" style={{ '--r': 'var(--seri-1)' } as React.CSSProperties}>hedefin altında</span>
        </div>
      </div>

      <div className="izgara-2">
        <div className="kart">
          <h2>Adalet özeti (kapanmış aylar)</h2>
          <table className="kompakt">
            <thead><tr><th>Birim</th><th>Ay</th><th>Unvan</th><th className="sayi">Kişi</th><th className="sayi">Ort. puan</th><th className="sayi" title="Hedeften farkın standart sapması">Sapma (std)</th><th className="sayi">±1,5 dışı</th><th className="sayi" title="En çok ve en az hafta sonu/tatil tutan arasındaki fark">Özel gün aralığı</th></tr></thead>
            <tbody>{(adalet.veri ?? []).map((r) => (
              <tr key={`${r.birimId}-${r.unvan}-${r.ay}`} className={r.birimId === birim ? 'vurgulu' : ''}>
                <td>{r.birimKod}</td><td>{ayKisa(r.ay)}</td><td>{r.unvan}</td><td className="sayi">{r.kisi}</td><td className="sayi">{sayi(r.ortPuan, 2)}</td>
                <td className="sayi">{sayi(r.sapmaStd, 2)}</td><td className={`sayi ${r.sapanKisi ? 'hata-metin' : ''}`}>{r.sapanKisi}</td><td className="sayi">{r.ozelGunAraligi}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
        <div className="kart">
          <h2>Nöbet değişimleri</h2>
          <table className="kompakt">
            <thead><tr><th>Birim</th><th>Ay</th><th className="sayi">Talep</th><th className="sayi">Onay</th><th className="sayi">Ret</th><th className="sayi">Bekleyen</th><th className="sayi">Devir / takas</th><th className="sayi">Ort. karar (saat)</th></tr></thead>
            <tbody>{(degisim.veri ?? []).map((r) => (
              <tr key={`${r.birimId}-${r.ay}`} className={r.birimId === birim ? 'vurgulu' : ''}>
                <td>{r.birimKod}</td><td>{ayKisa(r.ay)}</td><td className="sayi">{r.talep}</td><td className="sayi">{r.onaylanan}</td><td className="sayi">{r.reddedilen}</td>
                <td className="sayi">{r.bekleyen || ''}</td><td className="sayi">{r.devir} / {r.takas}</td><td className="sayi">{sayi(r.ortKararSaat, 1)}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      </div>

      <div className="kart">
        <div className="kart-baslik">
          <h2>Bağımsız SQL kural denetimi (rapor.sp_KuralDenetimi)</h2>
          <select value={denAy} onChange={(e) => setDenAy(Number(e.target.value))}>
            {Array.from({ length: 12 }, (_, i) => <option key={i + 1} value={i + 1}>{ayAdi(yil, i + 1)}</option>)}
          </select>
        </div>
        <p className="soluk kucuk-metin">Uygulamadaki C# denetçisinden ayrı, LAG() ile aynı kuralları SQL'de yeniden kontrol eder (önceki ayın son günleri dahil). İki denetimin aynı sonucu vermesi beklenir.</p>
        {denetim.veri === null && <div className="bos">Bu ay için çizelge yok.</div>}
        {denetim.veri && denetim.veri.length === 0 && <div className="uyari-kutu yesil">İhlal ya da uyarı bulunmadı.</div>}
        {denetim.veri && denetim.veri.length > 0 && (
          <table className="kompakt">
            <thead><tr><th>Kod</th><th>Tür</th><th>Tarih</th><th>Hekim</th><th>Açıklama</th></tr></thead>
            <tbody>{denetim.veri.map((d, i) => (
              <tr key={i}><td className="mono">{d.kod}</td><td><span className={`rozet ${d.sert ? 'kirmizi' : 'sari'}`}>{d.sert ? 'sert' : 'uyarı'}</span></td>
                <td>{d.tarih ? tarih(d.tarih) : '—'}</td><td>{d.adSoyad ?? '—'}</td><td>{d.aciklama}</td></tr>
            ))}</tbody>
          </table>
        )}
      </div>
    </div>
  )
}
