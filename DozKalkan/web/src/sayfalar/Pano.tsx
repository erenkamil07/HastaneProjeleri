import { useEffect, useMemo, useState } from 'react'
import { alerjiListesi, NEDEN_BASLIK, saat, saatSn, sayi, trDakika, trGunBasi, yolAdi, type DozSatiri, type Pano } from '../api'
import { Ikon, Rozet } from '../ikon'

// Sunucudaki DozUclari.ZamanDurumu ile aynı eşikler (±30 dk zamanında, 120 dk sonrası kaçırıldı).
function durumu(d: DozSatiri, simdi: number, karantina: boolean): string {
  if (karantina && d.durum === 'Bekliyor') return 'KARANTINA'
  if (d.durum === 'Uygulandi') return 'UYGULANDI'
  if (d.durum === 'Iptal') return 'IPTAL'
  const dk = (simdi - Date.parse(d.planlanan)) / 60_000
  if (dk < -30) return 'BEKLIYOR'
  if (dk <= 30) return 'ZAMANINDA'
  return dk > 120 ? 'KACIRILDI' : 'GEC'
}

const STIL: Record<string, { dolgu: string; kenar?: string; ad: string }> = {
  UYGULANDI: { dolgu: 'var(--onay)', ad: 'Uygulandı' },
  ZAMANINDA: { dolgu: 'rgba(16,185,129,.18)', kenar: 'var(--onay)', ad: 'Pencerede' },
  GEC: { dolgu: 'var(--uyari)', ad: 'Geç' },
  KACIRILDI: { dolgu: 'var(--engel)', ad: 'Kaçırıldı' },
  KARANTINA: { dolgu: 'url(#tarama)', kenar: 'var(--engel)', ad: 'Karantina' },
  BEKLIYOR: { dolgu: 'var(--cizgi)', ad: 'Planlı' },
  IPTAL: { dolgu: 'transparent', kenar: 'var(--soluk)', ad: 'İptal' },
}

export default function PanoSayfasi({ pano }: { pano: Pano | null }) {
  const [simdi, setSimdi] = useState(Date.now())
  useEffect(() => { const t = setInterval(() => setSimdi(Date.now()), 15000); return () => clearInterval(t) }, [])

  const karantinaDozlari = useMemo(() => new Set(pano?.sonUygulamalar.filter((u) => u.sonuc === 'Karantina').map((u) => u.planliDozId)), [pano])
  const gunBasi = trGunBasi(simdi)
  const bugun = useMemo(() => (pano?.dozlar ?? []).filter((d) => { const t = Date.parse(d.planlanan); return t >= gunBasi && t < gunBasi + 86_400_000 }), [pano, gunBasi])

  const sayac = useMemo(() => {
    const s: Record<string, number> = {}
    for (const d of bugun) { const k = durumu(d, simdi, karantinaDozlari.has(d.id)); s[k] = (s[k] ?? 0) + 1 }
    return s
  }, [bugun, simdi, karantinaDozlari])

  if (!pano) return <div className="bos">Pano yükleniyor…</div>

  return (
    <>
      <div className="sayfa-baslik">
        <div><div className="etiket">Dahiliye 3. kat · bugün</div><h1>Servis panosu</h1></div>
        <div className="mono ikincil" style={{ fontSize: 12 }}>SUNUCU {saatSn(pano.sunucuZamani)}</div>
      </div>

      <div className="metrikler">
        <Metrik e="Uygulandı" d={sayac.UYGULANDI ?? 0} r="var(--onay)" alt={`/ ${bugun.length} planlı doz`} />
        <Metrik e="Pencerede" d={sayac.ZAMANINDA ?? 0} r="var(--imza)" alt="±30 dk içinde" />
        <Metrik e="Geç / kaçırıldı" d={(sayac.GEC ?? 0) + (sayac.KACIRILDI ?? 0)} r="var(--uyari)" alt={`${sayac.KACIRILDI ?? 0} kaçırıldı`} />
        <Metrik e="Açık karantina" d={pano.acikInceleme} r="var(--engel)" alt="inceleme kuyruğunda" />
      </div>

      <div className="panel">
        <div className="panel-baslik">
          <Ikon ad="pano" renk="var(--imza)" />
          <span style={{ fontWeight: 600 }}>24 saatlik doz matrisi</span>
          <div className="lejant" style={{ marginLeft: 'auto' }}>
            {['UYGULANDI', 'ZAMANINDA', 'GEC', 'KACIRILDI', 'KARANTINA', 'BEKLIYOR'].map((k) => (
              <span key={k}><i style={{ background: STIL[k].dolgu === 'url(#tarama)' ? 'repeating-linear-gradient(45deg,var(--engel) 0 2px,transparent 2px 5px)' : STIL[k].dolgu, border: STIL[k].kenar ? `1px solid ${STIL[k].kenar}` : undefined }} />{STIL[k].ad}</span>
            ))}
            <span><i style={{ background: 'transparent', border: '1.5px solid var(--uyari)' }} />Yüksek risk</span>
          </div>
        </div>
        <Matris pano={pano} dozlar={bugun} simdi={simdi} karantina={karantinaDozlari} />
      </div>

      <div className="iki-kolon">
        <div className="panel">
          <div className="panel-baslik"><Ikon ad="kullanici" renk="var(--ikincil)" /><span style={{ fontWeight: 600 }}>Yataklar · sıradaki doz</span></div>
          <table className="tablo">
            <thead><tr><th>Yatak</th><th>Hasta</th><th>Sıradaki</th><th>Plan</th><th>Durum</th></tr></thead>
            <tbody>
              {pano.hastalar.map((h) => {
                const s = pano.dozlar.filter((d) => d.hastaId === h.id && d.durum === 'Bekliyor').sort((a, b) => Date.parse(a.planlanan) - Date.parse(b.planlanan))[0]
                const dr = s ? durumu(s, simdi, karantinaDozlari.has(s.id)) : null
                const renk = dr === 'GEC' ? 'var(--uyari)' : dr === 'KACIRILDI' || dr === 'KARANTINA' ? 'var(--engel)' : dr === 'ZAMANINDA' ? 'var(--onay)' : 'var(--soluk)'
                return (
                  <tr key={h.id}>
                    <td className="mono">{h.yatak}</td>
                    <td>
                      <div style={{ fontWeight: 600 }}>{h.adSoyad} <span className="mono soluk" style={{ fontWeight: 400, fontSize: 12 }}>{h.yas}Y</span></div>
                      {alerjiListesi(h).length > 0 && <Rozet metin={`Alerji: ${alerjiListesi(h).join(', ')}`} renk="var(--engel)" />}
                    </td>
                    <td>{s ? <>{s.ilac} {s.yuksekRiskli && <Rozet metin="Yüksek risk" renk="var(--uyari)" />}<div className="mono ikincil" style={{ fontSize: 11 }}>{sayi(s.doz)} {s.dozBirim} · {s.yol} · v{s.orderSurum}</div></> : <span className="soluk">—</span>}</td>
                    <td className="mono">{s ? saat(s.planlanan) : '—'}</td>
                    <td>{dr && <Rozet metin={STIL[dr]?.ad ?? dr} renk={renk} />}</td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>

        <div className="panel">
          <div className="panel-baslik"><Ikon ad="zincir" renk="var(--ikincil)" /><span style={{ fontWeight: 600 }}>Son uygulamalar</span><span className="mono soluk" style={{ marginLeft: 'auto', fontSize: 11 }}>SHA-256 ZİNCİRİ</span></div>
          {pano.sonUygulamalar.length === 0 && <div className="bos">Henüz kayıt yok. Telefondan ilk dozu uygulayın.</div>}
          {pano.sonUygulamalar.map((u) => {
            const renk = u.sonuc === 'Kabul' ? 'var(--onay)' : 'var(--engel)'
            const h = pano.hastalar.find((x) => x.id === u.hastaId)
            return (
              <div key={u.id} className="akis-satir">
                <div style={{ background: renk }} />
                <div style={{ minWidth: 0 }}>
                  <div style={{ fontWeight: 600, fontSize: 13 }}>{h?.yatak} · {u.ilac}</div>
                  <div className="ikincil" style={{ fontSize: 12 }}>{u.hemsire} · {u.cihazId} · {u.kanal === 'Kuyruk' ? 'kuyruktan' : 'anlık'}</div>
                  {u.sonuc !== 'Kabul' && <div style={{ fontSize: 12, color: 'var(--engel)', marginTop: 2 }}>{NEDEN_BASLIK[u.neden ?? ''] ?? u.neden}</div>}
                </div>
                <div style={{ textAlign: 'right' }}>
                  <Rozet metin={u.sonuc === 'Kabul' ? 'Kabul' : u.sonuc === 'Karantina' ? 'Karantina' : 'Ret'} renk={renk} dolu={u.sonuc === 'Karantina'} />
                  <div className="mono soluk" style={{ fontSize: 11, marginTop: 4 }}>{saatSn(u.sunucuZamani)}</div>
                  <div className="mono" style={{ fontSize: 11, color: 'var(--imza)' }}>{u.ozetKisa}</div>
                </div>
              </div>
            )
          })}
        </div>
      </div>
    </>
  )
}

function Metrik({ e, d, r, alt }: { e: string; d: number; r: string; alt: string }) {
  return (
    <div className="metrik">
      <div className="cubuk" style={{ background: r }} />
      <span className="etiket">{e}</span>
      <div style={{ display: 'flex', alignItems: 'baseline', gap: 10 }}>
        <span className="deger" style={{ color: d ? r : 'var(--metin)' }}>{d}</span>
        <span className="soluk" style={{ fontSize: 12 }}>{alt}</span>
      </div>
    </div>
  )
}

const SOL = 190
const GEN = 1180
const SATIR = 46
const UST = 30
const HUCRE_G = 14
const HUCRE_Y = 24

/** Yatay eksen 00:00–24:00 (TR), dikey eksen yataklar. Şimdiki saatte #38BDF8 iğne. */
function Matris({ pano, dozlar, simdi, karantina }: { pano: Pano; dozlar: DozSatiri[]; simdi: number; karantina: Set<number> }) {
  const [ipucu, setIpucu] = useState<{ x: number; y: number; d: DozSatiri; dr: string } | null>(null)
  const x = (dk: number) => SOL + (dk / 1440) * (GEN - SOL - 16)
  const yukseklik = UST + pano.hastalar.length * SATIR + 8
  const simdiX = x(trDakika(simdi))
  return (
    <div className="matris" onMouseLeave={() => setIpucu(null)}>
      <svg viewBox={`0 0 ${GEN} ${yukseklik}`} role="img" aria-label="Bugünkü dozların yatak ve saate göre matrisi">
        <defs>
          <pattern id="tarama" width="5" height="5" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
            <rect width="5" height="5" fill="rgba(239,68,68,.15)" /><rect width="2" height="5" fill="#EF4444" />
          </pattern>
          <linearGradient id="gecmis" x1="0" x2="1"><stop offset="0" stopColor="#131A26" stopOpacity="0" /><stop offset="1" stopColor="#131A26" stopOpacity=".9" /></linearGradient>
        </defs>
        <rect x={SOL} y={UST - 6} width={Math.max(0, simdiX - SOL)} height={yukseklik - UST + 6} fill="url(#gecmis)" />
        {Array.from({ length: 13 }, (_, i) => i * 2).map((s) => (
          <g key={s}>
            <line x1={x(s * 60)} x2={x(s * 60)} y1={UST - 6} y2={yukseklik} stroke="#293548" strokeDasharray={s % 6 === 0 ? undefined : '2 4'} />
            <text x={x(s * 60)} y={14} fill="#64748B" fontSize="11" fontFamily="JetBrains Mono" textAnchor="middle">{String(s).padStart(2, '0')}:00</text>
          </g>
        ))}
        {pano.hastalar.map((h, i) => {
          const y = UST + i * SATIR
          return (
            <g key={h.id}>
              <line x1={0} x2={GEN} y1={y + SATIR} y2={y + SATIR} stroke="#293548" />
              <text x={16} y={y + 20} fill="#F1F5F9" fontSize="13" fontWeight="600" fontFamily="Inter">{h.adSoyad}</text>
              <text x={16} y={y + 36} fill="#94A3B8" fontSize="11" fontFamily="JetBrains Mono">{h.yatak}{alerjiListesi(h).length ? '  · ALERJİ' : ''}</text>
              {dozlar.filter((d) => d.hastaId === h.id).map((d) => {
                const dr = durumu(d, simdi, karantina.has(d.id))
                const st = STIL[dr]
                const cx = x(trDakika(d.planlanan))
                return (
                  <g key={d.id} style={{ cursor: 'pointer' }}
                    onMouseEnter={(e) => setIpucu({ x: e.clientX, y: e.clientY, d, dr })}
                    onMouseMove={(e) => setIpucu({ x: e.clientX, y: e.clientY, d, dr })}>
                    <rect x={cx - HUCRE_G / 2} y={y + (SATIR - HUCRE_Y) / 2} width={HUCRE_G} height={HUCRE_Y} rx={2}
                      fill={st.dolgu} stroke={d.yuksekRiskli ? '#F59E0B' : st.kenar ?? 'none'} strokeWidth={d.yuksekRiskli ? 1.5 : 1} />
                    {dr === 'IPTAL' && <line x1={cx - 6} x2={cx + 6} y1={y + 32} y2={y + 14} stroke="#64748B" />}
                  </g>
                )
              })}
            </g>
          )
        })}
        <line x1={simdiX} x2={simdiX} y1={UST - 10} y2={yukseklik} stroke="#38BDF8" strokeWidth={1.5} />
        <rect x={simdiX - 24} y={UST - 26} width={48} height={16} rx={3} fill="#38BDF8" />
        <text x={simdiX} y={UST - 14} fill="#0B0F17" fontSize="11" fontWeight="700" fontFamily="JetBrains Mono" textAnchor="middle">{saat(new Date(simdi).toISOString())}</text>
      </svg>
      {ipucu && (
        <div className="ipucu" style={{ left: ipucu.x + 14, top: ipucu.y + 14 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, marginBottom: 6 }}>
            <b>{ipucu.d.ilac}</b><span className="mono" style={{ color: 'var(--imza)' }}>v{ipucu.d.orderSurum}</span>
          </div>
          <div className="mono ikincil" style={{ fontSize: 11, lineHeight: 1.7 }}>
            PLAN {saat(ipucu.d.planlanan)} · {sayi(ipucu.d.doz)} {ipucu.d.dozBirim}<br />
            {yolAdi(ipucu.d.yol)}<br />
            {ipucu.d.uygulayan ? <>UYGULAYAN {ipucu.d.uygulayan} · {saat(ipucu.d.uygulamaZamani!)}<br />SAPMA {Math.round((Date.parse(ipucu.d.uygulamaZamani!) - Date.parse(ipucu.d.planlanan)) / 60000)} dk</> : <>DURUM {STIL[ipucu.dr]?.ad}</>}
          </div>
          {ipucu.d.yuksekRiskli && <div style={{ marginTop: 6 }}><Rozet metin="Yüksek risk · çift onay" renk="var(--uyari)" /></div>}
        </div>
      )}
    </div>
  )
}
