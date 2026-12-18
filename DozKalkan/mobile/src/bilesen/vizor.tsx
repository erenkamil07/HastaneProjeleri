import { CameraView, useCameraPermissions } from 'expo-camera';
import { useRef, useState } from 'react';
import { Modal, Platform, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { etiket, F, mono, R, SURE, yazi } from '../tema';
import { Ikon } from './ikon';
import { dokun } from './temel';

export interface SimSecenek { baslik: string; alt: string; deger: string; vurgu?: string }

const PENCERE = { g: 260, y: 156 };
const KOSE = 22;

/**
 * Tarama vizörü (expo-camera): %65 maske, 260×156 pencere, 2 px köşe braketleri, üstte adım başlığı, altta canlı
 * ayrıştırma şeridi. Hatalı okumada braketler 150 ms kehribar titrer. Kamerasız ortam (web önizleme, emülatör)
 * için "Simüle Barkod" çekmecesi aynı onOku yolunu kullanır.
 */
export function Vizor({ adim, ipucu, onOku, secenekler, serit }: {
  adim: string;
  ipucu: string;
  /** Hata mesajı döndürürse okuma reddedilir. */
  onOku: (metin: string) => string | null;
  secenekler: SimSecenek[];
  serit: (sonOkuma: string | null) => [string, string][];
}) {
  const [izin, izinIste] = useCameraPermissions();
  const [titresim, setTitresim] = useState(false);
  const [hata, setHata] = useState<string | null>(null);
  const [son, setSon] = useState<string | null>(null);
  const [cekmece, setCekmece] = useState(false);
  const kilit = useRef<{ metin: string; an: number } | null>(null);

  const oku = (metin: string) => {
    const an = Date.now();
    if (kilit.current && kilit.current.metin === metin && an - kilit.current.an < 2000) return;
    kilit.current = { metin, an };
    setSon(metin);
    const h = onOku(metin);
    setHata(h);
    if (h) {
      dokun.uyari();
      setTitresim(true);
      setTimeout(() => setTitresim(false), SURE.titresim);
    } else dokun.hafif();
  };

  const kameraVar = Platform.OS !== 'web' && izin?.granted;
  const koseRenk = titresim ? R.uyari : hata ? R.uyari : R.imza;
  const alanlar = serit(son);

  return (
    <View style={{ flex: 1 }}>
      <View style={st.adim}>
        <Text style={[mono(12, R.imza, true), { flexShrink: 0 }]} numberOfLines={1}>{adim}</Text>
        <Text style={[yazi(13, R.ikincil), { flex: 1 }]} numberOfLines={1}>{ipucu}</Text>
      </View>

      <View style={st.sahne}>
        {kameraVar ? (
          <CameraView style={StyleSheet.absoluteFill} facing="back"
            barcodeScannerSettings={{ barcodeTypes: ['qr', 'datamatrix'] }}
            onBarcodeScanned={(r) => oku(r.data)} />
        ) : (
          <View style={[StyleSheet.absoluteFill, st.kamerasiz]}>
            {Platform.OS !== 'web' && izin && !izin.granted && (
              <Pressable onPress={izinIste} style={st.izin}><Text style={etiket(R.imza)}>KAMERA İZNİ VER</Text></Pressable>
            )}
          </View>
        )}
        {/* %65 maske: pencere dışı dört şerit */}
        <View pointerEvents="none" style={StyleSheet.absoluteFill}>
          <View style={[st.maske, { flex: 1 }]} />
          <View style={{ flexDirection: 'row', height: PENCERE.y }}>
            <View style={[st.maske, { flex: 1 }]} />
            <View style={{ width: PENCERE.g, height: PENCERE.y }}>
              {(['sol-ust', 'sag-ust', 'sol-alt', 'sag-alt'] as const).map((k) => (
                <View key={k} style={[st.kose, {
                  borderColor: koseRenk,
                  ...(k.includes('ust') ? { top: 0, borderTopWidth: 2 } : { bottom: 0, borderBottomWidth: 2 }),
                  ...(k.includes('sol') ? { left: 0, borderLeftWidth: 2 } : { right: 0, borderRightWidth: 2 }),
                }]} />
              ))}
              {!kameraVar && (
                <View style={st.pencereIci}>
                  <Ikon ad="tara" boy={28} renk={R.soluk} />
                  <Text style={[yazi(12, R.soluk), { textAlign: 'center' }]}>
                    {Platform.OS === 'web' ? 'Web önizlemede kamera yok —\nSİMÜLE BARKOD ile okutun' : 'Kamera bekleniyor'}
                  </Text>
                </View>
              )}
            </View>
            <View style={[st.maske, { flex: 1 }]} />
          </View>
          <View style={[st.maske, { flex: 1 }]} />
        </View>
      </View>

      {/* Canlı ayrıştırma şeridi */}
      <View style={[st.serit, hata && { borderTopColor: R.uyari }]}>
        {hata ? (
          <View style={{ flexDirection: 'row', gap: 8, alignItems: 'center' }}>
            <Ikon ad="ucgen" boy={16} renk={R.uyari} />
            <Text style={[yazi(13, R.uyari, F.m), { flex: 1 }]}>{hata}</Text>
          </View>
        ) : alanlar.length ? (
          <View style={{ flexDirection: 'row', flexWrap: 'wrap', columnGap: 14, rowGap: 4 }}>
            {alanlar.map(([ai, d]) => (
              <Text key={ai} style={mono(12, R.metin)}><Text style={{ color: R.imza }}>({ai})</Text>{d}</Text>
            ))}
          </View>
        ) : (
          <Text style={mono(12, R.soluk)}>— okuma bekleniyor —</Text>
        )}
      </View>

      <Pressable onPress={() => setCekmece(true)} style={st.simBtn} accessibilityRole="button">
        <Ikon ad="barkod" boy={16} renk={R.ikincil} />
        <Text style={etiket(R.ikincil)}>SİMÜLE BARKOD</Text>
      </Pressable>

      <SimCekmece acik={cekmece} kapat={() => setCekmece(false)} secenekler={secenekler}
        sec={(d) => { setCekmece(false); setTimeout(() => oku(d), 120); }} />
    </View>
  );
}

function SimCekmece({ acik, kapat, secenekler, sec }: { acik: boolean; kapat: () => void; secenekler: SimSecenek[]; sec: (d: string) => void }) {
  const [elle, setElle] = useState('');
  const alt = useSafeAreaInsets().bottom;
  return (
    <Modal visible={acik} transparent animationType="slide" onRequestClose={kapat}>
      <Pressable style={st.perde} onPress={kapat} />
      <View style={[st.cekmece, { paddingBottom: alt + 12 }]}>
        <View style={st.tutamac} />
        <Text style={[etiket(), { paddingHorizontal: 16, marginBottom: 6 }]}>Simüle barkod · etiket listesi</Text>
        <ScrollView style={{ maxHeight: 380 }}>
          {secenekler.map((o) => (
            <Pressable key={o.deger + o.baslik} onPress={() => sec(o.deger)} style={({ pressed }) => [st.secenek, pressed && { backgroundColor: R.yuksek }]}>
              <View style={{ flex: 1 }}>
                <Text style={yazi(15, R.metin, F.m)} numberOfLines={1}>{o.baslik}</Text>
                <Text style={mono(11, R.ikincil)} numberOfLines={1}>{o.alt}</Text>
              </View>
              {o.vurgu && <Text style={[etiket(o.vurgu === 'Uygun kutu' ? R.ikincil : R.uyari), { fontSize: 10 }]}>{o.vurgu}</Text>}
            </Pressable>
          ))}
        </ScrollView>
        <View style={st.elle}>
          <TextInput value={elle} onChangeText={setElle} placeholder="Ham metin yapıştır (GS için <GS>)" placeholderTextColor={R.soluk}
            style={[mono(13), { flex: 1, paddingVertical: 10 }]} autoCapitalize="none" autoCorrect={false} />
          <Pressable onPress={() => elle.trim() && sec(elle.trim())} hitSlop={8}><Text style={etiket(R.imza)}>OKUT</Text></Pressable>
        </View>
      </View>
    </Modal>
  );
}

const st = StyleSheet.create({
  adim: { height: 40, paddingHorizontal: 16, justifyContent: 'center', borderBottomWidth: 1, borderBottomColor: R.cizgi, flexDirection: 'row', alignItems: 'center', gap: 12 },
  sahne: { height: 330, backgroundColor: '#05070B', overflow: 'hidden' },
  kamerasiz: { backgroundColor: '#05070B', alignItems: 'center', justifyContent: 'flex-end', paddingBottom: 12 },
  izin: { borderWidth: 1, borderColor: R.imza, paddingHorizontal: 12, paddingVertical: 8, borderRadius: 4 },
  maske: { backgroundColor: 'rgba(11,15,23,0.65)' },
  kose: { position: 'absolute', width: KOSE, height: KOSE },
  pencereIci: { ...StyleSheet.absoluteFill, alignItems: 'center', justifyContent: 'center', gap: 6 },
  serit: { minHeight: 52, paddingHorizontal: 16, paddingVertical: 12, borderTopWidth: 2, borderTopColor: R.cizgi, backgroundColor: R.yuzey, justifyContent: 'center' },
  simBtn: { flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 8, height: 44, borderBottomWidth: 1, borderBottomColor: R.cizgi },
  perde: { flex: 1, backgroundColor: 'rgba(0,0,0,0.5)' },
  cekmece: { backgroundColor: R.yuzey, borderTopWidth: 1, borderTopColor: R.cizgi, paddingTop: 8 },
  tutamac: { alignSelf: 'center', width: 36, height: 4, borderRadius: 2, backgroundColor: R.cizgi, marginBottom: 10 },
  secenek: { flexDirection: 'row', alignItems: 'center', gap: 10, paddingHorizontal: 16, paddingVertical: 11, borderBottomWidth: 1, borderBottomColor: R.cizgi },
  elle: { flexDirection: 'row', alignItems: 'center', gap: 12, marginHorizontal: 16, marginTop: 10, borderWidth: 1, borderColor: R.cizgi, borderRadius: 6, paddingHorizontal: 12 },
});
