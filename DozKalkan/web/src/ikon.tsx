// Mobil uygulamadaki 1.75 px stroke ikon setinin aynısı.
const yollar = {
  kalkan: 'M12 3l7 3v5.5c0 4.3-2.9 8-7 9.5-4.1-1.5-7-5.2-7-9.5V6l7-3z M12 8.5v6 M9 11.5h6',
  kilit: 'M6.5 10.5h11v9h-11z M8.5 10.5V8a3.5 3.5 0 017 0v2.5 M12 14v2.5',
  pano: 'M4 4h7v7H4z M13 4h7v4h-7z M13 10h7v10h-7z M4 13h7v7H4z',
  order: 'M7 3h7l4 4v14H7z M14 3v4h4 M10 12h5 M10 16h5',
  inceleme: 'M12 3l9 16H3z M12 10v4.5 M12 17.3v.2',
  etiket: 'M4 6v12 M7 6v12 M10.5 6v12 M13 6v12 M16.5 6v12 M20 6v12',
  cikis: 'M10 5H5v14h5 M14 8l4 4-4 4 M18 12H9',
  sifirla: 'M19 8a7.5 7.5 0 00-13.5-1.5 M5 4v3h3 M5 16a7.5 7.5 0 0013.5 1.5 M19 20v-3h-3',
  muhur: 'M12 3l2.2 1.6 2.7-.1.8 2.6 2.2 1.6-.9 2.6.9 2.6-2.2 1.6-.8 2.6-2.7-.1L12 21l-2.2-1.6-2.7.1-.8-2.6-2.2-1.6.9-2.6-.9-2.6 2.2-1.6.8-2.6 2.7.1z M8.8 12.2l2.2 2.2 4.2-4.4',
  carpi: 'M6 6l12 12 M18 6L6 18',
  yazdir: 'M7 9V4h10v5 M5 9h14v8h-3 M8 17H5 M8 14h8v6H8z',
  kullanici: 'M12 4a3.5 3.5 0 110 7 3.5 3.5 0 010-7z M5 20c.8-3.6 3.6-5.5 7-5.5s6.2 1.9 7 5.5',
  zincir: 'M9.5 14.5l5-5 M8 11l-2 2a3 3 0 004.2 4.2l2-2 M16 13l2-2a3 3 0 00-4.2-4.2l-2 2',
  ucgen: 'M12 4l9 16H3z M12 10v4.5 M12 17.3v.2',
  tik: 'M5 12.5l4.5 4.5L19 7.5',
}
export type IkonAdi = keyof typeof yollar

export function Ikon({ ad, boy = 18, renk = 'currentColor', kalinlik = 1.75 }: { ad: IkonAdi; boy?: number; renk?: string; kalinlik?: number }) {
  return (
    <svg width={boy} height={boy} viewBox="0 0 24 24" fill="none" aria-hidden="true">
      <path d={yollar[ad]} stroke={renk} strokeWidth={kalinlik} strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  )
}

export const Rozet = ({ metin, renk, dolu }: { metin: string; renk: string; dolu?: boolean }) => (
  <span className={`rozet${dolu ? ' dolu' : ''}`} style={{ color: renk }}><span>{metin}</span></span>
)
