import { useMemo, useState } from 'react'
import { Ikon } from '../../ikon'
import { sayi, trSaat, yolAdi } from '../alan/besDogru'
import { geriSayim, zamanDurumu } from '../alan/zaman'
import { Baslik, Bos, etiket, EylemButonu, mono, R, Rozet, yazi, ZAMAN_ETIKET, ZAMAN_RENK } from '../bilesen/temel'
import { useDurum, useSimdi } from '../durum'
import { git } from '../rota'

/** Hasta detayı: bugünkü dozların dikey zaman çizelgesi; yüksek riskli doz 3 px kehribar kenar. */
export default function Hasta({ id }: { id: number }) {
  const { paket, yerelUygulanan } = useDurum()
  const simdi = useSimdi(5000)
  const hasta = paket?.hastalar.find((h) => h.id === id)
  const dozlar = useMemo(() => (paket?.dozlar ?? []).filter((d) => d.hastaId === id).sort((a, b) => Date.parse(a.planlanan) - Date.parse(b.planlanan)), [paket, id])
  const ilkBekleyen = dozlar.find((d) => d.durum === 'Bekliyor' && !yerelUygulanan.has(d.id))
  const [secili, setSecili] = useState<number | null>(null)
  const seciliDoz = dozlar.find((d) => d.id === (secili ?? ilkBekleyen?.id))
  const uygulanabilir = seciliDoz && seciliDoz.durum === 'Bekliyor' && !yerelUygulanan.has(seciliDoz.id)

  if (!hasta) return <><Baslik geriVar baslik="Hasta" /><Bos ikon="kullanici" metin="Hasta pakette yok" /></>
  return (
    <>
      <Baslik geriVar ust={`${hasta.yatak} · PROTOKOL ${hasta.protokolNo}`} baslik={hasta.adSoyad} />
      <div className="bilgi-izgara">
        <div><span style={etiket(R.ikincil, 10)}>Yaş</span><span style={yazi(14, R.metin, 500)}>{hasta.yas}</span></div>
        <div><span style={etiket(R.ikincil, 10)}>Kilo</span><span style={yazi(14, R.metin, 500)}>{hasta.kiloKg} kg</span></div>
        <div className="genis"><span style={etiket(R.ikincil, 10)}>Tanı</span><span style={yazi(14, R.metin, 500)} className="tek-satir">{hasta.tani}</span></div>
      </div>
      <div style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '10px 16px', borderBottom: `1px solid ${R.cizgi}`, flexWrap: 'wrap', flex: 'none' }}>
        <Ikon ad={hasta.alerjiler.length ? 'ucgen' : 'tik'} boy={16} renk={hasta.alerjiler.length ? R.engel : R.soluk} />
        {hasta.alerjiler.length ? hasta.alerjiler.map((a) => <Rozet key={a} metin={`ALERJİ: ${a.toLocaleUpperCase('tr')}`} renk={R.engel} />)
          : <span style={yazi(13, R.ikincil)}>Bilinen ilaç alerjisi yok</span>}
      </div>
      <div style={{ ...etiket(), padding: '14px 16px 6px', flex: 'none' }}>Bugünkü dozlar · {dozlar.length}</div>
      <div className="govde">
        {dozlar.map((d) => {
          const yerel = yerelUygulanan.has(d.id) && d.durum === 'Bekliyor'
          const durum = d.durum === 'Uygulandi' ? 'UYGULANDI' : d.durum === 'Iptal' ? 'IPTAL' : yerel ? 'KUYRUKTA' : zamanDurumu(Date.parse(d.planlanan), simdi)
          const renk = durum === 'KUYRUKTA' ? R.uyari : ZAMAN_RENK[durum]
          const bitti = d.durum !== 'Bekliyor' || yerel
          const order = paket?.orderlar.find((o) => o.id === d.orderId)
          const aktif = d.id === seciliDoz?.id
          return (
            <button key={d.id} className={`zaman-satir${aktif ? ' aktif' : ''}`} onClick={() => setSecili(d.id)} aria-pressed={aktif}>
              <div className="saat-kolon">
                <span style={mono(14, bitti ? R.soluk : R.metin, true)}>{trSaat(Date.parse(d.planlanan))}</span>
                {!bitti && <span style={mono(10, renk)}>{geriSayim(Date.parse(d.planlanan), simdi)}</span>}
              </div>
              <div className="eksen"><span className="n" style={{ borderColor: renk, background: bitti ? renk : R.zemin }}>
                {d.durum === 'Uygulandi' && <Ikon ad="tik" boy={8} renk={R.zemin} kalinlik={3} />}</span></div>
              <div className={`doz-govde${d.yuksekRiskli ? ' riskli' : ''}`}>
                <span style={yazi(15, bitti ? R.ikincil : R.metin, 600)} className="tek-satir">{d.ilac}</span>
                <span style={mono(12, R.ikincil)}>{sayi(d.doz)} {d.dozBirim} · {yolAdi(d.yol)} · v{d.orderSurum}</span>
                <span style={{ display: 'flex', gap: 6, marginTop: 2, flexWrap: 'wrap' }}>
                  <Rozet metin={durum === 'KUYRUKTA' ? 'KUYRUKTA · YEREL' : ZAMAN_ETIKET[durum]} renk={renk === R.cizgi ? R.soluk : renk} />
                  {d.yuksekRiskli && !bitti && <Rozet metin="YÜKSEK RİSK · ÇİFT ONAY" renk={R.uyari} />}
                </span>
                {d.uygulayan && <span style={yazi(12, R.soluk)}>{d.uygulayan} · {d.uygulamaZamani ? trSaat(Date.parse(d.uygulamaZamani)) : ''}</span>}
                {aktif && order?.not && <span style={{ ...yazi(12, R.ikincil), fontStyle: 'italic' }}>Hekim notu: {order.not}</span>}
              </div>
            </button>
          )
        })}
      </div>
      {uygulanabilir && (
        <div className="alt-cubuk">
          <EylemButonu metin={`UYGULAMAYA BAŞLA · ${trSaat(Date.parse(seciliDoz.planlanan))}`} ikon="bileklik" onClick={() => git(`/uygula/${seciliDoz.id}`)} />
        </div>
      )}
    </>
  )
}
