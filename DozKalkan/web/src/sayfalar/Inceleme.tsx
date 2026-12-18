import { useCallback, useEffect, useState } from 'react'
import { api, NEDEN_BASLIK, saat, saatSn, tarihSaat, type Inceleme, type Kardes, type Oturum } from '../api'
import { Ikon, Rozet } from '../ikon'

const KARARLAR = [
  { k: 'MÜKERRER RED', renk: 'var(--engel)', aciklama: 'İkinci kayıt geçersiz; hasta tek doz almıştır, hekime bilgi verildi.' },
  { k: 'GEÇERLİ KABUL', renk: 'var(--onay)', aciklama: 'Kayıt incelendi, uygulama klinik olarak geçerli kabul edildi.' },
  { k: 'HEKİME DÖN', renk: 'var(--uyari)', aciklama: 'Hekim değerlendirmesi istendi; hasta yakın izleme alındı.' },
]

export default function IncelemeSayfasi({ oturum, degisti }: { oturum: Oturum; degisti: () => void }) {
  const [liste, setListe] = useState<Inceleme[] | null>(null)
  const [secili, setSecili] = useState<number | null>(null)
  const [filtre, setFiltre] = useState<'Acik' | 'Kapandi'>('Acik')
  const yukle = useCallback(async () => {
    const l = await api<Inceleme[]>(`/api/incelemeler?durum=${filtre}`)
    setListe(l)
    setSecili((s) => (s && l.some((i) => i.id === s) ? s : l[0]?.id ?? null))
  }, [filtre])
  useEffect(() => { yukle(); const t = setInterval(yukle, 5000); return () => clearInterval(t) }, [yukle])
  const inc = liste?.find((i) => i.id === secili)

  return (
    <>
      <div className="sayfa-baslik">
        <div><div className="etiket">Sorumlu hemşire · karantina</div><h1>İnceleme kuyruğu</h1></div>
        <div className="secenekler">
          <button className={`secenek${filtre === 'Acik' ? ' aktif' : ''}`} onClick={() => setFiltre('Acik')}>Açık</button>
          <button className={`secenek${filtre === 'Kapandi' ? ' aktif' : ''}`} onClick={() => setFiltre('Kapandi')}>Kapanan</button>
        </div>
      </div>
      <div className="inceleme-izgara">
        <div className="panel">
          {liste?.length === 0 && <div className="bos"><Ikon ad="muhur" boy={28} renk="var(--onay)" /><div style={{ marginTop: 8 }}>{filtre === 'Acik' ? 'Kuyruk temiz.' : 'Kapanan inceleme yok.'}</div></div>}
          {liste?.map((i) => (
            <button key={i.id} className={`inceleme-ogesi${i.id === secili ? ' aktif' : ''}`} onClick={() => setSecili(i.id)}>
              <span className="bar" style={{ background: i.durum === 'Acik' ? 'var(--engel)' : 'var(--soluk)' }} />
              <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8 }}>
                <Rozet metin={NEDEN_BASLIK[i.tur] ?? i.tur} renk={i.durum === 'Acik' ? 'var(--engel)' : 'var(--soluk)'} />
                <span className="mono soluk" style={{ fontSize: 11 }}>{tarihSaat(i.acilisZamani)}</span>
              </div>
              <div style={{ fontWeight: 600, marginTop: 6 }}>{i.uygulama.yatak} · {i.uygulama.hasta}</div>
              <div className="ikincil" style={{ fontSize: 12 }}>{i.uygulama.ilac} · {i.uygulama.hemsire}</div>
            </button>
          ))}
        </div>
        {inc ? <Detay inc={inc} yetkili={oturum.rol === 'Sorumlu'} kapandi={async () => { await yukle(); degisti() }} /> : <div className="panel bos">Bir kayıt seçin.</div>}
      </div>
    </>
  )
}

function Detay({ inc, yetkili, kapandi }: { inc: Inceleme; yetkili: boolean; kapandi: () => Promise<void> }) {
  const [karar, setKarar] = useState<string | null>(null)
  const [not, setNot] = useState('')
  const [hata, setHata] = useState<string | null>(null)
  const [bekle, setBekle] = useState(false)
  useEffect(() => { setKarar(null); setNot(''); setHata(null) }, [inc.id])

  const u = inc.uygulama
  // Karşılaştırma: bu kayıt (B) ile aynı dozun ilk kabul edilen kaydı (A).
  const a: Kardes | undefined = inc.ayniDoz.find((k) => k.id !== u.id && k.sonuc === 'Kabul') ?? inc.ayniDoz.find((k) => k.id !== u.id)
  const b = inc.ayniDoz.find((k) => k.id === u.id)
  const kapat = async () => {
    setBekle(true); setHata(null)
    try {
      await api(`/api/incelemeler/${inc.id}/kapat`, { method: 'POST', body: { karar: `${karar} · ${not.trim()}` } })
      await kapandi()
    } catch (e) { setHata((e as Error).message) } finally { setBekle(false) }
  }

  const fark = (x?: string | number | null, y?: string | number | null) => x !== undefined && y !== undefined && x !== y
  const satirlar: [string, (k: Kardes | undefined, ana: boolean) => React.ReactNode, boolean][] = a ? [
    ['Kayıt (UUIDv7)', (k) => <span className="mono">…{k?.id.slice(-8)}</span>, true],
    ['Sonuç', (k) => k && <Rozet metin={k.sonuc} renk={k.sonuc === 'Kabul' ? 'var(--onay)' : 'var(--engel)'} dolu={k.sonuc === 'Karantina'} />, fark(a.sonuc, b?.sonuc)],
    ['Hemşire', (k) => k?.hemsire, fark(a.hemsire, b?.hemsire)],
    ['Cihaz · sıra', (k) => <span className="mono">{k?.cihazId} · #{k?.cihazSira}</span>, fark(a.cihazId, b?.cihazId)],
    ['Cihaz zamanı', (k) => <span className="mono">{k && saatSn(k.cihazZamani)}</span>, false],
    ['Sunucuya ulaştı', (k) => <span className="mono">{k && saatSn(k.sunucuZamani)}</span>, true],
    ['Δ cihaz → sunucu', (k) => k && <span className="mono">{Math.round((Date.parse(k.sunucuZamani) - Date.parse(k.cihazZamani)) / 1000)} sn</span>, true],
    ['Kanal', (k) => <span className="mono">{k?.kanal === 'Kuyruk' ? 'ÇEVRİMDIŞI KUYRUK' : 'ANLIK'}</span>, fark(a.kanal, b?.kanal)],
  ] : []

  return (
    <div className="panel">
      <div className="panel-baslik" style={{ height: 'auto', padding: '14px 16px', alignItems: 'flex-start' }}>
        <Ikon ad="ucgen" renk="var(--engel)" boy={22} />
        <div style={{ flex: 1 }}>
          <div style={{ fontWeight: 700, letterSpacing: '.05em', color: 'var(--engel)' }}>{NEDEN_BASLIK[inc.tur] ?? inc.tur}</div>
          <div style={{ fontSize: 14, marginTop: 4 }}>{inc.aciklama}</div>
          <div className="ikincil mono" style={{ fontSize: 12, marginTop: 6 }}>
            {u.yatak} · {u.hasta} · {u.ilac} · PLAN {saat(u.planlananZaman)} · ORDER v{u.orderSurum}{u.guncelSurum !== u.orderSurum && <span style={{ color: 'var(--uyari)' }}> (GÜNCEL v{u.guncelSurum})</span>}
          </div>
        </div>
      </div>

      {a ? (
        <div className="karsilastir">
          <div className="etiket" />
          <div className="baslik" style={{ color: 'var(--onay)' }}>KAYIT A · İLK</div>
          <div className="ayrac" />
          <div className="baslik" style={{ color: 'var(--engel)' }}>KAYIT B · KARANTİNA</div>
          {satirlar.map(([ad, f, vurgula]) => (
            <Satir key={ad} ad={ad} sol={f(a, false)} sag={f(b, true)} fark={vurgula} />
          ))}
        </div>
      ) : (
        <div className="karsilastir">
          {[
            ['Kayıt', <span className="mono">…{u.id.slice(-8)}</span>], ['Hemşire', u.hemsire], ['İkinci hemşire', u.ikinciHemsire ?? '—'],
            ['Cihaz · sıra', <span className="mono">{u.cihazId} · #{u.cihazSira}</span>], ['Cihaz zamanı', <span className="mono">{saatSn(u.cihazZamani)}</span>],
            ['Sunucu zamanı', <span className="mono">{saatSn(u.sunucuZamani)}</span>], ['GTIN · lot', <span className="mono">{u.gtin} · {u.lotNo ?? '—'}</span>],
            ['Gerekçe', u.gerekce ?? '—'],
          ].map(([ad, d]) => <Satir key={ad as string} ad={ad as string} sol={d} />)}
        </div>
      )}

      {inc.durum === 'Kapandi' ? (
        <div style={{ padding: 16, display: 'flex', gap: 12, alignItems: 'center' }}>
          <Ikon ad="muhur" boy={26} renk="var(--onay)" />
          <div><div style={{ fontWeight: 600 }}>{inc.karar}</div><div className="ikincil" style={{ fontSize: 12 }}>{inc.kapatanAdi} · <span className="mono">{inc.kapanisZamani && tarihSaat(inc.kapanisZamani)}</span></div></div>
        </div>
      ) : yetkili ? (
        <div style={{ padding: 16, display: 'flex', flexDirection: 'column', gap: 12, borderTop: '1px solid var(--cizgi)', background: 'var(--yuzey)' }}>
          <span className="etiket">Karar · zorunlu</span>
          <div className="secenekler">
            {KARARLAR.map((k) => (
              <button key={k.k} className="secenek" style={karar === k.k ? { borderColor: k.renk, color: k.renk, background: 'rgba(255,255,255,.04)' } : undefined}
                onClick={() => { setKarar(k.k); if (!not) setNot(k.aciklama) }}>{k.k}</button>
            ))}
          </div>
          <textarea className="girdi" value={not} onChange={(e) => setNot(e.target.value)} placeholder="İnceleme notu…" />
          {hata && <div className="hata">{hata}</div>}
          <button className="dugme onay" disabled={!karar || not.trim().length < 5 || bekle} onClick={kapat}><Ikon ad="muhur" boy={16} />{bekle ? 'Kapatılıyor…' : 'Kararı mühürle ve kapat'}</button>
        </div>
      ) : <div className="ikincil" style={{ padding: 16, fontSize: 13 }}>Kapatmak için sorumlu hemşire yetkisi gerekir.</div>}
    </div>
  )
}

function Satir({ ad, sol, sag, fark }: { ad: string; sol: React.ReactNode; sag?: React.ReactNode; fark?: boolean }) {
  return (
    <>
      <div className={`etiket${fark ? ' fark' : ''}`}>{ad}</div>
      <div style={sag === undefined ? { gridColumn: 'span 3' } : undefined}>{sol}</div>
      {sag !== undefined && <><div className="ayrac" /><div>{sag}</div></>}
    </>
  )
}
