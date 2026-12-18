import { router, useLocalSearchParams } from 'expo-router';
import { useMemo, useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { sayi, trSaat, yolAdi } from '../../alan/besDogru';
import { geriSayim, zamanDurumu } from '../../alan/zaman';
import { Ikon } from '../../bilesen/ikon';
import { Baslik, Bos, Ekran, EylemButonu, Rozet } from '../../bilesen/temel';
import { useDurum } from '../../durum';
import { useSimdi } from '../../kanca';
import { etiket, F, mono, R, yazi, ZAMAN_ETIKET, ZAMAN_RENK } from '../../tema';

export default function HastaDetay() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { paket, yerelUygulanan, oturum } = useDurum();
  const simdi = useSimdi(5000);
  const alt = useSafeAreaInsets().bottom;
  const hasta = paket?.hastalar.find((h) => h.id === Number(id));
  const dozlar = useMemo(() => (paket?.dozlar ?? []).filter((d) => d.hastaId === Number(id))
    .sort((a, b) => Date.parse(a.planlanan) - Date.parse(b.planlanan)), [paket, id]);
  const ilkBekleyen = dozlar.find((d) => d.durum === 'Bekliyor' && !yerelUygulanan.has(d.id));
  const [secili, setSecili] = useState<number | null>(null);
  const seciliDoz = dozlar.find((d) => d.id === (secili ?? ilkBekleyen?.id));
  const uygulanabilir = seciliDoz && seciliDoz.durum === 'Bekliyor' && !yerelUygulanan.has(seciliDoz.id) && oturum?.rol === 'Hemsire';

  if (!hasta) return <Ekran><Baslik geri baslik="Hasta" /><Bos ikon="kullanici" metin="Hasta pakette yok" /></Ekran>;

  return (
    <Ekran>
      <Baslik geri ust={`${hasta.yatak} · PROTOKOL ${hasta.protokolNo}`} baslik={hasta.adSoyad} />
      <View style={st.bilgi}>
        <Bilgi e="YAŞ" d={`${hasta.yas}`} />
        <Bilgi e="KİLO" d={`${hasta.kiloKg} kg`} />
        <Bilgi e="TANI" d={hasta.tani} genis />
      </View>
      <View style={st.alerji}>
        <Ikon ad={hasta.alerjiler.length ? 'ucgen' : 'tik'} boy={16} renk={hasta.alerjiler.length ? R.engel : R.soluk} />
        {hasta.alerjiler.length
          ? hasta.alerjiler.map((a) => <Rozet key={a} metin={`ALERJİ: ${a.toLocaleUpperCase('tr')}`} renk={R.engel} />)
          : <Text style={yazi(13, R.ikincil)}>Bilinen ilaç alerjisi yok</Text>}
      </View>

      <Text style={[etiket(), { paddingHorizontal: 16, paddingTop: 14, paddingBottom: 6 }]}>Bugünkü dozlar · {dozlar.length}</Text>
      <ScrollView contentContainerStyle={{ paddingBottom: 120 }}>
        {dozlar.map((d, i) => {
          const yerel = yerelUygulanan.has(d.id) && d.durum === 'Bekliyor';
          const durum = d.durum === 'Uygulandi' ? 'UYGULANDI' : d.durum === 'Iptal' ? 'IPTAL' : yerel ? 'KUYRUKTA' : zamanDurumu(Date.parse(d.planlanan), simdi);
          const renk = durum === 'KUYRUKTA' ? R.uyari : ZAMAN_RENK[durum];
          const aktif = d.id === seciliDoz?.id;
          const bitti = d.durum !== 'Bekliyor' || yerel;
          const order = paket?.orderlar.find((o) => o.id === d.orderId);
          return (
            <Pressable key={d.id} onPress={() => setSecili(d.id)} style={[st.zaman, aktif && { backgroundColor: R.yuksek }]}
              accessibilityRole="button" accessibilityState={{ selected: aktif }}>
              <View style={st.saatKolon}>
                <Text style={mono(14, bitti ? R.soluk : R.metin, true)}>{trSaat(Date.parse(d.planlanan))}</Text>
                {!bitti && <Text style={mono(10, renk)}>{geriSayim(Date.parse(d.planlanan), simdi)}</Text>}
              </View>
              <View style={st.eksen}>
                <View style={[st.eksenCizgi, i === 0 && { top: 26 }, i === dozlar.length - 1 && { bottom: '50%' }]} />
                <View style={[st.nokta, { borderColor: renk, backgroundColor: bitti ? renk : R.zemin }]}>
                  {d.durum === 'Uygulandi' && <Ikon ad="tik" boy={8} renk={R.zemin} kalinlik={3} />}
                </View>
              </View>
              <View style={[st.dozGovde, d.yuksekRiskli && { borderLeftColor: R.uyari, borderLeftWidth: 3, paddingLeft: 10 }]}>
                <Text style={yazi(15, bitti ? R.ikincil : R.metin, F.sb)} numberOfLines={1}>{d.ilac}</Text>
                <Text style={mono(12, R.ikincil)}>{sayi(d.doz)} {d.dozBirim} · {yolAdi(d.yol)} · v{d.orderSurum}</Text>
                <View style={{ flexDirection: 'row', gap: 6, marginTop: 2, flexWrap: 'wrap' }}>
                  <Rozet metin={durum === 'KUYRUKTA' ? 'KUYRUKTA · YEREL' : ZAMAN_ETIKET[durum]} renk={renk === R.cizgi ? R.soluk : renk} />
                  {d.yuksekRiskli && !bitti && <Rozet metin="YÜKSEK RİSK · ÇİFT ONAY" renk={R.uyari} />}
                </View>
                {d.uygulayan && <Text style={yazi(12, R.soluk)}>{d.uygulayan} · {d.uygulamaZamani ? trSaat(Date.parse(d.uygulamaZamani)) : ''}</Text>}
                {aktif && order?.not && <Text style={[yazi(12, R.ikincil), { fontStyle: 'italic' }]}>Hekim notu: {order.not}</Text>}
              </View>
            </Pressable>
          );
        })}
      </ScrollView>
      {uygulanabilir && (
        <View style={[st.eylemCubugu, { paddingBottom: alt + 12 }]}>
          <EylemButonu metin={`UYGULAMAYA BAŞLA · ${trSaat(Date.parse(seciliDoz.planlanan))}`} ikon="bileklik"
            onPress={() => router.push(`/uygula/${seciliDoz.id}`)} />
        </View>
      )}
    </Ekran>
  );
}

function Bilgi({ e, d, genis }: { e: string; d: string; genis?: boolean }) {
  return (
    <View style={[st.bilgiHucre, genis && { flex: 2 }]}>
      <Text style={[etiket(), { fontSize: 10 }]}>{e}</Text>
      <Text style={yazi(14, R.metin, F.m)} numberOfLines={1}>{d}</Text>
    </View>
  );
}

const st = StyleSheet.create({
  bilgi: { flexDirection: 'row', borderTopWidth: 1, borderBottomWidth: 1, borderColor: R.cizgi },
  bilgiHucre: { flex: 1, paddingHorizontal: 16, paddingVertical: 10, gap: 3, borderRightWidth: 1, borderRightColor: R.cizgi },
  alerji: { flexDirection: 'row', alignItems: 'center', gap: 8, paddingHorizontal: 16, paddingVertical: 10, borderBottomWidth: 1, borderBottomColor: R.cizgi, flexWrap: 'wrap' },
  zaman: { flexDirection: 'row', paddingRight: 16, minHeight: 84 },
  saatKolon: { width: 70, paddingTop: 16, alignItems: 'flex-end', gap: 2 },
  eksen: { width: 34, alignItems: 'center' },
  eksenCizgi: { position: 'absolute', top: 0, bottom: 0, width: 2, backgroundColor: R.cizgi },
  nokta: { marginTop: 18, width: 12, height: 12, borderRadius: 6, borderWidth: 2, alignItems: 'center', justifyContent: 'center' },
  dozGovde: { flex: 1, paddingVertical: 14, gap: 3, borderLeftWidth: 0, borderLeftColor: 'transparent' },
  eylemCubugu: { position: 'absolute', left: 0, right: 0, bottom: 0, paddingHorizontal: 16, paddingTop: 12, backgroundColor: R.yuzey, borderTopWidth: 1, borderTopColor: R.cizgi },
});
