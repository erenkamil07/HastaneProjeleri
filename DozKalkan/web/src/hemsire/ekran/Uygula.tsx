import { useEffect, useState } from 'react'
import { Ikon } from '../../ikon'
import { ADIMLAR, denetle, sayi, trSaat, type DenetimSonucu } from '../alan/besDogru'
import { coz, kismiCoz, KarekodHatasi, type Karekod } from '../alan/karekod'
import { coz as qrCoz, dilim } from '../alan/onayQr'
import { api } from '../api'
import { EngelEkrani } from '../bilesen/engel'
import { KontrolSeridi, seritDurumu, type SeritDurumu } from '../bilesen/serit'
import { BasiliTutButonu, Baslik, dokun, etiket, EylemButonu, mono, R, Rozet, yazi } from '../bilesen/temel'
import { Vizor, type SimSecenek } from '../bilesen/vizor'
import { yakin } from '../depo/yakin'
import { useDurum, type KayitSonucu } from '../durum'
import { geri, git } from '../rota'

type Faz = 'bileklik' | 'ilac' | 'kontrol' | 'sonuc'
interface Engel { kod: string; mesaj: string; ayrinti?: [string, string][]; ilacKaynakli?: boolean; order?: boolean }
interface Onay { metin: string; adSoyad: string }

const GEREKCELER = ['Hasta tetkikteydi', 'Hasta serviste değildi', 'Hekim talimatı', 'Hasta uyuyordu / NPO']
const KISIT = 'Kutu/ambalaj doğrulamasıdır; birim doz/kırılmış ampul için çift imza ve klinik kontrol zorunludur.'

export default function Uygula({ dozId }: { dozId: number }) {
  const d = useDurum()
  const { paket, etiketler, oturum, yerelUygulanan, cevrimici } = d

  const canli = paket?.dozlar.find((x) => x.id === dozId)
  // Ekran açıldığı andaki order sürümü sabitlenir. Paket 15 sn'de bir tazelenir; sabitlenmezse hekimin yeni sürümü
  // ekrana sessizce sızar ve eski sürüme göre yapılmış kontroller yeni dozla onaylanmış görünür.
  const [sabit, setSabit] = useState<typeof canli>()
  useEffect(() => { if (canli && !sabit) setSabit(canli) }, [canli, sabit])
  const doz = sabit ?? canli
  const order = paket?.orderlar.find((o) => o.id === doz?.orderId)
  const ilac = paket?.ilaclar.find((i) => i.id === order?.ilacId)
  const hasta = paket?.hastalar.find((h) => h.id === order?.hastaId)

  const [faz, setFaz] = useState<Faz>('bileklik')
  const [bileklik, setBileklik] = useState<string | null>(null)
  const [karekod, setKarekod] = useState<{ ham: string; k: Karekod; an: number } | null>(null)
  const [sonuc, setSonuc] = useState<DenetimSonucu | null>(null)
  const [acilan, setAcilan] = useState(-1)
  const [engel, setEngel] = useState<Engel | null>(null)
  const [gerekce, setGerekce] = useState('')
  const [onay, setOnay] = useState<Onay | null>(null)
  const [onayVizor, setOnayVizor] = useState(false)
  const [kayit, setKayit] = useState<KayitSonucu | null>(null)
  const [gonderiliyor, setGonderiliyor] = useState(false)
  const simdi = () => Date.now() + d.saatFarkiMs

  // ---- Bayat order: kontrol ekranı açıkken hekim order'ı değiştirirse kilit 3 sn içinde düşer. ----
  useEffect(() => {
    if (!order || !doz || faz === 'sonuc' || !cevrimici) return
    let iptal = false
    const yokla = async () => {
      try {
        const s = await api.orderSurum(order.id)
        if (iptal || (s.surum === doz.orderSurum && !s.iptal)) return
        setEngel({
          kod: 'ORDER_DEGISTI', order: true,
          mesaj: s.iptal ? "Hekim bu order'ı iptal etti. Uygulama yapılamaz." : "Hekim order'ı güncelledi. Güncel order ile baştan okutun.",
          ayrinti: [
            ['ESKİ', `v${doz.orderSurum} · ${sayi(doz.doz)} ${doz.dozBirim} ${doz.yol}`],
            ['GÜNCEL', `v${s.surum} · ${s.iptal ? 'İPTAL' : `${sayi(s.doz)} ${s.dozBirim} ${s.yol}`}`],
            ['DEĞİŞİM', trSaat(Date.parse(s.guncellemeZamani))],
          ],
        })
      } catch { /* bağlantı yoksa sunucu senkronda yakalar (ESKI_ORDER) */ }
    }
    yokla()
    const t = setInterval(yokla, 3000)
    return () => { iptal = true; clearInterval(t) }
  }, [order, doz, faz, cevrimici])

  // ---- 5 şerit sırayla açılır; ilk engelde durur. ----
  useEffect(() => {
    if (faz !== 'kontrol' || !sonuc || acilan >= ADIMLAR.length * 2) return
    const k = sonuc.kontroller[Math.floor(acilan / 2)]
    if (acilan >= 0 && acilan % 2 === 1 && k?.durum === 'Engel') {
      const t = setTimeout(() => setEngel({
        kod: k.kod, mesaj: k.mesaj, ilacKaynakli: k.adim === 'Ilac',
        ayrinti: karekod ? [['GTIN', karekod.k.gtin], ['LOT', karekod.k.lotNo ?? '—'], ['SKT', karekod.k.skt ?? '—']] : undefined,
      }), 380)
      return () => clearTimeout(t)
    }
    const t = setTimeout(() => setAcilan((a) => a + 1), acilan % 2 === 0 ? 160 : 140)
    return () => clearTimeout(t)
  }, [faz, sonuc, acilan, karekod])

  if (!doz || !order || !ilac || !hasta || !paket) return <Baslik geriVar baslik="Doz bulunamadı" />
  const listeyeDon = () => git('/servis')

  // ---- 1) Bileklik ----
  const bileklikOku = (metin: string) => {
    const kod = metin.trim()
    if (!kod.startsWith('DKH:')) return kod.startsWith('DKO1') ? 'Bu bir onay QR’ı; hasta bilekliğini okutun.' : 'Bileklik QR’ı değil (DKH: bekleniyor).'
    const h = paket.hastalar.find((x) => x.bileklikKodu === kod)
    if (!h) return `Bileklik tanınmadı: ${kod}`
    setBileklik(kod)
    if (h.id !== hasta.id) {
      setEngel({
        kod: 'YANLIS_HASTA', mesaj: `Okutulan bileklik ${h.adSoyad} (${h.yatak}). Bu doz ${hasta.adSoyad} (${hasta.yatak}) için.`,
        ayrinti: [['BİLEKLİK', `${h.protokolNo} · ${h.yatak}`], ['ORDER', `${hasta.protokolNo} · ${hasta.yatak}`]],
      })
      return null
    }
    setTimeout(() => setFaz('ilac'), 220)
    return null
  }

  // ---- 2) İlaç karekodu → yerel 5 doğru ----
  const ilacOku = (metin: string) => {
    if (metin.trim().startsWith('DKH:')) return 'Bu bir bileklik; ilaç kutusunun karekodunu okutun.'
    let k: Karekod
    try { k = coz(metin) } catch (e) { return e instanceof KarekodHatasi ? e.message : 'Karekod okunamadı.' }
    const an = simdi()
    const hb = { id: hasta.id, protokolNo: hasta.protokolNo, adSoyad: hasta.adSoyad, alerjiler: hasta.alerjiler }
    const s = denetle({
      bileklikHastasi: hb, orderHastasi: hb,
      order: { id: order.id, hastaId: order.hastaId, surum: doz.orderSurum, doz: doz.doz, dozBirim: doz.dozBirim, yol: doz.yol, iptal: order.iptal },
      orderIlaci: ilac, karekod: k, planlanan: Date.parse(doz.planlanan), simdi: an,
      geriCagrili: paket.geriCagirmalar.some((g) => g.gtin === k.gtin && g.lotNo === k.lotNo),
      dozZatenUygulandi: (canli ?? doz).durum === 'Uygulandi' || yerelUygulanan.has(doz.id),
    })
    setKarekod({ ham: metin, k, an })
    setSonuc(s)
    setAcilan(-1)
    setTimeout(() => { setFaz('kontrol'); setAcilan(0) }, 200)
    return null
  }

  const baskaKutu = () => { setEngel(null); setSonuc(null); setKarekod(null); setOnay(null); setFaz('ilac') }

  // ---- 3) Çift onay QR (ikinci hemşire) ----
  const onayOku = (metin: string) => {
    const q = qrCoz(metin)
    if (!q) return 'Onay QR biçimi değil (DKO1.id.dilim.imza).'
    if (q.kullaniciId === oturum.id) return 'Kendi QR’ınız geçmez: ikinci onay farklı bir hemşireden olmalı.'
    const h = paket.hemsireler.find((x) => x.id === q.kullaniciId)
    if (!h) return 'Tanınmayan kullanıcı; yalnızca servis hemşireleri onay verebilir.'
    const fark = q.dilim - dilim(simdi())
    if (fark > 1) return 'QR ileri tarihli: cihaz saatini kontrol edin.'
    if (fark < -1) return `QR süresi geçmiş (${Math.round(-fark * 30)} sn önce üretilmiş) — ekran görüntüsü kabul edilmez.`
    setOnay({ metin, adSoyad: h.adSoyad })
    dokun.basari()
    setTimeout(() => setOnayVizor(false), 260)
    return null
  }

  // ---- 4) Basılı tut → kaydet ----
  const kaydet = async () => {
    if (!karekod || !bileklik || !sonuc) return
    setGonderiliyor(true)
    try {
      const r = await d.kaydet({
        dozId: doz.id, orderSurum: doz.orderSurum, bileklikKodu: bileklik, karekod: karekod.ham, onayQr: onay?.metin ?? null,
        gerekce: sonuc.gerekceGerekli ? gerekce.trim() : null, hastaId: hasta.id, hasta: hasta.adSoyad, ilac: ilac.ad, okumaAni: simdi(), // uygulama anı = mühür anı
      })
      if (r.sonuc && r.sonuc.sonuc !== 'Kabul') {
        setEngel({ kod: r.sonuc.neden ?? 'SUNUCU_ENGEL', mesaj: r.sonuc.aciklama ?? 'Sunucu kaydı reddetti.', order: r.sonuc.neden === 'ORDER_DEGISTI',
          ayrinti: [['OLAY', `…${r.olay.id.slice(-6)} · sıra ${r.olay.cihazSira}`], ['KANAL', 'ANLIK · sunucu son söz']] })
      } else {
        setKayit(r)
        setFaz('sonuc')
      }
    } finally { setGonderiliyor(false) }
  }

  const tumuAcildi = acilan >= ADIMLAR.length * 2
  const gerekceTamam = !sonuc?.gerekceGerekli || gerekce.trim().length >= 3
  const onayTamam = !sonuc?.ciftOnayGerekli || !!onay

  // ---- Simülasyon listeleri (kamerasız deneme için) ----
  const bileklikSecenek: SimSecenek[] = (etiketler?.bileklikler ?? []).slice()
    .sort((a, b) => Number(b.protokolNo === hasta.protokolNo) - Number(a.protokolNo === hasta.protokolNo))
    .map((b) => ({ baslik: `${b.adSoyad} · ${b.yatak}`, alt: b.kod, deger: b.kod, vurgu: b.protokolNo === hasta.protokolNo ? 'BU HASTA' : 'BAŞKA HASTA' }))
  const ilacSecenek: SimSecenek[] = (etiketler?.ilaclar ?? []).slice()
    .sort((a, b) => Number(b.gtin === ilac.gtin) - Number(a.gtin === ilac.gtin))
    .map((e) => ({ baslik: e.ilac, alt: e.insanOkunur, deger: e.ham, vurgu: e.not }))
  const onaySecenek: SimSecenek[] = yakin.liste().map((q) => {
    const yas = Math.round((Date.now() - q.alindi) / 1000)
    return { baslik: `${q.adSoyad} · yan sekme`, alt: q.metin, deger: q.metin, vurgu: yas < 5 ? 'CANLI' : `${yas} SN ÖNCE` }
  })

  return (
    <>
      <Baslik geriVar ust={`${hasta.yatak} · ${hasta.adSoyad}`} baslik={ilac.ad}
        sag={<div style={{ textAlign: 'right', flex: 'none' }}><div style={mono(15, R.metin, true)}>{sayi(doz.doz)} {doz.dozBirim}</div>
          <div style={mono(11, R.ikincil)}>{doz.yol} · {trSaat(Date.parse(doz.planlanan))} · v{doz.orderSurum}</div></div>} />

      <div className="govde">
        {faz === 'bileklik' && (
          <Vizor key="b" adim="ADIM 1/2: BİLEKLİK" ipucu="Hasta bilekliğindeki QR’ı okutun" onOku={bileklikOku} secenekler={bileklikSecenek}
            serit={(m) => (m?.startsWith('DKH:') ? [['DKH', m.slice(4)]] : [])} />
        )}
        {faz === 'ilac' && (
          <Vizor key="i" adim="ADIM 2/2: İLAÇ GS1" ipucu="Kutudaki karekodu (DataMatrix) okutun" onOku={ilacOku} secenekler={ilacSecenek}
            serit={(m) => (m ? kismiCoz(m).alanlar.map(([a, v]) => [a, a === '17' ? v.split('-').reverse().join('.') : v] as [string, string]) : [])} />
        )}
        {faz === 'kontrol' && sonuc && (
          <div style={{ padding: 16, display: 'flex', flexDirection: 'column', gap: 8 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <span style={etiket()}>5 doğru · yerel denetim</span>
              <span style={mono(11, R.ikincil)}>{karekod?.k.gtin} · {karekod?.k.lotNo}</span>
            </div>
            {sonuc.kontroller.map((k, i) => {
              const durum: SeritDurumu = acilan < i * 2 ? 'kilitli' : acilan === i * 2 ? 'dogruluyor' : seritDurumu(k)
              return <KontrolSeridi key={k.adim} adim={k.adim} kontrol={k} durum={durum} />
            })}
            <span style={{ ...yazi(11, R.ikincil), lineHeight: 1.4 }}>{KISIT}</span>
            {tumuAcildi && !sonuc.engelli && (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 12, marginTop: 8 }}>
                {sonuc.gerekceGerekli && (
                  <div className="blok">
                    <div className="blok-baslik"><Ikon ad="saat" boy={16} renk={R.uyari} /><span style={etiket(R.uyari)}>Zaman dışı · gerekçe zorunlu</span></div>
                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                      {GEREKCELER.map((g) => <button key={g} className={`cip${gerekce === g ? ' aktif' : ''}`} onClick={() => { dokun.hafif(); setGerekce(g) }}>{g}</button>)}
                    </div>
                    <input className="girdi" value={gerekce} onChange={(e) => setGerekce(e.target.value)} placeholder="ya da yazın…" />
                  </div>
                )}
                {sonuc.ciftOnayGerekli && <CiftOnay onay={onay} neden={ilac.yuksekRiskNedeni} ac={() => setOnayVizor(true)} />}
              </div>
            )}
          </div>
        )}
        {faz === 'sonuc' && kayit && sonuc && <Muhur kayit={kayit} sonuc={sonuc} onDon={listeyeDon} />}
      </div>

      {faz === 'kontrol' && sonuc && tumuAcildi && !sonuc.engelli && !engel && (
        <div className="alt-cubuk">
          {!onayTamam ? <EylemButonu metin="30 SN HMAC QR OKUT" ikon="qr" onClick={() => setOnayVizor(true)} />
            : <BasiliTutButonu metin={gonderiliyor ? 'KAYDEDİLİYOR…' : cevrimici ? 'BASILI TUT · UYGULA' : 'BASILI TUT · KUYRUĞA YAZ'}
              renk={cevrimici ? R.onay : R.uyari} pasif={!gerekceTamam || gonderiliyor} onTamam={kaydet} />}
        </div>
      )}

      {onayVizor && (
        <div style={{ position: 'absolute', inset: 0, zIndex: 45, background: R.zemin, display: 'flex', flexDirection: 'column' }}>
          <Baslik ust="Çift onay · yüksek riskli ilaç" baslik="İkinci hemşire QR"
            sag={<button className="t-geri" onClick={() => setOnayVizor(false)} aria-label="Kapat"><Ikon ad="carpi" boy={22} /></button>} />
          <div className="govde">
            <Vizor adim="ONAY: DKO1 · 30 SN" ipucu="İkinci hemşirenin Onay QR ekranını okutun" onOku={onayOku}
              secenekler={onaySecenek.length ? onaySecenek : [{ baslik: 'Yan sekmede Onay QR açık değil', alt: 'İkinci sekmede ?profil=2 ile Burak olarak girip Onay QR’ı açın', deger: 'DKO1.0.0.0000000000000000' }]}
              serit={(m) => { const q = m ? qrCoz(m) : null; return q ? [['ID', String(q.kullaniciId)], ['DİLİM', String(q.dilim)], ['HMAC', q.imza]] : [] }} />
          </div>
        </div>
      )}

      {engel && (
        <EngelEkrani kod={engel.kod} mesaj={engel.mesaj} ayrinti={engel.ayrinti}
          onListe={async () => { if (engel.order) await d.paketYenile().catch(() => {}); listeyeDon() }}
          onYeniden={engel.ilacKaynakli ? baskaKutu : undefined} />
      )}
    </>
  )
}

/** Çift onay kilidi: mavi kilit → QR okununca 320 ms'de yeşil mühüre döner. */
function CiftOnay({ onay, neden, ac }: { onay: Onay | null; neden: string | null; ac: () => void }) {
  return (
    <div className="blok" style={{ borderColor: onay ? R.onay : R.imza }}>
      <div className="blok-baslik">
        <Ikon ad={onay ? 'muhur' : 'kilit'} boy={18} renk={onay ? R.onay : R.imza} />
        <span style={etiket(onay ? R.onay : R.imza)}>{onay ? 'Çift onay mühürlendi' : 'Çift onay kilidi'}</span>
      </div>
      {onay ? (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
          <span style={yazi(15, R.metin, 600)}>{onay.adSoyad}</span>
          <span style={mono(11, R.ikincil)} className="tek-satir">{onay.metin}</span>
          <span style={yazi(11, R.soluk)}>İmza sunucuda HMAC-SHA256 ile doğrulanır; cihaz yalnızca biçim ve zamanı denetler.</span>
        </div>
      ) : (
        <button onClick={ac} style={{ border: 0, background: 'none', padding: 0, textAlign: 'left' }}>
          <span style={yazi(14)}>{neden ?? 'Yüksek riskli ilaç'}: ikinci hemşire telefonundaki 30 sn’lik QR’ı göstersin.</span>
          <span style={{ ...etiket(R.imza), display: 'block', marginTop: 8 }}>QR okutmak için dokun →</span>
        </button>
      )}
    </div>
  )
}

/** Sonuç: 5 kilit 90 ms arayla yeşile döner, ardından MÜHÜRLENDİ rozeti (240 ms, 0.94 → 1). */
function Muhur({ kayit, sonuc, onDon }: { kayit: KayitSonucu; sonuc: DenetimSonucu; onDon: () => void }) {
  const kuyrukta = !kayit.sonuc
  const renk = kuyrukta ? R.uyari : R.onay
  const [yanan, setYanan] = useState(0)
  useEffect(() => {
    if (yanan < 5) { const t = setTimeout(() => setYanan((y) => y + 1), 90); return () => clearTimeout(t) }
    dokun.basari()
  }, [yanan])
  const r = kayit.sonuc
  const satirlar: [string, string][] = [
    ['OLAY', `…${kayit.olay.id.slice(-6)} · UUIDv7`],
    ['CİHAZ', `${kayit.olay.cihazId} · sıra ${kayit.olay.cihazSira}`],
    ['CİHAZ ZAMANI', new Date(kayit.olay.cihazZamani).toLocaleTimeString('tr-TR')],
    ['SUNUCU ZAMANI', r ? new Date(r.sunucuZamani).toLocaleTimeString('tr-TR') : '— bekleniyor'],
    ['DOZ', sonuc.kontroller[2]?.mesaj.split(' · ')[0] ?? '—'],
  ]
  return (
    <div style={{ padding: 16, display: 'flex', flexDirection: 'column', minHeight: '100%' }}>
      <div style={{ display: 'flex', gap: 6 }}>
        {ADIMLAR.map((a, i) => (
          <div key={a} className="muhur-kilit" style={{ borderColor: i < yanan ? renk : R.cizgi, color: i < yanan ? renk : R.soluk }}>
            <Ikon ad={i < yanan ? 'kilit' : 'kilitAcik'} boy={16} />{['HASTA', 'İLAÇ', 'DOZ', 'YOL', 'ZAMAN'][i]}
          </div>
        ))}
      </div>
      <div style={{ flex: 1, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', gap: 14, padding: '28px 0' }}>
        {yanan >= 5 && <div className="muhur-rozet" style={{ borderColor: renk, color: renk }}><Ikon ad="muhur" boy={30} kalinlik={2} />{kuyrukta ? 'YEREL MÜHÜR' : 'MÜHÜRLENDİ'}</div>}
        <Rozet metin={kuyrukta ? 'KUYRUĞA YAZILDI · SUNUCU ONAYI BEKLENİYOR' : r?.tekrar ? 'SUNUCUDA ZATEN VARDI · TEKRAR' : 'SUNUCUYA İŞLENDİ'} renk={renk} />
        {r?.ozet && (
          <div style={{ textAlign: 'center' }}>
            <div style={etiket(R.ikincil, 10)}>Hash zinciri özeti</div>
            <div style={mono(18, R.metin, true)}>ÖZET {r.ozet.slice(0, 10)}</div>
          </div>
        )}
      </div>
      <div className="tablo-mini">
        {satirlar.map(([e, v]) => <div key={e}><span style={etiket(R.ikincil, 10)}>{e}</span><span style={mono(12)}>{v}</span></div>)}
      </div>
      <div style={{ marginTop: 14 }}><EylemButonu metin="SERVİSE DÖN" ikon="liste" onClick={onDon} renk={renk} /></div>
      <button onClick={geri} hidden />
    </div>
  )
}
