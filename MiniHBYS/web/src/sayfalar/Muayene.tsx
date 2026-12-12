import { useEffect, useState } from 'react'
import type { BasvuruDetay, DenetimSonucu, Icd10, Istem, LoincTest, Muayene as MuayeneTipi, SutIslem, TaniTipi } from '../api'
import { ApiHatasi, api, guvenceMetni, oturumAl, paraBicimi, saat, tarihSaat } from '../api'
import { DurumRozeti, ProvizyonRozeti, SeviyeRozeti, useBildirim, useVeri } from '../ortak'

export default function Muayene({ id }: { id: number }) {
  const detay = useVeri(() => api<BasvuruDetay>(`/api/basvurular/${id}`), [id])
  const denetim = useVeri(() => api<DenetimSonucu>(`/api/basvurular/${id}/fatura-denetimi`), [id])
  const { veri: loinc } = useVeri(() => api<LoincTest[]>('/api/referans/loinc'))
  const { goster, eleman: bildirim } = useBildirim()

  const b = detay.veri
  const oturum = oturumAl()
  // Klinik kaydı yalnızca başvurunun kendi hekimi değiştirebilir (sunucu da aynı kuralı uygular).
  const kendiHastam = oturum?.rol === 'Hekim' && oturum.hekimId === b?.hekimId
  const kilitli = b?.durum === 'Faturalandi' || !kendiHastam
  const faturaYetkisi = oturum?.rol === 'Faturaci' || oturum?.rol === 'Yonetici'

  async function islem(fn: () => Promise<unknown>, basari?: string) {
    try {
      await fn()
      if (basari) goster(basari)
    } catch (e) {
      goster((e as Error).message, 'kirmizi')
    }
    await Promise.all([detay.yenile(), denetim.yenile()])
  }

  if (detay.hata) return <div className="sayfa"><div className="uyari-kutu kirmizi">{detay.hata}</div></div>
  if (!b) return <div className="sayfa"><div className="bos">Yükleniyor…</div></div>

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <div className="satir">
            <button className="link" onClick={() => { window.location.hash = '/poliklinik' }}>← Poliklinik</button>
          </div>
          <h1 style={{ marginTop: 6 }}>{b.hasta.ad} {b.hasta.soyad} <span className="soluk mono" style={{ fontWeight: 400 }}>{b.hasta.tckn}</span></h1>
          <p>
            {b.hasta.cinsiyet === 'Kadin' ? 'Kadın' : 'Erkek'} · {yas(b.hasta.dogumTarihi)} yaş · {guvenceMetni[b.hasta.guvence]} ·
            {' '}{b.bransAdi} · {b.hekimAdi} · Protokol <span className="mono">{b.protokolNo}</span> · {tarihSaat(b.basvuruZamani)}
          </p>
        </div>
        <div className="satir">
          <ProvizyonRozeti durum={b.provizyonDurumu} takipNo={b.provizyonTakipNo} />
          <DurumRozeti durum={b.durum} />
        </div>
      </div>

      {!kendiHastam && b.durum !== 'Faturalandi' && (
        <div className="uyari-kutu mavi">
          {oturum?.rol === 'Hekim' ? 'Bu başvuru başka bir hekime atanmış; ' : ''}Klinik kayıt salt okunur görüntüleniyor.
        </div>
      )}

      {b.provizyonDurumu === 'Basarisiz' && (
        <div className="uyari-kutu sari satir" style={{ justifyContent: 'space-between' }}>
          <span>Provizyon alınamadı: {b.provizyonMesaji}. Muayeneye devam edebilirsiniz; faturalamadan önce provizyon gerekir.</span>
          {oturum?.rol === 'Yonetici' && <button className="kucuk" onClick={() => void islem(() => api(`/api/basvurular/${id}/provizyon`, { method: 'POST' }))}>Tekrar dene</button>}
        </div>
      )}

      <div className="muayene-duzen">
        <div className="yigin">
          <MuayeneFormu basvuruId={id} muayene={b.muayene} kilitli={kilitli} kaydet={(m) => islem(() => api(`/api/basvurular/${id}/muayene`, { method: 'PUT', body: m }), 'Muayene kaydedildi.')} />
          <Tanilar b={b} kilitli={kilitli} islem={islem} />
          <Istemler b={b} kilitli={kilitli} islem={islem} loinc={loinc ?? []} />
        </div>
        <div className="yapiskan">
          <DenetimPaneli sonuc={denetim.veri} b={b} islem={islem} goster={goster} klinikYetki={kendiHastam} faturaYetkisi={faturaYetkisi} yenile={() => Promise.all([detay.yenile(), denetim.yenile()])} />
        </div>
      </div>
      {bildirim}
    </div>
  )
}

function yas(dogum: string) {
  const d = new Date(dogum), s = new Date()
  return s.getFullYear() - d.getFullYear() - (s < new Date(s.getFullYear(), d.getMonth(), d.getDate()) ? 1 : 0)
}

function MuayeneFormu({ basvuruId, muayene, kilitli, kaydet }: { basvuruId: number; muayene?: MuayeneTipi; kilitli: boolean; kaydet: (m: MuayeneTipi) => Promise<void> }) {
  const [m, setM] = useState<MuayeneTipi>(muayene ?? {})
  const [degisti, setDegisti] = useState(false)
  useEffect(() => { setM(muayene ?? {}); setDegisti(false) }, [basvuruId, muayene])
  const alan = (k: keyof MuayeneTipi, etiket: string, satir = 2) => (
    <label>{etiket}
      <textarea rows={satir} disabled={kilitli} value={m[k] ?? ''} onChange={(e) => { setM({ ...m, [k]: e.target.value }); setDegisti(true) }} />
    </label>
  )
  return (
    <div className="kart">
      <div className="kart-baslik">
        <h2>Muayene</h2>
        <button disabled={kilitli || !degisti} onClick={() => void kaydet(m).then(() => setDegisti(false))}>Kaydet</button>
      </div>
      <div className="izgara-2">
        {alan('sikayet', 'Şikâyet')}
        {alan('hikaye', 'Hikâye')}
        {alan('bulgu', 'Fizik muayene bulguları', 3)}
        {alan('plan', 'Plan / tedavi', 3)}
      </div>
    </div>
  )
}

type IslemFn = (fn: () => Promise<unknown>, basari?: string) => Promise<void>

function Tanilar({ b, kilitli, islem }: { b: BasvuruDetay; kilitli: boolean; islem: IslemFn }) {
  const [q, setQ] = useState('')
  const [tip, setTip] = useState<TaniTipi>('Kesin')
  const { veri: oneriler } = useVeri(() => (q.length >= 1 ? api<Icd10[]>(`/api/referans/icd10?q=${encodeURIComponent(q)}`) : Promise.resolve([])), [q])

  const ekle = (kod: string) => {
    setQ('')
    void islem(() => api(`/api/basvurular/${b.id}/tanilar`, { method: 'POST', body: { icd10Kodu: kod, tip } }))
  }

  return (
    <div className="kart">
      <h2>Tanılar (ICD-10)</h2>
      {b.tanilar.length === 0 && <p className="soluk">Henüz tanı girilmedi.</p>}
      <table>
        <tbody>
          {b.tanilar.map((t) => (
            <tr key={t.id}>
              <td className="mono" style={{ width: 70 }}>{t.icd10Kodu}</td>
              <td>{t.ad}</td>
              <td style={{ width: 70 }}><span className={`rozet ${t.tip === 'Kesin' ? 'mavi' : 'gri'}`}>{t.tip === 'Kesin' ? 'Kesin' : 'Ön tanı'}</span></td>
              <td style={{ width: 40 }}>
                {!kilitli && <button className="kucuk ikincil" title="Sil" onClick={() => void islem(() => api(`/api/basvurular/${b.id}/tanilar/${t.id}`, { method: 'DELETE' }))}>✕</button>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      {!kilitli && (
        <div style={{ marginTop: 10 }}>
          <div className="satir">
            <input style={{ flex: 1 }} placeholder="ICD-10 kodu veya tanı adı ara (ör. E11, baş ağrısı)" value={q} onChange={(e) => setQ(e.target.value)} />
            <select value={tip} onChange={(e) => setTip(e.target.value as TaniTipi)}>
              <option value="Kesin">Kesin tanı</option><option value="On">Ön tanı</option>
            </select>
          </div>
          {q && oneriler && oneriler.length > 0 && (
            <table style={{ marginTop: 6 }}>
              <tbody>
                {oneriler.map((o) => (
                  <tr key={o.kod} className="tiklanir" onClick={() => ekle(o.kod)}>
                    <td className="mono" style={{ width: 70 }}>{o.kod}</td><td>{o.ad}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      )}
    </div>
  )
}

function Istemler({ b, kilitli, islem, loinc }: { b: BasvuruDetay; kilitli: boolean; islem: IslemFn; loinc: LoincTest[] }) {
  const [q, setQ] = useState('')
  const [secili, setSecili] = useState<SutIslem>()
  const [endikasyon, setEndikasyon] = useState('')
  const [adet, setAdet] = useState(1)
  const { veri: oneriler } = useVeri(() => (q.length >= 1 && !secili ? api<SutIslem[]>(`/api/referans/sut?q=${encodeURIComponent(q)}`) : Promise.resolve([])), [q, secili])

  const ekle = async () => {
    if (!secili) return
    await islem(() => api(`/api/basvurular/${b.id}/istemler`, { method: 'POST', body: { sutKodu: secili.kod, adet, endikasyon } }))
    setSecili(undefined); setQ(''); setEndikasyon(''); setAdet(1)
  }

  return (
    <div className="kart">
      <h2>Hizmet ve tetkik istemleri (SUT)</h2>
      <table>
        <thead><tr><th>SUT</th><th>İşlem</th><th className="sayi">Adet</th><th className="sayi">Tutar</th><th>Endikasyon / sonuç</th><th></th></tr></thead>
        <tbody>
          {b.istemler.map((i) => (
            <tr key={i.id}>
              <td className="mono">{i.sutKodu}</td>
              <td>{i.ad}<div className="soluk kucuk-metin">{i.kategori} · {saat(i.istemZamani)}</div></td>
              <td className="sayi">{i.adet}</td>
              <td className="sayi">{paraBicimi(i.fiyat * i.adet)}</td>
              <td style={{ minWidth: 220 }}>
                {i.endikasyon ? <div className="kucuk-metin">{i.endikasyon}</div>
                  : i.endikasyonZorunlu ? <span className="rozet kirmizi">Endikasyon gerekli</span> : null}
                <Sonuc istem={i} loinc={loinc} kilitli={kilitli} islem={islem} />
              </td>
              <td>
                {!kilitli && i.kategori !== 'Muayene' && i.sonuclar.length === 0 && (
                  <button className="kucuk ikincil" title="İptal" onClick={() => void islem(() => api(`/api/basvurular/${b.id}/istemler/${i.id}`, { method: 'DELETE' }))}>✕</button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      {!kilitli && (
        <div style={{ marginTop: 12 }} className="yigin">
          {!secili ? (
            <>
              <input placeholder="SUT kodu veya işlem adı ara (ör. hemogram, mamografi, 9006)" value={q} onChange={(e) => setQ(e.target.value)} />
              {q && oneriler && oneriler.length > 0 && (
                <table>
                  <tbody>
                    {oneriler.map((o) => (
                      <tr key={o.kod} className="tiklanir" onClick={() => setSecili(o)}>
                        <td className="mono" style={{ width: 70 }}>{o.kod}</td>
                        <td>{o.ad} {o.endikasyonZorunlu && <span className="rozet sari">endikasyon</span>} {o.minBasamak > 1 && <span className="rozet gri">{o.minBasamak}. basamak</span>}</td>
                        <td className="sayi">{paraBicimi(o.fiyat)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </>
          ) : (
            <div className="uyari-kutu mavi yigin" style={{ gap: 8 }}>
              <strong>{secili.kod} · {secili.ad} · {paraBicimi(secili.fiyat)}</strong>
              <div className="satir">
                <label style={{ flex: 1 }}>Endikasyon {secili.endikasyonZorunlu ? '(zorunlu)' : '(isteğe bağlı)'}
                  <input autoFocus value={endikasyon} onChange={(e) => setEndikasyon(e.target.value)} placeholder="Neden istendiği, klinik ön tanı…" />
                </label>
                <label style={{ width: 80 }}>Adet<input type="number" min={1} max={10} value={adet} onChange={(e) => setAdet(Number(e.target.value))} /></label>
              </div>
              <div className="satir">
                <button onClick={() => void ekle()}>İstem ekle</button>
                <button className="ikincil" onClick={() => setSecili(undefined)}>Vazgeç</button>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  )
}

function Sonuc({ istem, loinc, kilitli, islem }: { istem: Istem; loinc: LoincTest[]; kilitli: boolean; islem: IslemFn }) {
  const [acik, setAcik] = useState(false)
  const [degerler, setDegerler] = useState<Record<string, string>>({})
  const [rapor, setRapor] = useState('')

  if (istem.kategori === 'Laboratuvar' && istem.sonuclar.length > 0) {
    return (
      <div style={{ marginTop: 4 }}>
        {istem.sonuclar.map((s) => (
          <div key={s.id} className="kucuk-metin">
            {s.testAdi}: <strong style={{ color: s.panik ? 'var(--kirmizi)' : s.referansDisi ? 'var(--sari)' : undefined }}>{s.deger} {s.birim}</strong>
            {s.panik && <span className="rozet kirmizi" style={{ marginLeft: 4 }}>PANİK</span>}
            {!s.panik && s.referansDisi && <span className="rozet sari" style={{ marginLeft: 4 }}>ref. dışı</span>}
          </div>
        ))}
      </div>
    )
  }
  if (istem.kategori === 'Goruntuleme' && istem.sonucRaporu) return <div className="kucuk-metin soluk" style={{ marginTop: 4 }}>Rapor: {istem.sonucRaporu}</div>
  if (kilitli || (istem.kategori !== 'Laboratuvar' && istem.kategori !== 'Goruntuleme')) return null
  if (!acik) return <div><button className="link kucuk-metin" onClick={() => setAcik(true)}>+ Sonuç gir</button></div>

  if (istem.kategori === 'Goruntuleme') {
    return (
      <div className="yigin" style={{ gap: 6, marginTop: 6 }}>
        <textarea rows={2} value={rapor} onChange={(e) => setRapor(e.target.value)} placeholder="Radyoloji raporu" />
        <button className="kucuk" disabled={!rapor.trim()} onClick={() => void islem(() => api(`/api/istemler/${istem.id}/rapor`, { method: 'POST', body: { rapor } }), 'Rapor kaydedildi.')}>Raporu kaydet</button>
      </div>
    )
  }

  const kaydet = () => islem(async () => {
    const girisler = istem.beklenenLoincKodlari.filter((k) => degerler[k]).map((k) => ({ loincKodu: k, deger: Number(degerler[k].replace(',', '.')) }))
    const r = await api<{ panikDegerler: string[] }>(`/api/istemler/${istem.id}/sonuclar`, { method: 'POST', body: girisler })
    if (r.panikDegerler.length > 0) throw new ApiHatasi(200, `PANİK DEĞER: ${r.panikDegerler.map((k) => loinc.find((l) => l.kod === k)?.ad ?? k).join(', ')} — hekime hemen bildirilmeli!`, r)
  }, 'Sonuçlar kaydedildi, e-Nabız 105 paketi kuyruğa alındı.')

  return (
    <div className="yigin" style={{ gap: 6, marginTop: 6 }}>
      {istem.beklenenLoincKodlari.map((k) => {
        const t = loinc.find((l) => l.kod === k)
        return (
          <div key={k} className="satir kucuk-metin">
            <span style={{ width: 110 }}>{t?.ad ?? k}</span>
            <input style={{ width: 80 }} value={degerler[k] ?? ''} onChange={(e) => setDegerler({ ...degerler, [k]: e.target.value })} />
            <span className="soluk">{t?.birim} ({t?.refAlt}–{t?.refUst})</span>
          </div>
        )
      })}
      <button className="kucuk" style={{ alignSelf: 'flex-start' }} onClick={() => void kaydet()}>Sonuçları kaydet</button>
    </div>
  )
}

function DenetimPaneli({ sonuc, b, islem, goster, yenile, klinikYetki, faturaYetkisi }: {
  sonuc?: DenetimSonucu; b: BasvuruDetay; islem: IslemFn; klinikYetki: boolean; faturaYetkisi: boolean
  goster: (m: string, t?: 'yesil' | 'kirmizi' | 'sari' | 'mavi') => void; yenile: () => Promise<unknown>
}) {
  if (!sonuc) return <div className="kart"><div className="bos">Denetleniyor…</div></div>
  const renk = sonuc.riskSkoru >= 60 ? 'var(--kirmizi)' : sonuc.riskSkoru > 0 ? '#d4a017' : 'var(--yesil)'

  const faturala = async () => {
    try {
      await api(`/api/basvurular/${b.id}/faturala`, { method: 'POST' })
      goster('Fatura oluşturuldu, e-Nabız 106 (çıkış) paketi kuyruğa alındı.')
    } catch (e) {
      goster(e instanceof ApiHatasi && e.durum === 422 ? 'Fatura engellendi: önce kırmızı bulguları düzeltin.' : (e as Error).message, 'kirmizi')
    }
    await yenile()
  }

  return (
    <div className="kart">
      <div className="kart-baslik">
        <h2>Fatura ön denetimi</h2>
        {sonuc.faturalanabilirMi ? <span className="rozet yesil">Faturalanabilir</span> : <span className="rozet kirmizi">Engelli</span>}
      </div>
      <div className="istatistikler" style={{ marginBottom: 10 }}>
        <div className="istatistik"><span className="deger" style={{ color: renk }}>{sonuc.riskSkoru}</span><span className="etiket">Kesinti risk skoru</span></div>
        <div className="istatistik"><span className="deger" style={{ fontSize: 18 }}>{paraBicimi(sonuc.riskliTutar)}</span><span className="etiket">/ {paraBicimi(sonuc.toplamTutar)} riskte</span></div>
      </div>
      <div className="risk-cubugu" style={{ marginBottom: 12 }}><div style={{ width: `${sonuc.riskSkoru}%`, background: renk }} /></div>

      <div className="yigin" style={{ gap: 8 }}>
        {sonuc.bulgular.length === 0 && <div className="uyari-kutu yesil">Kesinti riski bulunamadı. Dosya SGK'ya gönderilmeye hazır.</div>}
        {sonuc.bulgular.map((x, i) => (
          <div key={i} className={`bulgu ${x.seviye}`}>
            <div className="baslik"><span className="mono">{x.kuralKodu}</span> {x.kuralAdi} <SeviyeRozeti seviye={x.seviye} /></div>
            <div className="kucuk-metin">{x.mesaj}</div>
            <div className="oneri">→ {x.oneri}</div>
          </div>
        ))}
      </div>

      <div className="yigin" style={{ marginTop: 14, gap: 8 }}>
        {b.durum === 'Acik' && klinikYetki && (
          <button disabled={b.tanilar.length === 0} title={b.tanilar.length === 0 ? 'Önce tanı girin' : undefined}
            onClick={() => void islem(() => api(`/api/basvurular/${b.id}/muayene-tamamla`, { method: 'POST' }), 'Muayene tamamlandı, e-Nabız 103 paketi kuyruğa alındı.')}>
            Muayeneyi tamamla
          </button>
        )}
        {b.durum === 'MuayeneTamamlandi' && !faturaYetkisi && (
          <div className="uyari-kutu mavi">Muayene tamamlandı; faturalama fatura birimi tarafından yapılır.</div>
        )}
        {b.durum === 'MuayeneTamamlandi' && faturaYetkisi && (
          <button className={sonuc.faturalanabilirMi ? '' : 'tehlike'} onClick={() => void faturala()}>
            {sonuc.faturalanabilirMi ? 'Faturala' : 'Faturalamayı dene'}
          </button>
        )}
        {b.durum === 'Faturalandi' && <div className="uyari-kutu yesil">Faturalandı · {b.faturaZamani && tarihSaat(b.faturaZamani)}</div>}
      </div>
    </div>
  )
}
