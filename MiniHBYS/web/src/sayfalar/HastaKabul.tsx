import { useEffect, useRef, useState } from 'react'
import type { Brans, Cinsiyet, Hasta, Hekim, ProvizyonDurumu, SosyalGuvence } from '../api'
import { api, guvenceMetni, tarihSaat, tcknGecerliMi } from '../api'
import { DurumRozeti, ProvizyonRozeti, useBildirim, useVeri } from '../ortak'
import type { BasvuruDurumu } from '../api'

interface HastaDetay {
  hasta: Hasta
  sonBasvurular: { id: number; protokolNo: string; basvuruZamani: string; bransAdi: string; durum: BasvuruDurumu; tanilar: string[] }[]
}

interface AcilanBasvuru {
  id: number; protokolNo: string; provizyonDurumu: ProvizyonDurumu; provizyonTakipNo?: string; provizyonMesaji?: string
}

const bosForm = { tckn: '', ad: '', soyad: '', dogumTarihi: '', cinsiyet: 'Kadin' as Cinsiyet, guvence: 'SGK' as SosyalGuvence, telefon: '' }

export default function HastaKabul() {
  const [arama, setArama] = useState('')
  const [sonuclar, setSonuclar] = useState<Hasta[]>()
  const [secili, setSecili] = useState<HastaDetay>()
  const [yeni, setYeni] = useState<typeof bosForm>()
  const [brans, setBrans] = useState('')
  const [hekim, setHekim] = useState<number>()
  const [acilan, setAcilan] = useState<AcilanBasvuru>()
  const [mesgul, setMesgul] = useState(false)
  const aramaRef = useRef<HTMLInputElement>(null)
  const { goster, eleman: bildirim } = useBildirim()

  const { veri: branslar } = useVeri(() => api<Brans[]>('/api/referans/branslar'))
  const { veri: hekimler } = useVeri(() => (brans ? api<Hekim[]>(`/api/referans/hekimler?brans=${brans}`) : Promise.resolve([])), [brans])

  useEffect(() => { aramaRef.current?.focus() }, [])
  useEffect(() => { setHekim(hekimler?.[0]?.id) }, [hekimler])

  async function ara() {
    const q = arama.trim()
    setSecili(undefined); setAcilan(undefined); setYeni(undefined)
    if (q.length < 2) return
    const liste = await api<Hasta[]>(`/api/hastalar?q=${encodeURIComponent(q)}`)
    setSonuclar(liste)
    if (liste.length === 1) await sec(liste[0].id)
    else if (liste.length === 0 && tcknGecerliMi(q)) setYeni({ ...bosForm, tckn: q })
  }

  async function sec(id: number) {
    setAcilan(undefined); setYeni(undefined)
    setSecili(await api<HastaDetay>(`/api/hastalar/${id}`))
  }

  async function kaydet() {
    if (!yeni) return
    setMesgul(true)
    try {
      const h = await api<Hasta>('/api/hastalar', { method: 'POST', body: { ...yeni, telefon: yeni.telefon || null } })
      goster(`${h.ad} ${h.soyad} kaydedildi.`)
      setSonuclar([h])
      await sec(h.id)
    } catch (e) {
      goster((e as Error).message, 'kirmizi')
    } finally { setMesgul(false) }
  }

  async function basvuruAc() {
    if (!secili || !brans || !hekim) return
    setMesgul(true)
    try {
      const b = await api<AcilanBasvuru>('/api/basvurular', { method: 'POST', body: { hastaId: secili.hasta.id, bransKodu: brans, hekimId: hekim } })
      setAcilan(b)
      goster(b.provizyonDurumu === 'Basarisiz' ? 'Başvuru açıldı ama provizyon alınamadı.' : `Başvuru açıldı: ${b.protokolNo}`,
        b.provizyonDurumu === 'Basarisiz' ? 'sari' : 'yesil')
    } catch (e) {
      goster((e as Error).message, 'kirmizi')
    } finally { setMesgul(false) }
  }

  async function provizyonTekrar() {
    if (!acilan) return
    setMesgul(true)
    try {
      const b = await api<AcilanBasvuru>(`/api/basvurular/${acilan.id}/provizyon`, { method: 'POST' })
      setAcilan({ ...acilan, ...b })
    } catch (e) {
      goster((e as Error).message, 'kirmizi')
    } finally { setMesgul(false) }
  }

  const tcknHatali = yeni && yeni.tckn.length === 11 && !tcknGecerliMi(yeni.tckn)

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Hasta Kabul</h1>
          <p>T.C. kimlik no veya ad soyad ile arayın; bulunamazsa yeni kayıt açılır. SGK'lı hastalarda MEDULA provizyonu otomatik alınır.</p>
        </div>
      </div>

      <div className="kart">
        <form className="satir" onSubmit={(e) => { e.preventDefault(); void ara() }}>
          <input ref={aramaRef} style={{ flex: 1, minWidth: 260 }} placeholder="T.C. kimlik no veya ad soyad (Enter)"
            value={arama} onChange={(e) => setArama(e.target.value)} />
          <button type="submit">Ara</button>
          <button type="button" className="ikincil" onClick={() => { setSecili(undefined); setYeni({ ...bosForm }) }}>Yeni hasta</button>
        </form>
        <p className="soluk kucuk-metin" style={{ marginBottom: 0 }}>
          Demo: <button className="link" onClick={() => setArama('99999999990')}>99999999990</button> (MEDULA test hastası) ·
          TCKN'nin 9. hanesi 0 olan hastalar için mock MEDULA "müstehaklık yok" döner.
        </p>
        {sonuclar && sonuclar.length > 1 && (
          <table style={{ marginTop: 12 }}>
            <thead><tr><th>TCKN</th><th>Ad Soyad</th><th>Doğum tarihi</th><th>Güvence</th></tr></thead>
            <tbody>
              {sonuclar.map((h) => (
                <tr key={h.id} className="tiklanir" onClick={() => void sec(h.id)}>
                  <td className="mono">{h.tckn}</td><td>{h.ad} {h.soyad}</td>
                  <td>{new Date(h.dogumTarihi).toLocaleDateString('tr-TR')}</td><td>{guvenceMetni[h.guvence]}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
        {sonuclar?.length === 0 && !yeni && <p className="soluk">Hasta bulunamadı.</p>}
      </div>

      {yeni && (
        <div className="kart">
          <h2>Yeni hasta kaydı</h2>
          <div className="form-izgara">
            <label>T.C. kimlik no
              <input className={tcknHatali ? 'gecersiz' : ''} maxLength={11} value={yeni.tckn}
                onChange={(e) => setYeni({ ...yeni, tckn: e.target.value.replace(/\D/g, '') })} />
              {tcknHatali && <span className="hata-metin">Algoritma kontrolünden geçmedi</span>}
            </label>
            <label>Ad<input value={yeni.ad} onChange={(e) => setYeni({ ...yeni, ad: e.target.value })} /></label>
            <label>Soyad<input value={yeni.soyad} onChange={(e) => setYeni({ ...yeni, soyad: e.target.value })} /></label>
            <label>Doğum tarihi<input type="date" value={yeni.dogumTarihi} onChange={(e) => setYeni({ ...yeni, dogumTarihi: e.target.value })} /></label>
            <label>Cinsiyet
              <select value={yeni.cinsiyet} onChange={(e) => setYeni({ ...yeni, cinsiyet: e.target.value as Cinsiyet })}>
                <option value="Kadin">Kadın</option><option value="Erkek">Erkek</option>
              </select>
            </label>
            <label>Sosyal güvence
              <select value={yeni.guvence} onChange={(e) => setYeni({ ...yeni, guvence: e.target.value as SosyalGuvence })}>
                <option value="SGK">SGK</option><option value="Ucretli">Ücretli</option><option value="OzelSigorta">Özel sigorta</option>
              </select>
            </label>
            <label>Telefon<input value={yeni.telefon} onChange={(e) => setYeni({ ...yeni, telefon: e.target.value })} /></label>
          </div>
          <div className="satir" style={{ marginTop: 12 }}>
            <button disabled={mesgul || !tcknGecerliMi(yeni.tckn) || !yeni.ad || !yeni.soyad || !yeni.dogumTarihi} onClick={() => void kaydet()}>Kaydet</button>
            <button className="ikincil" onClick={() => setYeni(undefined)}>Vazgeç</button>
          </div>
        </div>
      )}

      {secili && (
        <div className="izgara-2">
          <div className="kart">
            <div className="kart-baslik">
              <h2>{secili.hasta.ad} {secili.hasta.soyad}</h2>
              <span className="rozet gri">{guvenceMetni[secili.hasta.guvence]}</span>
            </div>
            <table>
              <tbody>
                <tr><th>TCKN</th><td className="mono">{secili.hasta.tckn}</td></tr>
                <tr><th>Doğum tarihi</th><td>{new Date(secili.hasta.dogumTarihi).toLocaleDateString('tr-TR')}</td></tr>
                <tr><th>Cinsiyet</th><td>{secili.hasta.cinsiyet === 'Kadin' ? 'Kadın' : 'Erkek'}</td></tr>
                <tr><th>Telefon</th><td>{secili.hasta.telefon ?? '—'}</td></tr>
              </tbody>
            </table>
            <h3 style={{ margin: '16px 0 8px' }}>Son başvurular</h3>
            {secili.sonBasvurular.length === 0 ? <p className="soluk">Kayıt yok.</p> : (
              <table>
                <tbody>
                  {secili.sonBasvurular.map((b) => (
                    <tr key={b.id} className="tiklanir" onClick={() => { window.location.hash = `/poliklinik/${b.id}` }}>
                      <td className="kucuk-metin">{tarihSaat(b.basvuruZamani)}</td>
                      <td>{b.bransAdi}<div className="soluk kucuk-metin">{b.tanilar.join(', ')}</div></td>
                      <td><DurumRozeti durum={b.durum} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>

          <div className="kart">
            <h2>Başvuru aç</h2>
            <div className="yigin">
              <label>Branş
                <select value={brans} onChange={(e) => setBrans(e.target.value)}>
                  <option value="">Seçin…</option>
                  {branslar?.map((b) => <option key={b.kod} value={b.kod}>{b.ad}</option>)}
                </select>
              </label>
              <label>Hekim
                <select value={hekim ?? ''} onChange={(e) => setHekim(Number(e.target.value))} disabled={!brans}>
                  {hekimler?.map((h) => <option key={h.id} value={h.id}>{h.adSoyad}</option>)}
                </select>
              </label>
              <button disabled={mesgul || !brans || !hekim || !!acilan} onClick={() => void basvuruAc()}>
                {mesgul ? 'İşleniyor…' : 'Başvuru aç ve provizyon al'}
              </button>

              {acilan && (
                <div className={`uyari-kutu ${acilan.provizyonDurumu === 'Basarisiz' ? 'sari' : 'yesil'}`}>
                  <div className="satir" style={{ justifyContent: 'space-between' }}>
                    <strong>Protokol {acilan.protokolNo}</strong>
                    <ProvizyonRozeti durum={acilan.provizyonDurumu} takipNo={acilan.provizyonTakipNo} />
                  </div>
                  {acilan.provizyonMesaji && <div className="kucuk-metin" style={{ marginTop: 6 }}>MEDULA: {acilan.provizyonMesaji}</div>}
                  <div className="satir" style={{ marginTop: 10 }}>
                    {acilan.provizyonDurumu === 'Basarisiz' && (
                      <button className="kucuk" disabled={mesgul} onClick={() => void provizyonTekrar()}>Provizyonu tekrar dene</button>
                    )}
                    <button className="kucuk ikincil" onClick={() => { window.location.hash = `/poliklinik/${acilan.id}` }}>Muayeneye git →</button>
                  </div>
                </div>
              )}
            </div>
          </div>
        </div>
      )}
      {bildirim}
    </div>
  )
}
