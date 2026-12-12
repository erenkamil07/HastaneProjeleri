import { Fragment, useEffect, useRef, useState } from 'react'
import { api, saatSn, tarihSaat } from '../api'
import { useAralik, useBildirim, useVeri } from '../ortak'

interface LbysCihaz {
  kod: string; ad: string; protokol: string; port: number; numuneTipi: string; dinliyor: boolean; bagliIstemci?: string
  sonMesaj?: string; mesajSayisi: number; hataSayisi: number; sonHata?: string
  eslesmeler: { cihazTestKodu: string; loincKodu: string; kisaAd: string; birim: string; carpan: number }[]
}
interface SimCihaz { kod: string; ad: string; protokol: string; port: number; durum: string; bagli: boolean; kapali: boolean; bekleyen: number; islenen: number; sonHata?: string }
interface Ariza { cerceveBozmaOrani: number; kopmaOrani: number }
interface Satir { no: number; zaman: string; cihaz: string; yon: string; metin: string }
interface Mesaj { id: number; cihazKodu: string; zaman: string; yon: string; tur: string; barkod?: string; ham: string; basarili: boolean; hata?: string }

const yonSinifi: Record<string, string> = { '←': 'y-gelen', '→': 'y-giden', '!': 'y-hata', '•': 'y-bilgi' }

/** <STX>, <ETX>, <ACK> gibi kontrol karakteri gösterimlerini renklendirir. */
function Metin({ m }: { m: string }) {
  return <>{m.split(/(<[A-Z]{2,3}>)/).map((p, i) => (/^<[A-Z]{2,3}>$/.test(p) ? <span key={i} className="kk">{p}</span> : p))}</>
}

export default function CihazMonitoru() {
  const { veri: cihazlar, hata, yenile } = useVeri(() => api<LbysCihaz[]>('/api/cihazlar'))
  const sim = useVeri(() => api<SimCihaz[]>('/sim/cihazlar'))
  const { goster, eleman } = useBildirim()
  const [ariza, setAriza] = useState<Ariza>()
  const [satirlar, setSatirlar] = useState<Satir[]>([])
  const [filtre, setFiltre] = useState('')
  const [secili, setSecili] = useState<string>()
  const son = useRef(0)
  const kutu = useRef<HTMLDivElement>(null)

  useEffect(() => { api<Ariza>('/sim/ariza').then(setAriza).catch(() => {}) }, [])
  useAralik(() => { void yenile(); void sim.yenile() }, 2000)
  useAralik(async () => {
    try {
      const yeni = await api<Satir[]>(`/api/cihazlar/hat?sonra=${son.current}`)
      if (yeni.length) {
        son.current = yeni[yeni.length - 1].no
        setSatirlar((s) => [...s, ...yeni].slice(-400))
      }
    } catch { /* geçici */ }
  }, 1000)
  useEffect(() => { kutu.current?.scrollTo({ top: kutu.current.scrollHeight }) }, [satirlar])

  async function arizaKaydet(a: Ariza) {
    try { setAriza(await api<Ariza>('/sim/ariza', { method: 'POST', body: a })); goster('Arıza ayarları uygulandı.', 'mavi') }
    catch (e) { goster((e as Error).message, 'kirmizi') }
  }
  async function guc(kod: string, acik: boolean) {
    try { await api(`/sim/cihazlar/${kod}/guc`, { method: 'POST', body: { acik } }); await sim.yenile() }
    catch (e) { goster((e as Error).message, 'kirmizi') }
  }

  const gorunen = satirlar.filter((s) => !filtre || s.cihaz === filtre)
  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Cihaz Monitörü</h1>
          <p>LBYS cihaz portları (TCP), sanal analizörler ve hat üzerindeki ham trafik.</p>
        </div>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      <div className="izgara-2">
        {(cihazlar ?? []).map((c) => {
          const s = sim.veri?.find((x) => x.kod === c.kod)
          return (
            <div key={c.kod} className="kart">
              <div className="kart-baslik">
                <h2><span className={`nokta ${c.bagliIstemci ? 'acik' : c.dinliyor ? 'bekle' : 'kapali'}`} /> {c.kod} <span className="soluk kucuk-metin">{c.ad}</span></h2>
                <span className="rozet mavi">{c.protokol === 'ASTM' ? 'ASTM E1381/E1394' : 'HL7 v2.5 / MLLP'}</span>
              </div>
              <dl className="ozellikler">
                <dt>LBYS portu</dt><dd className="mono">{c.port} · {c.dinliyor ? 'dinliyor' : 'kapalı'}</dd>
                <dt>Bağlı istemci</dt><dd className="mono">{c.bagliIstemci ?? '—'}</dd>
                <dt>Mesaj / hata</dt><dd>{c.mesajSayisi} / <span className={c.hataSayisi ? 'hata-metin' : ''}>{c.hataSayisi}</span></dd>
                <dt>Son mesaj</dt><dd>{c.sonMesaj ? tarihSaat(c.sonMesaj) : '—'}</dd>
                {c.sonHata && <><dt>Son hata</dt><dd className="hata-metin">{c.sonHata}</dd></>}
              </dl>
              <div className="ayrac" />
              {s ? (
                <div className="satir" style={{ justifyContent: 'space-between' }}>
                  <span className="kucuk-metin">
                    Sanal cihaz: <b>{s.kapali ? 'Kapalı' : s.durum}</b> · kuyruk {s.bekleyen} · işlenen {s.islenen}
                    {s.sonHata && <span className="hata-metin"> · {s.sonHata}</span>}
                  </span>
                  <button className={`kucuk ${s.kapali ? '' : 'ikincil'}`} onClick={() => void guc(c.kod, s.kapali)}>{s.kapali ? 'Cihazı aç' : 'Cihazı kapat'}</button>
                </div>
              ) : <span className="soluk kucuk-metin">Simülatöre ulaşılamıyor (port 5301).</span>}
              <div className="satir" style={{ marginTop: 8 }}>
                <button className="link" onClick={() => setSecili(secili === c.kod ? undefined : c.kod)}>
                  {secili === c.kod ? 'Ayrıntıyı gizle' : 'Test eşleştirmesi ve ham mesajlar'}
                </button>
              </div>
              {secili === c.kod && <CihazAyrinti c={c} />}
            </div>
          )
        })}
      </div>

      {ariza && (
        <div className="kart">
          <h2>Arıza enjeksiyonu</h2>
          <p className="soluk kucuk-metin">Protokol dayanıklılığını görmek için: bozuk çerçevede LBYS NAK döner ve cihaz yeniden gönderir; kopmada yarım mesaj kaydedilmez, cihaz numuneyi yeniden dener.</p>
          <div className="form-izgara">
            <label>Çerçeve bozma oranı: %{Math.round(ariza.cerceveBozmaOrani * 100)}
              <input type="range" min={0} max={0.5} step={0.05} value={ariza.cerceveBozmaOrani}
                onChange={(e) => setAriza({ ...ariza, cerceveBozmaOrani: Number(e.target.value) })} onMouseUp={() => void arizaKaydet(ariza)} />
            </label>
            <label>Bağlantı kopma oranı: %{Math.round(ariza.kopmaOrani * 100)}
              <input type="range" min={0} max={0.5} step={0.05} value={ariza.kopmaOrani}
                onChange={(e) => setAriza({ ...ariza, kopmaOrani: Number(e.target.value) })} onMouseUp={() => void arizaKaydet(ariza)} />
            </label>
          </div>
          <div className="satir" style={{ marginTop: 8 }}>
            <button className="kucuk ikincil" onClick={() => void arizaKaydet(ariza)}>Uygula</button>
            <button className="kucuk ikincil" onClick={() => void arizaKaydet({ cerceveBozmaOrani: 0, kopmaOrani: 0 })}>Sıfırla</button>
          </div>
        </div>
      )}

      <div className="kart">
        <div className="kart-baslik">
          <h2>Hat izleme</h2>
          <div className="satir">
            <select value={filtre} onChange={(e) => setFiltre(e.target.value)}>
              <option value="">Tüm cihazlar</option>
              {(cihazlar ?? []).map((c) => <option key={c.kod}>{c.kod}</option>)}
            </select>
            <button className="kucuk ikincil" onClick={() => setSatirlar([])}>Temizle</button>
          </div>
        </div>
        <p className="soluk kucuk-metin">← cihazdan gelen · → LBYS'nin gönderdiği · ! hata · kontrol karakterleri &lt;STX&gt; &lt;ETX&gt; &lt;ACK&gt; biçiminde gösterilir.</p>
        <div className="hat" ref={kutu}>
          {gorunen.length === 0 && <div className="soluk">Henüz trafik yok. Bir numuneyi cihaza yükleyin.</div>}
          {gorunen.map((s) => (
            <div key={s.no} className="s">
              <span className="z">{saatSn(s.zaman)}</span><span className="c">{s.cihaz}</span>
              <span className={yonSinifi[s.yon] ?? ''}>{s.yon} <Metin m={s.metin} /></span>
            </div>
          ))}
        </div>
      </div>
      {eleman}
    </div>
  )
}

function CihazAyrinti({ c }: { c: LbysCihaz }) {
  const { veri } = useVeri(() => api<Mesaj[]>(`/api/cihazlar/${c.kod}/mesajlar?take=20`), [c.kod])
  const [acik, setAcik] = useState<number>()
  return (
    <div className="yigin" style={{ marginTop: 8 }}>
      <table>
        <thead><tr><th>Cihaz kodu</th><th>LOINC</th><th>Test</th><th>Birim</th><th className="sayi">Çarpan</th></tr></thead>
        <tbody>
          {c.eslesmeler.map((e) => (
            <tr key={e.cihazTestKodu}>
              <td className="mono">{e.cihazTestKodu}</td><td className="mono">{e.loincKodu}</td><td>{e.kisaAd}</td><td>{e.birim}</td>
              <td className="sayi">{e.carpan === 1 ? '1' : <b title="Cihaz birimi LBYS biriminden farklı">{e.carpan}</b>}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <h3>Son ham mesajlar</h3>
      <table>
        <thead><tr><th>Zaman</th><th>Yön</th><th>Tür</th><th>Barkod</th><th>Durum</th><th></th></tr></thead>
        <tbody>
          {(veri ?? []).map((m) => (
            <Fragment key={m.id}>
              <tr className="tiklanir" onClick={() => setAcik(acik === m.id ? undefined : m.id)}>
                <td>{saatSn(m.zaman)}</td><td>{m.yon}</td><td>{m.tur}</td><td className="mono">{m.barkod ?? '—'}</td>
                <td>{m.basarili ? <span className="rozet yesil">İşlendi</span> : <span className="rozet kirmizi">Hata</span>} {m.hata && <span className="hata-metin">{m.hata}</span>}</td>
                <td className="soluk kucuk-metin">{acik === m.id ? 'gizle' : 'ham mesaj'}</td>
              </tr>
              {acik === m.id && <tr><td colSpan={6}><pre className="ham-mesaj">{m.ham}</pre></td></tr>}
            </Fragment>
          ))}
        </tbody>
      </table>
    </div>
  )
}
