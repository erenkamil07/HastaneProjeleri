import { useEffect, useRef } from 'react';
import { Animated, Platform, StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { ENGEL_BASLIK } from '../alan/besDogru';
import { EGRI, etiket, F, mono, R, SURE, yazi } from '../tema';
import { Ikon, Sekizgen, type IkonAdi } from './ikon';
import { dokun, EylemButonu } from './temel';

const IKON: Record<string, IkonAdi> = {
  ALERJI: 'ucgen', SKT_GECTI: 'takvim', GERI_CAGRILI: 'carpi', YANLIS_HASTA: 'bileklik', YANLIS_ILAC: 'barkod',
  ORDER_DEGISTI: 'senkron', ESKI_ORDER: 'senkron', ORDER_IPTAL: 'carpi', YANLIS_YOL: 'yol', ZATEN_UYGULANDI: 'muhur',
  COK_ERKEN: 'saat', ONAY_GECERSIZ: 'qr', MUKERRER: 'muhur',
};

/**
 * Engel ekranı: üç ayrı sinyal (sekizgen DUR çerçevesi + ikon, tek kelimelik başlık, hata titreşimi); renk tek
 * başına taşımaz. "Devam et" yok — yalnızca listeye dönmek ya da (ilaç kaynaklıysa) başka kutu okutmak.
 */
export function EngelEkrani({ kod, mesaj, ayrinti, onListe, onYeniden, yenidenMetni = 'BAŞKA KUTU OKUT' }: {
  kod: string; mesaj: string; ayrinti?: [string, string][]; onListe: () => void; onYeniden?: () => void; yenidenMetni?: string;
}) {
  const ins = useSafeAreaInsets();
  const a = useRef(new Animated.Value(0)).current;
  useEffect(() => {
    dokun.hata();
    Animated.timing(a, { toValue: 1, duration: SURE.adim, easing: EGRI, useNativeDriver: Platform.OS !== 'web' }).start();
  }, [a]);
  const baslik = ENGEL_BASLIK[kod] ?? kod.replaceAll('_', ' ');
  return (
    <Animated.View style={[StyleSheet.absoluteFill, st.kok, { paddingTop: ins.top, paddingBottom: ins.bottom + 16, opacity: a }]}
      accessibilityRole="alert" accessibilityLabel={`Engel: ${baslik}. ${mesaj}`}>
      <View style={st.bant}>
        <Ikon ad="kilit" boy={16} renk={R.zemin} kalinlik={2.25} />
        <Text style={[etiket(R.zemin), { fontSize: 12 }]}>ENGEL · UYGULAMA DURDURULDU</Text>
      </View>
      <Animated.View style={[st.orta, { transform: [{ scale: a.interpolate({ inputRange: [0, 1], outputRange: [0.96, 1] }) }] }]}>
        <View style={{ width: 132, height: 132, alignItems: 'center', justifyContent: 'center' }}>
          <View style={StyleSheet.absoluteFill}><Sekizgen boy={132} /></View>
          <Ikon ad={IKON[kod] ?? 'carpi'} boy={48} renk={R.engel} kalinlik={2.25} />
        </View>
        <Text style={st.baslik}>{baslik}</Text>
        <Text style={[yazi(16, R.metin, F.m), { textAlign: 'center', lineHeight: 23, maxWidth: 330 }]}>{mesaj}</Text>
        {ayrinti && (
          <View style={st.ayrinti}>
            {ayrinti.map(([e, d]) => (
              <View key={e} style={st.ayrintiSatir}>
                <Text style={[etiket(), { fontSize: 10 }]}>{e}</Text>
                <Text style={mono(12, R.metin)} numberOfLines={1}>{d}</Text>
              </View>
            ))}
          </View>
        )}
        <Text style={mono(11, R.soluk)}>KOD {kod}</Text>
      </Animated.View>
      <View style={{ paddingHorizontal: 16, gap: 10 }}>
        {onYeniden && <EylemButonu metin={yenidenMetni} ikon="barkod" onPress={onYeniden} renk={R.ikincil} />}
        <EylemButonu metin="LİSTEYE DÖN" ikon="liste" onPress={onListe} ikincil />
      </View>
    </Animated.View>
  );
}

const st = StyleSheet.create({
  kok: { backgroundColor: '#120B10', zIndex: 50 },
  bant: { height: 40, backgroundColor: R.engel, flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 8 },
  orta: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: 16, paddingHorizontal: 24 },
  baslik: { fontFamily: F.b, fontSize: 32, letterSpacing: 2.5, color: R.engel, textAlign: 'center' },
  ayrinti: { alignSelf: 'stretch', borderWidth: 1, borderColor: '#4A2028', borderRadius: 6, marginTop: 4 },
  ayrintiSatir: { flexDirection: 'row', justifyContent: 'space-between', gap: 12, paddingHorizontal: 12, paddingVertical: 8, borderBottomWidth: 1, borderBottomColor: '#2A1A20' },
});
