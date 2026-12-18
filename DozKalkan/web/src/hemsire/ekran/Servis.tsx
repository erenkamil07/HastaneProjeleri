import { useMemo, useState } from 'react'
import { Ikon } from '../../ikon'
import { geriSayim, zamanDurumu } from '../alan/zaman'
import type { DozSatiri, PaketHasta } from '../api'
import { Baslik, Bos, etiket, Logo, mono, R, Rozet, yazi, ZAMAN_ETIKET, ZAMAN_RENK } from '../bilesen/temel'
import { useDurum, useSimdi } from '../durum'
import { git } from '../rota'

type Filtre = 'HEPSI' | 'BEKLIYOR' | 'ZAMANINDA' | 'GEC' | 'KACIRILDI'
const OZET: { k: Exclude<Filtre, 'HEPSI'>; e: string }[] = [
  { k: 'BEKLIYOR', e: 'BEK' }, { k: 'ZAMANINDA', e: 'ZAM' }, { k: 'GEC', e: 'GEÇ' }, { k: 'KACIRILDI', e: 'KAÇ' },
]
interface Satir { hasta: PaketHasta; siradaki: DozSatiri | null; durum: string }

export default function Servis() {
  const { paket, yerelUygulanan, oturum } = useDurum()
  const simdi = useSimdi(1000)
  const [filtre, setFiltre] = useState<Filtre>('HEPSI')

  const satirlar = useMemo<Satir[]>(() => (paket?.hastalar ?? []).map((h) => {
    const siradaki = paket!.dozlar
      .filter((d) => d.hastaId === h.id && d.durum === 'Bekliyor' && !yerelUygulanan.has(d.id))
      .sort((a, b) => Date.parse(a.planlanan) - Date.parse(b.planlanan))[0] ?? null
    return { hasta: h, siradaki, durum: siradaki ? zamanDurumu(Date.parse(siradaki.planlanan), simdi) : 'UYGULANDI' }
  }), [paket, yerelUygulanan, simdi])

  const sayilar = useMemo(() => {
    const s: Record<string, number> = { BEKLIYOR: 0, ZAMANINDA: 0, GEC: 0, KACIRILDI: 0 }
    for (const d of paket?.dozlar ?? []) if (d.durum === 'Bekliyor' && !yerelUygulanan.has(d.id)) s[zamanDurumu(Date.parse(d.planlanan), simdi)]++
    return s
  }, [paket, yerelUygulanan, simdi])

  const gosterilen = filtre === 'HEPSI' ? satirlar : satirlar.filter((r) => r.durum === filtre)
  return (
    <>
      <Baslik ust={`${paket?.servis ?? 'Servis'} · ${paket?.hastalar.length ?? 0} yatak`} baslik={oturum.adSoyad} sag={<Logo boy={15} />} />
      <div className="ozet-serit">
        {OZET.map(({ k, e }) => (
          <button key={k} className={filtre === k ? 'aktif' : ''} onClick={() => setFiltre(filtre === k ? 'HEPSI' : k)} aria-label={`${ZAMAN_ETIKET[k]} ${sayilar[k]}, filtrele`}>
            <i style={{ background: k === 'BEKLIYOR' ? R.soluk : ZAMAN_RENK[k] }} />
            <span style={etiket(filtre === k ? R.metin : R.ikincil)}>{e}</span>
            <span style={mono(15, sayilar[k] && k !== 'BEKLIYOR' ? ZAMAN_RENK[k] : R.metin, true)}>{sayilar[k]}</span>
          </button>
        ))}
      </div>
      <div className="govde">
        {gosterilen.length === 0 && <Bos ikon="liste" metin={paket ? 'Bu filtrede hasta yok' : 'Paket yükleniyor…'} />}
        {gosterilen.map(({ hasta, siradaki, durum }) => {
          const renk = ZAMAN_RENK[durum] ?? R.cizgi
          return (
            <button key={hasta.id} className="hasta-satir" onClick={() => git(`/hasta/${hasta.id}`)} aria-label={`${hasta.adSoyad}, yatak ${hasta.yatak}, ${ZAMAN_ETIKET[durum]}`}>
              <span className="durum-cubugu" style={{ background: renk }} />
              <div style={{ flex: 1, minWidth: 0, display: 'flex', flexDirection: 'column', gap: 4 }}>
                <div style={{ display: 'flex', alignItems: 'baseline', gap: 8 }}>
                  <span style={{ ...yazi(17, R.metin, 600), letterSpacing: -0.2 }} className="tek-satir">{hasta.adSoyad}</span>
                  <span style={mono(12, R.ikincil)}>{hasta.yatak} · {hasta.yas}{hasta.cinsiyet === 'K' ? 'K' : 'E'}</span>
                </div>
                <div style={{ display: 'flex', alignItems: 'center', gap: 6, minWidth: 0 }}>
                  {hasta.alerjiler.length > 0 && <Rozet metin={`ALERJİ: ${hasta.alerjiler.join(', ').toLocaleUpperCase('tr')}`} renk={R.engel} />}
                  {siradaki ? <>
                    {siradaki.yuksekRiskli && <Rozet metin="YÜKSEK RİSK" renk={R.uyari} />}
                    <span style={yazi(12, R.ikincil, 500)} className="tek-satir">{siradaki.ilac.split(' ')[0].toLocaleUpperCase('tr')}</span>
                  </> : <span style={yazi(12, R.soluk)}>Bekleyen doz yok</span>}
                </div>
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: 4, minWidth: 74 }}>
                {siradaki && <span style={mono(15, durum === 'BEKLIYOR' ? R.metin : renk, true)}>{geriSayim(Date.parse(siradaki.planlanan), simdi)}</span>}
                <span style={etiket(durum === 'BEKLIYOR' ? R.soluk : renk, 10)}>{ZAMAN_ETIKET[durum]}</span>
              </div>
              <Ikon ad="ileri" boy={16} renk={R.soluk} />
            </button>
          )
        })}
      </div>
    </>
  )
}
