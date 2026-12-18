import { useCallback, useEffect, useState } from 'react'
import { api, ApiHatasi, sayi, tarihSaat, yolAdi, type OrderSatiri, type OrderSurumu, type Oturum } from '../api'
import { Ikon, Rozet } from '../ikon'

export default function OrderSayfasi({ oturum, degisti }: { oturum: Oturum; degisti: () => void }) {
  const [orderlar, setOrderlar] = useState<OrderSatiri[] | null>(null)
  const [acik, setAcik] = useState<number | null>(null)
  const yukle = useCallback(async () => setOrderlar(await api<OrderSatiri[]>('/api/orderlar')), [])
  useEffect(() => { yukle(); const t = setInterval(yukle, 10000); return () => clearInterval(t) }, [yukle])
  const hekim = oturum.rol === 'Hekim'
  const secili = orderlar?.find((o) => o.id === acik)

  return (
    <>
      <div className="sayfa-baslik">
        <div><div className="etiket">{hekim ? 'Hekim · order yazar' : 'Salt okunur'}</div><h1>Orderlar</h1></div>
        <div className="ikincil" style={{ fontSize: 13, maxWidth: 520, textAlign: 'right' }}>
          Her değişiklik sürümü bir artırır. Telefonda eski sürümle açık kalan kontrol ekranı 3 sn içinde <b style={{ color: 'var(--engel)' }}>ORDER DEĞİŞTİ</b> kilidine düşer.
        </div>
      </div>
      <div className="panel">
        <table className="tablo">
          <thead><tr><th>Yatak</th><th>Hasta</th><th>İlaç</th><th>Doz</th><th>Yol</th><th>Sıklık</th><th>Sürüm</th><th>Son değişiklik</th><th /></tr></thead>
          <tbody>
            {!orderlar && <tr><td colSpan={9} className="bos">Yükleniyor…</td></tr>}
            {orderlar?.map((o) => (
              <tr key={o.id} onClick={() => setAcik(o.id)} style={{ cursor: 'pointer', opacity: o.durum === 'Iptal' ? 0.5 : 1 }}>
                <td className="mono">{o.hasta.yatak}</td>
                <td style={{ fontWeight: 600 }}>{o.hasta.adSoyad}</td>
                <td>{o.ilac.ad} {o.ilac.yuksekRiskli && <Rozet metin="Yüksek risk" renk="var(--uyari)" />}</td>
                <td className="mono">{sayi(o.doz)} {o.dozBirim}</td>
                <td className="mono">{o.yol}</td>
                <td className="mono ikincil">{o.siklikSaat} sa</td>
                <td><span className="mono" style={{ color: o.surum > 1 ? 'var(--imza)' : 'var(--ikincil)', fontWeight: 700 }}>v{o.surum}</span> {o.durum === 'Iptal' && <Rozet metin="İptal" renk="var(--engel)" />}</td>
                <td className="ikincil" style={{ fontSize: 12 }}>{o.hekimAdi}<br /><span className="mono">{tarihSaat(o.guncellemeZamani)}</span></td>
                <td><span className="dugme ikincil kucuk">{hekim && o.durum === 'Aktif' ? 'Düzenle' : 'Geçmiş'}</span></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {secili && <Cekmece order={secili} hekim={hekim} kapat={() => setAcik(null)} kaydedildi={async () => { await yukle(); degisti() }} />}
    </>
  )
}

const NEDENLER = ['Doz titrasyonu', 'Böbrek fonksiyonuna göre', 'Klinik yanıt yetersiz', 'Yan etki', 'Hasta oral alamıyor']

function Cekmece({ order, hekim, kapat, kaydedildi }: { order: OrderSatiri; hekim: boolean; kapat: () => void; kaydedildi: () => Promise<void> }) {
  const [taban, setTaban] = useState(order) // düzenlemenin dayandığı sürüm
  const [doz, setDoz] = useState(String(order.doz).replace('.', ','))
  const [yol, setYol] = useState(order.yol)
  const [iptal, setIptal] = useState(false)
  const [neden, setNeden] = useState('')
  const [gecmis, setGecmis] = useState<OrderSurumu[]>([])
  const [hata, setHata] = useState<string | null>(null)
  const [cakisma, setCakisma] = useState<number | null>(null)
  const [kaydediliyor, setKaydediliyor] = useState(false)
  const [tamam, setTamam] = useState<number | null>(null)

  useEffect(() => { api<OrderSurumu[]>(`/api/orderlar/${order.id}/gecmis`).then(setGecmis) }, [order.id, order.surum])
  useEffect(() => { const k = (e: KeyboardEvent) => e.key === 'Escape' && kapat(); addEventListener('keydown', k); return () => removeEventListener('keydown', k) }, [kapat])

  const dozSayi = Number(doz.replace(',', '.'))
  const yollar = taban.ilac.uygunYollar.split(',').map((y) => y.trim()).filter(Boolean)
  const degisiklik = iptal || dozSayi !== taban.doz || yol !== taban.yol
  const gecerli = degisiklik && neden.trim().length >= 8 && (iptal || dozSayi > 0)
  const duzenlenebilir = hekim && taban.durum === 'Aktif' && cakisma === null && tamam === null

  const kaydet = async () => {
    setKaydediliyor(true); setHata(null)
    try {
      const r = await api<{ surum: number }>(`/api/orderlar/${order.id}`, {
        method: 'PUT', body: { beklenenSurum: taban.surum, doz: iptal ? null : dozSayi, yol: iptal ? null : yol, iptal, neden: neden.trim() },
      })
      setTamam(r.surum)
      await kaydedildi()
    } catch (e) {
      if (e instanceof ApiHatasi && e.kod === 'SURUM_CAKISMA') setCakisma(Number(e.ek?.surum ?? 0))
      else setHata((e as Error).message)
    } finally { setKaydediliyor(false) }
  }

  const guncelYukle = async () => {
    const tum = await api<OrderSatiri[]>('/api/orderlar')
    const g = tum.find((o) => o.id === order.id)!
    setTaban(g); setDoz(String(g.doz).replace('.', ',')); setYol(g.yol); setIptal(false); setCakisma(null)
    setGecmis(await api<OrderSurumu[]>(`/api/orderlar/${order.id}/gecmis`))
  }

  return (
    <>
      <div className="perde" onClick={kapat} />
      <aside className="cekmece" role="dialog" aria-label="Order düzenle">
        {cakisma !== null && <div className="kilit-bant"><Ikon ad="kilit" boy={15} />SÜRÜM ÇAKIŞMASI · SUNUCUDA v{cakisma} VAR</div>}
        <div className="panel-baslik" style={{ height: 64 }}>
          <div style={{ flex: 1 }}>
            <div className="etiket">{taban.hasta.yatak} · {taban.hasta.adSoyad}</div>
            <div style={{ fontWeight: 600, fontSize: 17 }}>{taban.ilac.ad}</div>
          </div>
          <span className="mono" style={{ color: 'var(--imza)', fontWeight: 700 }}>v{tamam ?? taban.surum}</span>
          <button className="dugme ikincil kucuk" onClick={kapat} aria-label="Kapat"><Ikon ad="carpi" boy={14} /></button>
        </div>
        <div className="cekmece-govde">
          {tamam !== null ? (
            <div style={{ border: '1px solid var(--onay)', borderRadius: 6, padding: 16, display: 'flex', gap: 12, alignItems: 'center' }}>
              <Ikon ad="muhur" boy={28} renk="var(--onay)" />
              <div><div style={{ fontWeight: 700, color: 'var(--onay)', letterSpacing: '.06em' }}>v{tamam} YAYINLANDI</div>
                <div className="ikincil" style={{ fontSize: 13 }}>Eski sürümle açık telefon ekranları kilitlenir; kuyruktaki eski kayıtlar karantinaya düşer.</div></div>
            </div>
          ) : duzenlenebilir ? (
            <>
              <div className="alan">
                <span className="etiket">İşlem</span>
                <div className="secenekler">
                  <button className={`secenek${!iptal ? ' aktif' : ''}`} onClick={() => setIptal(false)}>Doz / yol değiştir</button>
                  <button className={`secenek tehlike${iptal ? ' aktif' : ''}`} onClick={() => setIptal(true)}>Order'ı iptal et</button>
                </div>
              </div>
              {!iptal && (
                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                  <label className="alan"><span className="etiket">Doz ({taban.dozBirim})</span>
                    <input className="girdi mono" value={doz} onChange={(e) => setDoz(e.target.value)} inputMode="decimal" /></label>
                  <div className="alan"><span className="etiket">Yol</span>
                    <div className="secenekler">{yollar.map((y) => <button key={y} className={`secenek${yol === y ? ' aktif' : ''}`} onClick={() => setYol(y)}>{y}</button>)}</div></div>
                </div>
              )}
              <label className="alan"><span className="etiket">Değişiklik gerekçesi · zorunlu (en az 8 karakter)</span>
                <div className="secenekler">{NEDENLER.map((n) => <button key={n} className={`secenek${neden === n ? ' aktif' : ''}`} onClick={() => setNeden(n)}>{n}</button>)}</div>
                <textarea className="girdi" value={neden} onChange={(e) => setNeden(e.target.value)} placeholder="ya da yazın…" />
              </label>
            </>
          ) : (
            !hekim && <div className="ikincil" style={{ fontSize: 13 }}>Order'ı yalnızca hekim değiştirebilir. Aşağıda sürüm geçmişi var.</div>
          )}

          {(degisiklik || cakisma !== null) && tamam === null && (
            <div className="alan">
              <span className="etiket">{cakisma !== null ? `Taslağınız (v${taban.surum} üzerine) · sunucudaki güncel v${cakisma}` : `Fark · v${taban.surum} → v${taban.surum + 1}`}</span>
              <div className="diff">
                {iptal ? (
                  <><div className="eski"><span>−</span><span>AKTİF · {sayi(taban.doz)} {taban.dozBirim} {taban.yol}</span></div><div className="yeni"><span>+</span><span>İPTAL · bekleyen dozlar iptal</span></div></>
                ) : (
                  <>
                    {dozSayi !== taban.doz && <><div className="eski"><span>−</span><span>DOZ {sayi(taban.doz)} {taban.dozBirim}</span></div><div className="yeni"><span>+</span><span>DOZ {isNaN(dozSayi) ? '?' : sayi(dozSayi)} {taban.dozBirim}</span></div></>}
                    {yol !== taban.yol && <><div className="eski"><span>−</span><span>YOL {yolAdi(taban.yol)}</span></div><div className="yeni"><span>+</span><span>YOL {yolAdi(yol)}</span></div></>}
                  </>
                )}
              </div>
            </div>
          )}
          {hata && <div className="hata">{hata}</div>}

          <div className="alan">
            <span className="etiket">Sürüm geçmişi</span>
            <div className="surum-gecmis">
              {gecmis.slice().reverse().map((s) => (
                <div key={s.id}>
                  <span className="mono" style={{ color: 'var(--imza)', fontWeight: 700 }}>v{s.surum}</span>
                  <div>
                    <div className="mono">{s.durum === 'Iptal' ? 'İPTAL' : `${sayi(s.doz)} ${s.dozBirim} · ${s.yol}`}</div>
                    <div className="ikincil">{s.hekimAdi} · <span className="mono">{tarihSaat(s.zaman)}</span>{s.neden ? ` · ${s.neden}` : ''}</div>
                  </div>
                </div>
              ))}
            </div>
          </div>
        </div>
        <div className="cekmece-alt">
          {cakisma !== null ? (
            <button className="dugme" style={{ flex: 1 }} onClick={guncelYukle}><Ikon ad="sifirla" boy={15} />Güncel sürümü yükle</button>
          ) : tamam !== null ? (
            <button className="dugme ikincil" style={{ flex: 1 }} onClick={kapat}>Kapat</button>
          ) : duzenlenebilir ? (
            <>
              <button className="dugme ikincil" onClick={kapat}>Vazgeç</button>
              <button className={`dugme ${iptal ? 'engel' : 'onay'}`} style={{ flex: 1 }} disabled={!gecerli || kaydediliyor} onClick={kaydet}>
                <Ikon ad="muhur" boy={15} />{kaydediliyor ? 'Yayınlanıyor…' : iptal ? `İptal et · v${taban.surum + 1}` : `Yayınla · v${taban.surum + 1}`}
              </button>
            </>
          ) : <button className="dugme ikincil" style={{ flex: 1 }} onClick={kapat}>Kapat</button>}
        </div>
      </aside>
    </>
  )
}
