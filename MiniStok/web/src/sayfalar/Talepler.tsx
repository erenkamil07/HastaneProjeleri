import { useEffect, useState } from 'react'
import type { CikisKalemi, Depo, IslemSonucu, Malzeme, TalepDurumu } from '../api'
import { api, rolVar, tarih, tarihSaat } from '../api'
import { TalepRozeti, useAralik, useBildirim, useVeri } from '../ortak'

interface Talep {
  id: number; servisDepoId: number; servis: string; malzemeId: number; malzeme: string; birim: string; miktar: number
  karsilananMiktar: number; durum: TalepDurumu; zaman: string; isteyen: string; karsilamaZamani?: string; karsilayan?: string; not?: string
}

export default function Talepler() {
  const [durum, setDurum] = useState<TalepDurumu | ''>('Bekliyor')
  const { veri, hata, yenile } = useVeri(() => api<Talep[]>(`/api/talepler${durum ? `?durum=${durum}` : ''}`), [durum])
  const { goster, eleman } = useBildirim()
  const eczaci = rolVar('Eczaci')
  useAralik(() => void yenile(), 10000)

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Talepler</h1>
          <p>{eczaci ? 'Servislerin ana depodan istemleri. Karşılarken partiler FEFO ile seçilir; stok yetmezse kısmi karşılanır.' : 'Servisinizin ana depodan istemleri.'}</p>
        </div>
        <select value={durum} onChange={(e) => setDurum(e.target.value as TalepDurumu | '')}>
          <option value="">Tümü</option><option value="Bekliyor">Bekleyenler</option><option value="Karsilandi">Karşılananlar</option>
          <option value="KismiKarsilandi">Kısmi karşılananlar</option><option value="Reddedildi">Reddedilenler</option>
        </select>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
      {rolVar('Hemsire') && <YeniTalep tamam={() => { goster('Talep ana depoya iletildi.'); void yenile() }} />}
      <div className="kart">
        {veri && veri.length === 0 ? <div className="bos">Talep yok.</div> : (
          <table>
            <thead><tr><th>Zaman</th><th>Servis</th><th>Malzeme</th><th className="sayi">İstenen</th><th className="sayi">Verilen</th><th>Durum</th><th>Not</th><th></th></tr></thead>
            <tbody>
              {(veri ?? []).map((t) => (
                <tr key={t.id}>
                  <td>{tarihSaat(t.zaman)}<div className="soluk kucuk-metin">{t.isteyen}</div></td>
                  <td>{t.servis}</td>
                  <td>{t.malzeme}</td>
                  <td className="sayi">{t.miktar} <span className="soluk kucuk-metin">{t.birim}</span></td>
                  <td className="sayi">{t.durum === 'Bekliyor' ? '—' : t.karsilananMiktar}</td>
                  <td><TalepRozeti durum={t.durum} />{t.karsilayan && <div className="soluk kucuk-metin">{t.karsilayan} · {t.karsilamaZamani && tarihSaat(t.karsilamaZamani)}</div>}</td>
                  <td className="kucuk-metin">{t.not}</td>
                  <td>{eczaci && t.durum === 'Bekliyor' && <Karsila t={t} tamam={(m, h) => { goster(m, h ? 'kirmizi' : 'yesil'); void yenile() }} />}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
      {eleman}
    </div>
  )
}

function Karsila({ t, tamam }: { t: Talep; tamam: (m: string, hata?: boolean) => void }) {
  const [acik, setAcik] = useState(false)
  const [plan, setPlan] = useState<{ kalemler: CikisKalemi[]; eksik: number }>()
  const [neden, setNeden] = useState('')
  const { veri: depolar } = useVeri(() => api<Depo[]>('/api/depolar'))
  const ana = depolar?.find((d) => d.tur === 'Ana')
  useEffect(() => {
    if (acik && ana) api<typeof plan>(`/api/stok/fefo?depoId=${ana.id}&malzemeId=${t.malzemeId}&miktar=${t.miktar}`).then(setPlan)
  }, [acik, ana, t])

  if (!acik) return <button className="kucuk" onClick={() => setAcik(true)}>İşle</button>
  return (
    <div className="yigin kucuk-metin" style={{ gap: 6, minWidth: 240 }}>
      {plan && <>
        <span className="soluk">Ana depodan FEFO ile:</span>
        {plan.kalemler.map((k) => <span key={k.partiId}>lot <span className="mono">{k.lotNo}</span> · SKT {tarih(k.skt)} · <b>{k.miktar}</b></span>)}
        {plan.eksik > 0 && <span className="hata-metin">{plan.eksik} eksik → kısmi karşılanır</span>}
      </>}
      <div className="satir">
        <button className="kucuk" disabled={!plan || plan.kalemler.length === 0} onClick={async () => {
          try { tamam((await api<IslemSonucu>(`/api/talepler/${t.id}/karsila`, { method: 'POST' })).mesaj) } catch (e) { tamam((e as Error).message, true) }
        }}>Karşıla</button>
        <button className="kucuk ikincil" onClick={() => setAcik(false)}>Vazgeç</button>
      </div>
      <div className="satir">
        <input placeholder="Red nedeni" value={neden} onChange={(e) => setNeden(e.target.value)} style={{ width: 140 }} />
        <button className="kucuk tehlike" disabled={!neden.trim()} onClick={async () => {
          try { await api(`/api/talepler/${t.id}/reddet`, { method: 'POST', body: { neden } }); tamam('Talep reddedildi.') } catch (e) { tamam((e as Error).message, true) }
        }}>Reddet</button>
      </div>
    </div>
  )
}

function YeniTalep({ tamam }: { tamam: () => void }) {
  const { veri: malzemeler } = useVeri(() => api<Malzeme[]>('/api/malzemeler'))
  const [malzemeId, setMalzemeId] = useState<number>()
  const [miktar, setMiktar] = useState(10)
  const [not, setNot] = useState('')
  const [hata, setHata] = useState<string>()
  return (
    <div className="kart yigin" style={{ gap: 8 }}>
      <h2>Yeni talep</h2>
      <div className="satir">
        <select value={malzemeId ?? ''} onChange={(e) => setMalzemeId(Number(e.target.value) || undefined)}>
          <option value="">Malzeme seçin…</option>
          {(malzemeler ?? []).map((m) => <option key={m.id} value={m.id}>{m.ad} (ana depo: {m.anaDepoStok})</option>)}
        </select>
        <input type="number" min={1} value={miktar} onChange={(e) => setMiktar(Number(e.target.value))} style={{ width: 80 }} />
        <input placeholder="Not" value={not} onChange={(e) => setNot(e.target.value)} />
        <button disabled={!malzemeId || miktar < 1} onClick={async () => {
          setHata(undefined)
          try { await api('/api/talepler', { method: 'POST', body: { malzemeId, miktar, not: not || null } }); setNot(''); tamam() }
          catch (e) { setHata((e as Error).message) }
        }}>Talep et</button>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}
    </div>
  )
}
