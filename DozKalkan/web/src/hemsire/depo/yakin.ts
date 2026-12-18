/**
 * "Yandaki telefon": aynı tarayıcıda iki profil = iki cihaz. İkinci hemşirenin Onay QR ekranı o anki QR metnini
 * BroadcastChannel ile yayınlar, birincinin "Simüle barkod" listesinde görünür. Kamerası olan telefonda QR
 * kamerayla okunur; bu kanal yalnızca masaüstü demosu içindir.
 */
const kanal = typeof BroadcastChannel !== 'undefined' ? new BroadcastChannel('dozkalkan-onay-qr') : null

export interface YakinQr { metin: string; adSoyad: string; alindi: number }
const gorulen = new Map<string, YakinQr>()

kanal?.addEventListener('message', (e: MessageEvent<{ metin: string; adSoyad: string }>) => {
  gorulen.set(e.data.metin, { ...e.data, alindi: Date.now() })
  while (gorulen.size > 20) gorulen.delete(gorulen.keys().next().value!)
})

export const yakin = {
  yayinla: (metin: string, adSoyad: string) => kanal?.postMessage({ metin, adSoyad }),
  liste: () => Array.from(gorulen.values()).sort((a, b) => b.alindi - a.alindi),
}
