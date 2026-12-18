import { useState } from 'react';
import { FlatList, Pressable, StyleSheet, Switch, Text, View } from 'react-native';
import { ENGEL_BASLIK } from '../../alan/besDogru';
import { Ikon } from '../../bilesen/ikon';
import { Baslik, Bos, dokun, Ekran, EylemButonu, Rozet } from '../../bilesen/temel';
import type { KuyrukSatiri } from '../../depo/kuyruk';
import { useDurum, useKuyrukSatirlari } from '../../durum';
import { etiket, F, mono, R, yazi } from '../../tema';

type Sekme = 'HEPSI' | 'KUYRUKTA' | 'KARANTINA';
const RENK: Record<string, string> = { Kuyrukta: R.uyari, Kabul: R.onay, Karantina: R.engel, Reddedildi: R.engel };
const ETIKET: Record<string, string> = { Kuyrukta: 'KUYRUKTA', Kabul: 'KABUL', Karantina: 'KARANTİNA', Reddedildi: 'RET' };
const saat = (iso: string) => new Date(iso).toLocaleTimeString('tr-TR');

export default function Senkron() {
  const d = useDurum();
  const satirlar = useKuyrukSatirlari();
  const [sekme, setSekme] = useState<Sekme>('HEPSI');
  const [mesaj, setMesaj] = useState<string | null>(null);
  const gosterilen = satirlar.filter((s) => sekme === 'HEPSI' || (sekme === 'KUYRUKTA' ? s.durum === 'Kuyrukta' : s.durum === 'Karantina'));

  const senkronla = async () => {
    setMesaj(null);
    try {
      const r = await d.senkronla();
      const k = r.filter((x) => x.sonuc === 'Kabul').length;
      const q = r.filter((x) => x.sonuc === 'Karantina').length;
      if (q) dokun.hata(); else dokun.basari();
      setMesaj(r.length ? `${r.length} olay işlendi · ${k} kabul · ${q} karantina` : 'Kuyruk boş.');
    } catch (e) { dokun.uyari(); setMesaj(`Senkron başarısız: ${(e as Error).message}`); }
  };

  return (
    <Ekran>
      <Baslik ust={`${d.oturum?.adSoyad ?? ''} · ${d.cihaz}`} baslik="Senkron"
        sag={<Pressable onPress={d.cikis} hitSlop={10} accessibilityLabel="Oturumu kapat"><Ikon ad="cikis" boy={22} renk={R.ikincil} /></Pressable>} />

      <View style={st.izgara}>
        <Hucre e="BAĞLANTI" d={d.cevrimici ? 'ONLINE' : 'OFFLINE'} renk={d.cevrimici ? R.onay : R.uyari} />
        <Hucre e="KUYRUK" d={String(d.bekleyen)} renk={d.bekleyen ? R.uyari : R.metin} />
        <Hucre e="KARANTİNA" d={String(d.karantina)} renk={d.karantina ? R.engel : R.metin} />
      </View>
      <View style={st.izgara}>
        <Hucre e="SON SENKRON" d={d.sonSenkron ? saat(d.sonSenkron) : '—'} />
        <Hucre e="SAAT FARKI (SUNUCU−CİHAZ)" d={`${d.saatFarkiMs >= 0 ? '+' : ''}${(d.saatFarkiMs / 1000).toFixed(1)} sn`} genis />
      </View>

      <View style={st.ucak}>
        <Ikon ad={d.ucakModu ? 'bulutYok' : 'bulut'} boy={20} renk={d.ucakModu ? R.uyari : R.ikincil} />
        <View style={{ flex: 1 }}>
          <Text style={yazi(14, R.metin, F.m)}>Uçak modu (demo)</Text>
          <Text style={yazi(12, R.ikincil)}>Ağı kesmeden çevrimdışı davranır; kayıtlar yerel kuyruğa yazılır.</Text>
        </View>
        <Switch value={d.ucakModu} onValueChange={(v) => { dokun.hafif(); d.ucakModuAyarla(v); }}
          trackColor={{ true: R.uyari + "88", false: R.cizgi }} thumbColor={d.ucakModu ? R.uyari : R.ikincil}
          {...({ activeThumbColor: R.uyari } as object)} />
      </View>

      <View style={{ paddingHorizontal: 16, paddingVertical: 12, gap: 8 }}>
        <EylemButonu metin={d.senkronda ? 'SENKRONLANIYOR…' : `ŞİMDİ SENKRONLA · ${d.bekleyen}`} ikon="senkron" onPress={senkronla}
          pasif={!d.cevrimici || d.senkronda} renk={R.imza} />
        {mesaj && <Text style={mono(12, R.ikincil)}>{mesaj}</Text>}
      </View>

      <View style={st.sekmeler}>
        {(['HEPSI', 'KUYRUKTA', 'KARANTINA'] as Sekme[]).map((s) => (
          <Pressable key={s} onPress={() => setSekme(s)} style={[st.sekme, sekme === s && { borderBottomColor: s === 'KARANTINA' ? R.engel : R.imza }]}>
            <Text style={etiket(sekme === s ? (s === 'KARANTINA' ? R.engel : R.metin) : R.soluk)}>
              {s === 'HEPSI' ? `Tümü · ${satirlar.length}` : s === 'KUYRUKTA' ? `Kuyrukta · ${d.bekleyen}` : `Karantina · ${d.karantina}`}
            </Text>
          </Pressable>
        ))}
      </View>
      <FlatList data={gosterilen} keyExtractor={(s) => s.id}
        ItemSeparatorComponent={() => <View style={{ height: 1, backgroundColor: R.cizgi }} />}
        ListEmptyComponent={<Bos ikon="senkron" metin="Kayıt yok" alt="Bu cihazda yapılan uygulamalar burada olay olay görünür." />}
        renderItem={({ item }) => <OlaySatiri s={item} />} />
    </Ekran>
  );
}

function Hucre({ e, d, renk = R.metin, genis }: { e: string; d: string; renk?: string; genis?: boolean }) {
  return (
    <View style={[st.hucre, genis && { flex: 2 }]}>
      <Text style={[etiket(), { fontSize: 10 }]}>{e}</Text>
      <Text style={mono(16, renk, true)}>{d}</Text>
    </View>
  );
}

function OlaySatiri({ s }: { s: KuyrukSatiri }) {
  const renk = RENK[s.durum];
  const fark = s.sunucuZamani ? (Date.parse(s.sunucuZamani) - Date.parse(s.olay.cihazZamani)) / 1000 : null;
  return (
    <View style={st.olay}>
      <View style={[st.olayBar, { backgroundColor: renk }]} />
      <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' }}>
        <Text style={mono(13, R.metin, true)}>…{s.id.slice(-6)} <Text style={{ color: R.ikincil, fontFamily: F.mono }}>#{s.olay.cihazSira} · {s.kanal === 'Anlik' ? 'ANLIK' : 'KUYRUK'}</Text></Text>
        <Rozet metin={ETIKET[s.durum]} renk={renk} dolu={s.durum === 'Karantina'} />
      </View>
      <Text style={yazi(14, R.metin, F.m)} numberOfLines={1}>{s.hasta} · {s.ilac}</Text>
      <Text style={mono(11, R.ikincil)}>
        cihaz {saat(s.olay.cihazZamani)} → sunucu {s.sunucuZamani ? saat(s.sunucuZamani) : '—'}{fark != null ? `  Δ${fark >= 0 ? '+' : ''}${fark.toFixed(0)} sn` : ''}
      </Text>
      {s.neden && s.durum !== 'Kabul' && (
        <View style={[st.neden, { borderColor: renk }]}>
          <Text style={etiket(renk)}>{ENGEL_BASLIK[s.neden] ?? s.neden.replaceAll('_', ' ')}</Text>
          {s.aciklama && <Text style={yazi(12, R.metin)}>{s.aciklama}</Text>}
          {s.durum === 'Karantina' && <Text style={yazi(11, R.ikincil)}>Sorumlu hemşirenin inceleme kuyruğuna düştü.</Text>}
        </View>
      )}
    </View>
  );
}

const st = StyleSheet.create({
  izgara: { flexDirection: 'row', borderBottomWidth: 1, borderColor: R.cizgi, borderTopWidth: 1, marginTop: -1 },
  hucre: { flex: 1, paddingHorizontal: 16, paddingVertical: 10, gap: 3, borderRightWidth: 1, borderRightColor: R.cizgi },
  ucak: { flexDirection: 'row', alignItems: 'center', gap: 12, paddingHorizontal: 16, paddingVertical: 12, borderBottomWidth: 1, borderBottomColor: R.cizgi },
  sekmeler: { flexDirection: 'row', borderTopWidth: 1, borderBottomWidth: 1, borderColor: R.cizgi },
  sekme: { flex: 1, height: 40, alignItems: 'center', justifyContent: 'center', borderBottomWidth: 2, borderBottomColor: 'transparent' },
  olay: { paddingLeft: 18, paddingRight: 16, paddingVertical: 12, gap: 4 },
  olayBar: { position: 'absolute', left: 0, top: 0, bottom: 0, width: 3 },
  neden: { borderLeftWidth: 2, paddingLeft: 10, marginTop: 4, gap: 3 },
});
