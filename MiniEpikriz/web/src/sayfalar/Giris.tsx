import { useState } from 'react'
import { girisYap } from '../api'

const demo = [
  { ad: 'dr.selin', aciklama: 'Dahiliye uzmanı: taslak düzenler ve onaylar' },
  { ad: 'asistan.emre', aciklama: 'Dahiliye asistanı: taslak üretir, onaylayamaz' },
  { ad: 'dr.murat', aciklama: 'Kardiyoloji uzmanı' },
  { ad: 'dr.ayse', aciklama: 'Göğüs Hastalıkları uzmanı' },
  { ad: 'kalite', aciklama: 'Kalite birimi: tüm servisler (salt okuma) ve raporlar' },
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
          <div>MiniEpikriz<small>Kaynağa bağlı epikriz taslağı</small></div>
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
