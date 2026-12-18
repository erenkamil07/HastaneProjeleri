import { hmac } from '@noble/hashes/hmac.js';
import { sha256 } from '@noble/hashes/sha2.js';

/**
 * İkinci hemşire onay QR'ı — sunucudaki Alan/OnayQr.cs ile aynı biçim: DKO1.{id}.{dilim}.{hmac16}.
 * Anahtar girişte (yalnızca hemşireye) verilir; QR internetsiz üretilir, sunucu senkronda doğrular.
 */
export const ONEK = 'DKO1';
export const DILIM_SANIYE = 30;

export const dilim = (ms: number) => Math.floor(ms / 1000 / DILIM_SANIYE);

const hex = (b: Uint8Array) => Array.from(b, (x) => x.toString(16).padStart(2, '0')).join('');

export function base64Coz(b64: string): Uint8Array {
  const t = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';
  const temiz = b64.replace(/=+$/, '');
  const cikti: number[] = [];
  let tampon = 0, bit = 0;
  for (const c of temiz) {
    tampon = (tampon << 6) | t.indexOf(c);
    bit += 6;
    if (bit >= 8) { bit -= 8; cikti.push((tampon >> bit) & 0xff); }
  }
  return Uint8Array.from(cikti);
}

export function imza(anahtar: Uint8Array, kullaniciId: number, d: number): string {
  const mesaj = new TextEncoder().encode(`${ONEK}.${kullaniciId}.${d}`);
  return hex(hmac(sha256, anahtar, mesaj)).slice(0, 16);
}

export function uret(anahtar: Uint8Array, kullaniciId: number, ms: number): string {
  const d = dilim(ms);
  return `${ONEK}.${kullaniciId}.${d}.${imza(anahtar, kullaniciId, d)}`;
}

/** Biçim kontrolü (imza telefonda doğrulanamaz: anahtar ikinci hemşirenindir). */
export function coz(metin: string): { kullaniciId: number; dilim: number; imza: string } | null {
  const p = metin.trim().split('.');
  if (p.length !== 4 || p[0] !== ONEK || !/^\d+$/.test(p[1]) || !/^\d+$/.test(p[2]) || !/^[0-9a-fA-F]{16}$/.test(p[3])) return null;
  return { kullaniciId: Number(p[1]), dilim: Number(p[2]), imza: p[3].toLowerCase() };
}

/** Dilimin bitmesine kalan saniye (geri sayım halkası için). */
export const kalanSaniye = (ms: number) => DILIM_SANIYE - (Math.floor(ms / 1000) % DILIM_SANIYE);
