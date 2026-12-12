import { useEffect, useState } from 'react'
import type { PaketDurumu } from '../api'
import { api, paketAdi, tarihSaat } from '../api'
import { PaketRozeti, useBildirim, useVeri } from '../ortak'

interface Paket {
  id: number; basvuruId: number; protokolNo: string; paketKodu: string; durum: PaketDurumu; denemeSayisi: number
  olusturmaZamani: string; sonrakiDenemeZamani: string; gonderimZamani?: string; sonHata?: string; sysTakipNo?: string
}
interface MockAyarlari { kesintiOrani: number; zamanAsimiOrani: number; isKuraliHataOrani: number; minGecikmeMs: number; maxGecikmeMs: number }

export default function ENabizKuyrugu() {
  const [durum, setDurum] = useState<PaketDurumu | ''>('')
  const [secili, setSecili] = useState<number>()
  const liste = useVeri(() => api<Paket[]>(`/api/enabiz/paketler?take=150${durum ? `&durum=${durum}` : ''}`), [durum])
  const ozet = useVeri(() => api<{ durum: PaketDurumu; sayi: number }[]>('/api/enabiz/ozet'))
  const xml = useVeri(() => (secili ? api<{ icerik: string }>(`/api/enabiz/paketler/${secili}`) : Promise.resolve(undefined)), [secili])
  const mock = useVeri(() => api<MockAyarlari>('/mock/ayarlar'))
  const { goster, eleman: bildirim } = useBildirim()

  // Kuyruk canlı izlensin: 3 saniyede bir yenile.
  useEffect(() => {
    const t = setInterval(() => { void liste.yenile(); void ozet.yenile() }, 3000)
    return () => clearInterval(t)
  }, [liste.yenile, ozet.yenile])

  async function yenidenDene(id: number) {
    try {
      await api(`/api/enabiz/paketler/${id}/yeniden-dene`, { method: 'POST' })
      goster('Paket yeniden kuyruğa alındı.')
      await liste.yenile()
    } catch (e) { goster((e as Error).message, 'kirmizi') }
  }

  async function mockAyarla(a: Partial<MockAyarlari>, mesaj: string) {
    try {
      await api('/mock/ayarlar', { method: 'POST', body: { ...mock.veri, ...a } })
      await mock.yenile()
      goster(mesaj, 'mavi')
    } catch (e) { goster(`Mock servise ulaşılamadı: ${(e as Error).message}`, 'kirmizi') }
  }

  const sayi = (d: PaketDurumu) => ozet.veri?.find((x) => x.durum === d)?.sayi ?? 0
  const cokmus = (mock.veri?.kesintiOrani ?? 0) >= 1

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>e-Nabız Gönderim Kuyruğu</h1>
          <p>Outbox deseni: paketler hasta işlemiyle aynı transaction'da yazılır, arka plan servisi gönderir. Geçici hatalarda bekleme süresi her denemede ikiye katlanır.</p>
        </div>
      </div>

      <div className="izgara-2">
        <div className="kart istatistikler">
          <div className="istatistik"><span className="deger" style={{ color: 'var(--mavi)' }}>{sayi('Bekliyor')}</span><span className="etiket">Bekliyor</span></div>
          <div className="istatistik"><span className="deger" style={{ color: 'var(--sari)' }}>{sayi('TekrarDenenecek')}</span><span className="etiket">Tekrar denenecek</span></div>
          <div className="istatistik"><span className="deger" style={{ color: 'var(--kirmizi)' }}>{sayi('Basarisiz')}</span><span className="etiket">Başarısız</span></div>
          <div className="istatistik"><span className="deger" style={{ color: 'var(--yesil)' }}>{sayi('Gonderildi')}</span><span className="etiket">Gönderildi</span></div>
        </div>
        <div className="kart">
          <div className="kart-baslik">
            <h3>Dış servis simülasyonu (mock)</h3>
            {mock.veri && (cokmus ? <span className="rozet kirmizi">Servisler kapalı</span> : <span className="rozet yesil">Servisler açık</span>)}
          </div>
          {mock.hata ? <div className="hata-metin">Mock servis çalışmıyor: {mock.hata}</div> : (
            <>
              <p className="soluk kucuk-metin" style={{ marginTop: 0 }}>
                Kesinti %{Math.round((mock.veri?.kesintiOrani ?? 0) * 100)} · zaman aşımı %{Math.round((mock.veri?.zamanAsimiOrani ?? 0) * 100)} ·
                iş kuralı hatası %{Math.round((mock.veri?.isKuraliHataOrani ?? 0) * 100)}
              </p>
              <div className="satir">
                <button className="tehlike kucuk" onClick={() => void mockAyarla({ kesintiOrani: 1 }, 'MEDULA ve e-Nabız "çöktü". Yeni paketler birikip yeniden denenecek.')}>Servisleri çökert</button>
                <button className="kucuk" onClick={() => void mockAyarla({ kesintiOrani: 0.05, zamanAsimiOrani: 0.02, isKuraliHataOrani: 0.05 }, 'Servisler normale döndü.')}>Normale döndür</button>
              </div>
            </>
          )}
        </div>
      </div>

      <div className="kart">
        <div className="kart-baslik">
          <h2>Paketler</h2>
          <select value={durum} onChange={(e) => setDurum(e.target.value as PaketDurumu | '')}>
            <option value="">Tümü</option><option value="Bekliyor">Bekliyor</option><option value="TekrarDenenecek">Tekrar denenecek</option>
            <option value="Basarisiz">Başarısız</option><option value="Gonderildi">Gönderildi</option>
          </select>
        </div>
        <table>
          <thead><tr><th>#</th><th>Paket</th><th>Protokol</th><th>Durum</th><th className="sayi">Deneme</th><th>Oluşturma</th><th>Sonuç / hata</th><th></th></tr></thead>
          <tbody>
            {liste.veri?.map((p) => (
              <tr key={p.id} className="tiklanir" onClick={() => setSecili(p.id)}>
                <td className="mono">{p.id}</td>
                <td><span className="mono">{p.paketKodu}</span> {paketAdi[p.paketKodu]}</td>
                <td className="mono">{p.protokolNo}</td>
                <td><PaketRozeti durum={p.durum} /></td>
                <td className="sayi">{p.denemeSayisi}</td>
                <td className="kucuk-metin">{tarihSaat(p.olusturmaZamani)}</td>
                <td className="kucuk-metin">
                  {p.sysTakipNo && <span className="mono">{p.sysTakipNo}</span>}
                  {p.sonHata && <span className="hata-metin">{p.sonHata}</span>}
                  {p.durum === 'TekrarDenenecek' && <div className="soluk">Sonraki deneme: {tarihSaat(p.sonrakiDenemeZamani)}</div>}
                </td>
                <td>{p.durum === 'Basarisiz' && <button className="kucuk" onClick={(e) => { e.stopPropagation(); void yenidenDene(p.id) }}>Yeniden dene</button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {secili && xml.veri && (
        <div className="kart">
          <div className="kart-baslik"><h2>Paket #{secili} içeriği (sadeleştirilmiş XML)</h2><button className="ikincil kucuk" onClick={() => setSecili(undefined)}>Kapat</button></div>
          <pre className="xml">{xml.veri.icerik}</pre>
        </div>
      )}
      {bildirim}
    </div>
  )
}
