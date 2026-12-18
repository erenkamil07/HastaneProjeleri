import { useState } from 'react'
import { Ikon } from '../../ikon'
import { ENGEL_BASLIK } from '../alan/besDogru'
import { Baslik, Bos, dokun, etiket, EylemButonu, mono, R, Rozet, yazi } from '../bilesen/temel'
import type { KuyrukSatiri } from '../depo/kuyruk'
import { useDurum, useKuyrukSatirlari } from '../durum'

type Sekme = 'HEPSI' | 'KUYRUKTA' | 'KARANTINA'
const RENK: Record<string, string> = { Kuyrukta: R.uyari, Kabul: R.onay, Karantina: R.engel, Reddedildi: R.engel }
const ETIKET: Record<string, string> = { Kuyrukta: 'KUYRUKTA', Kabul: 'KABUL', Karantina: 'KARANTİNA', Reddedildi: 'RET' }
const saat = (iso: string) => new Date(iso).toLocaleTimeString('tr-TR')
const saatFarki = (ms: number) => (Math.abs(ms) < 50 ? '0.0 sn' : `${ms > 0 ? '+' : '−'}${(Math.abs(ms) / 1000).toFixed(1)} sn`)

export default function Senkron() {
  const d = useDurum()
  const satirlar = useKuyrukSatirlari()
  const [sekme, setSekme] = useState<Sekme>('HEPSI')
  const [mesaj, setMesaj] = useState<string | null>(null)
  const gosterilen = satirlar.filter((s) => sekme === 'HEPSI' || (sekme === 'KUYRUKTA' ? s.durum === 'Kuyrukta' : s.durum === 'Karantina'))

  const senkronla = async () => {
    setMesaj(null)
    try {
      const r = await d.senkronla()
      const k = r.filter((x) => x.sonuc === 'Kabul').length
      const q = r.filter((x) => x.sonuc === 'Karantina').length
      if (q) dokun.hata(); else dokun.basari()
      setMesaj(r.length ? `${r.length} olay işlendi · ${k} kabul · ${q} karantina` : 'Kuyruk boş.')
    } catch (e) { dokun.uyari(); setMesaj(`Senkron başarısız: ${(e as Error).message}`) }
  }

  return (
    <>
      <Baslik ust={`${d.oturum.adSoyad} · ${d.cihaz}`} baslik="Senkron"
        sag={<button className="t-geri" onClick={d.cikis} aria-label="Oturumu kapat"><Ikon ad="cikis" boy={22} /></button>} />
      <div className="govde">
        <div className="izgara">
          <Hucre e="Bağlantı" d={d.cevrimici ? 'ONLINE' : 'OFFLINE'} renk={d.cevrimici ? R.onay : R.uyari} />
          <Hucre e="Kuyruk" d={String(d.bekleyen)} renk={d.bekleyen ? R.uyari : R.metin} />
          <Hucre e="Karantina" d={String(d.karantina)} renk={d.karantina ? R.engel : R.metin} />
        </div>
        <div className="izgara">
          <Hucre e="Son senkron" d={d.sonSenkron ? saat(d.sonSenkron) : '—'} />
          <Hucre e="Saat farkı (sunucu−cihaz)" d={saatFarki(d.saatFarkiMs)} genis />
        </div>
        <div style={{ display: 'flex', alignItems: 'center', gap: 12, padding: '12px 16px', borderBottom: `1px solid ${R.cizgi}` }}>
          <Ikon ad={d.ucakModu ? 'bulutYok' : 'bulut'} boy={20} renk={d.ucakModu ? R.uyari : R.ikincil} />
          <div style={{ flex: 1 }}>
            <div style={yazi(14, R.metin, 500)}>Uçak modu (demo)</div>
            <div style={yazi(12, R.ikincil)}>Ağı kesmeden çevrimdışı davranır; kayıtlar yerel kuyruğa yazılır.</div>
          </div>
          <button role="switch" aria-checked={d.ucakModu} aria-label="Uçak modu" className={`anahtar${d.ucakModu ? ' acik' : ''}`}
            onClick={() => { dokun.hafif(); d.ucakModuAyarla(!d.ucakModu) }} />
        </div>
        <div style={{ padding: '12px 16px', display: 'flex', flexDirection: 'column', gap: 8 }}>
          <EylemButonu metin={d.senkronda ? 'SENKRONLANIYOR…' : `ŞİMDİ SENKRONLA · ${d.bekleyen}`} ikon="senkron" onClick={senkronla} pasif={!d.cevrimici || d.senkronda} />
          {mesaj && <span style={mono(12, R.ikincil)}>{mesaj}</span>}
        </div>
        <div className="alt-sekmeler">
          {(['HEPSI', 'KUYRUKTA', 'KARANTINA'] as Sekme[]).map((s) => (
            <button key={s} onClick={() => setSekme(s)} style={{ borderBottomColor: sekme === s ? (s === 'KARANTINA' ? R.engel : R.imza) : 'transparent', ...etiket(sekme === s ? (s === 'KARANTINA' ? R.engel : R.metin) : R.soluk) }}>
              {s === 'HEPSI' ? `Tümü · ${satirlar.length}` : s === 'KUYRUKTA' ? `Kuyrukta · ${d.bekleyen}` : `Karantina · ${d.karantina}`}
            </button>
          ))}
        </div>
        {gosterilen.length === 0 && <Bos ikon="senkron" metin="Kayıt yok" alt="Bu cihazda yapılan uygulamalar burada olay olay görünür." />}
        {gosterilen.map((s) => <OlaySatiri key={s.id} s={s} />)}
      </div>
    </>
  )
}

function Hucre({ e, d, renk = R.metin, genis }: { e: string; d: string; renk?: string; genis?: boolean }) {
  return <div style={genis ? { flex: 2 } : undefined}><span style={etiket(R.ikincil, 10)}>{e}</span><span style={mono(16, renk, true)}>{d}</span></div>
}

function OlaySatiri({ s }: { s: KuyrukSatiri }) {
  const renk = RENK[s.durum]
  const fark = s.sunucuZamani ? (Date.parse(s.sunucuZamani) - Date.parse(s.olay.cihazZamani)) / 1000 : null
  return (
    <div className="olay">
      <span className="bar" style={{ background: renk }} />
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
        <span style={mono(13, R.metin, true)}>…{s.id.slice(-6)} <span style={{ color: R.ikincil, fontWeight: 400 }}>#{s.olay.cihazSira} · {s.kanal === 'Anlik' ? 'ANLIK' : 'KUYRUK'}</span></span>
        <Rozet metin={ETIKET[s.durum]} renk={renk} dolu={s.durum === 'Karantina'} />
      </div>
      <span style={yazi(14, R.metin, 500)} className="tek-satir">{s.hasta} · {s.ilac}</span>
      <span style={mono(11, R.ikincil)}>cihaz {saat(s.olay.cihazZamani)} → sunucu {s.sunucuZamani ? saat(s.sunucuZamani) : '—'}{fark != null ? `  Δ${fark >= 0 ? '+' : ''}${fark.toFixed(0)} sn` : ''}</span>
      {s.neden && s.durum !== 'Kabul' && (
        <div className="neden" style={{ borderColor: renk }}>
          <span style={etiket(renk)}>{ENGEL_BASLIK[s.neden] ?? s.neden.replaceAll('_', ' ')}</span>
          {s.aciklama && <span style={yazi(12, R.metin)}>{s.aciklama}</span>}
          {s.durum === 'Karantina' && <span style={yazi(11, R.ikincil)}>Sorumlu hemşirenin inceleme kuyruğuna düştü.</span>}
        </div>
      )}
    </div>
  )
}
