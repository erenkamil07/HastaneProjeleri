import { KACIRILDI_DK, PENCERE_DK, trSaat } from './besDogru';

/** Sunucudaki DozUclari.ZamanDurumu ile aynı eşikler; telefonda canlı hesaplanır. */
export function zamanDurumu(planlanan: number, simdi: number): 'BEKLIYOR' | 'ZAMANINDA' | 'GEC' | 'KACIRILDI' {
  const dk = (simdi - planlanan) / 60_000;
  if (dk < -PENCERE_DK) return 'BEKLIYOR';
  if (dk <= PENCERE_DK) return 'ZAMANINDA';
  return dk > KACIRILDI_DK ? 'KACIRILDI' : 'GEC';
}

/** Telemetri dili: T−14 dk (yaklaşıyor), T+25 dk (geçti); bir saatten uzaksa saat. */
export function geriSayim(planlanan: number, simdi: number): string {
  const dk = Math.round((planlanan - simdi) / 60_000);
  if (Math.abs(dk) > 60) return trSaat(planlanan);
  return dk >= 0 ? `T−${dk} dk` : `T+${-dk} dk`;
}
