/**
 * GS1 DataMatrix (İTS karekodu) ayrıştırıcı — sunucudaki Alan/Karekod.cs ile birebir aynı kurallar.
 * Desteklenen AI'ler: 01 GTIN, 21 seri, 17 SKT, 11 üretim, 10 lot.
 */
export const GS = '\u001d';

/** Tarihler takvim günü olarak tutulur: 'YYYY-MM-DD'. */
export type Gun = string;

export interface Karekod {
  gtin: string;
  seriNo: string | null;
  skt: Gun | null;
  lotNo: string | null;
  uretim: Gun | null;
}

export class KarekodHatasi extends Error {}

const SABIT: Record<string, number> = { '01': 14, '11': 6, '17': 6 };
const DEGISKEN: Record<string, number> = { '10': 20, '21': 20 };

export function kontrolBasamagi(ilk13: string): number {
  let t = 0;
  for (let i = 0; i < ilk13.length; i++) t += Number(ilk13[ilk13.length - 1 - i]) * (i % 2 === 0 ? 3 : 1);
  return (10 - (t % 10)) % 10;
}

export const gtinGecerliMi = (g: string) => /^\d{14}$/.test(g) && kontrolBasamagi(g.slice(0, 13)) === Number(g[13]);

const iki = (n: number) => String(n).padStart(2, '0');

export function tarih(yymmdd: string, ai: string): Gun {
  if (!/^\d{6}$/.test(yymmdd)) throw new KarekodHatasi(`(${ai}) tarihi YYMMDD olmalı: ${yymmdd}`);
  const yil = 2000 + Number(yymmdd.slice(0, 2));
  const ay = Number(yymmdd.slice(2, 4));
  let gun = Number(yymmdd.slice(4));
  if (ay < 1 || ay > 12) throw new KarekodHatasi(`(${ai}) tarihinde ay geçersiz: ${yymmdd}`);
  const son = new Date(Date.UTC(yil, ay, 0)).getUTCDate();
  if (gun === 0) gun = son;
  if (gun > son) throw new KarekodHatasi(`(${ai}) tarihinde gün geçersiz: ${yymmdd}`);
  return `${yil}-${iki(ay)}-${iki(gun)}`;
}

function ekle(s: Map<string, string>, ai: string, d: string) {
  if (s.has(ai)) throw new KarekodHatasi(`(${ai}) alanı iki kez geçiyor.`);
  s.set(ai, d);
}

function hamOku(m: string) {
  const s = new Map<string, string>();
  let i = 0;
  while (i < m.length) {
    if (m[i] === GS) { i++; continue; }
    if (i + 2 > m.length) throw new KarekodHatasi(`Konum ${i}: eksik uygulama tanımlayıcısı.`);
    const ai = m.slice(i, i + 2);
    i += 2;
    let d: string;
    if (ai in SABIT) {
      const n = SABIT[ai];
      if (i + n > m.length) throw new KarekodHatasi(`(${ai}) alanı ${n} karakter olmalı.`);
      d = m.slice(i, i + n);
      i += n;
    } else if (ai in DEGISKEN) {
      let son = m.indexOf(GS, i);
      if (son < 0) son = m.length;
      d = m.slice(i, son);
      if (d.length === 0 || d.length > DEGISKEN[ai]) throw new KarekodHatasi(`(${ai}) alanı 1–${DEGISKEN[ai]} karakter olmalı.`);
      i = son;
    } else throw new KarekodHatasi(`Desteklenmeyen uygulama tanımlayıcısı: (${ai}).`);
    ekle(s, ai, d);
  }
  return s;
}

function parantezliOku(m: string) {
  const s = new Map<string, string>();
  let i = 0;
  while (i < m.length) {
    if (m[i] !== '(') throw new KarekodHatasi(`Konum ${i}: '(' bekleniyordu.`);
    const kapa = m.indexOf(')', i);
    if (kapa < 0) throw new KarekodHatasi('Kapanmayan parantez.');
    const ai = m.slice(i + 1, kapa);
    const sonraki = m.indexOf('(', kapa);
    const d = m.slice(kapa + 1, sonraki < 0 ? m.length : sonraki);
    if (ai in SABIT && d.length !== SABIT[ai]) throw new KarekodHatasi(`(${ai}) alanı ${SABIT[ai]} karakter olmalı.`);
    if (ai in DEGISKEN && (d.length === 0 || d.length > DEGISKEN[ai])) throw new KarekodHatasi(`(${ai}) alanı 1–${DEGISKEN[ai]} karakter olmalı.`);
    if (!(ai in SABIT) && !(ai in DEGISKEN)) throw new KarekodHatasi(`Desteklenmeyen uygulama tanımlayıcısı: (${ai}).`);
    ekle(s, ai, d);
    i = sonraki < 0 ? m.length : sonraki;
  }
  return s;
}

export function coz(metin: string | null | undefined): Karekod {
  if (!metin || !metin.trim()) throw new KarekodHatasi('Karekod boş.');
  let m = metin.trim().replace(/[\r\n]/g, '').replaceAll('<GS>', GS).replaceAll('{GS}', GS);
  if (m.startsWith(']d2') || m.startsWith(']C1') || m.startsWith(']Q3')) m = m.slice(3);
  const a = m.startsWith('(') ? parantezliOku(m) : hamOku(m);
  const gtin = a.get('01');
  if (!gtin) throw new KarekodHatasi('GTIN (01) alanı yok.');
  if (!gtinGecerliMi(gtin)) throw new KarekodHatasi(`GTIN kontrol basamağı hatalı: ${gtin}`);
  return {
    gtin,
    seriNo: a.get('21') ?? null,
    skt: a.has('17') ? tarih(a.get('17')!, '17') : null,
    lotNo: a.get('10') ?? null,
    uretim: a.has('11') ? tarih(a.get('11')!, '11') : null,
  };
}

/** Kısmi okuma: canlı ayrıştırma şeridi için, hata fırlatmadan bulunabilen alanları döndürür. */
export function kismiCoz(metin: string): { alanlar: [string, string][]; hata: string | null } {
  try {
    const k = coz(metin);
    const al: [string, string][] = [['01', k.gtin]];
    if (k.seriNo) al.push(['21', k.seriNo]);
    if (k.skt) al.push(['17', k.skt]);
    if (k.lotNo) al.push(['10', k.lotNo]);
    return { alanlar: al, hata: null };
  } catch (e) {
    return { alanlar: [], hata: (e as Error).message };
  }
}

export const insanOkunur = (k: Karekod) =>
  `(01)${k.gtin}` + (k.seriNo ? `(21)${k.seriNo}` : '') + (k.skt ? `(17)${k.skt.slice(2).replaceAll('-', '')}` : '') + (k.lotNo ? `(10)${k.lotNo}` : '');
