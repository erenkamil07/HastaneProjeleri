import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useMemo, useRef, useState } from 'react';
import { Animated, Modal, Platform, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { api, type OlaySonucu } from '../../api';
import { ADIMLAR, denetle, sayi, trSaat, type DenetimSonucu } from '../../alan/besDogru';
import { coz, kismiCoz, KarekodHatasi, type Karekod } from '../../alan/karekod';
import { coz as qrCoz, dilim } from '../../alan/onayQr';
import { EngelEkrani } from '../../bilesen/engel';
import { Ikon } from '../../bilesen/ikon';
import { KontrolSeridi, seritDurumu, type SeritDurumu } from '../../bilesen/serit';
import { BasiliTutButonu, Baslik, dokun, Ekran, EylemButonu, Rozet } from '../../bilesen/temel';
import { Vizor, type SimSecenek } from '../../bilesen/vizor';
import { yakin } from '../../depo/yakin';
import { useDurum, type KayitSonucu } from '../../durum';
import { EGRI, etiket, F, mono, R, SURE, yazi } from '../../tema';

type Faz = 'bileklik' | 'ilac' | 'kontrol' | 'sonuc';
interface Engel { kod: string; mesaj: string; ayrinti?: [string, string][]; ilacKaynakli?: boolean; order?: boolean }
interface Onay { metin: string; adSoyad: string }

const GEREKCELER = ['Hasta tetkikteydi', 'Hasta serviste değildi', 'Hekim talimatı', 'Hasta uyuyordu / NPO'];
const KISIT = 'Kutu/ambalaj doğrulamasıdır; birim doz/kırılmış ampul için çift imza ve klinik kontrol zorunludur.';

export default function Uygula() {
  const { dozId } = useLocalSearchParams<{ dozId: string }>();
  const d = useDurum();
  const { paket, etiketler, oturum, yerelUygulanan, cevrimici } = d;
  const ins = useSafeAreaInsets();

  const canli = paket?.dozlar.find((x) => x.id === Number(dozId));
  // Ekran açıldığı andaki order sürümü sabitlenir. Paket 15 sn'de bir tazelenir; sabitlenmezse hekimin
  // yeni sürümü ekrana sessizce sızar ve eski sürüme göre yapılmış kontroller yeni dozla onaylanmış görünür.
  const [sabit, setSabit] = useState<typeof canli>();
  useEffect(() => { if (canli && !sabit) setSabit(canli); }, [canli, sabit]);
  const doz = sabit ?? canli;
  const order = paket?.orderlar.find((o) => o.id === doz?.orderId);
  const ilac = paket?.ilaclar.find((i) => i.id === order?.ilacId);
  const hasta = paket?.hastalar.find((h) => h.id === order?.hastaId);

  const [faz, setFaz] = useState<Faz>('bileklik');
  const [bileklik, setBileklik] = useState<string | null>(null);
  const [karekod, setKarekod] = useState<{ ham: string; k: Karekod; an: number } | null>(null);
  const [sonuc, setSonuc] = useState<DenetimSonucu | null>(null);
  const [acilan, setAcilan] = useState(-1);
  const [engel, setEngel] = useState<Engel | null>(null);
  const [gerekce, setGerekce] = useState('');
  const [onay, setOnay] = useState<Onay | null>(null);
  const [onayVizor, setOnayVizor] = useState(false);
  const [kayit, setKayit] = useState<KayitSonucu | null>(null);
  const [gonderiliyor, setGonderiliyor] = useState(false);
  const simdi = () => Date.now() + d.saatFarkiMs;

  // ---- Bayat order: kontrol ekranı açıkken hekim order'ı değiştirirse kilit anında düşer (3 sn polling). ----
  useEffect(() => {
    if (!order || !doz || faz === 'sonuc' || !cevrimici) return;
    let iptal = false;
    const yokla = async () => {
      try {
        const s = await api.orderSurum(order.id);
        if (iptal || (s.surum === doz.orderSurum && !s.iptal)) return;
        setEngel({
          kod: 'ORDER_DEGISTI', order: true,
          mesaj: s.iptal ? "Hekim bu order'ı iptal etti. Uygulama yapılamaz."
            : `Hekim order'ı güncelledi. Güncel order ile baştan okutun.`,
          ayrinti: [
            ['ESKİ', `v${doz.orderSurum} · ${sayi(doz.doz)} ${doz.dozBirim} ${doz.yol}`],
            ['GÜNCEL', `v${s.surum} · ${s.iptal ? 'İPTAL' : `${sayi(s.doz)} ${s.dozBirim} ${s.yol}`}`],
            ['DEĞİŞİM', trSaat(Date.parse(s.guncellemeZamani))],
          ],
        });
      } catch { /* bağlantı yoksa sunucu senkronda yakalar (ESKI_ORDER) */ }
    };
    yokla();
    const t = setInterval(yokla, 3000);
    return () => { iptal = true; clearInterval(t); };
  }, [order, doz, faz, cevrimici]);

  // ---- 5 şerit sırayla açılır; ilk engelde durur. ----
  useEffect(() => {
    if (faz !== 'kontrol' || !sonuc) return;
    if (acilan >= ADIMLAR.length * 2) return;
    const adimNo = Math.floor(acilan / 2);
    const k = sonuc.kontroller[adimNo];
    if (acilan >= 0 && acilan % 2 === 1 && k?.durum === 'Engel') {
      const t = setTimeout(() => setEngel({
        kod: k.kod, mesaj: k.mesaj, ilacKaynakli: k.adim === 'Ilac',
        ayrinti: karekod ? [['GTIN', karekod.k.gtin], ['LOT', karekod.k.lotNo ?? '—'], ['SKT', karekod.k.skt ?? '—']] : undefined,
      }), 380);
      return () => clearTimeout(t);
    }
    const t = setTimeout(() => setAcilan((a) => a + 1), acilan % 2 === 0 ? SURE.tarama + 40 : 140);
    return () => clearTimeout(t);
  }, [faz, sonuc, acilan, karekod]);

  if (!doz || !order || !ilac || !hasta || !paket || !oturum) {
    return <Ekran><Baslik geri baslik="Doz bulunamadı" /></Ekran>;
  }

  const listeyeDon = () => router.canGoBack() ? router.back() : router.navigate('/servis');

  // ---- 1) Bileklik ----
  const bileklikOku = (metin: string) => {
    const kod = metin.trim();
    if (!kod.startsWith('DKH:')) return kod.startsWith('DKO1') ? 'Bu bir onay QR’ı; hasta bilekliğini okutun.' : 'Bileklik QR’ı değil (DKH: bekleniyor).';
    const h = paket.hastalar.find((x) => x.bileklikKodu === kod);
    if (!h) return `Bileklik tanınmadı: ${kod}`;
    setBileklik(kod);
    if (h.id !== hasta.id) {
      setEngel({
        kod: 'YANLIS_HASTA', mesaj: `Okutulan bileklik ${h.adSoyad} (${h.yatak}). Bu doz ${hasta.adSoyad} (${hasta.yatak}) için.`,
        ayrinti: [['BİLEKLİK', `${h.protokolNo} · ${h.yatak}`], ['ORDER', `${hasta.protokolNo} · ${hasta.yatak}`]],
      });
      return null;
    }
    setTimeout(() => setFaz('ilac'), 220);
    return null;
  };

  // ---- 2) İlaç karekodu → yerel 5 doğru ----
  const ilacOku = (metin: string) => {
    if (metin.trim().startsWith('DKH:')) return 'Bu bir bileklik; ilaç kutusunun karekodunu okutun.';
    let k: Karekod;
    try { k = coz(metin); } catch (e) { return e instanceof KarekodHatasi ? e.message : 'Karekod okunamadı.'; }
    const an = simdi();
    const hb = { id: hasta.id, protokolNo: hasta.protokolNo, adSoyad: hasta.adSoyad, alerjiler: hasta.alerjiler };
    const s = denetle({
      bileklikHastasi: hb, orderHastasi: hb,
      order: { id: order.id, hastaId: order.hastaId, surum: doz.orderSurum, doz: doz.doz, dozBirim: doz.dozBirim, yol: doz.yol, iptal: order.iptal },
      orderIlaci: ilac, karekod: k, planlanan: Date.parse(doz.planlanan), simdi: an,
      geriCagrili: paket.geriCagirmalar.some((g) => g.gtin === k.gtin && g.lotNo === k.lotNo),
      dozZatenUygulandi: (canli ?? doz).durum === 'Uygulandi' || yerelUygulanan.has(doz.id),
    });
    setKarekod({ ham: metin, k, an });
    setSonuc(s);
    setAcilan(-1);
    setTimeout(() => { setFaz('kontrol'); setAcilan(0); }, 200);
    return null;
  };

  const baskaKutu = () => { setEngel(null); setSonuc(null); setKarekod(null); setOnay(null); setFaz('ilac'); };

  // ---- 3) Çift onay QR (ikinci hemşire) ----
  const onayOku = (metin: string) => {
    const q = qrCoz(metin);
    if (!q) return 'Onay QR biçimi değil (DKO1.id.dilim.imza).';
    if (q.kullaniciId === oturum.id) return 'Kendi QR’ınız geçmez: ikinci onay farklı bir hemşireden olmalı.';
    const h = paket.hemsireler.find((x) => x.id === q.kullaniciId);
    if (!h) return 'Tanınmayan kullanıcı; yalnızca servis hemşireleri onay verebilir.';
    const fark = q.dilim - dilim(simdi());
    if (fark > 1) return 'QR ileri tarihli: cihaz saatini kontrol edin.';
    if (fark < -1) return `QR süresi geçmiş (${Math.round(-fark * 30)} sn önce üretilmiş) — ekran görüntüsü kabul edilmez.`;
    setOnay({ metin, adSoyad: h.adSoyad });
    setTimeout(() => setOnayVizor(false), 260);
    return null;
  };

  // ---- 4) Basılı tut → kaydet ----
  const kaydet = async () => {
    if (!karekod || !bileklik || !sonuc) return;
    setGonderiliyor(true);
    try {
      const r = await d.kaydet({
        dozId: doz.id, orderSurum: doz.orderSurum, bileklikKodu: bileklik, karekod: karekod.ham, onayQr: onay?.metin ?? null,
        gerekce: sonuc.gerekceGerekli ? gerekce.trim() : null, hastaId: hasta.id, hasta: hasta.adSoyad, ilac: ilac.ad, okumaAni: simdi(), // uygulama anı = mühür anı
      });
      if (r.sonuc && r.sonuc.sonuc !== 'Kabul') {
        setEngel({ kod: r.sonuc.neden ?? 'SUNUCU_ENGEL', mesaj: r.sonuc.aciklama ?? 'Sunucu kaydı reddetti.', order: r.sonuc.neden === 'ORDER_DEGISTI',
          ayrinti: [['OLAY', `…${r.olay.id.slice(-6)} · sıra ${r.olay.cihazSira}`], ['KANAL', 'ANLIK · sunucu son söz']] });
      } else {
        setKayit(r);
        setFaz('sonuc');
      }
    } finally { setGonderiliyor(false); }
  };

  const tumuAcildi = acilan >= ADIMLAR.length * 2;
  const gerekceTamam = !sonuc?.gerekceGerekli || gerekce.trim().length >= 3;
  const onayTamam = !sonuc?.ciftOnayGerekli || !!onay;

  // ---- Simülasyon listeleri ----
  const bileklikSecenek: SimSecenek[] = (etiketler?.bileklikler ?? [])
    .slice().sort((a, b) => Number(b.protokolNo === hasta.protokolNo) - Number(a.protokolNo === hasta.protokolNo))
    .map((b) => ({ baslik: `${b.adSoyad} · ${b.yatak}`, alt: b.kod, deger: b.kod, vurgu: b.protokolNo === hasta.protokolNo ? 'BU HASTA' : 'BAŞKA HASTA' }));
  const ilacSecenek: SimSecenek[] = (etiketler?.ilaclar ?? [])
    .slice().sort((a, b) => Number(b.gtin === ilac.gtin) - Number(a.gtin === ilac.gtin))
    .map((e) => ({ baslik: e.ilac, alt: e.insanOkunur, deger: e.ham, vurgu: e.not }));
  const onaySecenek: SimSecenek[] = yakin.liste().map((q) => {
    const yas = Math.round((Date.now() - q.alindi) / 1000);
    return { baslik: `${q.adSoyad} · yan sekme`, alt: q.metin, deger: q.metin, vurgu: yas < 5 ? 'CANLI' : `${yas} SN ÖNCE` };
  });

  return (
    <Ekran>
      <Baslik geri ust={`${hasta.yatak} · ${hasta.adSoyad}`} baslik={ilac.ad}
        sag={<View style={{ alignItems: 'flex-end' }}><Text style={mono(15, R.metin, true)}>{sayi(doz.doz)} {doz.dozBirim}</Text><Text style={mono(11, R.ikincil)}>{doz.yol} · {trSaat(Date.parse(doz.planlanan))} · v{doz.orderSurum}</Text></View>} />

      {faz === 'bileklik' && (
        <Vizor adim="ADIM 1/2: BİLEKLİK" ipucu="Hasta bilekliğindeki QR’ı okutun" onOku={bileklikOku} secenekler={bileklikSecenek}
          serit={(m) => (m?.startsWith('DKH:') ? [['DKH', m.slice(4)]] : [])} />
      )}
      {faz === 'ilac' && (
        <Vizor adim="ADIM 2/2: İLAÇ GS1" ipucu="Kutudaki karekodu (DataMatrix) okutun" onOku={ilacOku} secenekler={ilacSecenek}
          serit={(m) => (m ? kismiCoz(m).alanlar.map(([a, v]) => [a, a === '17' ? v.split('-').reverse().join('.') : v]) : [])} />
      )}

      {faz === 'kontrol' && sonuc && (
        <ScrollView contentContainerStyle={{ padding: 16, gap: 8, paddingBottom: 140 }}>
          <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', marginBottom: 2 }}>
            <Text style={etiket()}>5 doğru · yerel denetim</Text>
            <Text style={mono(11, R.ikincil)}>{karekod?.k.gtin} · {karekod?.k.lotNo}</Text>
          </View>
          {sonuc.kontroller.map((k, i) => {
            const durum: SeritDurumu = acilan < i * 2 ? 'kilitli' : acilan === i * 2 ? 'dogruluyor' : seritDurumu(k);
            return <KontrolSeridi key={k.adim} adim={k.adim} kontrol={k} durum={durum} />;
          })}
          <Text style={[yazi(11, R.ikincil), { marginTop: 2, lineHeight: 15 }]}>{KISIT}</Text>

          {tumuAcildi && !sonuc.engelli && (
            <View style={{ gap: 12, marginTop: 8 }}>
              {sonuc.gerekceGerekli && (
                <View style={st.blok}>
                  <View style={st.blokBaslik}><Ikon ad="saat" boy={16} renk={R.uyari} /><Text style={etiket(R.uyari)}>Zaman dışı · gerekçe zorunlu</Text></View>
                  <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
                    {GEREKCELER.map((g) => (
                      <Pressable key={g} onPress={() => { dokun.hafif(); setGerekce(g); }}
                        style={[st.cip, gerekce === g && { borderColor: R.uyari, backgroundColor: R.uyari + '22' }]}>
                        <Text style={yazi(13, gerekce === g ? R.uyari : R.ikincil, F.m)}>{g}</Text>
                      </Pressable>
                    ))}
                  </View>
                  <TextInput value={gerekce} onChangeText={setGerekce} placeholder="ya da yazın…" placeholderTextColor={R.soluk}
                    style={[yazi(14), st.girdi]} />
                </View>
              )}
              {sonuc.ciftOnayGerekli && <CiftOnay onay={onay} neden={ilac.yuksekRiskNedeni} ac={() => setOnayVizor(true)} />}
            </View>
          )}
        </ScrollView>
      )}

      {faz === 'kontrol' && sonuc && tumuAcildi && !sonuc.engelli && !engel && (
        <View style={[st.alt, { paddingBottom: ins.bottom + 12 }]}>
          {!onayTamam ? (
            <EylemButonu metin="30 SN HMAC QR OKUT" ikon="qr" onPress={() => setOnayVizor(true)} />
          ) : (
            <BasiliTutButonu metin={gonderiliyor ? 'KAYDEDİLİYOR…' : cevrimici ? 'BASILI TUT · UYGULA' : 'BASILI TUT · KUYRUĞA YAZ'}
              renk={cevrimici ? R.onay : R.uyari} pasif={!gerekceTamam || gonderiliyor} onTamam={kaydet} />
          )}
        </View>
      )}

      {faz === 'sonuc' && kayit && sonuc && <Muhur kayit={kayit} sonuc={sonuc} onDon={listeyeDon} />}

      <Modal visible={onayVizor} animationType="slide" onRequestClose={() => setOnayVizor(false)}>
        <Ekran>
          <Baslik ust="Çift onay · yüksek riskli ilaç" baslik="İkinci hemşire QR"
            sag={<Pressable onPress={() => setOnayVizor(false)} hitSlop={10}><Ikon ad="carpi" boy={22} renk={R.ikincil} /></Pressable>} />
          <Vizor adim="ONAY: DKO1 · 30 SN" ipucu="İkinci hemşirenin Onay QR ekranını okutun" onOku={onayOku}
            secenekler={onaySecenek.length ? onaySecenek : [{ baslik: 'Yan sekmede Onay QR açık değil', alt: 'Web: ikinci sekmede Burak ile girip Onay QR sekmesini açın', deger: 'DKO1.0.0.0000000000000000' }]}
            serit={(m) => { const q = m ? qrCoz(m) : null; return q ? [['ID', String(q.kullaniciId)], ['DİLİM', String(q.dilim)], ['HMAC', q.imza]] : []; }} />
        </Ekran>
      </Modal>

      {engel && (
        <EngelEkrani kod={engel.kod} mesaj={engel.mesaj} ayrinti={engel.ayrinti} onListe={async () => {
          if (engel.order) await d.paketYenile().catch(() => {});
          listeyeDon();
        }} onYeniden={engel.ilacKaynakli ? baskaKutu : undefined} />
      )}
    </Ekran>
  );
}

/** Çift onay kilidi: #38BDF8 kilit → QR okununca 320 ms'de yeşil mühüre döner. */
function CiftOnay({ onay, neden, ac }: { onay: Onay | null; neden: string | null; ac: () => void }) {
  const a = useRef(new Animated.Value(onay ? 1 : 0)).current;
  useEffect(() => {
    if (onay) { dokun.basari(); Animated.timing(a, { toValue: 1, duration: SURE.muhur, easing: EGRI, useNativeDriver: false }).start(); }
    else a.setValue(0);
  }, [onay, a]);
  const renk = a.interpolate({ inputRange: [0, 1], outputRange: [R.imza, R.onay] });
  return (
    <Animated.View style={[st.blok, { borderColor: renk }]}>
      <View style={st.blokBaslik}>
        <Ikon ad={onay ? 'muhur' : 'kilit'} boy={18} renk={onay ? R.onay : R.imza} />
        <Text style={etiket(onay ? R.onay : R.imza)}>{onay ? 'Çift onay mühürlendi' : 'Çift onay kilidi'}</Text>
      </View>
      {onay ? (
        <View style={{ gap: 4 }}>
          <Text style={yazi(15, R.metin, F.sb)}>{onay.adSoyad}</Text>
          <Text style={mono(11, R.ikincil)} numberOfLines={1}>{onay.metin}</Text>
          <Text style={yazi(11, R.soluk)}>İmza sunucuda HMAC-SHA256 ile doğrulanır; cihaz yalnızca biçim ve zamanı denetler.</Text>
        </View>
      ) : (
        <Pressable onPress={ac}>
          <Text style={yazi(14, R.metin)}>{neden ?? 'Yüksek riskli ilaç'}: ikinci hemşire telefonundaki 30 sn’lik QR’ı göstersin.</Text>
          <Text style={[etiket(R.imza), { marginTop: 8 }]}>QR okutmak için dokun →</Text>
        </Pressable>
      )}
    </Animated.View>
  );
}

/** Sonuç: 5 kilit 90 ms arayla yeşile döner, ardından MÜHÜRLENDİ rozeti (240 ms, 0.94 → 1). */
function Muhur({ kayit, sonuc, onDon }: { kayit: KayitSonucu; sonuc: DenetimSonucu; onDon: () => void }) {
  const ins = useSafeAreaInsets();
  const kuyrukta = !kayit.sonuc;
  const renk = kuyrukta ? R.uyari : R.onay;
  const [yanan, setYanan] = useState(0);
  const rozet = useRef(new Animated.Value(0)).current;
  useEffect(() => {
    if (yanan < 5) { const t = setTimeout(() => setYanan((y) => y + 1), 90); return () => clearTimeout(t); }
    dokun.basari();
    Animated.timing(rozet, { toValue: 1, duration: 240, easing: EGRI, useNativeDriver: Platform.OS !== 'web' }).start();
  }, [yanan, rozet]);
  const r: OlaySonucu | null = kayit.sonuc;
  const satirlar: [string, string][] = useMemo(() => [
    ['OLAY', `…${kayit.olay.id.slice(-6)} · UUIDv7`],
    ['CİHAZ', `${kayit.olay.cihazId} · sıra ${kayit.olay.cihazSira}`],
    ['CİHAZ ZAMANI', new Date(kayit.olay.cihazZamani).toLocaleTimeString('tr-TR')],
    ['SUNUCU ZAMANI', r ? new Date(r.sunucuZamani).toLocaleTimeString('tr-TR') : '— bekleniyor'],
    ['DOZ', sonuc.kontroller[2]?.mesaj.split(' · ')[0] ?? '—'],
  ], [kayit, r, sonuc]);
  return (
    <View style={{ flex: 1, padding: 16, paddingBottom: ins.bottom + 16 }}>
      <View style={{ flexDirection: 'row', gap: 6 }}>
        {ADIMLAR.map((a, i) => (
          <View key={a} style={[st.muhurKilit, { borderColor: i < yanan ? renk : R.cizgi }]}>
            <Ikon ad={i < yanan ? 'kilit' : 'kilitAcik'} boy={16} renk={i < yanan ? renk : R.soluk} />
            <Text style={[etiket(i < yanan ? renk : R.soluk), { fontSize: 9 }]}>{['HASTA', 'İLAÇ', 'DOZ', 'YOL', 'ZAMAN'][i]}</Text>
          </View>
        ))}
      </View>
      <View style={{ flex: 1, alignItems: 'center', justifyContent: 'center', gap: 14 }}>
        <Animated.View style={[st.muhurRozet, { borderColor: renk, opacity: rozet, transform: [{ scale: rozet.interpolate({ inputRange: [0, 1], outputRange: [0.94, 1] }) }] }]}>
          <Ikon ad="muhur" boy={30} renk={renk} kalinlik={2} />
          <Text style={{ fontFamily: F.b, fontSize: 22, letterSpacing: 2, color: renk }}>{kuyrukta ? 'YEREL MÜHÜR' : 'MÜHÜRLENDİ'}</Text>
        </Animated.View>
        <Rozet metin={kuyrukta ? 'KUYRUĞA YAZILDI · SUNUCU ONAYI BEKLENİYOR' : r?.tekrar ? 'SUNUCUDA ZATEN VARDI · TEKRAR' : 'SUNUCUYA İŞLENDİ'} renk={renk} ortala />
        {r?.ozet && (
          <View style={{ alignItems: 'center', gap: 2 }}>
            <Text style={[etiket(), { fontSize: 10 }]}>Hash zinciri özeti</Text>
            <Text style={mono(18, R.metin, true)}>ÖZET {r.ozet.slice(0, 10)}</Text>
          </View>
        )}
      </View>
      <View style={st.ozetTablo}>
        {satirlar.map(([e, v]) => (
          <View key={e} style={st.ozetSatir}><Text style={[etiket(), { fontSize: 10 }]}>{e}</Text><Text style={mono(12, R.metin)}>{v}</Text></View>
        ))}
      </View>
      <View style={{ marginTop: 14 }}><EylemButonu metin="SERVİSE DÖN" ikon="liste" onPress={onDon} renk={renk} /></View>
    </View>
  );
}

const st = StyleSheet.create({
  blok: { borderWidth: 1, borderColor: R.cizgi, borderRadius: 6, padding: 14, gap: 10, backgroundColor: R.yuzey },
  blokBaslik: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  cip: { borderWidth: 1, borderColor: R.cizgi, borderRadius: 4, paddingHorizontal: 10, paddingVertical: 7 },
  girdi: { borderWidth: 1, borderColor: R.cizgi, borderRadius: 6, paddingHorizontal: 12, paddingVertical: 10 },
  alt: { position: 'absolute', left: 0, right: 0, bottom: 0, paddingHorizontal: 16, paddingTop: 12, backgroundColor: R.yuzey, borderTopWidth: 1, borderTopColor: R.cizgi },
  muhurKilit: { flex: 1, height: 52, borderWidth: 1, borderRadius: 6, alignItems: 'center', justifyContent: 'center', gap: 4 },
  muhurRozet: { flexDirection: 'row', alignItems: 'center', gap: 12, borderWidth: 2, borderRadius: 8, paddingHorizontal: 22, height: 64 },
  ozetTablo: { borderWidth: 1, borderColor: R.cizgi, borderRadius: 6 },
  ozetSatir: { flexDirection: 'row', justifyContent: 'space-between', paddingHorizontal: 12, paddingVertical: 9, borderBottomWidth: 1, borderBottomColor: R.cizgi },
});
