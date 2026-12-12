import { Fragment, useMemo, useState } from 'react'
import type { CizelgeDurumu, Ihlal, NobetTuru, TercihTuru, Unvan } from '../api'
import { api, ayAdi, durumMetni, durumRozet, oturumAl, sayi, tarihSaat, uzunTarih } from '../api'
import { AyGezgin, BirimSecici, Sapma, useBildirim, useVeri } from '../ortak'

interface Maliyet { toplam: number; acik: number; kidem: number; puan: number; ozelGun: number; istemiyor: number; istiyor: number; sikNobet: number }
interface Gun { tarih: string; gunPuani: number; ozel: boolean; tatil?: string; yarimGun: boolean }
interface AtamaG { id: number; tarih: string; slotNo: number; tur: NobetTuru; unvan: Unvan; personelId?: number; kilitli: boolean; puan: number }
interface Kisi {
  kisiId: number; ad: string; unvan: Unvan; kidem: number; nobet: number; icap: number; puan: number; hedef: number; ozelGun: number; ozelGunHedef: number
  istemedigiGunAtanan: number; istedigiGunVerilmeyen: number; sikNobet: number; bakiye: number; izinliGun: number; yukKatsayisi: number; muaf: boolean; aylikEnFazla: number
  izinliGunler: number[]; tercihler: { gun: number; tur: TercihTuru }[]
}
interface Gorunum {
  birim: { id: number; kod: string; ad: string; kidemliGerekli: boolean }; yil: number; ay: number; gizli: boolean
  cizelge?: { id: number; durum: CizelgeDurumu; olusturmaZamani: string; olusturan: string; yayinZamani?: string; yayinlayan?: string
    cozum?: { baslangic: Maliyet; son: Maliyet; iterasyon: number; kabulEdilen: number; sureMs: number; tohum: number } }
  gunler: Gun[]; atamalar: AtamaG[]; slotlar: { tur: NobetTuru; unvan: Unvan; toplam: number; puan: number }[]
  kisiler: Kisi[]; ihlaller: Ihlal[]; maliyet?: Maliyet
}
interface Aday { personelId: number; adSoyad: string; kidem: number; uygun: boolean; nedenler: string[]; puanSonra: number; hedef: number; tercih?: TercihTuru; mevcut: boolean }

const unvanMetni: Record<Unvan, string> = { Asistan: 'Asistanlar', Uzman: 'Uzmanlar' }
const gunHarf = ['Pz', 'Pt', 'Sa', 'Ça', 'Pe', 'Cu', 'Ct']

export default function CizelgeSayfa() {
  const oturum = oturumAl()!
  const simdi = new Date()
  // Sorumlu bir sonraki ayı hazırlar; diğerleri içinde bulunulan ayı görür
  const baslangic = new Date(simdi.getFullYear(), simdi.getMonth() + (oturum.rol === 'Sorumlu' ? 1 : 0), 1)
  const [yil, setYil] = useState(baslangic.getFullYear())
  const [ay, setAy] = useState(baslangic.getMonth() + 1)
  const [birim, setBirim] = useState<number | undefined>(oturum.birimId)
  const [secili, setSecili] = useState<AtamaG>()
  const [mesgul, setMesgul] = useState(false)
  const { goster, hata: hataGoster, eleman } = useBildirim()
  const { veri: g, hata, yenile } = useVeri(
    () => (birim ? api<Gorunum>(`/api/cizelge?birimId=${birim}&yil=${yil}&ay=${ay}`) : Promise.resolve(undefined)), [birim, yil, ay])
  const adaylar = useVeri(() => (secili ? api<Aday[]>(`/api/atamalar/${secili.id}/adaylar`) : Promise.resolve(undefined)), [secili?.id, g])

  const sorumlu = oturum.rol === 'Sorumlu'
  const durum = g?.cizelge?.durum
  const duzenlenebilir = sorumlu && durum === 'Taslak'
  const ayBitti = new Date(yil, ay, 1) <= simdi

  const harita = useMemo(() => {
    const m = new Map<string, AtamaG>()
    g?.atamalar.forEach((a) => { if (a.personelId) m.set(`${a.personelId}|${Number(a.tarih.slice(8, 10))}`, a) })
    return m
  }, [g])
  const ihlalli = useMemo(() => new Set((g?.ihlaller ?? []).filter((i) => i.sert && i.kisiId && i.gun).map((i) => `${i.kisiId}|${i.gun}`)), [g])
  const acikGun = useMemo(() => {
    const m = new Map<number, number>()
    g?.atamalar.filter((a) => !a.personelId).forEach((a) => { const d = Number(a.tarih.slice(8, 10)); m.set(d, (m.get(d) ?? 0) + 1) })
    return m
  }, [g])

  async function islem(fn: () => Promise<{ mesaj: string }>, sonra?: () => void) {
    setMesgul(true)
    try { goster((await fn()).mesaj); sonra?.(); await yenile() } catch (e) { hataGoster(e) } finally { setMesgul(false) }
  }
  const olustur = () => {
    if (g?.cizelge && !confirm('Kilitli olmayan tüm atamalar yeniden üretilecek. Devam edilsin mi?')) return
    void islem(() => api('/api/cizelgeler/olustur', { method: 'POST', body: { birimId: birim, yil, ay } }), () => setSecili(undefined))
  }
  const yayinla = () => { if (confirm(`${ayAdi(yil, ay)} çizelgesi yayınlansın mı? Yayından sonra değişiklik yalnızca nöbet değişimiyle yapılır.`)) void islem(() => api(`/api/cizelgeler/${g!.cizelge!.id}/yayinla`, { method: 'POST' }), () => setSecili(undefined)) }
  const kapat = () => { if (confirm('Ay kapatılsın mı? Hedef/gerçekleşen farkı devreden bakiyeye yazılır.')) void islem(() => api(`/api/cizelgeler/${g!.cizelge!.id}/kapat`, { method: 'POST' })) }
  const ata = (personelId: number | null, kilitli: boolean) =>
    void islem(() => api(`/api/atamalar/${secili!.id}`, { method: 'PUT', body: { personelId, kilitli } }), () => setSecili((s) => s && { ...s, personelId: personelId ?? undefined, kilitli }))

  const sert = (g?.ihlaller ?? []).filter((i) => i.sert)
  const uyari = (g?.ihlaller ?? []).filter((i) => !i.sert)
  const toplamGorev = (g?.slotlar ?? []).reduce((t, s) => t + s.toplam, 0)
  const unvanlar: Unvan[] = ['Asistan', 'Uzman']

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Nöbet Çizelgesi {g?.cizelge && <span className={`rozet ${durumRozet[g.cizelge.durum]}`}>{durumMetni[g.cizelge.durum]}</span>}</h1>
          <p>
            Kişi × gün çizelgesi. Sert kurallar (izin, 24 saat nöbet ertesi dinlenme, günde tek görev, aylık sınır{g?.birim.kidemliGerekli ? ', her ekipte kıdemli asistan' : ''}) asla bozulmaz;
            yük nöbet sayısıyla değil puanla (hafta içi 1, cuma 1,25, hafta sonu 1,5, bayram 2, icap yarısı) adil dağıtılır.
          </p>
        </div>
        <div className="satir">
          <BirimSecici deger={birim} degistir={(b) => { setBirim(b); setSecili(undefined) }} />
          <AyGezgin yil={yil} ay={ay} degistir={(y, a) => { setYil(y); setAy(a); setSecili(undefined) }} />
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      {g && (
        <>
          <div className="kart satir" style={{ justifyContent: 'space-between' }}>
            <div className="istatistikler" style={{ flex: 1 }}>
              <div className="istatistik"><span className="deger">{toplamGorev}</span><span className="etiket">görev ({g.slotlar.map((s) => `${s.toplam} ${s.unvan.toLowerCase()} ${s.tur === 'Nobet' ? 'nöbeti' : 'icabı'}`).join(', ')})</span></div>
              <div className="istatistik"><span className="deger">{g.kisiler.filter((k) => !k.muaf).length}</span><span className="etiket">nöbet tutan hekim · {g.kisiler.reduce((t, k) => t + k.izinliGun, 0)} izinli gün</span></div>
              {g.cizelge ? (
                <>
                  <div className="istatistik"><span className={`deger ${sert.length ? 'hata-metin' : ''}`} style={{ fontSize: 24 }}>{sert.length}</span><span className="etiket">sert kural ihlali</span></div>
                  <div className="istatistik"><span className="deger">{uyari.length}</span><span className="etiket">uyarı (tercih, sık nöbet, sapma)</span></div>
                  {g.cizelge.cozum && g.maliyet && (
                    <div className="istatistik" title={`${sayi(g.cizelge.cozum.iterasyon)} iterasyon, ${sayi(g.cizelge.cozum.kabulEdilen)} kabul edilen hamle, tohum ${g.cizelge.cozum.tohum}`}>
                      <span className="deger">{sayi(g.cizelge.cozum.baslangic.toplam)} → {sayi(g.maliyet.toplam)}</span>
                      <span className="etiket">ceza puanı: açgözlü başlangıç → şimdi ({g.cizelge.cozum.sureMs} ms)</span>
                    </div>
                  )}
                </>
              ) : (
                <div className="istatistik"><span className="deger">{g.kisiler.reduce((t, k) => t + k.tercihler.length, 0)}</span><span className="etiket">tercih edilen gün ({g.kisiler.filter((k) => k.tercihler.length).length} kişi)</span></div>
              )}
            </div>
            {sorumlu && (
              <div className="satir">
                {(!g.cizelge || durum === 'Taslak') && <button disabled={mesgul} onClick={olustur}>{mesgul ? 'Çözülüyor…' : g.cizelge ? 'Yeniden oluştur' : 'Çizelge oluştur'}</button>}
                {durum === 'Taslak' && <button className="ikincil" disabled={mesgul || sert.length > 0} title={sert.length ? 'Sert ihlaller giderilmeli' : ''} onClick={yayinla}>Yayınla</button>}
                {durum === 'Yayinda' && ayBitti && <button className="ikincil" disabled={mesgul} onClick={kapat}>Ayı kapat</button>}
              </div>
            )}
          </div>

          {g.gizli && <div className="uyari-kutu mavi">{ayAdi(yil, ay)} çizelgesi henüz yayınlanmadı. Tercihlerinizi “Nöbetlerim” sayfasından girebilirsiniz.</div>}
          {!g.cizelge && <div className="uyari-kutu mavi">Bu ay için çizelge yok. Aşağıda onaylı izinler (taralı), tercihler (✕ istemiyor, + istiyor) ve her hekimin adil payı (hedef puan) görünüyor{sorumlu ? '; “Çizelge oluştur” çözücüyü çalıştırır.' : '.'}</div>}

          <div className={secili ? 'duzen-yan' : ''}>
            <div className="kart" style={{ padding: 0 }}>
              <div className="cizelge-kap">
                <table className="cizelge">
                  <thead>
                    <tr>
                      <th className="ad">Hekim (kıdem)</th>
                      {g.gunler.map((d, i) => {
                        const t = new Date(d.tarih + 'T00:00:00')
                        return (
                          <th key={d.tarih} className={`gun ${d.tatil ? 'tatil' : d.ozel ? 'ozel' : ''}`} title={`${uzunTarih(d.tarih)} · gün puanı ${sayi(d.gunPuani, 2)}${d.tatil ? ` · ${d.tatil}` : ''}`}>
                            {i + 1}<small>{gunHarf[t.getDay()]}</small>
                          </th>
                        )
                      })}
                      <th className="ozet">Görev</th>
                      <th className="ozet" title="Gerçekleşen / adil pay (hedef). Hedef; aynı unvandaki toplam iş, yük katsayısı, izin günleri ve devreden bakiyeye göre hesaplanır.">Puan / hedef</th>
                      <th className="ozet" title="Hafta sonu ve resmî tatil sayısı / hedef">Özel gün</th>
                      <th className="ozet" title="Önceki kapanmış aylarda hedefin üstünde (+) ya da altında (−) tutulan puan">Devreden</th>
                    </tr>
                  </thead>
                  <tbody>
                    {unvanlar.map((u) => (
                      <Fragment key={u}>
                        <tr className="grup"><td colSpan={g.gunler.length + 5}>{unvanMetni[u]}</td></tr>
                        {g.kisiler.filter((k) => k.unvan === u).map((k) => {
                          const izin = new Set(k.izinliGunler)
                          const tercih = new Map(k.tercihler.map((t) => [t.gun, t.tur]))
                          return (
                            <tr key={k.kisiId} className={k.kisiId === oturum.personelId ? 'ben' : ''} style={k.muaf ? { opacity: 0.55 } : undefined}>
                              <td className="ad">
                                {k.ad} <span className="soluk">({k.kidem})</span>
                                {k.muaf && <span className="rozet gri" style={{ marginLeft: 4 }}>muaf</span>}
                                {k.yukKatsayisi < 1 && <span className="rozet mavi" style={{ marginLeft: 4 }} title="Yük katsayısı">×{k.yukKatsayisi}</span>}
                              </td>
                              {g.gunler.map((d, i) => {
                                const gun = i + 1
                                const a = harita.get(`${k.kisiId}|${gun}`)
                                const tr = tercih.get(gun)
                                const sinif = d.tatil ? 'tatil' : d.ozel ? 'ozel' : ''
                                return (
                                  <td key={gun} className={sinif}>
                                    <div className={`hucre ${izin.has(gun) && !a ? 'izin' : ''}`}>
                                      {a ? (
                                        duzenlenebilir
                                          ? <button className={`gorev ${a.tur === 'Nobet' ? 'nobet' : 'icap'} ${secili?.id === a.id ? 'secili' : ''} ${ihlalli.has(`${k.kisiId}|${gun}`) ? 'ihlalli' : ''}`}
                                              title={`${uzunTarih(a.tarih)} · ${k.ad} · ${a.tur === 'Nobet' ? '24 saat nöbet' : 'icap'} · ${sayi(a.puan, 2)} puan${a.kilitli ? ' · kilitli' : ''}`}
                                              onClick={() => setSecili(a)}>{a.tur === 'Nobet' ? 'N' : 'İ'}</button>
                                          : <span className={`gorev ${a.tur === 'Nobet' ? 'nobet' : 'icap'} ${ihlalli.has(`${k.kisiId}|${gun}`) ? 'ihlalli' : ''}`}
                                              title={`${uzunTarih(a.tarih)} · ${a.tur === 'Nobet' ? '24 saat nöbet' : 'icap'} · ${sayi(a.puan, 2)} puan`}>{a.tur === 'Nobet' ? 'N' : 'İ'}</span>
                                      ) : izin.has(gun) ? 'iz' : null}
                                      {a?.kilitli && <span className="kilit" aria-label="kilitli">🔒</span>}
                                      {tr && <span className={`tercih-isaret ${tr === 'Istemiyor' ? 'istemiyor' : 'istiyor'}`} title={tr === 'Istemiyor' ? 'Bu gün nöbet istemiyor' : 'Bu gün nöbet istiyor'}>{tr === 'Istemiyor' ? '✕' : '+'}</span>}
                                    </div>
                                  </td>
                                )
                              })}
                              <td className="ozet">{k.nobet + k.icap || ''}</td>
                              <td className="ozet">{k.muaf ? '—' : <>{sayi(k.puan, 2)} / {sayi(k.hedef, 2)}{g.cizelge && !g.gizli && <Sapma fark={k.puan - k.hedef} />}</>}</td>
                              <td className="ozet">{k.muaf ? '—' : `${k.ozelGun} / ${sayi(k.ozelGunHedef, 1)}`}</td>
                              <td className={`ozet ${Math.abs(k.bakiye) >= 1 ? '' : 'soluk'}`}>{k.bakiye > 0 ? '+' : ''}{sayi(k.bakiye, 2)}</td>
                            </tr>
                          )
                        })}
                      </Fragment>
                    ))}
                    {acikGun.size > 0 && (
                      <tr className="acik-satir">
                        <td className="ad">Açık görev</td>
                        {g.gunler.map((_, i) => <td key={i}>{acikGun.get(i + 1) || ''}</td>)}
                        <td colSpan={4} />
                      </tr>
                    )}
                  </tbody>
                </table>
              </div>
              <div className="lejant" style={{ padding: '8px 12px' }}>
                <span style={{ '--r': 'var(--birincil)' } as React.CSSProperties}>N: 24 saat nöbet (ertesi gün dinlenme)</span>
                <span style={{ '--r': '#fff' } as React.CSSProperties}>İ: icap (evden)</span>
                <span className="soluk">iz: onaylı izin · ✕ istemediği gün · + istediği gün · 🔒 elle sabitlendi · koyu zemin: hafta sonu · turuncu: resmî tatil</span>
              </div>
            </div>

            {secili && (
              <div className="kart yigin" style={{ gap: 10, position: 'sticky', top: 12 }}>
                <div className="kart-baslik" style={{ marginBottom: 0 }}>
                  <h2>{uzunTarih(secili.tarih)}</h2>
                  <button className="ikincil kucuk" onClick={() => setSecili(undefined)}>Kapat</button>
                </div>
                <div className="soluk kucuk-metin">
                  {secili.unvan} · {secili.tur === 'Nobet' ? '24 saat nöbet' : 'icap'} · {sayi(secili.puan, 2)} puan.
                  Sert kuralı bozan aday atanamaz; sebep yanında yazar. Kilitli atama yeniden oluşturmada korunur.
                </div>
                {secili.personelId && (
                  <div className="satir">
                    <button className="ikincil kucuk" disabled={mesgul} onClick={() => ata(secili.personelId!, !secili.kilitli)}>{secili.kilitli ? 'Kilidi kaldır' : 'Kilitle'}</button>
                    <button className="ikincil kucuk" disabled={mesgul} onClick={() => ata(null, false)}>Boşalt</button>
                  </div>
                )}
                <div className="aday-liste">
                  {(adaylar.veri ?? []).map((a) => (
                    <div key={a.personelId} className={`aday ${a.mevcut ? 'mevcut' : a.uygun ? '' : 'uygun-degil'}`}>
                      <div>
                        <b>{a.adSoyad}</b> <span className="soluk">({a.kidem})</span>
                        {a.mevcut && <span className="rozet mavi" style={{ marginLeft: 4 }}>şu an</span>}
                        {a.tercih && <span className={`rozet ${a.tercih === 'Istemiyor' ? 'kirmizi' : 'yesil'}`} style={{ marginLeft: 4 }}>{a.tercih === 'Istemiyor' ? 'istemiyor' : 'istiyor'}</span>}
                        <div className="soluk">
                          {a.uygun ? <>atanırsa {sayi(a.puanSonra, 2)} / {sayi(a.hedef, 2)} puan <Sapma fark={a.puanSonra - a.hedef} /></> : a.nedenler.join(' · ')}
                        </div>
                      </div>
                      {!a.mevcut && a.uygun && (
                        <div className="satir" style={{ flexWrap: 'nowrap' }}>
                          <button className="kucuk" disabled={mesgul} onClick={() => ata(a.personelId, false)}>Ata</button>
                          <button className="kucuk ikincil" disabled={mesgul} title="Ata ve kilitle" onClick={() => ata(a.personelId, true)}>🔒</button>
                        </div>
                      )}
                    </div>
                  ))}
                </div>
              </div>
            )}
          </div>

          {g.cizelge && !g.gizli && (
            <div className="izgara-2">
              <div className="kart">
                <h2>Kural denetimi</h2>
                {g.ihlaller.length === 0 ? <div className="uyari-kutu yesil">Hiçbir kural ihlali ya da uyarı yok.</div> : (
                  <div className="ihlal-liste">
                    {g.ihlaller.map((i, n) => (
                      <div key={n}><span className={`rozet ${i.sert ? 'kirmizi' : 'sari'}`}>{i.sert ? 'sert' : 'uyarı'}</span> {i.mesaj}</div>
                    ))}
                  </div>
                )}
                <p className="soluk kucuk-metin" style={{ marginBottom: 0 }}>
                  Denetçi çözücüden bağımsız yazıldı; elle düzenleme, değişim ve yayın da aynı denetimden geçer. SQL tarafında aynı kurallar rapor.sp_KuralDenetimi ile tekrar denetlenir.
                </p>
              </div>
              {g.maliyet && (
                <div className="kart">
                  <h2>Ceza puanı kırılımı</h2>
                  <table className="kompakt">
                    <thead><tr><th>Bileşen</th><th>Ağırlık</th><th className="sayi">Başlangıç</th><th className="sayi">Şimdi</th></tr></thead>
                    <tbody>
                      {([
                        ['acik', 'Açık görev', '1000 / görev'], ['kidem', 'Kıdemli asistan yok', '400 / gün'], ['puan', 'Puan sapması', '10 × fark²'],
                        ['ozelGun', 'Hafta sonu/tatil sapması', '6 × fark²'], ['istemiyor', 'İstemediği güne nöbet', '12 / gün'], ['istiyor', 'İstediği gün verilmedi', '3 / gün'], ['sikNobet', 'İki nöbet arası tek gün', '4 / kez'],
                      ] as [keyof Maliyet, string, string][]).map(([k, ad, w]) => (
                        <tr key={k}><td>{ad}</td><td className="soluk">{w}</td><td className="sayi">{g.cizelge?.cozum ? sayi(g.cizelge.cozum.baslangic[k], 1) : '—'}</td><td className="sayi"><b>{sayi(g.maliyet![k], 1)}</b></td></tr>
                      ))}
                    </tbody>
                  </table>
                  <p className="soluk kucuk-metin" style={{ marginBottom: 0 }}>
                    Açgözlü başlangıçtan sonra benzetimli tavlama (simulated annealing) yeniden atama ve takas hamleleriyle cezayı düşürür. Son oluşturma: {tarihSaat(g.cizelge!.olusturmaZamani)} · {g.cizelge!.olusturan}
                    {g.cizelge!.yayinZamani && <> · yayın: {tarihSaat(g.cizelge!.yayinZamani)}</>}
                  </p>
                </div>
              )}
            </div>
          )}
        </>
      )}
      {eleman}
    </div>
  )
}
