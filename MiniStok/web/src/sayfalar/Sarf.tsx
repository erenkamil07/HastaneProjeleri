import { useEffect, useState } from 'react'
import type { CikisKalemi, IslemSonucu, Malzeme } from '../api'
import { ApiHatasi, api, gsCevir, tarih } from '../api'
import { DepoSecici, Skt, kalanGunHesapla, useVeri } from '../ortak'

interface Kutu { karekod: string; insanOkunur: string; lotNo: string; skt: string; seriNo: string }
interface Kayit { zaman: string; mesaj: string; uyari?: string; tur: 'yesil' | 'kirmizi' | 'sari' }

export default function Sarf() {
  const [depoId, setDepoId] = useState<number>()
  const [hasta, setHasta] = useState('')
  const [okutma, setOkutma] = useState('')
  const [fefo, setFefo] = useState<{ karekod: string; mesaj: string }>()
  const [gerekce, setGerekce] = useState('')
  const [kayitlar, setKayitlar] = useState<Kayit[]>([])
  const { veri: malzemeler } = useVeri(() => api<Malzeme[]>('/api/malzemeler'))

  const kaydet = (k: Omit<Kayit, 'zaman'>) => setKayitlar((l) => [{ ...k, zaman: new Date().toLocaleTimeString('tr-TR') }, ...l].slice(0, 12))

  async function karekodSarf(karekod: string, g?: string) {
    try {
      const s = await api<IslemSonucu>('/api/sarf', { method: 'POST', body: { depoId, karekod: gsCevir(karekod), hastaProtokol: hasta, gerekce: g ?? null } })
      kaydet({ mesaj: s.mesaj + (g ? ` (FEFO istisnası: ${g})` : ''), uyari: s.uyari, tur: 'yesil' })
      setFefo(undefined); setGerekce('')
    } catch (e) {
      if (e instanceof ApiHatasi && e.kod === 'FEFO_UYARI') setFefo({ karekod, mesaj: e.message })
      else kaydet({ mesaj: (e as Error).message, tur: 'kirmizi' })
    }
  }

  const hazir = !!depoId && hasta.trim().length > 0
  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Hastaya Sarf</h1>
          <p>İTS takipli ilaçta kutu karekodu okutulur (kutu "kullanıldı" olur, tekrar okutulamaz). Tıbbi malzemede miktar girilir; parti FEFO ile otomatik seçilir.</p>
        </div>
        <DepoSecici deger={depoId} degistir={setDepoId} />
      </div>

      <div className="kart form-izgara">
        <label>Hasta protokol no<input value={hasta} onChange={(e) => setHasta(e.target.value)} placeholder="ör. 2026123456" /></label>
      </div>

      <div className="izgara-2">
        <div className="kart yigin" style={{ gap: 10 }}>
          <h2>İlaç (karekod)</h2>
          <form onSubmit={(e) => { e.preventDefault(); if (okutma.trim()) void karekodSarf(okutma.trim()); setOkutma('') }}>
            <input className="okutma" style={{ width: '100%' }} disabled={!hazir} value={okutma} onChange={(e) => setOkutma(e.target.value)}
              placeholder={hazir ? 'Karekodu okutun…' : 'Önce hasta protokol no girin'} />
          </form>
          {fefo && (
            <div className="uyari-kutu sari yigin" style={{ gap: 6 }}>
              <span><b>FEFO uyarısı.</b> {fefo.mesaj}</span>
              <input placeholder="Gerekçe (ör. erken partinin kutusu hasarlı)" value={gerekce} onChange={(e) => setGerekce(e.target.value)} />
              <div className="satir">
                <button className="kucuk" disabled={!gerekce.trim()} onClick={() => void karekodSarf(fefo.karekod, gerekce.trim())}>Gerekçeyle uygula</button>
                <button className="kucuk ikincil" onClick={() => { setFefo(undefined); kaydet({ mesaj: 'Kutu rafa geri kondu; erken miatlı parti kullanılacak.', tur: 'sari' }) }}>Vazgeç</button>
              </div>
            </div>
          )}
          {depoId && <Raf depoId={depoId} malzemeler={(malzemeler ?? []).filter((m) => m.itsTakipli)} okut={(k) => hazir && void karekodSarf(k)} hazir={hazir} />}
        </div>
        <div className="kart yigin" style={{ gap: 10 }}>
          <h2>Tıbbi malzeme (miktar)</h2>
          {depoId && <MalzemeSarf depoId={depoId} hasta={hasta} hazir={hazir} malzemeler={(malzemeler ?? []).filter((m) => !m.itsTakipli)} kaydet={kaydet} />}
        </div>
      </div>

      {kayitlar.length > 0 && (
        <div className="kart yigin" style={{ gap: 6 }}>
          <h2>Bu oturumdaki işlemler</h2>
          {kayitlar.map((k, i) => (
            <div key={i} className={`uyari-kutu ${k.tur}`}><span className="mono">{k.zaman}</span> · {k.mesaj}{k.uyari && <b> · {k.uyari}</b>}</div>
          ))}
        </div>
      )}
    </div>
  )
}

/** Simülasyon: raftaki kutulardan rastgele birkaçı (farklı partilerden olabilir). */
function Raf({ depoId, malzemeler, okut, hazir }: { depoId: number; malzemeler: Malzeme[]; okut: (k: string) => void; hazir: boolean }) {
  const [malzemeId, setMalzemeId] = useState<number>()
  const [kutular, setKutular] = useState<Kutu[]>([])
  const getir = async (id = malzemeId) => { if (id) setKutular(await api<Kutu[]>(`/api/karekod/ornek?depoId=${depoId}&malzemeId=${id}&adet=6`)) }
  useEffect(() => { setKutular([]) }, [depoId])
  return (
    <div className="yigin" style={{ gap: 6, borderTop: '1px solid var(--cizgi)', paddingTop: 10 }}>
      <span className="soluk kucuk-metin">Simülasyon: raftan kutu al. Kutuya tıklamak karekodu okutmaktır.</span>
      <div className="satir">
        <select value={malzemeId ?? ''} onChange={(e) => { const id = Number(e.target.value) || undefined; setMalzemeId(id); void getir(id) }}>
          <option value="">İlaç seçin…</option>
          {malzemeler.map((m) => <option key={m.id} value={m.id}>{m.ad}</option>)}
        </select>
        {malzemeId && <button className="kucuk ikincil" onClick={() => void getir()}>Başka kutular</button>}
      </div>
      {malzemeId && kutular.length === 0 && <span className="soluk">Bu depoda bu ilaçtan kutu yok.</span>}
      <div className="karekod-liste">
        {kutular.map((k) => (
          <button key={k.seriNo} className="kucuk ikincil" disabled={!hazir} onClick={() => { okut(k.karekod); setKutular((l) => l.filter((x) => x !== k)) }}>
            lot {k.lotNo} · SKT {tarih(k.skt)} ({kalanGunHesapla(k.skt)} gün) · seri {k.seriNo}
          </button>
        ))}
      </div>
    </div>
  )
}

function MalzemeSarf({ depoId, hasta, hazir, malzemeler, kaydet }: {
  depoId: number; hasta: string; hazir: boolean; malzemeler: Malzeme[]; kaydet: (k: Omit<Kayit, 'zaman'>) => void
}) {
  const [malzemeId, setMalzemeId] = useState<number>()
  const [miktar, setMiktar] = useState(1)
  const [plan, setPlan] = useState<{ kalemler: CikisKalemi[]; eksik: number; miadiGecmis: number }>()
  useEffect(() => {
    if (!malzemeId || miktar < 1) { setPlan(undefined); return }
    api<typeof plan>(`/api/stok/fefo?depoId=${depoId}&malzemeId=${malzemeId}&miktar=${miktar}`).then(setPlan).catch(() => setPlan(undefined))
  }, [depoId, malzemeId, miktar])

  return (
    <>
      <div className="satir">
        <select value={malzemeId ?? ''} onChange={(e) => setMalzemeId(Number(e.target.value) || undefined)}>
          <option value="">Malzeme seçin…</option>
          {malzemeler.map((m) => <option key={m.id} value={m.id}>{m.ad}</option>)}
        </select>
        <input type="number" min={1} value={miktar} onChange={(e) => setMiktar(Number(e.target.value))} style={{ width: 80 }} />
      </div>
      {plan && (
        <div className="kucuk-metin yigin" style={{ gap: 4 }}>
          <span className="soluk">FEFO planı:</span>
          {plan.kalemler.map((k) => (
            <span key={k.partiId}>lot <span className="mono">{k.lotNo}</span> · <Skt skt={k.skt} kalanGun={kalanGunHesapla(k.skt)} /> · <b>{k.miktar}</b></span>
          ))}
          {plan.eksik > 0 && <span className="hata-metin">Stok yetersiz: {plan.eksik} eksik.</span>}
          {plan.miadiGecmis > 0 && <span className="hata-metin">Depoda {plan.miadiGecmis} adet miadı geçmiş ürün var (kullanılmaz, imha edilmeli).</span>}
        </div>
      )}
      <button disabled={!hazir || !malzemeId || !plan || plan.eksik > 0} onClick={async () => {
        try {
          const s = await api<IslemSonucu>('/api/sarf', { method: 'POST', body: { depoId, malzemeId, miktar, hastaProtokol: hasta } })
          kaydet({ mesaj: s.mesaj, tur: 'yesil' })
          setMiktar(1); setMalzemeId(undefined)
        } catch (e) { kaydet({ mesaj: (e as Error).message, tur: 'kirmizi' }) }
      }}>Sarf et</button>
    </>
  )
}
