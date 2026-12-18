import { Easing, type TextStyle } from 'react-native';

/** "Klinik Telemetri & Donanım Kilidi" — Gemini ile birlikte belirlenen tasarım dili. Kart yok, bordür var. */
export const R = {
  zemin: '#0B0F17',
  yuzey: '#131A26',
  yuksek: '#1B2434',
  cizgi: '#293548',
  metin: '#F1F5F9',
  ikincil: '#94A3B8',
  soluk: '#64748B',
  onay: '#10B981',
  uyari: '#F59E0B',
  engel: '#EF4444',
  imza: '#38BDF8',
} as const;

export const F = {
  r: 'Inter_400Regular',
  m: 'Inter_500Medium',
  sb: 'Inter_600SemiBold',
  b: 'Inter_700Bold',
  mono: 'JetBrainsMono_400Regular',
  monoM: 'JetBrainsMono_500Medium',
  monoB: 'JetBrainsMono_700Bold',
} as const;

/** Klinik veriler (GTIN, seri, doz, saat) titremesin: eş genişlikli rakamlar. */
export const mono = (boy = 13, renk: string = R.metin, kalin = false): TextStyle => ({
  fontFamily: kalin ? F.monoB : F.mono,
  fontSize: boy,
  color: renk,
  fontVariant: ['tabular-nums'],
});

export const yazi = (boy = 15, renk: string = R.metin, aile: string = F.r, ekstra: TextStyle = {}): TextStyle => ({
  fontFamily: aile,
  fontSize: boy,
  color: renk,
  ...ekstra,
});

/** Etiket: 11 px, büyük harf, aralıklı. */
export const etiket = (renk: string = R.ikincil): TextStyle => ({
  fontFamily: F.sb,
  fontSize: 11,
  letterSpacing: 1.1,
  color: renk,
  textTransform: 'uppercase',
});

export const EGRI = Easing.bezier(0.2, 0.9, 0.3, 1);
export const SURE = { adim: 180, tarama: 120, muhur: 320, basiliTut: 650, titresim: 150 } as const;
export const OLCU = { satir: 72, eylem: 56, telemetri: 28, tabBar: 56 } as const;

export const ZAMAN_RENK: Record<string, string> = {
  BEKLIYOR: R.cizgi,
  ZAMANINDA: R.onay,
  GEC: R.uyari,
  KACIRILDI: R.engel,
  UYGULANDI: R.soluk,
  IPTAL: R.soluk,
};

export const ZAMAN_ETIKET: Record<string, string> = {
  BEKLIYOR: 'BEKLİYOR',
  ZAMANINDA: 'ZAMANINDA',
  GEC: 'GEÇ',
  KACIRILDI: 'KAÇIRILDI',
  UYGULANDI: 'UYGULANDI',
  IPTAL: 'İPTAL',
};
