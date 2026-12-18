import { useEffect } from 'react'
import { Ikon } from '../../ikon'
import type { Adim, Kontrol } from '../alan/besDogru'
import { dokun, etiket, R, yazi } from './temel'

export type SeritDurumu = 'kilitli' | 'dogruluyor' | 'gecti' | 'isaretli' | 'engel'

const ADIM_ADI: Record<Adim, string> = { Hasta: '1 · HASTA', Ilac: '2 · İLAÇ', Doz: '3 · DOZ', Yol: '4 · YOL', Zaman: '5 · ZAMAN' }
const RENK: Record<SeritDurumu, string> = { kilitli: R.cizgi, dogruluyor: R.imza, gecti: R.onay, isaretli: R.uyari, engel: R.engel }

export const seritDurumu = (k: Kontrol): SeritDurumu => (k.durum === 'Gecti' ? 'gecti' : k.durum === 'Uyari' ? 'isaretli' : 'engel')

/** Beş doğrunun bir şeridi: kilitli → doğruluyor (120 ms tarama çizgisi) → geçti / işaretli / engel (180 ms açılış). */
export function KontrolSeridi({ adim, kontrol, durum }: { adim: Adim; kontrol: Kontrol | null; durum: SeritDurumu }) {
  useEffect(() => { if (durum !== 'kilitli' && durum !== 'dogruluyor') dokun.hafif() }, [durum])
  const renk = RENK[durum]
  const kilitli = durum === 'kilitli'
  const sonuclandi = !kilitli && durum !== 'dogruluyor'
  return (
    <div className={`k-serit${kilitli ? '' : ' acik'}${durum === 'dogruluyor' ? ' dogruluyor' : ''}`}
      aria-label={`${ADIM_ADI[adim]}: ${kilitli ? 'kilitli' : kontrol?.mesaj ?? 'doğrulanıyor'}`}>
      {sonuclandi && <span className="bar" style={{ background: renk }} />}
      {durum === 'dogruluyor' && <span className="tarama" />}
      <span style={{ width: 24, display: 'flex', justifyContent: 'center', flex: 'none' }}>
        <Ikon ad={kilitli ? 'kilit' : durum === 'gecti' ? 'tik' : durum === 'engel' ? 'carpi' : durum === 'isaretli' ? 'ucgen' : 'tara'}
          boy={18} renk={kilitli ? R.soluk : renk} kalinlik={durum === 'gecti' || durum === 'engel' ? 2.25 : 1.75} />
      </span>
      <div style={{ flex: 1, minWidth: 0, opacity: kilitli ? 0.5 : 1 }}>
        <div style={etiket(kilitli ? R.soluk : durum === 'dogruluyor' ? R.imza : renk, 10)}>
          {ADIM_ADI[adim]}{kontrol && sonuclandi ? ` · ${kontrol.kod.replaceAll('_', ' ')}` : ''}
        </div>
        <div style={yazi(14, kilitli ? R.soluk : R.metin, 500)}>
          {kilitli ? 'Kilitli — önceki adım bekleniyor' : durum === 'dogruluyor' ? 'Doğrulanıyor…' : kontrol?.mesaj}
        </div>
      </div>
    </div>
  )
}
