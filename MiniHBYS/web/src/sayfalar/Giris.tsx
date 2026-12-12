import { useState } from 'react'
import { girisYap } from '../api'

// Demo hesapları (sentetik). Hepsinin şifresi aynı; README'de yazılı.
const demoHesaplar = [
  { ad: 'sekreter', aciklama: 'Hasta kabul' },
  { ad: 'dr.kaplan', aciklama: 'Hekim · Dahiliye' },
  { ad: 'dr.polat', aciklama: 'Hekim · Nöroloji' },
  { ad: 'faturaci', aciklama: 'Fatura birimi' },
  { ad: 'yonetici', aciklama: 'Raporlar, e-Nabız, denetim' },
]
const DEMO_SIFRE = 'Demo.2026!'

export default function Giris() {
  const [kullaniciAdi, setKullaniciAdi] = useState('')
  const [sifre, setSifre] = useState('')
  const [hata, setHata] = useState<string>()
  const [bekliyor, setBekliyor] = useState(false)

  async function gonder(k = kullaniciAdi, s = sifre) {
    setHata(undefined)
    setBekliyor(true)
    try {
      await girisYap(k, s)
    } catch (e) {
      setHata((e as Error).message)
    } finally {
      setBekliyor(false)
    }
  }

  return (
    <div className="giris-sayfa">
      <form className="kart giris-kart" onSubmit={(e) => { e.preventDefault(); void gonder() }}>
        <div className="logo koyu">
          <img src="/favicon.svg" width={32} height={32} alt="" />
          <div>MiniHBYS<small>Hastane bilgi yönetim simülatörü</small></div>
        </div>
        <label>Kullanıcı adı
          <input autoFocus autoComplete="username" value={kullaniciAdi} onChange={(e) => setKullaniciAdi(e.target.value)} />
        </label>
        <label>Şifre
          <input type="password" autoComplete="current-password" value={sifre} onChange={(e) => setSifre(e.target.value)} />
        </label>
        {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
        <button disabled={bekliyor || !kullaniciAdi || !sifre}>{bekliyor ? 'Giriş yapılıyor…' : 'Giriş yap'}</button>

        <div className="demo-hesaplar">
          <div className="soluk kucuk-metin">Demo hesapları (şifre: <span className="mono">{DEMO_SIFRE}</span>)</div>
          {demoHesaplar.map((h) => (
            <button type="button" key={h.ad} className="ikincil kucuk" disabled={bekliyor}
              onClick={() => { setKullaniciAdi(h.ad); setSifre(DEMO_SIFRE); void gonder(h.ad, DEMO_SIFRE) }}>
              <span className="mono">{h.ad}</span> <span className="soluk">· {h.aciklama}</span>
            </button>
          ))}
        </div>
      </form>
    </div>
  )
}
