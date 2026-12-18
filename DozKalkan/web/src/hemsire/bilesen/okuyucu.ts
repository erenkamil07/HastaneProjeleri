/**
 * Barkod okuyucu: tarayıcının yerleşik BarcodeDetector'ı (Android Chrome) QR ve DataMatrix destekliyorsa o,
 * değilse zxing-cpp'nin WebAssembly sürümü (barcode-detector ponyfill). Wasm dosyası CDN'den değil bu sunucudan iner.
 */
export interface Okuyucu { detect(kaynak: CanvasImageSource): Promise<{ rawValue: string }[]> }

const BICIMLER = ['qr_code', 'data_matrix']
let hazir: Promise<Okuyucu> | null = null

export function okuyucuAl(): Promise<Okuyucu> {
  return (hazir ??= (async () => {
    const Yerel = (globalThis as { BarcodeDetector?: { new (o: { formats: string[] }): Okuyucu; getSupportedFormats(): Promise<string[]> } }).BarcodeDetector
    if (Yerel) {
      try {
        const destek = await Yerel.getSupportedFormats()
        if (BICIMLER.every((b) => destek.includes(b))) return new Yerel({ formats: BICIMLER })
      } catch { /* yerel okuyucu kullanılamıyor */ }
    }
    const [{ BarcodeDetector, prepareZXingModule }, { default: wasmAdresi }] = await Promise.all([
      import('barcode-detector/ponyfill'),
      import('zxing-wasm/reader/zxing_reader.wasm?url'),
    ])
    prepareZXingModule({ overrides: { locateFile: (yol: string, onek: string) => (yol.endsWith('.wasm') ? wasmAdresi : onek + yol) }, fireImmediately: true })
    return new BarcodeDetector({ formats: ['qr_code', 'data_matrix'] }) as Okuyucu
  })())
}
