import { Platform } from 'react-native';

/**
 * Web önizlemede "yandaki telefon": iki sekme = iki cihaz. İkinci hemşirenin Onay QR ekranı o anki QR metnini
 * BroadcastChannel ile yayınlar, birinci hemşirenin vizöründeki Simüle Barkod listesinde görünür. Kamerası olan
 * gerçek telefonda kullanılmaz; QR kamerayla okunur.
 */
const kanal = Platform.OS === 'web' && typeof BroadcastChannel !== 'undefined' ? new BroadcastChannel('dozkalkan-onay-qr') : null;

export interface YakinQr { metin: string; adSoyad: string; alindi: number }
const gorulen = new Map<string, YakinQr>();

kanal?.addEventListener('message', (e: MessageEvent<{ metin: string; adSoyad: string }>) => {
  gorulen.set(e.data.metin, { ...e.data, alindi: Date.now() });
  // Son 20 QR yeter (eski olanlar "ekran görüntüsü" denemesi için listede kalır).
  while (gorulen.size > 20) gorulen.delete(gorulen.keys().next().value!);
});

export const yakin = {
  yayinla: (metin: string, adSoyad: string) => kanal?.postMessage({ metin, adSoyad }),
  liste: () => Array.from(gorulen.values()).sort((a, b) => b.alindi - a.alindi),
};
