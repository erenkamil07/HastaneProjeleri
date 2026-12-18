import Svg, { Circle, Path, Rect } from 'react-native-svg';
import { R } from '../tema';

/** 1.75 px stroke ikon seti (react-native-svg ile elle çizildi, 24×24 ızgara). */
export type IkonAdi =
  | 'kalkan' | 'kilit' | 'kilitAcik' | 'barkod' | 'bileklik' | 'siringa' | 'ucgen' | 'senkron' | 'qr' | 'muhur'
  | 'carpi' | 'takvim' | 'saat' | 'yol' | 'liste' | 'tara' | 'geri' | 'cikis' | 'bulut' | 'bulutYok' | 'kopya' | 'kullanici' | 'tik' | 'ileri';

const yollar: Record<IkonAdi, string> = {
  kalkan: 'M12 3l7 3v5.5c0 4.3-2.9 8-7 9.5-4.1-1.5-7-5.2-7-9.5V6l7-3z M12 8.5v6 M9 11.5h6',
  kilit: 'M6.5 10.5h11v9h-11z M8.5 10.5V8a3.5 3.5 0 017 0v2.5 M12 14v2.5',
  kilitAcik: 'M6.5 10.5h11v9h-11z M8.5 10.5V8a3.5 3.5 0 016.8-1.2 M12 14v2.5',
  barkod: 'M4 6v12 M7 6v12 M10.5 6v12 M13 6v12 M16.5 6v12 M20 6v12',
  bileklik: 'M4 9h16v6H4z M8 9v6 M16 9v6 M10.5 11.2h3 M10.5 12.8h3',
  siringa: 'M15 4l5 5 M17.5 6.5l-9 9-3-3 9-9 M6.5 14.5L4 17l3 3 2.5-2.5 M10 9l2 2 M12 7l2 2',
  ucgen: 'M12 4l9 16H3z M12 10v4.5 M12 17.3v.2',
  senkron: 'M19 8a7.5 7.5 0 00-13.5-1.5 M5 4v3h3 M5 16a7.5 7.5 0 0013.5 1.5 M19 20v-3h-3',
  qr: 'M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14 14h2v2h-2z M18 14h2 M14 18h2 M18 18h2v2 M6.5 6.5h1 M16.5 6.5h1 M6.5 16.5h1',
  muhur: 'M12 3l2.2 1.6 2.7-.1.8 2.6 2.2 1.6-.9 2.6.9 2.6-2.2 1.6-.8 2.6-2.7-.1L12 21l-2.2-1.6-2.7.1-.8-2.6-2.2-1.6.9-2.6-.9-2.6 2.2-1.6.8-2.6 2.7.1z M8.8 12.2l2.2 2.2 4.2-4.4',
  carpi: 'M6 6l12 12 M18 6L6 18',
  takvim: 'M4.5 6.5h15v13h-15z M4.5 10.5h15 M8.5 4v4 M15.5 4v4 M9.5 13.5l5 4.5 M14.5 13.5l-5 4.5',
  saat: 'M12 4a8 8 0 100 16 8 8 0 000-16z M12 8v4.5l3 2',
  yol: 'M5 19c3-6 11-8 14-14 M15 5h4v4',
  liste: 'M8 7h12 M8 12h12 M8 17h12 M4 7h.5 M4 12h.5 M4 17h.5',
  tara: 'M4 8V5.5A1.5 1.5 0 015.5 4H8 M16 4h2.5A1.5 1.5 0 0120 5.5V8 M20 16v2.5a1.5 1.5 0 01-1.5 1.5H16 M8 20H5.5A1.5 1.5 0 014 18.5V16 M7 12h10',
  geri: 'M15 5l-7 7 7 7',
  cikis: 'M10 5H5v14h5 M14 8l4 4-4 4 M18 12H9',
  bulut: 'M7 18h10a4 4 0 00.5-8A6 6 0 006 9.5 4.3 4.3 0 007 18z',
  bulutYok: 'M7 18h10a4 4 0 00.5-8A6 6 0 006 9.5 4.3 4.3 0 007 18z M4 4l16 16',
  kopya: 'M9 9h10v10H9z M5 15V5h10',
  kullanici: 'M12 4a3.5 3.5 0 110 7 3.5 3.5 0 010-7z M5 20c.8-3.6 3.6-5.5 7-5.5s6.2 1.9 7 5.5',
  tik: 'M5 12.5l4.5 4.5L19 7.5',
  ileri: 'M9 5l7 7-7 7',
};

export function Ikon({ ad, boy = 20, renk = R.metin, kalinlik = 1.75 }: { ad: IkonAdi; boy?: number; renk?: string; kalinlik?: number }) {
  return (
    <Svg width={boy} height={boy} viewBox="0 0 24 24" fill="none">
      <Path d={yollar[ad]} stroke={renk} strokeWidth={kalinlik} strokeLinecap="round" strokeLinejoin="round" />
    </Svg>
  );
}

/** Marka işareti: içi boş kalkan + artı, 1.75 px #38BDF8. */
export function KalkanIsareti({ boy = 20 }: { boy?: number }) {
  return <Ikon ad="kalkan" boy={boy} renk={R.imza} />;
}

/** Engel ekranı için sekizgen "DUR" çerçevesi. */
export function Sekizgen({ boy = 120, renk = R.engel, children }: { boy?: number; renk?: string; children?: React.ReactNode }) {
  const a = boy * 0.29;
  const b = boy;
  const d = `M${a} 2 L${b - a} 2 L${b - 2} ${a} L${b - 2} ${b - a} L${b - a} ${b - 2} L${a} ${b - 2} L2 ${b - a} L2 ${a} Z`;
  return (
    <Svg width={boy} height={boy} viewBox={`0 0 ${boy} ${boy}`}>
      <Path d={d} stroke={renk} strokeWidth={3} fill="none" />
      {children}
    </Svg>
  );
}

export { Circle, Rect };
