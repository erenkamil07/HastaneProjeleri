import { useState } from 'react'

/**
 * Küçük SVG grafik: tek eksen, ince çizgiler (2px), ≥8px işaretler, soluk ızgara, lejant + uçta doğrudan etiket,
 * üzerine gelince en yakın x için ipucu. Renkler rol değişkenlerinden (--seri-1, --seri-2) gelir; metin hiçbir zaman seri rengi değildir.
 */
export interface Seri { ad: string; renk: string; noktalar: { x: number; y: number; etiket?: string }[]; kesikli?: boolean }

export function XYGrafik({
  seriler, xEtiket, yEtiket, xBicim = (v) => String(v), yBicim = (v) => String(v), xAlan, yAlan, kosegen, tip = 'cizgi',
  xIsaretleri, yukseklik = 240, aciklama, genislik = 560, yBolum = 4,
}: {
  seriler: Seri[]; xEtiket: string; yEtiket: string; xBicim?: (v: number) => string; yBicim?: (v: number) => string
  xAlan: [number, number]; yAlan: [number, number]; kosegen?: string; tip?: 'cizgi' | 'nokta'
  xIsaretleri?: number[]; yukseklik?: number; aciklama: string; genislik?: number; yBolum?: number
}) {
  // Sağ boşluk: çoklu seride uç etiketleri sığsın
  const G = genislik, Y = yukseklik, sol = 48, ust = 12, alt = 36
  const sag = seriler.length > 1 ? Math.max(...seriler.map((s) => s.ad.length)) * 6.2 + 16 : 16
  const x = (v: number) => sol + ((v - xAlan[0]) / (xAlan[1] - xAlan[0])) * (G - sol - sag)
  const y = (v: number) => Y - alt - ((v - yAlan[0]) / (yAlan[1] - yAlan[0])) * (Y - ust - alt)
  const [imlec, setImlec] = useState<number>()
  const yIsaret = Array.from({ length: yBolum + 1 }, (_, i) => yAlan[0] + ((yAlan[1] - yAlan[0]) * i) / yBolum)
  const xIs = xIsaretleri ?? Array.from({ length: 5 }, (_, i) => xAlan[0] + ((xAlan[1] - xAlan[0]) * i) / 4)
  const tumX = [...new Set(seriler.flatMap((s) => s.noktalar.map((n) => n.x)))].sort((a, b) => a - b)

  function hareket(e: React.MouseEvent<SVGRectElement>) {
    const r = e.currentTarget.getBoundingClientRect()
    const px = ((e.clientX - r.left) / r.width) * (G - sol - sag) + sol
    let en = tumX[0], fark = Infinity
    for (const v of tumX) { const f = Math.abs(x(v) - px); if (f < fark) { fark = f; en = v } }
    setImlec(en)
  }
  // Uç etiketleri: y'ye göre sırala, en az 13px aralıkla it (çakışmasın)
  const ucEtiket = new Map<string, number>()
  if (seriler.length > 1) {
    const l = seriler.filter((s) => s.noktalar.length).map((s) => ({ ad: s.ad, y: y(s.noktalar[s.noktalar.length - 1].y) + 4 })).sort((a, b) => a.y - b.y)
    for (let i = 1; i < l.length; i++) if (l[i].y - l[i - 1].y < 13) l[i].y = l[i - 1].y + 13
    l.forEach((e) => ucEtiket.set(e.ad, e.y))
  }
  const ipucu = imlec == null ? [] : seriler.map((s) => ({ s, n: s.noktalar.find((n) => n.x === imlec) })).filter((t) => t.n)

  return (
    <figure className="grafik" aria-label={aciklama}>
      <div className="lejant">
        {seriler.map((s) => <span key={s.ad} style={{ '--r': s.renk } as React.CSSProperties} className={s.kesikli ? 'kesikli' : ''}>{s.ad}</span>)}
        {kosegen && <span className="kosegen-lejant">{kosegen}</span>}
      </div>
      <div style={{ position: 'relative' }}>
        <svg viewBox={`0 0 ${G} ${Y}`} role="img" aria-label={aciklama}>
          {yIsaret.map((v) => (
            <g key={v}>
              <line x1={sol} x2={G - sag} y1={y(v)} y2={y(v)} className="izgara" />
              <text x={sol - 6} y={y(v) + 4} textAnchor="end" className="eksen">{yBicim(v)}</text>
            </g>
          ))}
          {xIs.map((v) => <text key={v} x={x(v)} y={Y - alt + 16} textAnchor="middle" className="eksen">{xBicim(v)}</text>)}
          <text x={(sol + G - sag) / 2} y={Y - 4} textAnchor="middle" className="eksen-baslik">{xEtiket}</text>
          <text x={12} y={(ust + Y - alt) / 2} textAnchor="middle" className="eksen-baslik" transform={`rotate(-90 12 ${(ust + Y - alt) / 2})`}>{yEtiket}</text>
          {kosegen && <line x1={x(xAlan[0])} y1={y(yAlan[0])} x2={x(Math.min(xAlan[1], yAlan[1]))} y2={y(Math.min(xAlan[1], yAlan[1]))} className="kosegen" />}
          {imlec != null && <line x1={x(imlec)} x2={x(imlec)} y1={ust} y2={Y - alt} className="imlec" />}
          {seriler.map((s) => {
            const yol = s.noktalar.map((n, i) => `${i ? 'L' : 'M'}${x(n.x).toFixed(1)},${y(n.y).toFixed(1)}`).join('')
            const son = s.noktalar[s.noktalar.length - 1]
            return (
              <g key={s.ad}>
                {tip === 'cizgi' && <path d={yol} fill="none" stroke={s.renk} strokeWidth={2} strokeDasharray={s.kesikli ? '5 4' : undefined} strokeLinejoin="round" />}
                {(tip === 'nokta' || s.noktalar.length <= 16) && s.noktalar.map((n, i) => (
                  <circle key={i} cx={x(n.x)} cy={y(n.y)} r={imlec === n.x ? 6 : tip === 'nokta' ? 5 : 4} fill={s.renk} className="isaret" />
                ))}
                {son && ucEtiket.has(s.ad) && <text x={x(son.x) + 8} y={ucEtiket.get(s.ad)} className="dogrudan-etiket">{s.ad}</text>}
              </g>
            )
          })}
          <rect x={sol} y={ust} width={G - sol - sag} height={Y - ust - alt} fill="transparent" onMouseMove={hareket} onMouseLeave={() => setImlec(undefined)} />
        </svg>
        {ipucu.length > 0 && (
          <div className="ipucu" style={{ left: `${(x(imlec!) / G) * 100}%` }}>
            <b>{ipucu[0].n!.etiket ?? xBicim(imlec!)}</b>
            {ipucu.map(({ s, n }) => (
              <div key={s.ad}><i style={{ background: s.renk }} />{s.ad}: <b>{yBicim(n!.y)}</b></div>
            ))}
          </div>
        )}
      </div>
    </figure>
  )
}

/** Yatay çubuklar (kırılımlar): her çubukta değer etiketi, referans çizgisi (genel oran). */
export function YatayCubuk({ satirlar, referans, bicim, refEtiket }: {
  satirlar: { ad: string; deger: number; alt?: string }[]; referans?: number; bicim: (v: number) => string; refEtiket?: string
}) {
  const enBuyuk = Math.max(...satirlar.map((s) => s.deger), referans ?? 0) * 1.1 || 1
  return (
    <div className="yatay-cubuk">
      {satirlar.map((s) => (
        <div key={s.ad} className="yc-satir" title={`${s.ad}: ${bicim(s.deger)}${s.alt ? ` · ${s.alt}` : ''}`}>
          <span className="yc-ad">{s.ad}</span>
          <div className="yc-iz">
            <div className="yc-cubuk" style={{ width: `${(s.deger / enBuyuk) * 100}%` }} />
            {referans != null && <div className="yc-ref" style={{ left: `${(referans / enBuyuk) * 100}%` }} />}
          </div>
          <span className="yc-deger">{bicim(s.deger)}</span>
        </div>
      ))}
      {referans != null && <div className="soluk kucuk-metin yc-ref-lejant">┆ {refEtiket ?? 'genel'}: {bicim(referans)}</div>}
    </div>
  )
}
