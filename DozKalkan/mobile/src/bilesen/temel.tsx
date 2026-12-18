import { router } from 'expo-router';
import * as Haptics from 'expo-haptics';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Animated, Platform, Pressable, StyleSheet, Text, View, type ViewStyle } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useDurum } from '../durum';
import { EGRI, etiket, F, mono, OLCU, R, SURE, yazi } from '../tema';
import { Ikon, KalkanIsareti, type IkonAdi } from './ikon';

export const dokun = {
  hafif: () => Platform.OS !== 'web' && Haptics.impactAsync(Haptics.ImpactFeedbackStyle.Light).catch(() => {}),
  basari: () => Platform.OS !== 'web' && Haptics.notificationAsync(Haptics.NotificationFeedbackType.Success).catch(() => {}),
  uyari: () => Platform.OS !== 'web' && Haptics.notificationAsync(Haptics.NotificationFeedbackType.Warning).catch(() => {}),
  hata: () => Platform.OS !== 'web' && Haptics.notificationAsync(Haptics.NotificationFeedbackType.Error).catch(() => {}),
};

export function Logo({ boy = 24 }: { boy?: number }) {
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
      <KalkanIsareti boy={Math.round(boy * 0.85)} />
      <Text style={yazi(boy, R.metin, F.sb, { letterSpacing: -0.4 })}>
        Doz<Text style={{ color: R.imza }}>Kalkan</Text>
      </Text>
    </View>
  );
}

/** Her ekranın üstündeki 28 px telemetri şeridi: bağlantı, kuyruk, çakışma. Asla "senkron" yalanı söylemez. */
export function TelemetriSeridi() {
  const { cevrimici, bekleyen, karantina, senkronda, cihaz } = useDurum();
  const nabiz = useRef(new Animated.Value(1)).current;
  useEffect(() => {
    if (cevrimici) { nabiz.setValue(1); return; }
    const a = Animated.loop(Animated.sequence([
      Animated.timing(nabiz, { toValue: 0.3, duration: 700, useNativeDriver: Platform.OS !== 'web' }),
      Animated.timing(nabiz, { toValue: 1, duration: 700, useNativeDriver: Platform.OS !== 'web' }),
    ]));
    a.start();
    return () => a.stop();
  }, [cevrimici, nabiz]);
  const renk = cevrimici ? R.onay : R.uyari;
  return (
    <Pressable onPress={() => router.navigate('/senkron')} style={s.telemetri} accessibilityRole="button"
      accessibilityLabel={`${cevrimici ? 'Çevrimiçi' : 'Çevrimdışı'}, kuyrukta ${bekleyen}, çakışma ${karantina}`}>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 6 }}>
        <Animated.View style={[s.nokta, { backgroundColor: renk, opacity: nabiz }]} />
        <Text style={mono(11, renk, true)}>{cevrimici ? (senkronda ? 'ONLINE · SENKRON…' : 'ONLINE') : 'OFFLINE · YEREL KUYRUK'}</Text>
      </View>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10 }}>
        <Text style={mono(11, R.ikincil)}>{cihaz}</Text>
        <Text style={mono(11, bekleyen ? R.uyari : R.ikincil, bekleyen > 0)}>KUYRUK: {bekleyen}</Text>
        {karantina > 0 && (
          <View style={s.cakisma}><Text style={mono(11, R.engel, true)}>ÇAKIŞMA: {karantina}</Text></View>
        )}
      </View>
    </Pressable>
  );
}

export function Ekran({ children, telemetri = true, style }: { children: ReactNode; telemetri?: boolean; style?: ViewStyle }) {
  const ust = useSafeAreaInsets().top;
  return (
    <View style={[{ flex: 1, backgroundColor: R.zemin, paddingTop: ust }, style]}>
      {telemetri && <TelemetriSeridi />}
      {children}
    </View>
  );
}

export function Baslik({ ust, baslik, sag, geri }: { ust?: string; baslik: string; sag?: ReactNode; geri?: boolean }) {
  return (
    <View style={s.baslik}>
      {geri && (
        <Pressable onPress={() => (router.canGoBack() ? router.back() : router.navigate('/servis'))} hitSlop={12} style={{ marginRight: 10 }}
          accessibilityRole="button" accessibilityLabel="Geri">
          <Ikon ad="geri" boy={22} renk={R.ikincil} />
        </Pressable>
      )}
      <View style={{ flex: 1 }}>
        {ust && <Text style={etiket()}>{ust}</Text>}
        <Text style={yazi(22, R.metin, F.sb, { letterSpacing: -0.3 })} numberOfLines={1}>{baslik}</Text>
      </View>
      {sag}
    </View>
  );
}

export function Rozet({ metin, renk, dolu = false, ortala }: { metin: string; renk: string; dolu?: boolean; ortala?: boolean }) {
  return (
    <View style={[s.rozet, { borderColor: renk, backgroundColor: dolu ? renk : 'transparent' }, ortala && { alignSelf: 'center' }]}>
      <Text style={[etiket(dolu ? R.zemin : renk), { fontSize: 10, letterSpacing: 0.8 }]}>{metin}</Text>
    </View>
  );
}

/** 56 px tam genişlik eylem butonu. */
export function EylemButonu({ metin, ikon, onPress, renk = R.imza, pasif, ikincil }: {
  metin: string; ikon?: IkonAdi; onPress: () => void; renk?: string; pasif?: boolean; ikincil?: boolean;
}) {
  return (
    <Pressable onPress={() => { if (!pasif) { dokun.hafif(); onPress(); } }} disabled={pasif}
      style={({ pressed }) => [s.eylem, ikincil ? { borderColor: R.cizgi, backgroundColor: 'transparent' } : { borderColor: renk, backgroundColor: renk + '1A' },
        pasif && { opacity: 0.35 }, pressed && { opacity: 0.7 }]}
      accessibilityRole="button" accessibilityState={{ disabled: !!pasif }}>
      {ikon && <Ikon ad={ikon} boy={20} renk={ikincil ? R.ikincil : renk} />}
      <Text style={[etiket(ikincil ? R.ikincil : renk), { fontSize: 13 }]}>{metin}</Text>
    </Pressable>
  );
}

/**
 * Basılı tut → işle (650 ms). Yanlışlıkla dokunmayla kayıt açılmaz; dolum çubuğu bırakılınca geri sarılır.
 */
export function BasiliTutButonu({ metin, onTamam, renk = R.onay, pasif }: { metin: string; onTamam: () => void; renk?: string; pasif?: boolean }) {
  const dolum = useRef(new Animated.Value(0)).current;
  const [basili, setBasili] = useState(false);
  const anim = useRef<Animated.CompositeAnimation | null>(null);
  const basla = () => {
    if (pasif) return;
    setBasili(true);
    dokun.hafif();
    anim.current = Animated.timing(dolum, { toValue: 1, duration: SURE.basiliTut, easing: EGRI, useNativeDriver: false });
    anim.current.start(({ finished }) => {
      if (finished) { dokun.basari(); onTamam(); dolum.setValue(0); setBasili(false); }
    });
  };
  const birak = () => {
    anim.current?.stop();
    setBasili(false);
    Animated.timing(dolum, { toValue: 0, duration: 160, useNativeDriver: false }).start();
  };
  const genislik = dolum.interpolate({ inputRange: [0, 1], outputRange: ['0%', '100%'] });
  return (
    <Pressable onPressIn={basla} onPressOut={birak} disabled={pasif} accessibilityRole="button" accessibilityHint="Kaydetmek için basılı tutun"
      style={[s.eylem, { borderColor: pasif ? R.cizgi : renk, overflow: 'hidden' }, pasif && { opacity: 0.4 }]}>
      <Animated.View style={[StyleSheet.absoluteFill, { width: genislik, backgroundColor: renk + '40' }]} />
      <Ikon ad={pasif ? 'kilit' : 'muhur'} boy={20} renk={pasif ? R.ikincil : renk} />
      <Text style={[etiket(pasif ? R.ikincil : renk), { fontSize: 13 }]}>{basili ? 'BIRAKMA…' : metin}</Text>
    </Pressable>
  );
}

export function Cizgi({ style }: { style?: ViewStyle }) {
  return <View style={[{ height: 1, backgroundColor: R.cizgi }, style]} />;
}

export function Bos({ ikon, metin, alt }: { ikon: IkonAdi; metin: string; alt?: string }) {
  return (
    <View style={{ alignItems: 'center', paddingVertical: 48, gap: 10 }}>
      <Ikon ad={ikon} boy={32} renk={R.soluk} />
      <Text style={yazi(15, R.ikincil, F.m)}>{metin}</Text>
      {alt && <Text style={[yazi(13, R.soluk), { textAlign: 'center', maxWidth: 280 }]}>{alt}</Text>}
    </View>
  );
}

export const s = StyleSheet.create({
  telemetri: {
    height: OLCU.telemetri, flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between',
    paddingHorizontal: 14, backgroundColor: R.yuzey, borderBottomWidth: 1, borderBottomColor: R.cizgi,
  },
  nokta: { width: 7, height: 7, borderRadius: 4 },
  cakisma: { borderWidth: 1, borderColor: R.engel, paddingHorizontal: 5, paddingVertical: 1, borderRadius: 3 },
  baslik: { flexDirection: 'row', alignItems: 'center', paddingHorizontal: 16, paddingTop: 14, paddingBottom: 12 },
  rozet: { borderWidth: 1, borderRadius: 3, paddingHorizontal: 6, paddingVertical: 2, alignSelf: 'flex-start' },
  eylem: {
    height: OLCU.eylem, borderWidth: 1.5, borderRadius: 6, flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 10,
  },
});
