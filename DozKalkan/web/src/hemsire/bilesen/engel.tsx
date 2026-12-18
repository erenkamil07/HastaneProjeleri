import { useEffect } from 'react'
import { Ikon, Sekizgen, type IkonAdi } from '../../ikon'
import { ENGEL_BASLIK } from '../alan/besDogru'
import { dokun, etiket, EylemButonu, mono, R, yazi } from './temel'

const IKON: Record<string, IkonAdi> = {
  ALERJI: 'ucgen', SKT_GECTI: 'takvim', GERI_CAGRILI: 'carpi', YANLIS_HASTA: 'bileklik', YANLIS_ILAC: 'barkod',
  ORDER_DEGISTI: 'senkron', ESKI_ORDER: 'senkron', ORDER_IPTAL: 'carpi', YANLIS_YOL: 'yol', ZATEN_UYGULANDI: 'muhur',
  COK_ERKEN: 'saat', ONAY_GECERSIZ: 'qr', MUKERRER: 'muhur',
}

/**
 * Engel ekranı: üç ayrı sinyal (sekizgen DUR çerçevesi + ikon, tek kelimelik başlık, hata titreşimi); renk tek başına
 * taşımaz. "Devam et" yok — yalnızca listeye dönmek ya da (ilaç kaynaklıysa) başka kutu okutmak.
 */
export function EngelEkrani({ kod, mesaj, ayrinti, onListe, onYeniden }: {
  kod: string; mesaj: string; ayrinti?: [string, string][]; onListe: () => void; onYeniden?: () => void
}) {
  useEffect(() => { dokun.hata() }, [])
  const baslik = ENGEL_BASLIK[kod] ?? kod.replaceAll('_', ' ')
  return (
    <div className="engel" role="alert" aria-label={`Engel: ${baslik}. ${mesaj}`}>
      <div className="engel-bant"><Ikon ad="kilit" boy={16} kalinlik={2.25} />ENGEL · UYGULAMA DURDURULDU</div>
      <div className="engel-orta">
        <div style={{ position: 'relative', width: 132, height: 132, display: 'grid', placeItems: 'center', flex: 'none' }}>
          <span style={{ position: 'absolute', inset: 0 }}><Sekizgen /></span>
          <Ikon ad={IKON[kod] ?? 'carpi'} boy={48} renk={R.engel} kalinlik={2.25} />
        </div>
        <h2>{baslik}</h2>
        <div style={{ ...yazi(16, R.metin, 500), textAlign: 'center', lineHeight: 1.45, maxWidth: 330 }}>{mesaj}</div>
        {ayrinti && (
          <div className="engel-ayrinti">
            {ayrinti.map(([e, d]) => <div key={e}><span style={etiket(R.ikincil, 10)}>{e}</span><span style={mono(12)} className="tek-satir">{d}</span></div>)}
          </div>
        )}
        <div style={mono(11, R.soluk)}>KOD {kod}</div>
      </div>
      <div style={{ padding: '0 16px', display: 'flex', flexDirection: 'column', gap: 10 }}>
        {onYeniden && <EylemButonu metin="BAŞKA KUTU OKUT" ikon="barkod" onClick={onYeniden} renk={R.ikincil} />}
        <EylemButonu metin="LİSTEYE DÖN" ikon="liste" onClick={onListe} ikincil />
      </div>
    </div>
  )
}
