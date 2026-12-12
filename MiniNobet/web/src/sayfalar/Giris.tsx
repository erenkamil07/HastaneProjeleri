import { useState } from 'react'
import { girisYap } from '../api'

const demo = [
  { ad: 'sorumlu.acil', aciklama: 'Acil Tıp sorumlusu: ocak çizelgesini oluştur, onayla' },
  { ad: 'elif.aydin', aciklama: 'Acil asistanı: nöbetlerim, tercih, değişim' },
  { ad: 'can.demir', aciklama: 'Acil asistanı (Elif ile değişim talepleri var)' },
  { ad: 'sorumlu.dahiliye', aciklama: 'İç Hastalıkları sorumlusu' },
  { ad: 'yonetici', aciklama: 'Tüm birimler (salt okuma) ve raporlar' },
]
const SIFRE = 'Demo.2026!'

export default function Giris() {
  const [k, setK] = useState('')
  const [s, setS] = useState('')
  const [hata, setHata] = useState<string>()
  const [bekliyor, setBekliyor] = useState(false)

  async function gonder(ad = k, sifre = s) {
    setHata(undefined)
    setBekliyor(true)
    try { await girisYap(ad, sifre) } catch (e) { setHata((e as Error).message) } finally { setBekliyor(false) }
  }

  return (
    <div className="giris-sayfa">
      <form className="kart giris-kart" onSubmit={(e) => { e.preventDefault(); void gonder() }}>
        <div className="logo koyu">
          <img src="/favicon.svg" width={32} height={32} alt="" />
          <div>MiniNobet<small>Hekim nöbet çizelgesi</small></div>
        </div>
        <label>Kullanıcı adı<input autoFocus autoComplete="username" value={k} onChange={(e) => setK(e.target.value)} /></label>
        <label>Şifre<input type="password" autoComplete="current-password" value={s} onChange={(e) => setS(e.target.value)} /></label>
        {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
        <button disabled={bekliyor || !k || !s}>{bekliyor ? 'Giriş yapılıyor…' : 'Giriş yap'}</button>
        <div className="demo-hesaplar">
          <div className="soluk kucuk-metin">Demo hesapları (şifre: <span className="mono">{SIFRE}</span>)</div>
          {demo.map((h) => (
            <button type="button" key={h.ad} className="ikincil kucuk" disabled={bekliyor}
              onClick={() => { setK(h.ad); setS(SIFRE); void gonder(h.ad, SIFRE) }}>
              <span className="mono">{h.ad}</span> <span className="soluk">· {h.aciklama}</span>
            </button>
          ))}
        </div>
      </form>
    </div>
  )
}
