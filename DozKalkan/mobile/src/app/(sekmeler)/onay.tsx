import { useIsFocused } from 'expo-router';
import { useEffect, useMemo } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import QRCode from 'react-native-qrcode-svg';
import Svg, { Circle } from 'react-native-svg';
import { base64Coz, DILIM_SANIYE, kalanSaniye, uret } from '../../alan/onayQr';
import { Ikon } from '../../bilesen/ikon';
import { Baslik, Bos, Ekran } from '../../bilesen/temel';
import { yakin } from '../../depo/yakin';
import { useDurum } from '../../durum';
import { useSimdi } from '../../kanca';
import { etiket, F, mono, R, yazi } from '../../tema';

const HALKA = 220;
const KALINLIK = 6;
const YARICAP = (HALKA - KALINLIK) / 2;
const CEVRE = 2 * Math.PI * YARICAP;

/**
 * İkinci hemşirenin onay QR'ı: anahtar girişte telefona iner, QR internetsiz üretilir ve 30 sn'de bir döner.
 * Halka saat yönünde erir; son 5 sn sabit kehribar (yanıp sönmez).
 */
export default function OnayQr() {
  const { oturum } = useDurum();
  const simdi = useSimdi(250);
  const odak = useIsFocused();
  const anahtar = useMemo(() => (oturum?.onayAnahtari ? base64Coz(oturum.onayAnahtari) : null), [oturum]);
  const metin = anahtar && oturum ? uret(anahtar, oturum.id, simdi) : null;
  const kalan = kalanSaniye(simdi);
  const oran = (kalan - (simdi % 1000) / 1000) / DILIM_SANIYE;
  const son5 = kalan <= 5;

  useEffect(() => { if (odak && metin && oturum) yakin.yayinla(metin, oturum.adSoyad); }, [odak, metin, oturum]);

  if (!anahtar || !oturum) return <Ekran><Baslik baslik="Onay QR" /><Bos ikon="qr" metin="Onay anahtarı yalnızca hemşirelere verilir" /></Ekran>;

  const renk = son5 ? R.uyari : R.imza;
  return (
    <Ekran>
      <Baslik ust="Çift onay · ikinci hemşire" baslik="Onay QR’ım" />
      <View style={st.orta}>
        <View style={{ width: HALKA, height: HALKA, alignItems: 'center', justifyContent: 'center' }}>
          <Svg width={HALKA} height={HALKA} style={StyleSheet.absoluteFill}>
            <Circle cx={HALKA / 2} cy={HALKA / 2} r={YARICAP} stroke={R.cizgi} strokeWidth={KALINLIK} fill="none" />
            <Circle cx={HALKA / 2} cy={HALKA / 2} r={YARICAP} stroke={renk} strokeWidth={KALINLIK} fill="none" strokeLinecap="butt"
              strokeDasharray={`${CEVRE} ${CEVRE}`} strokeDashoffset={CEVRE * (1 - oran)}
              transform={`rotate(-90 ${HALKA / 2} ${HALKA / 2})`} />
          </Svg>
          <View style={st.qrZemin}>
            {metin && <QRCode value={metin} size={152} color={R.zemin} backgroundColor={R.metin} ecl="M" />}
          </View>
        </View>
        <View style={{ alignItems: 'center', gap: 6, marginTop: 22 }}>
          <View style={{ flexDirection: 'row', alignItems: 'baseline', gap: 14 }}>
            <Text style={mono(15, R.metin, true)}>DKO1 · {oturum.id}</Text>
            <Text style={mono(28, renk, true)}>00:{String(kalan).padStart(2, '0')}</Text>
          </View>
          <Text style={etiket(R.ikincil)}>HMAC-SHA256 · 30S · {oturum.adSoyad}</Text>
          <Text style={mono(11, R.soluk)} numberOfLines={1}>{metin}</Text>
        </View>
      </View>
      <View style={st.not}>
        <Ikon ad="kalkan" boy={16} renk={R.soluk} />
        <Text style={[yazi(12, R.ikincil), { flex: 1, lineHeight: 17 }]}>
          QR, girişte bu cihaza verilen gizli anahtarla imzalanır; internet gerekmez. Bir dakikadan eski QR (ekran görüntüsü) sunucuda reddedilir.
          Kendi QR’ınızla kendi uygulamanızı onaylayamazsınız.
        </Text>
      </View>
    </Ekran>
  );
}

const st = StyleSheet.create({
  orta: { flex: 1, alignItems: 'center', justifyContent: 'center' },
  qrZemin: { width: 168, height: 168, backgroundColor: R.metin, alignItems: 'center', justifyContent: 'center', borderRadius: 4 },
  not: { flexDirection: 'row', gap: 10, margin: 16, padding: 12, borderWidth: 1, borderColor: R.cizgi, borderRadius: 6 },
});
