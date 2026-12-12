import { useState } from 'react'
import type { IslemSonucu, RiskSeviyesi } from '../api'
import { api, rolVar, sayi, tarih, tl } from '../api'
import { DepoSecici, RiskRozeti, Skt, useBildirim, useVeri } from '../ortak'

interface PartiRiski {
  depoId: number; depo: string; malzemeId: number; malzeme: string; birim: string; birimFiyat: number; gunlukTuketim: number
  partiId: number; lotNo: string; skt: string; miktar: number; kalanGun: number; tahminiTuketim: number; riskliMiktar: number
  tukenmeGunu?: number; seviye: RiskSeviyesi; riskDegeri: number
}
interface Oneri {
  kaynakDepoId: number; kaynakDepo: string; hedefDepoId: number; hedefDepo: string; malzemeId: number; malzeme: string; birim: string
  partiId: number; lotNo: string; skt: string; miktar: number; kurtarilanMiktar: number; kurtarilanDeger: number; kaynakHiz: number; hedefHiz: number
}
interface Rapor {
  bugun: string; pencereGun: number
  ozet: { riskDegeri: number; miadiGecmisDeger: number; kurtarilabilirDeger: number; oneriSayisi: number }
  partiler: PartiRiski[]; oneriler: Oneri[]
}
interface Ozet { toplamDeger: number; miadiGecmisDeger: number; miadiGecmisKalem: number; sonraki30GunDeger: number; bekleyenTalep: number; kritikStokAlti: number }

export default function SktRisk() {
  const [depoId, setDepoId] = useState<number>()
  const [hepsi, setHepsi] = useState(false)
  const rapor = useVeri(() => api<Rapor>(`/api/skt-risk${depoId ? `?depoId=${depoId}` : ''}`), [depoId])
  const ozet = useVeri(() => api<Ozet>('/api/ozet'))
  const { goster, eleman } = useBildirim()
  const eczaci = rolVar('Eczaci')
  const r = rapor.veri

  async function uygula(o: Oneri) {
    try {
      const s = await api<IslemSonucu>('/api/skt-risk/uygula', { method: 'POST',
        body: { kaynakDepoId: o.kaynakDepoId, hedefDepoId: o.hedefDepoId, partiId: o.partiId, miktar: o.miktar } })
      goster(s.mesaj)
      await Promise.all([rapor.yenile(), ozet.yenile()])
    } catch (e) { goster((e as Error).message, 'kirmizi') }
  }

  const satirlar = (r?.partiler ?? []).filter((p) => hepsi || p.seviye !== 'Yok')
    .sort((a, b) => b.riskDegeri - a.riskDegeri || a.kalanGun - b.kalanGun)
  const sabitEsikteYanlisAlarm = (r?.partiler ?? []).filter((p) => p.kalanGun >= 0 && p.kalanGun <= 90 && p.seviye === 'Yok')

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>SKT Risk Paneli</h1>
          <p>Her parti için: depo bu malzemeyi son {r?.pencereGun ?? 30} gündeki hızıyla, FEFO sırasıyla tüketirse SKT'ye kadar ne kadarı biter, ne kadarı imhaya kalır?</p>
        </div>
        <DepoSecici deger={depoId} degistir={setDepoId} tumu={rolVar('Hemsire') ? undefined : 'Tüm depolar'} />
      </div>
      {(rapor.hata || ozet.hata) && <div className="uyari-kutu kirmizi">{rapor.hata ?? ozet.hata}</div>}

      {r && ozet.veri && (
        <div className="istatistikler">
          <Kutu baslik="Stok değeri" deger={tl(ozet.veri.toplamDeger)} />
          <Kutu baslik="Miat riski (tahmini imha)" deger={tl(r.ozet.riskDegeri)} alt="tüketim hızına göre" kirmizi={r.ozet.riskDegeri > 0} />
          <Kutu baslik="Transferle kurtarılabilir" deger={tl(r.ozet.kurtarilabilirDeger)} alt={`${r.ozet.oneriSayisi} öneri`} />
          <Kutu baslik="Miadı geçmiş (imha bekliyor)" deger={tl(ozet.veri.miadiGecmisDeger)} alt={`${ozet.veri.miadiGecmisKalem} parti`} kirmizi={ozet.veri.miadiGecmisKalem > 0} />
          {ozet.veri.kritikStokAlti > 0 && <Kutu baslik="Kritik stok altı" deger={String(ozet.veri.kritikStokAlti)} alt="malzeme (ana depo)" />}
          <Kutu baslik="Bekleyen talep" deger={String(ozet.veri.bekleyenTalep)} />
        </div>
      )}

      {r && r.oneriler.length > 0 && (
        <div className="kart yigin" style={{ gap: 8 }}>
          <h2>Yeniden dağıtım önerileri</h2>
          <p className="soluk kucuk-metin" style={{ margin: 0 }}>
            Riskli miktar, aynı malzemeyi SKT'den önce tüketebilecek depoya aktarılır. Kurtarılan miktar nettir: hedefin kendi partilerinde doğabilecek yeni risk düşülmüştür.
          </p>
          {r.oneriler.map((o) => (
            <div key={`${o.partiId}-${o.hedefDepoId}`} className="oneri">
              <div>
                <b>{o.malzeme}</b> · lot <span className="mono">{o.lotNo}</span> (SKT {tarih(o.skt)})<br />
                <span>{o.kaynakDepo} <span className="soluk">({sayi(o.kaynakHiz, 1)}/gün)</span> → <b>{o.hedefDepo}</b> <span className="soluk">({sayi(o.hedefHiz, 1)}/gün)</span>: </span>
                <b>{o.miktar} {o.birim}</b> aktar · <span className="rozet yesil">{tl(o.kurtarilanDeger)} kurtarılır</span>
              </div>
              {eczaci && <button onClick={() => void uygula(o)}>Transferi yap</button>}
            </div>
          ))}
        </div>
      )}

      <div className="kart">
        <div className="kart-baslik">
          <h2>Partiler {hepsi ? '' : '(yalnızca riskli)'}</h2>
          <label style={{ flexDirection: 'row', alignItems: 'center', fontWeight: 400 }}>
            <input type="checkbox" checked={hepsi} onChange={(e) => setHepsi(e.target.checked)} /> Risksiz partileri de göster
          </label>
        </div>
        {satirlar.length === 0 ? <div className="bos">Riskli parti yok.</div> : (
          <table>
            <thead>
              <tr><th>Depo</th><th>Malzeme / lot</th><th>SKT</th><th className="sayi">Miktar</th><th className="sayi">Tüketim</th>
                <th>SKT'ye kadar tüketilecek</th><th className="sayi">İmhaya kalacak</th><th>Risk</th></tr>
            </thead>
            <tbody>
              {satirlar.map((p) => (
                <tr key={`${p.depoId}-${p.partiId}`}>
                  <td>{p.depo}</td>
                  <td>{p.malzeme}<div className="mono soluk">{p.lotNo}</div></td>
                  <td><Skt skt={p.skt} kalanGun={p.kalanGun} /></td>
                  <td className="sayi">{p.miktar} <span className="soluk kucuk-metin">{p.birim}</span></td>
                  <td className="sayi kucuk-metin">{sayi(p.gunlukTuketim, 1)}/gün</td>
                  <td>
                    <div className="zaman" title={`${p.tahminiTuketim} / ${p.miktar} tüketilir${p.tukenmeGunu != null ? ` · ${sayi(p.tukenmeGunu, 0)}. günde biter` : ''}`}>
                      <div style={{ width: `${(p.tahminiTuketim / p.miktar) * 100}%` }} />
                    </div>
                    <span className="soluk kucuk-metin">{p.tahminiTuketim}/{p.miktar}{p.tukenmeGunu != null && ` · ~${sayi(p.tukenmeGunu)}. günde biter`}</span>
                  </td>
                  <td className="sayi">{p.riskliMiktar > 0 ? <><b>{p.riskliMiktar}</b><div className="hata-metin">{tl(p.riskDegeri)}</div></> : '—'}</td>
                  <td><RiskRozeti seviye={p.seviye} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>

      {sabitEsikteYanlisAlarm.length > 0 && (
        <div className="uyari-kutu mavi">
          <b>Neden sabit eşik değil?</b> SKT'si 90 gün içinde olan {sabitEsikteYanlisAlarm.length} parti, tüketim hızına göre miadından önce bitecek
          (örn. {sabitEsikteYanlisAlarm[0].malzeme}, {sabitEsikteYanlisAlarm[0].depo}: {sabitEsikteYanlisAlarm[0].miktar} adet, {sabitEsikteYanlisAlarm[0].kalanGun} gün, {sayi(sabitEsikteYanlisAlarm[0].gunlukTuketim, 1)}/gün).
          "90 gün kala uyar" kuralı bunları da alarm listesine koyardı.
        </div>
      )}
      {eleman}
    </div>
  )
}

function Kutu({ baslik, deger, alt, kirmizi }: { baslik: string; deger: string; alt?: string; kirmizi?: boolean }) {
  return (
    <div className="kart istatistik">
      <span className="etiket">{baslik}</span>
      <span className={`deger ${kirmizi ? 'deger-panik' : ''}`} style={{ fontSize: 20 }}>{deger}</span>
      {alt && <span className="etiket">{alt}</span>}
    </div>
  )
}
