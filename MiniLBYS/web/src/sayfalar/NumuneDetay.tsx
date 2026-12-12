import { useState } from 'react'
import type { NumuneDetay as Detay, Sonuc } from '../api'
import { api, aralik, cihazKodu, rolVar, sayi, saatSn, tarihSaat, tupAdi } from '../api'
import { git } from '../App'
import { BayrakRozeti, CihazaYukle, NumuneRozeti, OncelikRozeti, TetkikRozeti, useAralik, useBildirim, useVeri } from '../ortak'

export default function NumuneDetay({ id }: { id: number }) {
  const { veri: n, hata, yenile } = useVeri(() => api<Detay>(`/api/numuneler/${id}`), [id])
  const { goster, eleman } = useBildirim()
  // Cihazdan sonuç beklenirken otomatik yenile.
  useAralik(() => { if (n && n.durum !== 'Onaylandi' && n.durum !== 'Red') void yenile() }, 3000)

  const teknik = rolVar('Teknisyen', 'Uzman')
  const uzman = rolVar('Uzman')

  async function islem(fn: () => Promise<unknown>, basari: string) {
    try { await fn(); goster(basari) } catch (e) { goster((e as Error).message, 'kirmizi') }
    await yenile()
  }

  if (hata) return <div className="sayfa"><div className="uyari-kutu kirmizi">{hata}</div></div>
  if (!n) return <div className="sayfa"><div className="bos">Yükleniyor…</div></div>

  const teknikBekleyen = n.tetkikler.filter((t) => t.durum === 'SonucGeldi').length
  const bildirilmemis = n.tetkikler.filter((t) => t.sonuc?.panik && !t.sonuc.panikBildirim)
  const acik = n.durum !== 'Onaylandi' && n.durum !== 'Red'

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <button className="link" onClick={() => git('/numuneler')}>← İş listesi</button>
          <h1 style={{ marginTop: 6 }}>
            <span className="mono">{n.barkod}</span> · {n.hasta.adSoyad} <span className="soluk mono" style={{ fontWeight: 400 }}>{n.hasta.tckn}</span>
          </h1>
          <p>
            {n.hasta.cinsiyet === 'Kadin' ? 'Kadın' : 'Erkek'} · {tupAdi[n.numuneTipi]} · {n.isteyenBirim} · Kabul {tarihSaat(n.kabulZamani)} ({n.kabulEden})
            {n.onayZamani && <> · Onay {tarihSaat(n.onayZamani)}</>}
          </p>
        </div>
        <div className="satir"><OncelikRozeti oncelik={n.oncelik} /><NumuneRozeti durum={n.durum} /></div>
      </div>

      {n.durum === 'Red' && <div className="uyari-kutu kirmizi">Numune reddedildi: {n.redNedeni}</div>}
      {bildirilmemis.length > 0 && (
        <div className="uyari-kutu kirmizi">
          <b>Panik değer:</b> {bildirilmemis.map((t) => `${t.kisaAd} ${sayi(t.sonuc!.deger)} ${t.birim}`).join(', ')} — klinisyene bildirilmeden uzman onayı verilemez.
        </div>
      )}

      {acik && (n.durum === 'Kabul' || n.tetkikler.some((t) => t.durum === 'TekrarIstendi' || t.durum === 'Istendi')) && (
        <div className="kart satir" style={{ justifyContent: 'space-between' }}>
          <span>Numune cihaza yüklenmeyi bekliyor.</span>
          <CihazaYukle cihaz={cihazKodu[n.numuneTipi]} barkod={n.barkod} sonra={(m, h) => goster(m, h ? 'kirmizi' : 'mavi')} />
        </div>
      )}

      <div className="kart">
        <div className="kart-baslik">
          <h2>Sonuçlar</h2>
          <div className="satir">
            {teknik && teknikBekleyen > 0 && (
              <button onClick={() => void islem(() => api(`/api/numuneler/${id}/teknik-onay`, { method: 'POST' }), 'Teknik onay verildi.')}>
                Teknik onay ({teknikBekleyen})
              </button>
            )}
            {uzman && acik && (
              <button onClick={() => void islem(() => api(`/api/numuneler/${id}/uzman-onay`, { method: 'POST' }), 'Numune onaylandı, rapor yayımlandı.')}>
                Uzman onayı
              </button>
            )}
          </div>
        </div>
        <table>
          <thead>
            <tr>
              <th>Test</th><th className="sayi">Sonuç</th><th>Birim</th><th>Referans</th><th>Bayrak</th>
              <th className="sayi" title="Hastanın önceki onaylı sonucuna göre değişim">Delta</th><th>Otomatik onay</th><th>Durum</th><th></th>
            </tr>
          </thead>
          <tbody>
            {n.tetkikler.map((t) => {
              const s = t.sonuc
              return (
                <tr key={t.id}>
                  <td><b>{t.kisaAd}</b> <span className="soluk kucuk-metin">{t.ad}</span><div className="mono soluk">{t.loincKodu}</div></td>
                  <td className="sayi">{s ? <SonucDegeri s={s} /> : <span className="soluk">—</span>}</td>
                  <td className="kucuk-metin">{t.birim}</td>
                  <td className="kucuk-metin">{aralik(t.refAlt, t.refUst)}</td>
                  <td>{s && <BayrakRozeti bayrak={s.bayrak} />}</td>
                  <td className="sayi kucuk-metin">
                    {s?.deltaYuzde != null ? (
                      <span className={s.deltaAsildi ? 'deger-panik' : ''} title={`Önceki: ${sayi(s.oncekiDeger)}`}>
                        {s.deltaYuzde > 0 ? '+' : ''}{sayi(s.deltaYuzde, 1)}%
                      </span>
                    ) : '—'}
                  </td>
                  <td className="kucuk-metin">
                    {s && (s.otomatikOnaylandi ? <span className="rozet yesil">Geçti</span> : s.onayEngelleri.map((e) => <span key={e} className="engel" title={e}>{e}</span>))}
                    {s?.cihazNotu && <div className="hata-metin">Cihaz: {s.cihazNotu}</div>}
                  </td>
                  <td>
                    <TetkikRozeti durum={t.durum} />
                    {s?.teknikOnaylayan && <div className="soluk kucuk-metin">Teknik: {s.teknikOnaylayan}</div>}
                    {s?.uzmanOnaylayan && <div className="soluk kucuk-metin">Uzman: {s.uzmanOnaylayan}</div>}
                    {t.onceki.length > 0 && <div className="soluk kucuk-metin" title={t.onceki.map((o) => `${o.hamDeger} (${saatSn(o.alinmaZamani)})`).join(', ')}>{t.onceki.length} önceki çalışma</div>}
                  </td>
                  <td>
                    {teknik && s && acik && t.durum !== 'TekrarIstendi' && (
                      <button className="kucuk ikincil" title="Numuneyi cihazda tekrar çalıştır"
                        onClick={() => void islem(() => api(`/api/tetkikler/${t.id}/tekrar`, { method: 'POST' }), `${t.kisaAd} tekrar çalışılacak.`)}>Tekrar</button>
                    )}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>

      {teknik && bildirilmemis.map((t) => (
        <PanikFormu key={t.id} sonucId={t.sonuc!.id} baslik={`${t.kisaAd} = ${sayi(t.sonuc!.deger)} ${t.birim}`}
          tamam={() => void islem(async () => {}, 'Panik değer bildirimi kaydedildi.')} hata={(m) => goster(m, 'kirmizi')} />
      ))}

      {n.tetkikler.some((t) => t.sonuc?.panikBildirim) && (
        <div className="kart">
          <h2>Panik değer bildirimleri</h2>
          <table>
            <thead><tr><th>Test</th><th>Bildirilen</th><th>Yol</th><th>Zaman</th><th>Bildiren</th><th>Not</th></tr></thead>
            <tbody>
              {n.tetkikler.filter((t) => t.sonuc?.panikBildirim).map((t) => {
                const p = t.sonuc!.panikBildirim!
                const dk = Math.round((new Date(p.bildirimZamani).getTime() - new Date(t.sonuc!.alinmaZamani).getTime()) / 60000)
                return (
                  <tr key={t.id}>
                    <td>{t.kisaAd} {sayi(t.sonuc!.deger)}</td><td>{p.bildirilenKisi}</td><td>{p.bildirimYolu}</td>
                    <td>{tarihSaat(p.bildirimZamani)} <span className={dk > 30 ? 'sure-kritik' : 'soluk'}>({dk} dk)</span></td>
                    <td>{p.bildiren}</td><td className="kucuk-metin">{p.not}</td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      )}

      {acik && rolVar('Kabul', 'Teknisyen', 'Uzman') && <RedFormu id={id} tamam={(m) => void islem(async () => {}, m)} hata={(m) => goster(m, 'kirmizi')} />}
      {eleman}
    </div>
  )
}

function SonucDegeri({ s }: { s: Sonuc }) {
  const sinif = s.panik ? 'deger-panik' : s.bayrak === 'H' ? 'deger-yuksek' : s.bayrak === 'L' ? 'deger-dusuk' : ''
  return <span className={sinif} title={`Cihaz: ${s.cihazKodu} · ham değer "${s.hamDeger}" · cihaz bayrağı ${s.cihazBayragi}`}>
    {s.deger != null ? sayi(s.deger) : s.hamDeger}
  </span>
}

export function PanikFormu({ sonucId, baslik, tamam, hata }: { sonucId: number; baslik: string; tamam: () => void; hata: (m: string) => void }) {
  const [kisi, setKisi] = useState('')
  const [yolu, setYolu] = useState('Telefon')
  const [geriOkuma, setGeriOkuma] = useState(false)
  const [not, setNot] = useState('')
  return (
    <div className="kart" style={{ borderColor: '#f3c1bc' }}>
      <h3 className="deger-panik">Panik değer bildirimi: {baslik}</h3>
      <div className="form-izgara" style={{ marginTop: 10 }}>
        <label>Bildirilen kişi (ad, unvan)<input value={kisi} onChange={(e) => setKisi(e.target.value)} placeholder="Dr. … / Sorumlu hemşire …" /></label>
        <label>Bildirim yolu
          <select value={yolu} onChange={(e) => setYolu(e.target.value)}><option>Telefon</option><option>Yüz yüze</option></select>
        </label>
        <label>Not<input value={not} onChange={(e) => setNot(e.target.value)} /></label>
      </div>
      <div className="satir" style={{ marginTop: 10, justifyContent: 'space-between' }}>
        <label style={{ flexDirection: 'row', alignItems: 'center', color: 'var(--metin)' }}>
          <input type="checkbox" checked={geriOkuma} onChange={(e) => setGeriOkuma(e.target.checked)} />
          Karşı taraf değeri geri okudu (read-back)
        </label>
        <button className="tehlike" disabled={!kisi.trim() || !geriOkuma} onClick={async () => {
          try {
            await api(`/api/sonuclar/${sonucId}/panik-bildirim`, { method: 'POST', body: { bildirilenKisi: kisi, bildirimYolu: yolu, geriOkumaYapildi: geriOkuma, not } })
            tamam()
          } catch (e) { hata((e as Error).message) }
        }}>Bildirimi kaydet</button>
      </div>
    </div>
  )
}

function RedFormu({ id, tamam, hata }: { id: number; tamam: (m: string) => void; hata: (m: string) => void }) {
  const [neden, setNeden] = useState('')
  return (
    <div className="kart satir">
      <span className="soluk">Numune reddi:</span>
      <select value={neden} onChange={(e) => setNeden(e.target.value)}>
        <option value="">Neden seçin…</option>
        <option>Hemolizli numune</option><option>Pıhtılı numune</option><option>Yetersiz numune</option>
        <option>Yanlış tüp</option><option>Etiketsiz / hatalı etiket</option>
      </select>
      <button className="kucuk tehlike" disabled={!neden} onClick={async () => {
        try { await api(`/api/numuneler/${id}/red`, { method: 'POST', body: { neden } }); tamam('Numune reddedildi.') }
        catch (e) { hata((e as Error).message) }
      }}>Reddet</button>
    </div>
  )
}
