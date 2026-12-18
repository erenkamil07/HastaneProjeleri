import { useEffect, useRef } from 'react';
import { Animated, Easing, Platform, StyleSheet, Text, View } from 'react-native';
import type { Adim, Kontrol } from '../alan/besDogru';
import { EGRI, etiket, F, R, SURE, yazi } from '../tema';
import { Ikon } from './ikon';
import { dokun } from './temel';

export type SeritDurumu = 'kilitli' | 'dogruluyor' | 'gecti' | 'isaretli' | 'engel';

const ADIM_ADI: Record<Adim, string> = { Hasta: '1 · HASTA', Ilac: '2 · İLAÇ', Doz: '3 · DOZ', Yol: '4 · YOL', Zaman: '5 · ZAMAN' };
const RENK: Record<SeritDurumu, string> = { kilitli: R.cizgi, dogruluyor: R.imza, gecti: R.onay, isaretli: R.uyari, engel: R.engel };
const native = Platform.OS !== 'web';

export const seritDurumu = (k: Kontrol): SeritDurumu => (k.durum === 'Gecti' ? 'gecti' : k.durum === 'Uyari' ? 'isaretli' : 'engel');

/**
 * Beş doğrunun bir şeridi (60 px). kilitli → doğruluyor (120 ms tarama çizgisi) → geçti / işaretli / engel.
 * Açılış 180 ms cubic-bezier(0.2, 0.9, 0.3, 1) + hafif dokunsal tık.
 */
export function KontrolSeridi({ adim, kontrol, durum }: { adim: Adim; kontrol: Kontrol | null; durum: SeritDurumu }) {
  const acilis = useRef(new Animated.Value(durum === 'kilitli' ? 0 : 1)).current;
  const tarama = useRef(new Animated.Value(0)).current;
  const genislik = useRef(0);

  useEffect(() => {
    if (durum === 'dogruluyor') {
      tarama.setValue(0);
      Animated.timing(tarama, { toValue: 1, duration: SURE.tarama, easing: Easing.linear, useNativeDriver: native }).start();
    }
    if (durum !== 'kilitli') {
      Animated.timing(acilis, { toValue: 1, duration: SURE.adim, easing: EGRI, useNativeDriver: native }).start();
      if (durum !== 'dogruluyor') dokun.hafif();
    }
  }, [durum, acilis, tarama]);

  const renk = RENK[durum];
  const kilitli = durum === 'kilitli';
  return (
    <View style={[st.serit, { borderColor: kilitli ? R.cizgi : durum === 'dogruluyor' ? R.imza : R.cizgi, backgroundColor: kilitli ? 'transparent' : R.yuzey }]}
      onLayout={(e) => { genislik.current = e.nativeEvent.layout.width; }}
      accessibilityLabel={`${ADIM_ADI[adim]}: ${kilitli ? 'kilitli' : kontrol?.mesaj ?? 'doğrulanıyor'}`}>
      {!kilitli && durum !== 'dogruluyor' && <View style={[st.solBar, { backgroundColor: renk }]} />}
      {durum === 'dogruluyor' && (
        <Animated.View style={[st.taramaCizgisi, { transform: [{ translateX: tarama.interpolate({ inputRange: [0, 1], outputRange: [0, 360] }) }] }]} />
      )}
      <View style={st.ikon}>
        <Ikon ad={kilitli ? 'kilit' : durum === 'gecti' ? 'tik' : durum === 'engel' ? 'carpi' : durum === 'isaretli' ? 'ucgen' : 'tara'}
          boy={18} renk={kilitli ? R.soluk : renk} kalinlik={durum === 'gecti' || durum === 'engel' ? 2.25 : 1.75} />
      </View>
      <Animated.View style={{ flex: 1, opacity: kilitli ? 0.5 : acilis, transform: [{ translateY: acilis.interpolate({ inputRange: [0, 1], outputRange: [6, 0] }) }] }}>
        <Text style={[etiket(kilitli ? R.soluk : durum === 'dogruluyor' ? R.imza : renk), { fontSize: 10 }]}>
          {ADIM_ADI[adim]}{kontrol && !kilitli && durum !== 'dogruluyor' ? ` · ${kontrol.kod.replaceAll('_', ' ')}` : ''}
        </Text>
        <Text style={yazi(14, kilitli ? R.soluk : R.metin, F.m)} numberOfLines={2}>
          {kilitli ? 'Kilitli — önceki adım bekleniyor' : durum === 'dogruluyor' ? 'Doğrulanıyor…' : kontrol?.mesaj}
        </Text>
      </Animated.View>
    </View>
  );
}

const st = StyleSheet.create({
  serit: { minHeight: 60, flexDirection: 'row', alignItems: 'center', gap: 12, paddingHorizontal: 14, paddingVertical: 8, borderWidth: 1, borderRadius: 6, overflow: 'hidden' },
  solBar: { position: 'absolute', left: 0, top: 0, bottom: 0, width: 3 },
  taramaCizgisi: { position: 'absolute', top: 0, bottom: 0, left: 0, width: 2, backgroundColor: R.imza, opacity: 0.8 },
  ikon: { width: 24, alignItems: 'center' },
});
