import { useState } from 'react'
import type { Servis, YatisOzeti } from '../api'
import { api, oturumAl, tarih } from '../api'
import { git } from '../App'
import { useVeri } from '../ortak'

type EpikrizFiltre = 'hepsi' | 'bekleyen' | 'taslak' | 'onayli'
const epikrizDurumu = (y: YatisOzeti): Exclude<EpikrizFiltre, 'hepsi'> | 'yok' =>
  !y.epikriz ? (y.durum === 'Taburcu' ? 'bekleyen' : 'yok') : y.epikriz.durum === 'Onaylandi' ? 'onayli' : 'taslak'

function EpikrizRozeti({ y }: { y: YatisOzeti }) {
  const e = y.epikriz
  if (!e) return y.durum === 'Taburcu' ? <span className="rozet kirmizi">Epikriz yok</span> : <span className="soluk kucuk-metin">—</span>
  if (e.durum === 'Onaylandi') return <span className="rozet yesil" title={`${e.onaylayan} onayladı`}>Onaylandı · s{e.aktifSurum}</span>
  return (
    <span className="satir" style={{ gap: 4 }}>
      <span className="rozet sari">Taslak · s{e.aktifSurum}</span>
      {e.hata > 0 && <span className="rozet kirmizi" title="Onayı engelleyen hata">{e.hata} hata</span>}
      {e.uyari > 0 && <span className="rozet gri">{e.uyari} uyarı</span>}
    </span>
  )
}

export default function Yatislar() {
  const kisitli = oturumAl()?.servisId != null
  const [servisId, setServisId] = useState<number>()
  const [durum, setDurum] = useState<'' | 'Taburcu' | 'Yatan'>('')
  const [filtre, setFiltre] = useState<EpikrizFiltre>('hepsi')
  const [ara, setAra] = useState('')
  const servisler = useVeri(() => api<Servis[]>('/api/servisler')).veri ?? []
  const { veri, hata } = useVeri(
    () => api<YatisOzeti[]>(`/api/yatislar?${new URLSearchParams({ ...(servisId ? { servisId: String(servisId) } : {}), ...(durum ? { durum } : {}) })}`),
    [servisId, durum])

  const liste = (veri ?? []).filter((y) =>
    (filtre === 'hepsi' || epikrizDurumu(y) === filtre) &&
    (!ara || `${y.hasta} ${y.protokolNo} ${y.kesinTani ?? ''}`.toLocaleLowerCase('tr-TR').includes(ara.toLocaleLowerCase('tr-TR'))))
  const say = (f: Exclude<EpikrizFiltre, 'hepsi'>) => (veri ?? []).filter((y) => epikrizDurumu(y) === f).length
  const hatali = (veri ?? []).filter((y) => y.epikriz?.durum === 'Taslak' && y.epikriz.hata > 0).length

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Yatışlar ve epikrizler</h1>
          <p>Taburcu edilen her hasta için epikriz taslağı yapılandırılmış dosyadan üretilir, hekim düzeltir ve onaylar.</p>
        </div>
        <div className="satir">
          {!kisitli && (
            <select aria-label="Servis" value={servisId ?? ''} onChange={(e) => setServisId(e.target.value ? Number(e.target.value) : undefined)}>
              <option value="">Tüm servisler</option>
              {servisler.map((s) => <option key={s.id} value={s.id}>{s.ad}</option>)}
            </select>
          )}
          {kisitli && servisler[0] && <span className="rozet mavi">{servisler[0].ad}</span>}
          <select aria-label="Yatış durumu" value={durum} onChange={(e) => setDurum(e.target.value as typeof durum)}>
            <option value="">Yatan ve taburcu</option>
            <option value="Taburcu">Taburcu</option>
            <option value="Yatan">Halen yatan</option>
          </select>
          <input placeholder="Hasta, protokol, tanı ara" value={ara} onChange={(e) => setAra(e.target.value)} />
        </div>
      </div>

      <div className="istatistikler">
        {([['bekleyen', 'Epikrizi yazılmamış taburcu'], ['taslak', 'Onay bekleyen taslak'], ['onayli', 'Onaylı epikriz']] as const).map(([f, etiket]) => (
          <button key={f} className={`kart istatistik ${filtre === f ? 'secili-kart' : ''}`} style={{ textAlign: 'left', color: 'inherit', background: filtre === f ? 'var(--birincil-acik)' : '#fff', borderColor: 'var(--cizgi)', fontWeight: 400 }}
            onClick={() => setFiltre(filtre === f ? 'hepsi' : f)} aria-pressed={filtre === f}>
            <span className="deger">{say(f)}</span><span className="etiket">{etiket}</span>
          </button>
        ))}
        <div className="kart istatistik"><span className="deger" style={{ color: hatali ? 'var(--kirmizi)' : undefined }}>{hatali}</span><span className="etiket">Onayı engelleyen hatası olan taslak</span></div>
      </div>

      <div className="kart" style={{ padding: 0 }}>
        {hata && <div className="uyari-kutu kirmizi" style={{ margin: 12 }}>{hata}</div>}
        <table>
          <thead>
            <tr><th>Protokol</th><th>Hasta</th><th>Servis</th><th>Yatış</th><th>Taburcu</th><th>Kesin tanı</th><th>Epikriz</th></tr>
          </thead>
          <tbody>
            {liste.map((y) => (
              <tr key={y.id} className="tiklanir" onClick={() => git(`/epikriz/${y.id}`)}>
                <td className="mono">{y.protokolNo}</td>
                <td><b>{y.hasta}</b><div className="soluk kucuk-metin">{y.sikayet}</div></td>
                <td>{y.servis}</td>
                <td>{tarih(y.yatisZamani)}</td>
                <td>{y.taburcuZamani ? tarih(y.taburcuZamani) : <span className="rozet mavi">Yatıyor</span>}</td>
                <td>{y.kesinTani ?? <span className="rozet kirmizi">Kesin tanı yok</span>}</td>
                <td><EpikrizRozeti y={y} /></td>
              </tr>
            ))}
            {veri && liste.length === 0 && <tr><td colSpan={7} className="bos">Filtreye uyan yatış yok.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  )
}
