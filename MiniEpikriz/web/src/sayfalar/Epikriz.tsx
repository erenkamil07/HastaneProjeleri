import { useEffect, useMemo, useRef, useState } from 'react'
import type { Bolum, Bulgu, Epikriz, Uretici, YatisDosyasi } from '../api'
import { api, durumMetni, esnek, kisaZaman, rolVar, sayi, tarih, tarihSaat, ureticiMetni, utc } from '../api'
import { git } from '../App'
import { SeviyeRozeti, useBildirim, useVeri } from '../ortak'

type Sekme = 'not' | 'lab' | 'vital' | 'order' | 'islem' | 'tani'
const sekmeler: { k: Sekme; ad: string }[] = [
  { k: 'not', ad: 'Notlar' }, { k: 'lab', ad: 'Laboratuvar' }, { k: 'vital', ad: 'Vital' },
  { k: 'order', ad: 'Order' }, { k: 'islem', ad: 'İşlem' }, { k: 'tani', ad: 'Tanı' },
]
const seviyeSira = { Hata: 0, Uyari: 1, Bilgi: 2 } as const
const tur = (anahtar: string) => anahtar.split(':')[0] as Sekme | 'yatis'

export default function EpikrizSayfa({ yatisId }: { yatisId: number }) {
  const bildirim = useBildirim()
  const yazabilir = rolVar('Hekim', 'Asistan')
  const hekim = rolVar('Hekim')
  const [surum, setSurum] = useState<number>()
  const { veri: dosya, hata: dosyaHata } = useVeri(() => api<YatisDosyasi>(`/api/yatislar/${yatisId}`), [yatisId])
  const { veri: ep, yenile, setVeri: setEp } = useVeri(
    () => api<Epikriz | undefined>(`/api/yatislar/${yatisId}/epikriz${surum ? `?surum=${surum}` : ''}`), [yatisId, surum])
  const claude = useVeri(() => api<{ claude: boolean; model: string }>('/api/uretici')).veri
  const [karsilastir, setKarsilastir] = useState(false)
  const onceki = useVeri(async () => (karsilastir && ep && ep.surum.no > 1
    ? api<Epikriz>(`/api/yatislar/${yatisId}/epikriz?surum=${ep.surum.no - 1}`) : undefined), [karsilastir, ep?.surum.no]).veri

  const [secili, setSecili] = useState<{ bolum: string; i: number }>()
  const [vurguAnahtar, setVurguAnahtar] = useState<string>()
  const [sekme, setSekme] = useState<Sekme>('not')
  const [duzen, setDuzen] = useState<Bolum[]>()
  const [bekliyor, setBekliyor] = useState(false)
  const [geriAl, setGeriAl] = useState<string>()

  const aktifSurumde = ep && ep.surum.no === ep.aktifSurum
  const bolumler = duzen ?? ep?.icerik.bolumler ?? []
  const seciliCumle = secili && bolumler.find((b) => b.kod === secili.bolum)?.cumleler[secili.i]
  const vurgular = new Set([...(seciliCumle?.kaynaklar ?? []), ...(vurguAnahtar ? [vurguAnahtar] : [])])

  // Seçilen cümlenin ilk kaynağının sekmesine geç
  useEffect(() => {
    const ilk = [...vurgular][0]
    if (ilk && tur(ilk) !== 'yatis') setSekme(tur(ilk) as Sekme)
  }, [secili?.bolum, secili?.i, vurguAnahtar])

  const cumleBulgu = useMemo(() => {
    const m = new Map<string, Bulgu>()
    if (duzen) return m
    for (const b of ep?.bulgular ?? []) {
      if (b.bolum == null || b.cumle == null) continue
      const k = `${b.bolum}:${b.cumle}`
      const v = m.get(k)
      if (!v || seviyeSira[b.seviye] < seviyeSira[v.seviye]) m.set(k, b)
    }
    return m
  }, [ep, duzen])

  async function islem<T>(fn: () => Promise<T>, basari: string) {
    setBekliyor(true)
    try {
      const sonuc = await fn()
      bildirim.goster(basari)
      return sonuc
    } catch (e) { bildirim.hata(e) } finally { setBekliyor(false) }
  }

  const uret = async (u: Uretici) => {
    if (ep && !confirm(`Mevcut taslağın yerine ${u === 'Claude' ? 'Claude' : 'kural üretici'} ile yeni sürüm üretilsin mi? Eski sürümler saklanır.`)) return
    const g = await islem(() => api<Epikriz>(`/api/yatislar/${yatisId}/epikriz/uret`, { method: 'POST', body: { uretici: u } }),
      `${u === 'Claude' ? 'Claude' : 'Kural üretici'} ile taslak oluşturuldu.`)
    if (g) { setSurum(undefined); setEp(g); setSecili(undefined) }
  }
  const kaydet = async () => {
    if (!ep || !duzen) return
    const g = await islem(() => api<Epikriz>(`/api/epikriz/${ep.id}`, { method: 'PUT', body: { surumNo: ep.aktifSurum, bolumler: duzen } }),
      'Yeni sürüm kaydedildi.')
    if (g) { setEp(g); setDuzen(undefined); setSecili(undefined) }
  }
  const onayla = async () => {
    if (!ep) return
    const g = await islem(() => api<Epikriz>(`/api/epikriz/${ep.id}/onayla`, { method: 'POST', body: { surumNo: ep.aktifSurum } }),
      'Epikriz onaylandı ve kilitlendi.')
    if (g) setEp(g); else void yenile()
  }
  const geriAlGonder = async () => {
    if (!ep || !geriAl) return
    const g = await islem(() => api<Epikriz>(`/api/epikriz/${ep.id}/onay-geri-al`, { method: 'POST', body: { gerekce: geriAl } }),
      'Onay geri alındı; yeni taslak sürüm açıldı.')
    if (g) { setEp(g); setGeriAl(undefined) }
  }

  const duzenle = (f: (b: Bolum[]) => Bolum[]) => setDuzen((d) => f(structuredClone(d ?? [])))
  const olguTikla = (anahtar: string) => {
    if (duzen && secili) {
      duzenle((d) => {
        const c = d.find((b) => b.kod === secili.bolum)!.cumleler[secili.i]
        c.kaynaklar = c.kaynaklar.includes(anahtar) ? c.kaynaklar.filter((k) => k !== anahtar) : [...c.kaynaklar, anahtar]
        return d
      })
    } else setVurguAnahtar(vurguAnahtar === anahtar ? undefined : anahtar)
  }

  if (dosyaHata) return <div className="sayfa"><div className="uyari-kutu kirmizi">{dosyaHata}</div></div>
  if (!dosya) return <div className="sayfa"><div className="bos">Yükleniyor…</div></div>

  const oncekiMetinler = new Set(onceki?.icerik.bolumler.flatMap((b) => b.cumleler.map((c) => c.metin)))
  const bulgular = [...(ep?.bulgular ?? [])].sort((a, b) => seviyeSira[a.seviye] - seviyeSira[b.seviye])

  return (
    <div className="sayfa">
      {bildirim.eleman}
      <div className="sayfa-baslik">
        <div>
          <button className="link yazdirma" onClick={() => git('/yatislar')}>‹ Yatışlar</button>
          <h1>{dosya.hasta} <span className="soluk mono" style={{ fontSize: 14 }}>#{dosya.protokolNo}</span></h1>
        </div>
        <div className="satir yazdirma">
          {ep && <span className={`rozet ${ep.durum === 'Onaylandi' ? 'yesil' : 'sari'}`}>{durumMetni[ep.durum]}</span>}
          {ep && (
            <select aria-label="Sürüm" value={surum ?? ep.aktifSurum} onChange={(e) => { setSurum(Number(e.target.value) === ep.aktifSurum ? undefined : Number(e.target.value)); setDuzen(undefined) }}>
              {ep.surumler.map((s) => <option key={s.no} value={s.no}>Sürüm {s.no} · {ureticiMetni[s.uretici]} · {kisaZaman(utc(s.zaman))}</option>)}
            </select>
          )}
          {ep && ep.surum.no > 1 && !duzen && (
            <label className="satir" style={{ flexDirection: 'row', fontWeight: 400 }}>
              <input type="checkbox" checked={karsilastir} onChange={(e) => setKarsilastir(e.target.checked)} /> Önceki sürümle karşılaştır
            </label>
          )}
          {ep && <button className="ikincil" onClick={() => print()}>Yazdır</button>}
        </div>
      </div>

      <div className="kart hasta-serit">
        <div className="alan">Yaş / cinsiyet<b>{dosya.yas} · {dosya.cinsiyet === 'Kadin' ? 'Kadın' : 'Erkek'}</b></div>
        <div className="alan">Servis<b>{dosya.servis}</b></div>
        <div className="alan">Sorumlu hekim<b>{dosya.sorumluHekim}</b></div>
        <div className="alan">Yatış<b>{tarihSaat(dosya.yatisZamani)}</b></div>
        <div className="alan">Taburcu<b>{dosya.taburcuZamani ? tarihSaat(dosya.taburcuZamani) : 'Halen yatıyor'}</b></div>
        <div className="alan">Kesin tanı<b>{dosya.tanilar.filter((t) => t.tur === 'Kesin').map((t) => `${t.icdKod} ${t.ad}`).join(', ') || '—'}</b></div>
      </div>

      <div className="epikriz-duzen">
        <div className="yigin">
          {/* Eylemler */}
          <div className="kart satir yazdirma" style={{ justifyContent: 'space-between' }}>
            <div className="satir">
              {yazabilir && (!ep || (ep.durum === 'Taslak' && aktifSurumde && !duzen)) && (
                <>
                  <button className={ep ? 'ikincil' : ''} disabled={bekliyor} onClick={() => void uret('Kural')}>{ep ? 'Kural ile yeniden üret' : 'Kural ile taslak üret'}</button>
                  <button className="ikincil" disabled={bekliyor || !claude?.claude} onClick={() => void uret('Claude')}
                    title={claude?.claude ? `${claude.model} ile üretir; çıktı aynı doğrulamadan geçer` : 'ANTHROPIC_API_KEY tanımlı değil'}>
                    Claude ile üret
                  </button>
                </>
              )}
              {yazabilir && ep?.durum === 'Taslak' && aktifSurumde && !duzen && (
                <button className="ikincil" onClick={() => { setDuzen(structuredClone(ep.icerik.bolumler)); setKarsilastir(false) }}>Düzenle</button>
              )}
              {duzen && <>
                <button disabled={bekliyor} onClick={() => void kaydet()}>Yeni sürüm olarak kaydet</button>
                <button className="ikincil" onClick={() => { setDuzen(undefined); setSecili(undefined) }}>Vazgeç</button>
                <span className="soluk kucuk-metin">Cümleyi seçip sağdaki kayıtlara tıklayarak kaynak ekleyin/çıkarın.</span>
              </>}
            </div>
            <div className="satir">
              {hekim && ep?.durum === 'Taslak' && aktifSurumde && !duzen && (
                <button disabled={bekliyor || !ep.onaylanabilirMi} onClick={() => void onayla()}
                  title={ep.onaylanabilirMi ? 'Onaylanan sürüm kilitlenir' : 'Hatalar giderilmeden onaylanamaz'}>Onayla ve kilitle</button>
              )}
              {!hekim && ep?.durum === 'Taslak' && <span className="soluk kucuk-metin">Onay uzman hekim yetkisindedir.</span>}
              {hekim && ep?.durum === 'Onaylandi' && aktifSurumde && geriAl === undefined && (
                <button className="ikincil" onClick={() => setGeriAl('')}>Onayı geri al</button>
              )}
            </div>
            {geriAl !== undefined && (
              <div className="satir" style={{ width: '100%' }}>
                <input style={{ flex: 1 }} autoFocus placeholder="Gerekçe (en az 10 karakter)" value={geriAl} onChange={(e) => setGeriAl(e.target.value)} />
                <button className="tehlike" disabled={bekliyor || geriAl.trim().length < 10} onClick={() => void geriAlGonder()}>Geri al</button>
                <button className="ikincil" onClick={() => setGeriAl(undefined)}>Vazgeç</button>
              </div>
            )}
          </div>

          {/* Doğrulama bulguları */}
          {ep && !duzen && (
            <div className="kart bulgu-kart">
              <div className="kart-baslik">
                <h2>Doğrulama</h2>
                <span className="satir kucuk-metin soluk">
                  {(['Hata', 'Uyari', 'Bilgi'] as const).map((s) => <span key={s}><SeviyeRozeti s={s} /> {bulgular.filter((b) => b.seviye === s).length}</span>)}
                </span>
              </div>
              {bulgular.length === 0 ? <div className="uyari-kutu yesil">Tüm cümleler dosyadaki kayıtlara dayanıyor; eksik bölüm ya da uyumsuzluk yok.</div> : (
                <div className="bulgu-listesi">
                  {bulgular.map((b, n) => (
                    <div key={n} className="bulgu" onClick={() => {
                      if (b.bolum != null && b.cumle != null) setSecili({ bolum: b.bolum, i: b.cumle })
                      setVurguAnahtar(b.kaynak)
                      document.getElementById(`bolum-${b.bolum}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' })
                    }}>
                      <SeviyeRozeti s={b.seviye} />
                      <span>{b.mesaj}{b.oneri && b.kod === 'ICD_ONERI' && <> <span className="mono">({b.oneri})</span></>}</span>
                      <span className="mono soluk">{b.kod}</span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          )}

          {/* Belge */}
          {!ep && !duzen ? (
            <div className="kart bos">
              Bu yatış için henüz epikriz taslağı yok.
              {!yazabilir && <div className="kucuk-metin">Taslak servis hekimleri tarafından üretilir.</div>}
            </div>
          ) : (
            <article className="belge">
              <div className="yalniz-baski">
                <h2>EPİKRİZ</h2>
                <p className="kucuk-metin">{dosya.hasta} · Protokol {dosya.protokolNo} · {dosya.yas} yaş · {dosya.servis} · Yatış {tarih(dosya.yatisZamani)}
                  {dosya.taburcuZamani && ` · Taburcu ${tarih(dosya.taburcuZamani)}`} · Sorumlu hekim {dosya.sorumluHekim}</p>
              </div>
              <div className="yazan-lejant yazdirma" style={{ marginBottom: 6 }}>
                <span><i style={{ background: '#c5ccd0' }} />Kural üretici</span>
                <span><i style={{ background: 'var(--seri-1)' }} />Claude</span>
                <span><i style={{ background: 'var(--seri-2)' }} />Hekim</span>
                {karsilastir && onceki && <span><i style={{ background: 'var(--yesil)' }} />Sürüm {onceki.surum.no} sonrası eklenen</span>}
              </div>
              {bolumler.map((b) => {
                const silinen = karsilastir && onceki && !duzen
                  ? (onceki.icerik.bolumler.find((x) => x.kod === b.kod)?.cumleler ?? []).filter((c) => !b.cumleler.some((y) => y.metin === c.metin)) : []
                return (
                  <section key={b.kod} id={`bolum-${b.kod}`} className="belge-bolum">
                    <h3>{b.baslik}{!duzen && cumleBulguBolum(ep?.bulgular, b.kod)}</h3>
                    {duzen ? (
                      <>
                        {b.cumleler.map((c, i) => (
                          <div key={i} className={`duzen-cumle ${secili?.bolum === b.kod && secili.i === i ? 'secili' : ''}`}>
                            <textarea value={c.metin} onFocus={() => setSecili({ bolum: b.kod, i })}
                              onChange={(e) => duzenle((d) => { d.find((x) => x.kod === b.kod)!.cumleler[i].metin = e.target.value; return d })} />
                            <button className="ikincil kucuk" aria-label="Cümleyi sil" onClick={() => { setSecili(undefined); duzenle((d) => { d.find((x) => x.kod === b.kod)!.cumleler.splice(i, 1); return d }) }}>×</button>
                            <div className="kaynak-cipleri">
                              {c.kaynaklar.length === 0 && <span className="cip" style={{ color: 'var(--sari)' }}>kaynak yok</span>}
                              {c.kaynaklar.map((k) => <span key={k} className="cip" title={ep?.olgular[k]?.etiket}>{k}</span>)}
                            </div>
                          </div>
                        ))}
                        <button className="ikincil kucuk" onClick={() => {
                          duzenle((d) => { d.find((x) => x.kod === b.kod)!.cumleler.push({ metin: '', kaynaklar: [], yazan: 'Hekim' }); return d })
                          setSecili({ bolum: b.kod, i: b.cumleler.length })
                        }}>+ Cümle ekle</button>
                      </>
                    ) : (
                      <p style={{ margin: 0 }}>
                        {b.cumleler.length === 0 && <span className="soluk kucuk-metin">— Bu bölüm için bilgi yok —</span>}
                        {b.cumleler.map((c, i) => {
                          const bulgu = cumleBulgu.get(`${b.kod}:${i}`)
                          const sinif = ['cumle', c.yazan, secili?.bolum === b.kod && secili.i === i ? 'secili' : '',
                            bulgu?.seviye === 'Hata' ? 'hata' : bulgu?.seviye === 'Uyari' ? 'uyari' : '',
                            karsilastir && onceki && !oncekiMetinler.has(c.metin) ? 'yeni' : ''].join(' ')
                          return (
                            <span key={i}>
                              <span className={sinif} tabIndex={0} title={[ureticiMetni[c.yazan], bulgu?.mesaj].filter(Boolean).join(' · ')}
                                onClick={() => { setVurguAnahtar(undefined); setSecili(secili?.bolum === b.kod && secili.i === i ? undefined : { bolum: b.kod, i }) }}
                                onKeyDown={(e) => { if (e.key === 'Enter') setSecili({ bolum: b.kod, i }) }}>
                                {c.metin}
                              </span>{' '}
                            </span>
                          )
                        })}
                        {silinen.map((c, i) => <span key={`s${i}`} className="silinen">{c.metin}</span>)}
                      </p>
                    )}
                  </section>
                )
              })}
              {ep && !duzen && (
                <div className="imza">
                  Sürüm {ep.surum.no} · {ureticiMetni[ep.surum.uretici]} ({ep.surum.olusturan}, {tarihSaat(utc(ep.surum.zaman))})
                  {ep.surum.uretici !== 'Kural' && <> · kural taslağından sapma %{sayi(ep.surum.degisimOrani * 100, 1)}</>}
                  {ep.durum === 'Onaylandi' && ep.onayZamani && <> · <b>Onaylayan: {ep.onaylayan}, {tarihSaat(utc(ep.onayZamani))}</b></>}
                  {ep.surum.not && <div>{ep.surum.not}</div>}
                  <div className="mono">SHA-256 {ep.surum.ozet.slice(0, 16)}…</div>
                </div>
              )}
            </article>
          )}
        </div>

        {/* Kaynak dosyası */}
        <DosyaPaneli dosya={dosya} odak={`${secili?.bolum}:${secili?.i}:${vurguAnahtar}`} sekme={sekme} setSekme={setSekme} vurgular={vurgular} secilebilir={!!duzen && !!secili} tikla={olguTikla}
          baslik={seciliCumle ? (seciliCumle.kaynaklar.length ? `Seçili cümlenin ${seciliCumle.kaynaklar.length} kaynağı vurgulandı` : 'Seçili cümlenin kaynağı yok') : undefined} />
      </div>
    </div>
  )
}

function cumleBulguBolum(bulgular: Bulgu[] | undefined, kod: string) {
  const b = (bulgular ?? []).filter((x) => x.bolum === kod && x.cumle == null && x.seviye !== 'Bilgi')
  return b.length ? <span className={`rozet ${b.some((x) => x.seviye === 'Hata') ? 'kirmizi' : 'sari'}`} title={b.map((x) => x.mesaj).join('\n')}>{b.length} bulgu</span> : null
}

function DosyaPaneli({ dosya, odak, sekme, setSekme, vurgular, secilebilir, tikla, baslik }: {
  dosya: YatisDosyasi; odak: string; sekme: Sekme; setSekme: (s: Sekme) => void; vurgular: Set<string>; secilebilir: boolean; tikla: (a: string) => void; baslik?: string
}) {
  const kap = useRef<HTMLDivElement>(null)
  // Kaynak eklenip çıkarılırken liste kaymasın: yalnızca seçili cümle veya sekme değişince kaydır
  useEffect(() => { kap.current?.querySelector('.vurgu')?.scrollIntoView({ block: 'nearest', behavior: 'smooth' }) }, [sekme, odak])
  const satirlar: Record<Sekme, { anahtar: string; ust: string; metin: React.ReactNode }[]> = {
    not: dosya.notlar.map((n) => ({ anahtar: n.anahtar, ust: `${kisaZaman(n.zaman)} · ${n.tur} · ${n.yazar}`, metin: n.metin })),
    lab: dosya.labler.map((l) => ({
      anahtar: l.anahtar, ust: kisaZaman(l.zaman),
      metin: <><b>{l.test}</b> {esnek(l.deger)} {l.birim} {l.yon !== 'normal' && <span className={`rozet ${l.yon === 'yüksek' ? 'kirmizi' : 'mavi'}`}>{l.yon}</span>}
        <span className="soluk"> (ref {l.refAlt == null ? `<${esnek(l.refUst)}` : `${esnek(l.refAlt)}–${esnek(l.refUst)}`})</span></>,
    })),
    vital: dosya.vitaller.map((v) => ({ anahtar: v.anahtar, ust: kisaZaman(v.zaman), metin: `Ateş ${sayi(v.ates, 1)} °C · Nabız ${v.nabiz} · TA ${v.sistolik}/${v.diastolik} · SpO2 %${v.spO2}` })),
    order: dosya.orderlar.map((o) => ({
      anahtar: o.anahtar, ust: `${kisaZaman(o.baslangic)} – ${o.bitis ? kisaZaman(o.bitis) : 'devam'}`,
      metin: <><b>{o.ilac}</b> {o.doz} {o.yol} {o.siklik} {o.taburcudaDevam && <span className="rozet yesil">taburcuda devam</span>}</>,
    })),
    islem: dosya.islemler.map((i) => ({ anahtar: i.anahtar, ust: kisaZaman(i.zaman), metin: <><b>{i.ad}</b>: {i.sonuc}</> })),
    tani: dosya.tanilar.map((t) => ({ anahtar: t.anahtar, ust: t.tur, metin: <><span className="mono">{t.icdKod}</span> {t.ad}</> })),
  }
  return (
    <aside className="kart dosya-panel">
      <div style={{ padding: '12px 12px 0' }}>
        <h2>Yatış dosyası</h2>
        <div className="soluk kucuk-metin" style={{ minHeight: 18 }}>{baslik ?? 'Bir cümleye tıklayınca dayandığı kayıtlar burada vurgulanır.'}</div>
      </div>
      <div className="sekmeler" role="tablist">
        {sekmeler.map((s) => {
          const n = satirlar[s.k].filter((x) => vurgular.has(x.anahtar)).length
          return <button key={s.k} role="tab" aria-selected={sekme === s.k} className={sekme === s.k ? 'aktif' : ''} onClick={() => setSekme(s.k)}>
            {s.ad} <span className="soluk">{satirlar[s.k].length}</span>{n > 0 && <span className="rozet mavi" style={{ marginLeft: 4, padding: '0 6px' }}>{n}</span>}
          </button>
        })}
      </div>
      <div className="olgu-listesi" ref={kap}>
        {satirlar[sekme].map((x) => (
          <div key={x.anahtar} className={`olgu ${vurgular.has(x.anahtar) ? 'vurgu' : ''} ${secilebilir ? 'secilebilir' : ''}`} onClick={() => tikla(x.anahtar)}>
            <div><span className="anahtar">{x.anahtar}</span><span className="soluk">{x.ust}</span></div>
            <div>{x.metin}</div>
          </div>
        ))}
        {satirlar[sekme].length === 0 && <div className="bos">Kayıt yok.</div>}
      </div>
    </aside>
  )
}
