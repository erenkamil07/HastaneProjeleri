import { useCallback, useEffect, useState } from 'react'
import { api, cikisYap, girisYap, oturumAl, saatSn, type Oturum, type Pano, type Zincir } from './api'
import { Ikon, type IkonAdi } from './ikon'
import EtiketSayfasi from './sayfalar/Etiketler'
import IncelemeSayfasi from './sayfalar/Inceleme'
import OrderSayfasi from './sayfalar/Orderlar'
import PanoSayfasi from './sayfalar/Pano'

type Sayfa = 'pano' | 'orderlar' | 'inceleme' | 'etiketler'
const SAYFALAR: { k: Sayfa; ad: string; ikon: IkonAdi }[] = [
  { k: 'pano', ad: 'Servis Panosu', ikon: 'pano' },
  { k: 'orderlar', ad: 'Orderlar', ikon: 'order' },
  { k: 'inceleme', ad: 'İnceleme Kuyruğu', ikon: 'inceleme' },
  { k: 'etiketler', ad: 'Etiket Basımı', ikon: 'etiket' },
]
const ROL_ADI: Record<string, string> = { Hekim: 'HEKİM', Sorumlu: 'SORUMLU HEMŞİRE', Hemsire: 'HEMŞİRE · İZLEYİCİ' }

export default function App() {
  const [oturum, setOturum] = useState<Oturum | null>(oturumAl)
  if (!oturum) return <Giris onGiris={setOturum} />
  return <Kabuk oturum={oturum} onCikis={() => { cikisYap(); setOturum(null) }} />
}

function Kabuk({ oturum, onCikis }: { oturum: Oturum; onCikis: () => void }) {
  const [sayfa, setSayfa] = useState<Sayfa>(() => (location.hash.slice(1) as Sayfa) || (oturum.rol === 'Hekim' ? 'orderlar' : 'pano'))
  const [pano, setPano] = useState<Pano | null>(null)
  const [zincir, setZincir] = useState<Zincir | null>(null)
  const [sonYoklama, setSonYoklama] = useState<string | null>(null)
  const [bagli, setBagli] = useState(true)
  const [surum, setSurum] = useState(0)

  const yenile = useCallback(async () => {
    try {
      const [p, z] = await Promise.all([api<Pano>('/api/pano'), api<Zincir>('/api/denetim/zincir')])
      setPano(p); setZincir(z); setBagli(true); setSonYoklama(new Date().toISOString())
    } catch (e) {
      setBagli(false)
      if ((e as { durum?: number }).durum === 401) onCikis()
    }
  }, [onCikis])

  // SignalR yok, bilinçli olarak polling: 5 sn.
  useEffect(() => { yenile(); const t = setInterval(yenile, 5000); return () => clearInterval(t) }, [yenile, surum])
  useEffect(() => { location.hash = sayfa }, [sayfa])

  const sifirla = async () => {
    if (!confirm('Demo verisi sıfırlansın mı? Tüm uygulama kayıtları, incelemeler ve order değişiklikleri silinir; dozlar şimdiki saate göre yeniden planlanır.')) return
    await api('/api/demo/sifirla', { method: 'POST' })
    setSurum((s) => s + 1)
  }

  return (
    <div className="kabuk">
      <aside className="ray">
        <div className="ray-logo"><Ikon ad="kalkan" boy={20} renk="var(--imza)" />Doz<b>Kalkan</b></div>
        <nav>
          {SAYFALAR.map((s) => (
            <button key={s.k} className={`ray-ogesi${sayfa === s.k ? ' aktif' : ''}`} onClick={() => setSayfa(s.k)}>
              <Ikon ad={s.ikon} />{s.ad}
              {s.k === 'inceleme' && pano && pano.acikInceleme > 0 && <span className="sayac">{pano.acikInceleme}</span>}
            </button>
          ))}
        </nav>
        <div className="ray-alt">
          <div>
            <div style={{ fontWeight: 600, fontSize: 14 }}>{oturum.adSoyad}</div>
            <div className="etiket" style={{ color: 'var(--imza)', marginTop: 3 }}>{ROL_ADI[oturum.rol]}</div>
          </div>
          {oturum.rol === 'Sorumlu' && <button className="dugme uyari kucuk" onClick={sifirla}><Ikon ad="sifirla" boy={14} />Demo sıfırla</button>}
          <button className="dugme ikincil kucuk" onClick={onCikis}><Ikon ad="cikis" boy={14} />Çıkış</button>
        </div>
      </aside>
      <div className="ana">
        <div className="telemetri">
          <span><span className="nokta" style={{ background: bagli ? 'var(--onay)' : 'var(--uyari)' }} />{bagli ? 'ONLINE' : 'BAĞLANTI YOK'}</span>
          <span>DAHİLİYE 3 · {pano?.hastalar.length ?? 0} YATAK</span>
          {zincir && (
            <span title={`${zincir.kayit} kayıt SHA-256 zinciriyle doğrulandı`} style={{ color: zincir.saglam ? 'var(--onay)' : 'var(--engel)' }}>
              <span className="nokta" style={{ background: zincir.saglam ? 'var(--onay)' : 'var(--engel)' }} />
              ZİNCİR: {zincir.saglam ? 'SAĞLAM' : `KIRIK · …${zincir.kirikKayit?.slice(-6)}`} · {zincir.kayit} KAYIT
              {pano?.sonUygulamalar[0] && zincir.saglam && <span className="ikincil"> · SON {pano.sonUygulamalar[0].ozetKisa}</span>}
            </span>
          )}
          {pano && pano.acikInceleme > 0 && (
            <button onClick={() => setSayfa('inceleme')} className="rozet dolu" style={{ color: 'var(--engel)', border: 0, cursor: 'pointer' }}>
              <span>KARANTİNA: {pano.acikInceleme}</span>
            </button>
          )}
          <span className="sag">YOKLAMA {sonYoklama ? saatSn(sonYoklama) : '—'} · 5 SN</span>
        </div>
        <main className="icerik">
          {sayfa === 'pano' && <PanoSayfasi pano={pano} />}
          {sayfa === 'orderlar' && <OrderSayfasi oturum={oturum} degisti={yenile} />}
          {sayfa === 'inceleme' && <IncelemeSayfasi oturum={oturum} degisti={yenile} />}
          {sayfa === 'etiketler' && <EtiketSayfasi />}
        </main>
      </div>
    </div>
  )
}

const KULLANICILAR = [
  { ad: 'murat', adSoyad: 'Dr. Murat Öztürk', rol: 'HEKİM · ORDER YAZAR' },
  { ad: 'sevgi', adSoyad: 'Sevgi Yıldız', rol: 'SORUMLU HEMŞİRE · İNCELEME' },
  { ad: 'elif', adSoyad: 'Elif Aydın', rol: 'HEMŞİRE · İZLEYİCİ' },
]

function Giris({ onGiris }: { onGiris: (o: Oturum) => void }) {
  const [secili, setSecili] = useState('murat')
  const [hata, setHata] = useState<string | null>(null)
  const [bekle, setBekle] = useState(false)
  const gir = async () => {
    setBekle(true); setHata(null)
    try { onGiris(await girisYap(secili)) } catch (e) { setHata((e as Error).message) } finally { setBekle(false) }
  }
  return (
    <div className="giris">
      <div className="giris-kutu">
        <div style={{ padding: '26px 20px 18px' }}>
          <div className="ray-logo" style={{ padding: 0, height: 'auto', border: 0, fontSize: 24 }}><Ikon ad="kalkan" boy={22} renk="var(--imza)" />Doz<b>Kalkan</b></div>
          <div className="ikincil" style={{ fontSize: 13, marginTop: 8 }}>Servis paneli · hekim order'ları, inceleme kuyruğu, etiket basımı</div>
        </div>
        <div className="etiket" style={{ padding: '0 20px 8px' }}>Demo kullanıcı</div>
        {KULLANICILAR.map((k) => (
          <button key={k.ad} className={`giris-satir${secili === k.ad ? ' aktif' : ''}`} onClick={() => setSecili(k.ad)}>
            <Ikon ad="kullanici" renk={secili === k.ad ? 'var(--imza)' : 'var(--soluk)'} />
            <span style={{ flex: 1 }}>
              <span style={{ display: 'block', fontWeight: 600 }}>{k.adSoyad}</span>
              <span className="etiket" style={{ color: secili === k.ad ? 'var(--imza)' : undefined }}>{k.rol}</span>
            </span>
            <span className="rozet mono" style={{ color: 'var(--soluk)' }}><span>DEMO</span></span>
          </button>
        ))}
        <div style={{ padding: 20, borderTop: '1px solid var(--cizgi)', display: 'flex', flexDirection: 'column', gap: 10 }}>
          {hata && <div className="hata">{hata}</div>}
          <button className="dugme" style={{ height: 48 }} disabled={bekle} onClick={gir}><Ikon ad="kalkan" />{bekle ? 'Giriş…' : 'Giriş yap'}</button>
        </div>
      </div>
    </div>
  )
}
