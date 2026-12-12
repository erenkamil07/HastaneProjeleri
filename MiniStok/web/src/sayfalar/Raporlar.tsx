import { useState } from 'react'
import { api, sayi, tarih, tl } from '../api'
import { useVeri } from '../ortak'

interface StokDegeri { depo: string; miadiGecmis: number; gun0_30: number; gun31_90: number; gun91_180: number; gun180Ustu: number; toplam: number }
interface Imha { ay: string; depo: string; kalem: number; miktar: number; deger: number; enCokKayip: string }
interface FefoUyum { depo: string; cikisSayisi: number; istisna: number; uyumYuzde: number; sarfMiktar: number }
interface Mutabakat { malzeme: string; lotNo: string; skt: string; stokMiktar: number; stoktakiKutu: number; fark: number }

const bantlar: { k: keyof StokDegeri; ad: string; renk: string }[] = [
  { k: 'miadiGecmis', ad: 'Miadı geçmiş', renk: '#b42318' },
  { k: 'gun0_30', ad: '0–30 gün', renk: '#e8590c' },
  { k: 'gun31_90', ad: '31–90 gün', renk: '#e6a700' },
  { k: 'gun91_180', ad: '91–180 gün', renk: '#7fb8b1' },
  { k: 'gun180Ustu', ad: '180+ gün', renk: '#0f6e66' },
]

export default function Raporlar() {
  const [ay, setAy] = useState(6)
  const deger = useVeri(() => api<StokDegeri[]>('/api/raporlar/stok-degeri'))
  const imha = useVeri(() => api<Imha[]>(`/api/raporlar/imha?ay=${ay}`), [ay])
  const fefo = useVeri(() => api<FefoUyum[]>('/api/raporlar/fefo-uyum?gun=30'))
  const mut = useVeri(() => api<Mutabakat[]>('/api/raporlar/its-mutabakat'))
  const hata = deger.hata ?? imha.hata ?? fefo.hata ?? mut.hata
  const farkli = (mut.veri ?? []).filter((m) => m.fark !== 0)

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Raporlar</h1>
          <p>SQL Server görünüm ve saklı yordamlarından: rapor.vw_StokDetay, sp_StokDegeriSktBandi (PIVOT), sp_ImhaRaporu, sp_FefoUyum, sp_ItsMutabakat.</p>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      <div className="kart">
        <div className="kart-baslik">
          <h2>Stok değerinin SKT bantlarına dağılımı</h2>
          <div className="lejant">{bantlar.map((b) => <span key={b.k} style={{ '--r': b.renk } as React.CSSProperties}>{b.ad}</span>)}</div>
        </div>
        <table>
          <thead><tr><th>Depo</th><th style={{ width: '40%' }}></th>{bantlar.map((b) => <th key={b.k} className="sayi">{b.ad}</th>)}<th className="sayi">Toplam</th></tr></thead>
          <tbody>
            {(deger.veri ?? []).map((d) => (
              <tr key={d.depo}>
                <td>{d.depo}</td>
                <td>
                  <div className="yigilmis" title={tl(d.toplam)}>
                    {bantlar.map((b) => <div key={b.k} style={{ width: `${((d[b.k] as number) / d.toplam) * 100}%`, background: b.renk }} />)}
                  </div>
                </td>
                {bantlar.map((b) => <td key={b.k} className={`sayi kucuk-metin ${b.k === 'miadiGecmis' && d.miadiGecmis > 0 ? 'hata-metin' : ''}`}>{sayi(d[b.k] as number)}</td>)}
                <td className="sayi"><b>{tl(d.toplam)}</b></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="izgara-2">
        <div className="kart">
          <div className="kart-baslik">
            <h2>İmha kaybı</h2>
            <select value={ay} onChange={(e) => setAy(Number(e.target.value))}>
              <option value={1}>Bu ay</option><option value={3}>Son 3 ay</option><option value={6}>Son 6 ay</option><option value={12}>Son 12 ay</option>
            </select>
          </div>
          {(imha.veri ?? []).length === 0 ? <div className="bos">Bu dönemde imha yok.</div> : (
            <table>
              <thead><tr><th>Ay</th><th>Depo</th><th className="sayi">Miktar</th><th className="sayi">Kayıp</th><th>En çok kaybettiren</th></tr></thead>
              <tbody>
                {imha.veri!.map((i) => (
                  <tr key={i.ay + i.depo}><td>{i.ay}</td><td>{i.depo}</td><td className="sayi">{i.miktar}</td><td className="sayi hata-metin">{tl(i.deger)}</td><td className="kucuk-metin">{i.enCokKayip}</td></tr>
                ))}
              </tbody>
              <tfoot><tr><th colSpan={3}>Toplam</th><th className="sayi">{tl(imha.veri!.reduce((t, i) => t + i.deger, 0))}</th><th></th></tr></tfoot>
            </table>
          )}
        </div>
        <div className="kart">
          <h2>FEFO uyumu (son 30 gün)</h2>
          <table>
            <thead><tr><th>Depo</th><th className="sayi">Çıkış</th><th className="sayi">Gerekçeli istisna</th><th className="sayi">Uyum</th></tr></thead>
            <tbody>
              {(fefo.veri ?? []).map((f) => (
                <tr key={f.depo}><td>{f.depo}</td><td className="sayi">{f.cikisSayisi}</td><td className="sayi">{f.istisna}</td>
                  <td className={`sayi ${f.uyumYuzde < 98 ? 'sure-kritik' : ''}`}>%{sayi(f.uyumYuzde, 1)}</td></tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <div className="kart">
        <h2>İTS mutabakatı</h2>
        <p className="soluk kucuk-metin">Karekod takipli partilerde "stokta" durumundaki kutu sayısı, depolardaki toplam miktara eşit olmalı.</p>
        {mut.veri && (farkli.length === 0
          ? <div className="uyari-kutu yesil">{mut.veri.length} İTS partisinin tamamı tutarlı ({sayi(mut.veri.reduce((t, m) => t + m.stokMiktar, 0))} kutu).</div>
          : (
            <table>
              <thead><tr><th>Malzeme</th><th>Lot</th><th>SKT</th><th className="sayi">Stok</th><th className="sayi">Kutu</th><th className="sayi">Fark</th></tr></thead>
              <tbody>{farkli.map((m) => (
                <tr key={m.lotNo}><td>{m.malzeme}</td><td className="mono">{m.lotNo}</td><td>{tarih(m.skt)}</td><td className="sayi">{m.stokMiktar}</td><td className="sayi">{m.stoktakiKutu}</td><td className="sayi hata-metin">{m.fark}</td></tr>
              ))}</tbody>
            </table>
          ))}
      </div>
    </div>
  )
}
