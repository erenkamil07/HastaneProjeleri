import { useEffect, useState } from 'react'
import type { DegisimDurumu, IzinTuru, NobetTuru, TalepDurumu, TercihTuru, Unvan } from '../api'
import { api, ayAdi, degisimMetni, degisimRozet, izinMetni, iso, oturumAl, sayi, talepMetni, tarih, uzunTarih } from '../api'
import { useBildirim, useVeri } from '../ortak'

interface Nobet { id: number; tarih: string; tur: NobetTuru; puan: number; ekip: { adSoyad: string; unvan: Unvan; tur: NobetTuru }[]; acikDegisim?: DegisimDurumu; degistirilebilir: boolean }
interface Kisi { id: number; adSoyad: string; unvan: Unvan; kidem: number; muaf: boolean }
interface Tercihler { gunler: { tarih: string; tur: TercihTuru }[]; sinir: number; kilitli: boolean; tatiller: { tarih: string; ad: string; yarimGun: boolean }[] }
interface Izin { id: number; baslangic: string; bitis: string; tur: IzinTuru; durum: TalepDurumu; aciklama?: string; redNedeni?: string }

const gunHarf = ['Pt', 'Sa', 'Ça', 'Pe', 'Cu', 'Ct', 'Pz']

export default function Nobetlerim() {
  const oturum = oturumAl()!
  const { goster, hata: hataGoster, eleman } = useBildirim()
  const nobetler = useVeri(() => api<Nobet[]>('/api/benim'))
  const { veri: ekip } = useVeri(() => api<Kisi[]>(`/api/personel?birimId=${oturum.birimId}`))
  const ben = ekip?.find((k) => k.id === oturum.personelId)
  const [acik, setAcik] = useState<number>()

  async function takvimIndir() {
    const yanit = await fetch('/api/benim.ics', { headers: { Authorization: `Bearer ${oturum.token}` } })
    const url = URL.createObjectURL(await yanit.blob())
    const a = document.createElement('a'); a.href = url; a.download = 'nobetlerim.ics'; a.click(); URL.revokeObjectURL(url)
  }

  const liste = nobetler.veri ?? []
  const gelecek = liste.filter((n) => n.degistirilebilir)
  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Nöbetlerim</h1>
          <p>Yayınlanmış çizelgelerdeki nöbetleriniz. Değişim talebi kurallara (nöbet sonrası dinlenme, izin, aylık sınır, kıdem) göre anında denetlenir; karşı taraf ve sorumlu onaylayınca çizelge güncellenir.</p>
        </div>
        <button className="ikincil" onClick={() => void takvimIndir()} disabled={!gelecek.length}>Takvime ekle (.ics)</button>
      </div>

      <div className="izgara-2" style={{ alignItems: 'start' }}>
        <div className="kart">
          <h2>Bu ay ve gelecek ay</h2>
          {nobetler.hata && <div className="uyari-kutu kirmizi">{nobetler.hata}</div>}
          {liste.length === 0 && <div className="bos">Yayınlanmış nöbetiniz yok.</div>}
          {liste.map((n) => {
            const t = new Date(n.tarih + 'T00:00:00')
            return (
              <div key={n.id}>
                <div className="nobet-kart">
                  <div className={`tarih-kutu ${n.degistirilebilir ? '' : 'gecmis'}`}>
                    <b>{t.getDate()}</b>
                    <span className="kucuk-metin">{t.toLocaleDateString('tr-TR', { month: 'short', weekday: 'short' })}</span>
                  </div>
                  <div className="kucuk-metin">
                    <b style={{ fontSize: 13 }}>{n.tur === 'Nobet' ? '24 saat nöbet' : 'İcap'}</b> <span className="soluk">· {sayi(n.puan, 2)} puan</span>
                    <div className="soluk">Ekip: {n.ekip.map((e) => `${e.adSoyad}${e.unvan === 'Uzman' ? ` (uzman${e.tur === 'Icap' ? ', icap' : ''})` : ''}`).join(', ') || '—'}</div>
                    {n.acikDegisim && <span className={`rozet ${degisimRozet[n.acikDegisim]}`}>{degisimMetni[n.acikDegisim]}</span>}
                  </div>
                  <div>
                    {n.degistirilebilir && !n.acikDegisim && (
                      <button className="kucuk ikincil" onClick={() => setAcik(acik === n.id ? undefined : n.id)}>{acik === n.id ? 'Vazgeç' : 'Değiştir'}</button>
                    )}
                  </div>
                </div>
                {acik === n.id && ben && (
                  <DegisimFormu nobet={n} ben={ben} ekip={(ekip ?? []).filter((k) => k.unvan === ben.unvan && k.id !== ben.id && !k.muaf)}
                    tamam={(m) => { goster(m); setAcik(undefined); void nobetler.yenile() }} hata={hataGoster} />
                )}
              </div>
            )
          })}
        </div>

        <div className="yigin">
          <TercihKarti goster={goster} hata={hataGoster} />
          <IzinKarti goster={goster} hata={hataGoster} />
        </div>
      </div>
      {eleman}
    </div>
  )
}

function DegisimFormu({ nobet, ben, ekip, tamam, hata }: { nobet: Nobet; ben: Kisi; ekip: Kisi[]; tamam: (m: string) => void; hata: (e: unknown) => void }) {
  const oturum = oturumAl()!
  const [karsi, setKarsi] = useState<number>()
  const [alinan, setAlinan] = useState<number>()
  const [aciklama, setAciklama] = useState('')
  const [yil, ay] = [Number(nobet.tarih.slice(0, 4)), Number(nobet.tarih.slice(5, 7))]
  const { veri: onunkiler } = useVeri(async () => {
    if (!karsi) return []
    const c = await api<{ atamalar: { id: number; tarih: string; tur: NobetTuru; personelId?: number }[] }>(`/api/cizelge?birimId=${oturum.birimId}&yil=${yil}&ay=${ay}`)
    const bugun = iso(new Date())
    return c.atamalar.filter((a) => a.personelId === karsi && a.tarih > bugun && a.tarih !== nobet.tarih)
  }, [karsi])

  async function gonder() {
    try {
      const c = await api<{ mesaj: string }>('/api/degisimler', { method: 'POST', body: { verilenAtamaId: nobet.id, karsiTarafId: karsi, alinanAtamaId: alinan ?? null, aciklama } })
      tamam(c.mesaj)
    } catch (e) { hata(e) }
  }

  return (
    <div className="ek-analiz yigin" style={{ gap: 8, background: '#fafbfb', border: '1px solid var(--cizgi)', borderRadius: 6, padding: 10, marginBottom: 8 }}>
      <div className="form-izgara">
        <label>Kime ({ben.unvan.toLowerCase()})
          <select value={karsi ?? ''} onChange={(e) => { setKarsi(e.target.value ? Number(e.target.value) : undefined); setAlinan(undefined) }}>
            <option value="">Seçin…</option>
            {ekip.map((k) => <option key={k.id} value={k.id}>{k.adSoyad} ({k.kidem}. yıl)</option>)}
          </select>
        </label>
        <label>Karşılığında
          <select value={alinan ?? ''} onChange={(e) => setAlinan(e.target.value ? Number(e.target.value) : undefined)} disabled={!karsi}>
            <option value="">Hiçbiri — devir (o bir nöbet fazla tutar)</option>
            {(onunkiler ?? []).map((a) => <option key={a.id} value={a.id}>Takas: {uzunTarih(a.tarih)}</option>)}
          </select>
        </label>
      </div>
      <label>Açıklama<input value={aciklama} onChange={(e) => setAciklama(e.target.value)} placeholder="ör. ailevi nedenle" maxLength={300} /></label>
      <div><button disabled={!karsi} onClick={() => void gonder()}>Talep gönder</button></div>
    </div>
  )
}

function TercihKarti({ goster, hata }: { goster: (m: string) => void; hata: (e: unknown) => void }) {
  const simdi = new Date()
  const hedef = new Date(simdi.getFullYear(), simdi.getMonth() + 1, 1)
  const [yil, ay] = [hedef.getFullYear(), hedef.getMonth() + 1]
  const { veri } = useVeri(() => api<Tercihler>(`/api/tercihler?yil=${yil}&ay=${ay}`))
  const [secim, setSecim] = useState(new Map<string, TercihTuru>())
  useEffect(() => { if (veri) setSecim(new Map(veri.gunler.map((g) => [g.tarih, g.tur]))) }, [veri])
  if (!veri) return null
  const gunSayisi = new Date(yil, ay, 0).getDate()
  const bosluk = (new Date(yil, ay - 1, 1).getDay() + 6) % 7
  const tatil = new Map(veri.tatiller.map((t) => [t.tarih, t]))
  const sayac = (t: TercihTuru) => [...secim.values()].filter((x) => x === t).length

  function tikla(t: string) {
    const yeni = new Map(secim)
    const simdiki = yeni.get(t)
    const sonraki: TercihTuru | undefined = simdiki == null ? 'Istemiyor' : simdiki === 'Istemiyor' ? 'Istiyor' : undefined
    if (sonraki && sayac(sonraki) >= veri!.sinir) { if (sonraki === 'Istemiyor' && sayac('Istiyor') < veri!.sinir) yeni.set(t, 'Istiyor'); else yeni.delete(t) }
    else if (sonraki) yeni.set(t, sonraki)
    else yeni.delete(t)
    setSecim(yeni)
  }
  async function kaydet() {
    try {
      const c = await api<{ mesaj: string }>('/api/tercihler', { method: 'PUT', body: { yil, ay, gunler: [...secim].map(([tarih, tur]) => ({ tarih, tur })) } })
      goster(c.mesaj)
    } catch (e) { hata(e) }
  }

  return (
    <div className="kart">
      <div className="kart-baslik">
        <h2>{ayAdi(yil, ay)} tercihleri</h2>
        <span className="kucuk-metin soluk">✕ istemiyorum {sayac('Istemiyor')}/{veri.sinir} · + istiyorum {sayac('Istiyor')}/{veri.sinir}</span>
      </div>
      {veri.kilitli && <div className="uyari-kutu mavi" style={{ marginBottom: 8 }}>Bu ayın çizelgesi yayınlandı; tercihler kilitli.</div>}
      <div className="takvim">
        {gunHarf.map((h) => <div key={h} className="baslik">{h}</div>)}
        {Array.from({ length: bosluk }, (_, i) => <div key={`b${i}`} />)}
        {Array.from({ length: gunSayisi }, (_, i) => {
          const t = iso(new Date(yil, ay - 1, i + 1))
          const s = secim.get(t)
          const gun = new Date(yil, ay - 1, i + 1).getDay()
          const tt = tatil.get(t)
          return (
            <button key={t} disabled={veri.kilitli} className={`${s === 'Istemiyor' ? 'istemiyor' : s === 'Istiyor' ? 'istiyor' : ''} ${gun === 0 || gun === 6 || (tt && !tt.yarimGun) ? 'ozel' : ''}`}
              title={tt?.ad} onClick={() => tikla(t)}>
              {i + 1}<small>{s === 'Istemiyor' ? '✕ istemiyor' : s === 'Istiyor' ? '+ istiyor' : tt ? tt.ad.split(' ')[0] : ''}</small>
            </button>
          )
        })}
      </div>
      <p className="soluk kucuk-metin">Tıklayarak değiştirin: boş → istemiyorum → istiyorum → boş. Tercihler kesin değildir; çözücü ihlal etmemeye çalışır (istemediği güne nöbet 12, verilmeyen istek 3 ceza puanı).</p>
      <button disabled={veri.kilitli} onClick={() => void kaydet()}>Tercihleri kaydet</button>
    </div>
  )
}

function IzinKarti({ goster, hata }: { goster: (m: string) => void; hata: (e: unknown) => void }) {
  const { veri, yenile } = useVeri(() => api<Izin[]>('/api/izinler'))
  const [f, setF] = useState({ baslangic: '', bitis: '', tur: 'Yillik' as IzinTuru, aciklama: '' })
  async function gonder() {
    try {
      const c = await api<{ mesaj: string }>('/api/izinler', { method: 'POST', body: f })
      goster(c.mesaj); setF({ baslangic: '', bitis: '', tur: 'Yillik', aciklama: '' }); void yenile()
    } catch (e) { hata(e) }
  }
  return (
    <div className="kart yigin" style={{ gap: 10 }}>
      <h2 style={{ marginBottom: 0 }}>İzin talebi</h2>
      <div className="form-izgara">
        <label>Başlangıç<input type="date" value={f.baslangic} onChange={(e) => setF({ ...f, baslangic: e.target.value, bitis: f.bitis || e.target.value })} /></label>
        <label>Bitiş<input type="date" value={f.bitis} min={f.baslangic} onChange={(e) => setF({ ...f, bitis: e.target.value })} /></label>
        <label>Tür<select value={f.tur} onChange={(e) => setF({ ...f, tur: e.target.value as IzinTuru })}>
          {(Object.keys(izinMetni) as IzinTuru[]).map((t) => <option key={t} value={t}>{izinMetni[t]}</option>)}
        </select></label>
      </div>
      <label>Açıklama<input value={f.aciklama} onChange={(e) => setF({ ...f, aciklama: e.target.value })} maxLength={300} /></label>
      <div><button disabled={!f.baslangic || !f.bitis} onClick={() => void gonder()}>Talep gönder</button></div>
      {(veri ?? []).length > 0 && (
        <table className="kompakt">
          <thead><tr><th>Tarih</th><th>Tür</th><th>Durum</th></tr></thead>
          <tbody>{veri!.map((i) => (
            <tr key={i.id}>
              <td>{tarih(i.baslangic)}{i.bitis !== i.baslangic && ` – ${tarih(i.bitis)}`}</td><td>{izinMetni[i.tur]}</td>
              <td><span className={`rozet ${i.durum === 'Onaylandi' ? 'yesil' : i.durum === 'Reddedildi' ? 'kirmizi' : 'sari'}`}>{talepMetni[i.durum]}</span>
                {i.redNedeni && <div className="soluk kucuk-metin">{i.redNedeni}</div>}</td>
            </tr>
          ))}</tbody>
        </table>
      )}
    </div>
  )
}
