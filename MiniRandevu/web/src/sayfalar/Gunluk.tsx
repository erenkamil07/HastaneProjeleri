import { useState } from 'react'
import type { Durum, HatirlatmaKaydi, Kanal, Tahmin } from '../api'
import { api, bugunIso, durumMetni, kanalMetni, rolVar, saat, sayi, tarih, yuzde } from '../api'
import { HastaSecici, HatirlatmaIzi, Nedenler, PoliklinikSecici, RiskGostergesi, useAralik, useBildirim, useVeri } from '../ortak'

interface Satir {
  id: number; zaman: string; kanal: Kanal; durum: Durum; ilkMuayene: boolean; iptalNedeni?: string; durumKullanici?: string; beklemeGunu: number
  hasta: { id: number; adSoyad: string; protokolNo: string; yas: number; telefon: string; ilce: string; mesafeKm: number }
  risk?: number; tahmin?: Tahmin; hatirlatmalar: HatirlatmaKaydi[]
}
interface Secenek { ek: number; beklenenGelen: number; beklenenBosSlot: number; beklenenTasma: number; tasmaOlasiligi: number; maliyet: number }
interface Analiz { kapasite: number; planli: number; bosSlot: number; beklenenGelmeme: number; onerilen: number; kapasiteUstu: number; gerekce: string; secenekler: Secenek[] }
interface DoktorGunu { id: number; adSoyad: string; poliklinik: string; slotDakika: number; analiz: Analiz; ekAdaySlotlar: string[]; slotlar: { zaman: string; randevular: Satir[] }[] }
interface GunlukCevap { tarih: string; simdi: string; model?: { id: number; ad: string }; doktorlar: DoktorGunu[] }

const iptalMi = (d: Durum) => d === 'IptalHasta' || d === 'IptalKurum'

export default function Gunluk() {
  const [gun, setGun] = useState(bugunIso())
  const [pol, setPol] = useState<number>()
  const yonetici = rolVar('Yonetici')
  const { veri, hata, yenile } = useVeri(() => api<GunlukCevap>(`/api/gunluk?tarih=${gun}${pol ? `&poliklinikId=${pol}` : ''}`), [gun, pol])
  const { goster, eleman } = useBildirim()
  useAralik(() => void yenile(), 30000)

  const islem = async (yol: string, govde: unknown, basari: string) => {
    try { const s = await api<{ mesaj?: string }>(yol, { method: 'POST', body: govde }); goster(s?.mesaj ?? basari); void yenile() }
    catch (e) { goster((e as Error).message, 'kirmizi') }
  }

  const tum = (veri?.doktorlar ?? []).flatMap((d) => d.slotlar.flatMap((s) => s.randevular))
  const aktif = tum.filter((r) => !iptalMi(r.durum))
  const planli = aktif.filter((r) => r.durum === 'Planli')
  const beklenen = planli.reduce((t, r) => t + (r.tahmin?.risk ?? 0), 0)

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Günlük Randevu Listesi</h1>
          <p>Her randevu için gelmeme olasılığı ve nedenleri. Model hizmeti kısmak için değil, hatırlatma ve ek randevu kararını desteklemek için kullanılır.</p>
        </div>
        <div className="satir">
          <input type="date" value={gun} onChange={(e) => setGun(e.target.value)} />
          <PoliklinikSecici deger={pol} degistir={setPol} tumu={yonetici ? 'Tüm poliklinikler' : undefined} />
          {yonetici && gun <= bugunIso() && (
            <button className="ikincil" title="Simülasyon: kalan planlı randevuların sonucunu sentetik dünyanın gerçek davranışıyla belirler"
              onClick={() => void islem('/api/simulasyon/gunu-kapat', { tarih: gun }, 'Gün kapatıldı')}>Günü kapat (simülasyon)</button>
          )}
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      <div className="istatistikler kart">
        <div className="istatistik"><span className="deger">{aktif.length}</span><span className="etiket">randevu ({tarih(gun)})</span></div>
        <div className="istatistik"><span className="deger">{planli.length}</span><span className="etiket">henüz sonuçlanmamış</span></div>
        <div className="istatistik"><span className="deger">{sayi(beklenen, 1)}</span><span className="etiket">beklenen gelmeme (Σ olasılık)</span></div>
        <div className="istatistik"><span className="deger">{planli.filter((r) => (r.tahmin?.risk ?? 0) >= 0.3).length}</span><span className="etiket">yüksek riskli (≥ %30)</span></div>
        <div className="istatistik"><span className="deger">{aktif.filter((r) => r.durum === 'Gelmedi').length}</span><span className="etiket">gelmedi</span></div>
        <div className="istatistik"><span className="deger mono" style={{ fontSize: 18 }}>{veri?.model?.ad ?? '—'}</span><span className="etiket">aktif model</span></div>
      </div>

      {(veri?.doktorlar ?? []).map((d) => <DoktorKarti key={d.id} d={d} simdi={veri!.simdi} gun={gun} islem={islem} />)}
      {eleman}
    </div>
  )
}

function DoktorKarti({ d, simdi, gun, islem }: { d: DoktorGunu; simdi: string; gun: string; islem: (y: string, g: unknown, b: string) => Promise<void> }) {
  const [analizAcik, setAnalizAcik] = useState(false)
  const [ekSlot, setEkSlot] = useState<string>()
  const a = d.analiz
  const bugun = gun === bugunIso()
  const adaylar = new Set(d.ekAdaySlotlar.slice(0, Math.max(a.kapasiteUstu, 1)))

  return (
    <div className="kart">
      <div className="kart-baslik">
        <div>
          <h2>{d.adSoyad}</h2>
          <span className="soluk kucuk-metin">{d.poliklinik} · {d.slotDakika} dk slot · {a.planli}/{a.kapasite} dolu · beklenen gelmeme <b>{sayi(a.beklenenGelmeme, 1)}</b></span>
        </div>
        <button className={a.kapasiteUstu > 0 ? '' : 'ikincil'} onClick={() => setAnalizAcik((x) => !x)}>
          {a.kapasiteUstu > 0 ? `Ek randevu önerisi: ${a.kapasiteUstu}` : 'Ek randevu analizi'}
        </button>
      </div>

      {analizAcik && (
        <div className="ek-analiz">
          <p>{a.gerekce}</p>
          <table className="kompakt">
            <thead><tr><th className="sayi">Toplam ek</th><th className="sayi">Beklenen gelen</th><th className="sayi">Beklenen boş slot</th><th className="sayi">Beklenen taşma</th><th className="sayi">Taşma olasılığı</th><th className="sayi">Maliyet</th></tr></thead>
            <tbody>
              {a.secenekler.map((s) => (
                <tr key={s.ek} className={s.ek === a.onerilen ? 'vurgulu' : ''}>
                  <td className="sayi">{s.ek}{s.ek === a.onerilen && ' ◀ öneri'}</td><td className="sayi">{sayi(s.beklenenGelen, 1)}</td>
                  <td className="sayi">{sayi(s.beklenenBosSlot, 2)}</td><td className="sayi">{sayi(s.beklenenTasma, 2)}</td>
                  <td className="sayi">{yuzde(s.tasmaOlasiligi)}</td><td className="sayi">{sayi(s.maliyet, 2)}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <p className="soluk kucuk-metin">
            Gelen hasta sayısı Poisson-binom dağılır (her hastanın kendi olasılığı). Maliyet = beklenen boş slot × 1 + beklenen taşma × 2
            (bekleyen hasta / uzayan mesai boş slottan pahalı). Ek randevu, gelmeme olasılığı en yüksek slotlara çift kayıt olarak verilir.
          </p>
        </div>
      )}

      <table>
        <thead><tr><th style={{ width: 54 }}>Saat</th><th>Hasta</th><th>Kanal · bekleme</th><th style={{ width: 170 }}>Gelmeme riski</th><th>Neden</th><th>Hatırlatma</th><th style={{ width: 190 }}>Durum</th></tr></thead>
        <tbody>
          {d.slotlar.map((sl) => {
            const gorunen = sl.randevular
            const gecti = sl.zaman <= simdi
            if (gorunen.length === 0 || gorunen.every((r) => iptalMi(r.durum)))
              return (
                <tr key={sl.zaman} className="bos-slot">
                  <td className="mono">{saat(sl.zaman)}</td>
                  <td colSpan={6} className="soluk kucuk-metin">
                    Boş slot{gorunen.length > 0 && ` (${gorunen[0].hasta.adSoyad} iptal: ${gorunen[0].iptalNedeni ?? ''})`}
                    {!gecti && <a href={`#/randevu-ver`} style={{ marginLeft: 8 }}>Randevu ver</a>}
                  </td>
                </tr>
              )
            return gorunen.map((r, i) => (
              <tr key={r.id} className={`${iptalMi(r.durum) ? 'iptal' : ''} ${r.kanal === 'Ek' ? 'ek-satir' : ''}`}>
                <td className="mono">{i === 0 ? saat(sl.zaman) : '↳'}</td>
                <td>
                  {r.hasta.adSoyad} <span className="soluk kucuk-metin">{r.hasta.yas} yaş</span>
                  <div className="mono soluk">{r.hasta.protokolNo} · {r.hasta.telefon}</div>
                </td>
                <td className="kucuk-metin">
                  {kanalMetni[r.kanal]}{r.ilkMuayene && <span className="rozet mavi" style={{ marginLeft: 4 }}>ilk</span>}
                  <div className="soluk">{r.beklemeGunu === 0 ? 'aynı gün' : `${r.beklemeGunu} gün önce alındı`}</div>
                </td>
                <td>
                  <RiskGostergesi risk={r.risk} />
                  {adaylar.has(sl.zaman) && r.durum === 'Planli' && r.kanal !== 'Ek' && i === 0 && (
                    <button className="kucuk" style={{ marginTop: 4 }} onClick={() => setEkSlot(ekSlot === sl.zaman ? undefined : sl.zaman)}>+ Ek randevu ver</button>
                  )}
                </td>
                <td>{r.tahmin ? <Nedenler t={r.tahmin} /> : <span className="soluk kucuk-metin">{r.kanal === 'Ek' ? 'Kapasite üstü kayıt' : r.kanal === 'Gise' ? 'Gişe kaydı' : ''}</span>}</td>
                <td><HatirlatmaIzi liste={r.hatirlatmalar} /></td>
                <td>
                  {r.durum === 'Planli' ? (
                    <div className="satir">
                      <button className="kucuk" disabled={!bugun && gun > bugunIso()} onClick={() => void islem(`/api/randevular/${r.id}/durum`, { durum: 'Geldi' }, 'Geldi olarak işaretlendi')}>Geldi</button>
                      <button className="kucuk tehlike" disabled={!gecti} title={gecti ? '' : 'Randevu saati gelmeden işaretlenemez'}
                        onClick={() => void islem(`/api/randevular/${r.id}/durum`, { durum: 'Gelmedi' }, 'Gelmedi olarak işaretlendi')}>Gelmedi</button>
                      <button className="kucuk ikincil" onClick={() => {
                        const neden = window.prompt('İptal nedeni')
                        if (neden?.trim()) void islem(`/api/randevular/${r.id}/durum`, { durum: 'IptalHasta', neden }, 'Randevu iptal edildi')
                      }}>İptal</button>
                    </div>
                  ) : (
                    <span className={`rozet ${r.durum === 'Geldi' ? 'yesil' : r.durum === 'Gelmedi' ? 'kirmizi' : 'gri'}`}>{durumMetni[r.durum]}</span>
                  )}
                </td>
              </tr>
            )).concat(ekSlot === sl.zaman ? [(
              <tr key={sl.zaman + '-ek'}><td /><td colSpan={6}>
                <div className="ek-form">
                  <span className="kucuk-metin">{saat(sl.zaman)} slotuna <b>kapasite üstü</b> randevu verilecek hasta:</span>
                  <HastaSecici otomatikOdak sec={(h) => { setEkSlot(undefined); void islem('/api/randevular', { hastaId: h.id, doktorId: d.id, zaman: sl.zaman, kanal: 'Ek' }, 'Ek randevu verildi') }} />
                </div>
              </td></tr>
            )] : [])
          })}
        </tbody>
      </table>
    </div>
  )
}
