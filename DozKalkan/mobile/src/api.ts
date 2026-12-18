import { Platform } from 'react-native';
import type { Kontrol } from './alan/besDogru';
import { kv } from './depo/kv';

// ---- Sunucu sözleşmesi (DozKalkan.Api, camelCase JSON) ----
export type Rol = 'Hemsire' | 'Hekim' | 'Sorumlu';
export interface Oturum { token: string; bitis: string; id: number; kullaniciAdi: string; adSoyad: string; rol: Rol; onayAnahtari: string | null }

export interface PaketHasta {
  id: number; protokolNo: string; adSoyad: string; yatak: string; cinsiyet: string; kiloKg: number; tani: string;
  bileklikKodu: string; yas: number; alerjiler: string[];
}
export interface PaketIlac {
  id: number; gtin: string; ad: string; etkenMadde: string; form: string; kuvvet: number; kuvvetBirim: string;
  uygunYollar: string[]; yuksekRiskli: boolean; yuksekRiskNedeni: string | null;
}
export interface PaketOrder {
  id: number; hastaId: number; ilacId: number; doz: number; dozBirim: string; yol: string; siklikSaat: number;
  hekimAdi: string; not: string | null; surum: number; iptal: boolean;
}
export interface DozSatiri {
  id: number; orderId: number; hastaId: number; ilac: string; yuksekRiskli: boolean; doz: number; dozBirim: string; yol: string;
  orderSurum: number; planlanan: string; durum: 'Bekliyor' | 'Uygulandi' | 'Iptal'; zamanDurumu: string;
  uygulayan: string | null; uygulamaZamani: string | null;
}
export interface Paket {
  sunucuZamani: string; servis: string; hastalar: PaketHasta[]; ilaclar: PaketIlac[]; orderlar: PaketOrder[]; dozlar: DozSatiri[];
  geriCagirmalar: { gtin: string; lotNo: string; neden: string }[]; hemsireler: { id: number; adSoyad: string }[];
}
export interface Etiketler {
  bileklikler: { adSoyad: string; yatak: string; protokolNo: string; kod: string }[];
  ilaclar: { ilac: string; gtin: string; lotNo: string; skt: string; seriNo: string; ham: string; insanOkunur: string; not: string }[];
}
export type Sonuc = 'Kabul' | 'Karantina' | 'Reddedildi';
export interface OlaySonucu {
  id: string; sonuc: Sonuc; neden: string | null; aciklama: string | null; sunucuZamani: string; tekrar: boolean;
  kontroller: Kontrol[] | null; ozet: string | null;
}
export interface UygulamaOlayi {
  id: string; planliDozId: number; orderSurum: number; bileklikKodu: string; karekod: string; onayQr: string | null;
  cihazId: string; cihazSira: number; cihazZamani: string; gerekce: string | null;
}
export interface OrderSurumu { id: number; surum: number; iptal: boolean; doz: number; dozBirim: string; yol: string; guncellemeZamani: string }

export class ApiHatasi extends Error {
  constructor(public durum: number, mesaj: string, public kod?: string) { super(mesaj); }
}

/** Web önizlemesinde sayfanın açıldığı makine; telefonda .env (EXPO_PUBLIC_API_URL) ya da giriş ekranındaki alan. */
export function varsayilanSunucu(): string {
  if (process.env.EXPO_PUBLIC_API_URL) return process.env.EXPO_PUBLIC_API_URL;
  if (Platform.OS === 'web' && typeof location !== 'undefined') return `http://${location.hostname}:5800`;
  return Platform.OS === 'android' ? 'http://10.0.2.2:5800' : 'http://localhost:5800';
}

export const sunucu = () => kv.al('sunucu') ?? varsayilanSunucu();

let token: string | null = null;
export const tokenAyarla = (t: string | null) => { token = t; };

async function istek<T>(yol: string, init: RequestInit = {}, zamanAsimi = 8000): Promise<T> {
  const ac = new AbortController();
  const z = setTimeout(() => ac.abort(), zamanAsimi);
  try {
    const r = await fetch(sunucu() + yol, {
      ...init,
      signal: ac.signal,
      headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}), ...init.headers },
    });
    const metin = await r.text();
    const govde = metin ? JSON.parse(metin) : null;
    if (!r.ok) throw new ApiHatasi(r.status, govde?.detail ?? govde?.title ?? `HTTP ${r.status}`, govde?.kod);
    return govde as T;
  } finally {
    clearTimeout(z);
  }
}

export const api = {
  saglik: () => istek<{ durum: string; sunucuZamani: string }>('/api/saglik', {}, 2500),
  giris: (kullaniciAdi: string, sifre: string) =>
    istek<Oturum>('/api/auth/giris', { method: 'POST', body: JSON.stringify({ kullaniciAdi, sifre }) }),
  paket: () => istek<Paket>('/api/paket'),
  etiketler: () => istek<Etiketler>('/api/etiketler'),
  orderSurum: (id: number) => istek<OrderSurumu>(`/api/orderlar/${id}/surum`, {}, 3000),
  uygula: (o: UygulamaOlayi) => istek<OlaySonucu>('/api/uygulamalar', { method: 'POST', body: JSON.stringify(o) }),
  senkron: (o: UygulamaOlayi[]) => istek<OlaySonucu[]>('/api/senkron', { method: 'POST', body: JSON.stringify(o) }, 15000),
};
