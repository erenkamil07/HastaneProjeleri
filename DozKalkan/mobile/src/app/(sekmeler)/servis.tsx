import { router } from 'expo-router';
import { useMemo, useState } from 'react';
import { FlatList, Pressable, RefreshControl, StyleSheet, Text, View } from 'react-native';
import type { DozSatiri, PaketHasta } from '../../api';
import { geriSayim, zamanDurumu } from '../../alan/zaman';
import { Ikon } from '../../bilesen/ikon';
import { Baslik, Bos, Ekran, Logo, Rozet } from '../../bilesen/temel';
import { useDurum } from '../../durum';
import { useSimdi } from '../../kanca';
import { etiket, F, mono, OLCU, R, yazi, ZAMAN_ETIKET, ZAMAN_RENK } from '../../tema';

type Filtre = 'HEPSI' | 'BEKLIYOR' | 'ZAMANINDA' | 'GEC' | 'KACIRILDI';
const OZET: { k: Exclude<Filtre, 'HEPSI'>; e: string }[] = [
  { k: 'BEKLIYOR', e: 'BEK' }, { k: 'ZAMANINDA', e: 'ZAM' }, { k: 'GEC', e: 'GEÇ' }, { k: 'KACIRILDI', e: 'KAÇ' },
];

interface Satir { hasta: PaketHasta; siradaki: DozSatiri | null; durum: string; bekleyenSayi: number }

export default function Servis() {
  const { paket, paketYenile, yerelUygulanan, oturum } = useDurum();
  const simdi = useSimdi(1000);
  const [filtre, setFiltre] = useState<Filtre>('HEPSI');
  const [yenileniyor, setYenileniyor] = useState(false);

  const satirlar = useMemo<Satir[]>(() => {
    if (!paket) return [];
    return paket.hastalar.map((h) => {
      const bekleyen = paket.dozlar
        .filter((d) => d.hastaId === h.id && d.durum === 'Bekliyor' && !yerelUygulanan.has(d.id))
        .sort((a, b) => Date.parse(a.planlanan) - Date.parse(b.planlanan));
      const siradaki = bekleyen[0] ?? null;
      return { hasta: h, siradaki, bekleyenSayi: bekleyen.length, durum: siradaki ? zamanDurumu(Date.parse(siradaki.planlanan), simdi) : 'UYGULANDI' };
    });
  }, [paket, yerelUygulanan, simdi]);

  const sayilar = useMemo(() => {
    const s: Record<string, number> = { BEKLIYOR: 0, ZAMANINDA: 0, GEC: 0, KACIRILDI: 0 };
    if (!paket) return s;
    for (const d of paket.dozlar) {
      if (d.durum !== 'Bekliyor' || yerelUygulanan.has(d.id)) continue;
      s[zamanDurumu(Date.parse(d.planlanan), simdi)]++;
    }
    return s;
  }, [paket, yerelUygulanan, simdi]);

  const gosterilen = filtre === 'HEPSI' ? satirlar : satirlar.filter((r) => r.durum === filtre);

  return (
    <Ekran>
      <Baslik ust={`${paket?.servis ?? 'Servis'} · ${paket?.hastalar.length ?? 0} yatak`} baslik={oturum?.adSoyad ?? 'Servis'}
        sag={<Logo boy={15} />} />
      <View style={st.ozet}>
        {OZET.map(({ k, e }) => {
          const aktif = filtre === k;
          return (
            <Pressable key={k} onPress={() => setFiltre(aktif ? 'HEPSI' : k)} style={[st.ozetHucre, aktif && { backgroundColor: R.yuksek }]}
              accessibilityRole="button" accessibilityLabel={`${ZAMAN_ETIKET[k]} ${sayilar[k]}, filtrele`}>
              <View style={[st.ozetNokta, { backgroundColor: k === 'BEKLIYOR' ? R.soluk : ZAMAN_RENK[k] }]} />
              <Text style={etiket(aktif ? R.metin : R.ikincil)}>{e}</Text>
              <Text style={mono(15, sayilar[k] && k !== 'BEKLIYOR' ? ZAMAN_RENK[k] : R.metin, true)}>{sayilar[k]}</Text>
            </Pressable>
          );
        })}
      </View>
      <FlatList
        data={gosterilen}
        keyExtractor={(r) => String(r.hasta.id)}
        refreshControl={<RefreshControl refreshing={yenileniyor} tintColor={R.imza}
          onRefresh={async () => { setYenileniyor(true); await paketYenile().catch(() => {}); setYenileniyor(false); }} />}
        ItemSeparatorComponent={() => <View style={{ height: 1, backgroundColor: R.cizgi }} />}
        ListEmptyComponent={<Bos ikon="liste" metin={paket ? 'Bu filtrede hasta yok' : 'Paket yüklenmedi'} />}
        renderItem={({ item }) => <HastaSatiri satir={item} simdi={simdi} />}
      />
    </Ekran>
  );
}

function HastaSatiri({ satir, simdi }: { satir: Satir; simdi: number }) {
  const { hasta, siradaki, durum } = satir;
  const renk = ZAMAN_RENK[durum] ?? R.cizgi;
  return (
    <Pressable onPress={() => router.push(`/hasta/${hasta.id}`)} style={({ pressed }) => [st.satir, pressed && { backgroundColor: R.yuzey }]}
      accessibilityRole="button" accessibilityLabel={`${hasta.adSoyad}, yatak ${hasta.yatak}, ${ZAMAN_ETIKET[durum]}`}>
      <View style={[st.durumCubugu, { backgroundColor: renk }]} />
      <View style={{ flex: 1, gap: 4 }}>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
          <Text style={yazi(17, R.metin, F.sb, { letterSpacing: -0.2 })} numberOfLines={1}>{hasta.adSoyad}</Text>
          <Text style={mono(12, R.ikincil)}>{hasta.yatak} · {hasta.yas}{hasta.cinsiyet === 'K' ? 'K' : 'E'}</Text>
        </View>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 6, flexWrap: 'nowrap' }}>
          {hasta.alerjiler.length > 0 && <Rozet metin={`ALERJİ: ${hasta.alerjiler.join(', ').toLocaleUpperCase('tr')}`} renk={R.engel} />}
          {siradaki ? (
            <>
              {siradaki.yuksekRiskli && <Rozet metin="YÜKSEK RİSK" renk={R.uyari} />}
              <Text style={[yazi(12, R.ikincil, F.m), { flexShrink: 1 }]} numberOfLines={1}>{siradaki.ilac.split(' ')[0].toLocaleUpperCase('tr')}</Text>
            </>
          ) : (
            <Text style={yazi(12, R.soluk)}>Bekleyen doz yok</Text>
          )}
        </View>
      </View>
      <View style={{ alignItems: 'flex-end', gap: 4, minWidth: 74 }}>
        {siradaki && <Text style={mono(15, durum === 'BEKLIYOR' ? R.metin : renk, true)}>{geriSayim(Date.parse(siradaki.planlanan), simdi)}</Text>}
        <Text style={[etiket(durum === 'BEKLIYOR' ? R.soluk : renk), { fontSize: 10 }]}>{ZAMAN_ETIKET[durum]}</Text>
      </View>
      <Ikon ad="ileri" boy={16} renk={R.soluk} />
    </Pressable>
  );
}

const st = StyleSheet.create({
  ozet: { height: 40, flexDirection: 'row', backgroundColor: R.yuzey, borderTopWidth: 1, borderBottomWidth: 1, borderColor: R.cizgi },
  ozetHucre: { flex: 1, flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 6, borderRightWidth: 1, borderRightColor: R.cizgi },
  ozetNokta: { width: 6, height: 6, borderRadius: 3 },
  satir: { height: OLCU.satir, flexDirection: 'row', alignItems: 'center', gap: 12, paddingLeft: 16, paddingRight: 12 },
  durumCubugu: { position: 'absolute', left: 0, top: 0, bottom: 0, width: 4 },
});
