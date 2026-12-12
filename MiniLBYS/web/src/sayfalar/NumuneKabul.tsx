import { useState } from 'react'
import type { Hasta, NumuneTipi, Oncelik, Test } from '../api'
import { api, tupAdi } from '../api'
import { git } from '../App'
import { CihazaYukle, useBildirim, useVeri } from '../ortak'

interface Tup { id: number; barkod: string; numuneTipi: NumuneTipi; tup: string; cihaz?: string; testler: string[] }

// Sık istenen hazır paneller (hekimin "rutin biyokimya" demesi gibi).
const paneller: { ad: string; kodlar: string[] }[] = [
  { ad: 'Rutin biyokimya', kodlar: ['2345-7', '3091-6', '2160-0', '1742-6', '1920-8'] },
  { ad: 'Elektrolit', kodlar: ['2951-2', '2823-3'] },
  { ad: 'Tam kan sayımı', kodlar: ['6690-2', '789-8', '718-7', '4544-3', '787-2', '777-3'] },
]

export default function NumuneKabul() {
  const { veri: testler } = useVeri(() => api<Test[]>('/api/testler'))
  const { goster, eleman } = useBildirim()
  const [q, setQ] = useState('')
  const [bulunan, setBulunan] = useState<Hasta[]>()
  const [hasta, setHasta] = useState<Hasta>()
  const [secili, setSecili] = useState<Set<string>>(new Set())
  const [oncelik, setOncelik] = useState<Oncelik>('Rutin')
  const [birim, setBirim] = useState('Dahiliye Polikliniği')
  const [tuplar, setTuplar] = useState<Tup[]>()

  const ara = async () => setBulunan(await api<Hasta[]>(`/api/hastalar?q=${encodeURIComponent(q)}`))
  const degistir = (kod: string) => setSecili((s) => { const n = new Set(s); if (n.has(kod)) n.delete(kod); else n.add(kod); return n })

  async function kabulEt() {
    if (!hasta) return
    try {
      setTuplar(await api<Tup[]>('/api/numuneler', { method: 'POST', body: { hastaId: hasta.id, loincKodlari: [...secili], oncelik, isteyenBirim: birim } }))
      goster('Numune kabul edildi, barkodlar üretildi.')
    } catch (e) {
      goster((e as Error).message, 'kirmizi')
    }
  }

  const yeni = () => { setHasta(undefined); setSecili(new Set()); setTuplar(undefined); setBulunan(undefined); setQ('') }
  const bolumler = [...new Set((testler ?? []).map((t) => t.bolum))]

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Numune Kabul</h1>
          <p>Hastayı bulun, testleri seçin. Testler tüp tipine göre ayrılır; her tüpe ayrı barkod basılır.</p>
        </div>
        {(hasta || tuplar) && <button className="ikincil" onClick={yeni}>Yeni kabul</button>}
      </div>

      {tuplar ? (
        <div className="kart">
          <h2>Barkod etiketleri</h2>
          <p className="soluk">Tüpleri ilgili cihaza yükleyin (simülasyonda düğme sanal analizöre gönderir).</p>
          <div className="satir" style={{ alignItems: 'stretch', gap: 16 }}>
            {tuplar.map((t) => (
              <div key={t.id} className="etiket-kutusu">
                <div className="barkod" />
                <div className="mono" style={{ fontSize: 16, fontWeight: 700 }}>{t.barkod}</div>
                <div>{hasta?.ad} {hasta?.soyad} · {oncelik === 'Acil' ? <b className="deger-panik">ACİL</b> : 'Rutin'}</div>
                <div className="soluk kucuk-metin">{t.tup}</div>
                <div className="kucuk-metin">{t.testler.join(', ')}</div>
                {t.cihaz && <CihazaYukle cihaz={t.cihaz} barkod={t.barkod} sonra={(m, h) => goster(m, h ? 'kirmizi' : 'mavi')} />}
                <button className="link" style={{ alignSelf: 'flex-start' }} onClick={() => git(`/numuneler/${t.id}`)}>Numuneyi aç →</button>
              </div>
            ))}
          </div>
        </div>
      ) : !hasta ? (
        <div className="kart">
          <h2>Hasta</h2>
          <form className="satir" onSubmit={(e) => { e.preventDefault(); void ara() }}>
            <input style={{ flex: 1 }} placeholder="T.C. kimlik no veya ad soyad (örn. Kaya)" value={q} onChange={(e) => setQ(e.target.value)} />
            <button disabled={q.trim().length < 2}>Ara</button>
          </form>
          {bulunan && (bulunan.length === 0 ? <div className="bos">Hasta bulunamadı.</div> : (
            <table style={{ marginTop: 12 }}>
              <thead><tr><th>T.C. kimlik no</th><th>Ad soyad</th><th>Cinsiyet</th><th>Doğum tarihi</th></tr></thead>
              <tbody>
                {bulunan.map((h) => (
                  <tr key={h.id} className="tiklanir" onClick={() => setHasta(h)}>
                    <td className="mono">{h.tckn}</td><td>{h.ad} {h.soyad}</td><td>{h.cinsiyet === 'Kadin' ? 'Kadın' : 'Erkek'}</td>
                    <td>{new Date(h.dogumTarihi).toLocaleDateString('tr-TR')}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          ))}
        </div>
      ) : (
        <div className="kart yigin">
          <div className="kart-baslik" style={{ marginBottom: 0 }}>
            <h2>{hasta.ad} {hasta.soyad} <span className="mono soluk" style={{ fontWeight: 400 }}>{hasta.tckn}</span></h2>
            <button className="link" onClick={() => setHasta(undefined)}>Hastayı değiştir</button>
          </div>
          <div className="form-izgara">
            <label>Öncelik
              <select value={oncelik} onChange={(e) => setOncelik(e.target.value as Oncelik)}>
                <option value="Rutin">Rutin (hedef 4 saat)</option><option value="Acil">Acil (hedef 1 saat)</option>
              </select>
            </label>
            <label>İsteyen birim<input value={birim} onChange={(e) => setBirim(e.target.value)} /></label>
          </div>
          <div className="satir">
            <span className="soluk kucuk-metin">Hazır paneller:</span>
            {paneller.map((p) => (
              <button key={p.ad} className="kucuk ikincil" onClick={() => setSecili((s) => new Set([...s, ...p.kodlar]))}>+ {p.ad}</button>
            ))}
          </div>
          {bolumler.map((b) => (
            <div key={b}>
              <h3 style={{ marginBottom: 6 }}>{b} <span className="soluk kucuk-metin">· {tupAdi[(testler ?? []).find((t) => t.bolum === b)!.numuneTipi]}</span></h3>
              <div className="test-secim">
                {(testler ?? []).filter((t) => t.bolum === b).map((t) => (
                  <label key={t.loincKodu}>
                    <input type="checkbox" checked={secili.has(t.loincKodu)} onChange={() => degistir(t.loincKodu)} />
                    {t.ad} <span className="soluk mono">{t.loincKodu}</span>
                  </label>
                ))}
              </div>
            </div>
          ))}
          <div className="satir" style={{ justifyContent: 'flex-end' }}>
            <span className="soluk">{secili.size} test seçildi</span>
            <button disabled={secili.size === 0} onClick={() => void kabulEt()}>Kabul et ve barkod bas</button>
          </div>
        </div>
      )}
      {eleman}
    </div>
  )
}
