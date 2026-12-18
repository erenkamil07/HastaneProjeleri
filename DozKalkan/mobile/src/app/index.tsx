import { Redirect } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { sunucu } from '../api';
import { Ikon } from '../bilesen/ikon';
import { Cizgi, dokun, EylemButonu, Logo } from '../bilesen/temel';
import { kv } from '../depo/kv';
import { DEMO_SIFRE, useDurum } from '../durum';
import { etiket, F, mono, R, yazi } from '../tema';

const KULLANICILAR = [
  { ad: 'elif', adSoyad: 'Elif Aydın', rol: 'HEMŞİRE · DAHİLİYE 3' },
  { ad: 'burak', adSoyad: 'Burak Koç', rol: 'HEMŞİRE · DAHİLİYE 3' },
  { ad: 'murat', adSoyad: 'Dr. Murat Öztürk', rol: 'HEKİM · SALT OKUNUR' },
  { ad: 'sevgi', adSoyad: 'Sevgi Yıldız', rol: 'SORUMLU HEMŞİRE · KALİTE' },
];

export default function Giris() {
  const { oturum, giris, cihaz } = useDurum();
  const [secili, setSecili] = useState('elif');
  const [bekle, setBekle] = useState(false);
  const [hata, setHata] = useState<string | null>(null);
  const [adres, setAdres] = useState(sunucu());
  const [ayar, setAyar] = useState(false);
  const ins = useSafeAreaInsets();

  if (oturum) return <Redirect href="/servis" />;

  const gir = async () => {
    setBekle(true);
    setHata(null);
    kv.yaz('sunucu', adres.trim().replace(/\/$/, ''));
    try { await giris(secili); } catch (e) { dokun.hata(); setHata((e as Error).message === 'Aborted' ? 'Sunucuya ulaşılamadı.' : (e as Error).message); }
    finally { setBekle(false); }
  };

  return (
    <View style={[st.kok, { paddingTop: ins.top + 40, paddingBottom: ins.bottom + 16 }]}>
      <View style={{ paddingHorizontal: 20 }}>
        <Logo boy={28} />
        <Text style={[yazi(14, R.ikincil), { marginTop: 10, lineHeight: 20 }]}>
          Başucu kapalı döngü ilaç uygulama. Bileklik → karekod → 5 doğru → mühür.
        </Text>
      </View>

      <View style={{ marginTop: 36 }}>
        <Text style={[etiket(), { paddingHorizontal: 20, marginBottom: 8 }]}>Demo kullanıcı</Text>
        <Cizgi />
        {KULLANICILAR.map((k) => {
          const aktif = k.ad === secili;
          return (
            <View key={k.ad}>
              <Pressable onPress={() => { dokun.hafif(); setSecili(k.ad); }} accessibilityRole="radio" accessibilityState={{ selected: aktif }}
                style={[st.satir, aktif && { backgroundColor: R.yuksek }]}>
                <View style={[st.serit, { backgroundColor: aktif ? R.imza : 'transparent' }]} />
                <Ikon ad="kullanici" boy={20} renk={aktif ? R.imza : R.soluk} />
                <View style={{ flex: 1 }}>
                  <Text style={yazi(16, R.metin, F.sb)}>{k.adSoyad}</Text>
                  <Text style={[etiket(aktif ? R.imza : R.ikincil), { marginTop: 2 }]}>{k.rol}</Text>
                </View>
                <View style={st.demo}><Text style={mono(10, R.ikincil)}>DEMO</Text></View>
              </Pressable>
              <Cizgi />
            </View>
          );
        })}
      </View>

      <View style={{ flex: 1 }} />

      <View style={{ paddingHorizontal: 20, gap: 12 }}>
        {hata && (
          <View style={st.hata}><Ikon ad="ucgen" boy={16} renk={R.engel} /><Text style={[yazi(13, R.engel), { flex: 1 }]}>{hata}</Text></View>
        )}
        {ayar ? (
          <View style={st.adres}>
            <Text style={etiket()}>Sunucu</Text>
            <TextInput value={adres} onChangeText={setAdres} autoCapitalize="none" autoCorrect={false} style={[mono(13), { flex: 1, paddingVertical: 8 }]} />
          </View>
        ) : (
          <Pressable onPress={() => setAyar(true)}>
            <Text style={mono(11, R.soluk)}>{adres} · {cihaz} · şifre {DEMO_SIFRE.replace(/./g, '•')}</Text>
          </Pressable>
        )}
        {bekle ? (
          <View style={[st.yukleniyor]}><ActivityIndicator color={R.imza} /></View>
        ) : (
          <EylemButonu metin="GİRİŞ YAP" ikon="kalkan" onPress={gir} />
        )}
      </View>
    </View>
  );
}

const st = StyleSheet.create({
  kok: { flex: 1, backgroundColor: R.zemin },
  satir: { height: 64, flexDirection: 'row', alignItems: 'center', gap: 14, paddingRight: 20, paddingLeft: 17 },
  serit: { position: 'absolute', left: 0, top: 0, bottom: 0, width: 3 },
  demo: { borderWidth: 1, borderColor: R.cizgi, borderRadius: 3, paddingHorizontal: 5, paddingVertical: 1 },
  hata: { flexDirection: 'row', gap: 8, alignItems: 'center', borderWidth: 1, borderColor: R.engel, borderRadius: 6, padding: 10 },
  adres: { flexDirection: 'row', alignItems: 'center', gap: 10, borderWidth: 1, borderColor: R.cizgi, borderRadius: 6, paddingHorizontal: 12 },
  yukleniyor: { height: 56, alignItems: 'center', justifyContent: 'center' },
});
