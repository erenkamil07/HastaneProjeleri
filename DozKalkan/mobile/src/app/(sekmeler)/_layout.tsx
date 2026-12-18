import { Redirect, Tabs } from 'expo-router';
import { Pressable, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { Ikon, type IkonAdi } from '../../bilesen/ikon';
import { dokun } from '../../bilesen/temel';
import { useDurum } from '../../durum';
import { etiket, OLCU, R } from '../../tema';

const SEKMELER: Record<string, { baslik: string; ikon: IkonAdi; hemsire?: boolean }> = {
  servis: { baslik: 'Servis', ikon: 'liste' },
  tara: { baslik: 'Tara', ikon: 'tara', hemsire: true },
  senkron: { baslik: 'Senkron', ikon: 'senkron' },
  onay: { baslik: 'Onay QR', ikon: 'qr', hemsire: true },
};

export default function SekmeDuzeni() {
  const { oturum, bekleyen, karantina } = useDurum();
  const alt = useSafeAreaInsets().bottom;
  if (!oturum) return <Redirect href="/" />;
  const hemsire = oturum.rol === 'Hemsire';
  return (
    <Tabs
      screenOptions={{ headerShown: false, sceneStyle: { backgroundColor: R.zemin } }}
      tabBar={({ state, navigateToTab }) => (
        <View style={{ flexDirection: 'row', height: OLCU.tabBar + alt, paddingBottom: alt, backgroundColor: R.yuzey, borderTopWidth: 1, borderTopColor: R.cizgi }}>
          {state.routes.map((r, i) => {
            const t = SEKMELER[r.name];
            if (!t || (t.hemsire && !hemsire)) return null;
            const aktif = state.index === i;
            const tara = r.name === 'tara';
            const renk = aktif ? (tara ? R.imza : R.metin) : R.soluk;
            const sayi = r.name === 'senkron' ? bekleyen + karantina : 0;
            return (
              <Pressable key={r.key} style={{ flex: 1, alignItems: 'center', justifyContent: 'center', gap: 3 }}
                accessibilityRole="tab" accessibilityState={{ selected: aktif }} accessibilityLabel={t.baslik}
                onPress={() => { dokun.hafif(); navigateToTab(r.key); }}>
                {tara && <View style={{ position: 'absolute', top: -1, left: '22%', right: '22%', height: 3, backgroundColor: R.imza }} />}
                <View>
                  <Ikon ad={t.ikon} boy={22} renk={tara ? R.imza : renk} />
                  {sayi > 0 && (
                    <View style={{ position: 'absolute', top: -4, right: -10, minWidth: 16, height: 16, borderRadius: 8, paddingHorizontal: 3, alignItems: 'center', justifyContent: 'center', backgroundColor: karantina ? R.engel : R.uyari }}>
                      <Text style={{ fontSize: 10, color: R.zemin, fontWeight: '700' }}>{sayi}</Text>
                    </View>
                  )}
                </View>
                <Text style={[etiket(tara ? R.imza : renk), { fontSize: 10, letterSpacing: 0.6 }]}>{t.baslik}</Text>
              </Pressable>
            );
          })}
        </View>
      )}>
      <Tabs.Screen name="servis" />
      <Tabs.Screen name="tara" />
      <Tabs.Screen name="senkron" />
      <Tabs.Screen name="onay" />
    </Tabs>
  );
}
