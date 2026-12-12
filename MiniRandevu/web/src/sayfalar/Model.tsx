import { useState } from 'react'
import { api, sayi, tarih, tarihSaat, yuzde } from '../api'
import { XYGrafik } from '../grafik'
import { useBildirim, useVeri } from '../ortak'

interface Surum {
  id: number; ad: string; aktif: boolean; egitimZamani: string; egiten: string; veriBaslangic: string; testBaslangic: string; veriBitis: string
  egitimOrnek: number; testOrnek: number; tabanOran: number; auc: number; brier: number; tabanBrier: number; logLoss: number; tahminSayisi: number
}
interface Detay {
  id: number; ad: string
  degerlendirme: {
    test: {
      n: number; tabanOran: number; auc: number; brier: number; tabanBrier: number
      roc: { esik: number; fpr: number; tpr: number }[]
      kalibrasyon: { n: number; ortTahmin: number; gercekOran: number }[]
      lift: { dilimYuzde: number; yakalananYuzde: number; dilimdekiOran: number }[]
    }
    basitKuralAuc: number; mudahaleHaric: number; iterasyon: number; lambda: number
    katsayilar: { ad: string; etiket: string; agirlik: number; olasilikOrani: number; birim: string }[]
  }
}

export default function Model() {
  const { veri: surumler, hata, yenile } = useVeri(() => api<Surum[]>('/api/model/surumler'))
  const [secili, setSecili] = useState<number>()
  const etkin = secili ?? surumler?.find((s) => s.aktif)?.id
  const { veri: detay } = useVeri(() => (etkin ? api<Detay>(`/api/model/${etkin}`) : Promise.resolve(undefined)), [etkin])
  const { goster, eleman } = useBildirim()
  const [egitiliyor, setEgitiliyor] = useState(false)

  async function egit() {
    setEgitiliyor(true)
    try { const c = await api<{ id: number; mesaj: string }>('/api/model/egit', { method: 'POST' }); goster(c.mesaj); await yenile(); setSecili(c.id) }
    catch (e) { goster((e as Error).message, 'kirmizi') } finally { setEgitiliyor(false) }
  }
  async function aktiflestir(id: number) {
    try { goster((await api<{ mesaj: string }>(`/api/model/${id}/aktiflestir`, { method: 'POST' })).mesaj); await yenile() }
    catch (e) { goster((e as Error).message, 'kirmizi') }
  }

  const d = detay?.degerlendirme
  const katsayilar = [...(d?.katsayilar ?? [])].sort((a, b) => Math.abs(b.agirlik) - Math.abs(a.agirlik))
  const enBuyukAgirlik = Math.max(...katsayilar.map((k) => Math.abs(k.agirlik)), 0.01)

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Model</h1>
          <p>L2 cezalı lojistik regresyon (Newton/IRLS), harici ML kütüphanesi yok. Zaman bazlı doğrulama: verinin son %20'si test dönemi.</p>
        </div>
        <button disabled={egitiliyor} onClick={() => void egit()}>{egitiliyor ? 'Eğitiliyor…' : 'Dünkü veriyle yeni sürüm eğit'}</button>
      </div>
      {hata && <div className="uyari-kutu kirmizi">{hata}</div>}

      <div className="kart">
        <table>
          <thead><tr><th>Sürüm</th><th>Eğitim</th><th>Veri dönemi</th><th className="sayi">Eğitim / test</th><th className="sayi">Taban oran</th><th className="sayi">AUC</th><th className="sayi">Brier (taban)</th><th className="sayi">Verdiği tahmin</th><th></th></tr></thead>
          <tbody>
            {(surumler ?? []).map((s) => (
              <tr key={s.id} className={`tiklanir ${s.id === etkin ? 'vurgulu' : ''}`} onClick={() => setSecili(s.id)}>
                <td><b className="mono">{s.ad}</b> {s.aktif && <span className="rozet yesil">aktif</span>}</td>
                <td className="kucuk-metin">{tarihSaat(s.egitimZamani)}<div className="soluk">{s.egiten}</div></td>
                <td className="kucuk-metin">{tarih(s.veriBaslangic)} – {tarih(s.veriBitis)}<div className="soluk">test: {tarih(s.testBaslangic)} sonrası</div></td>
                <td className="sayi">{sayi(s.egitimOrnek)} / {sayi(s.testOrnek)}</td>
                <td className="sayi">{yuzde(s.tabanOran, 1)}</td>
                <td className="sayi"><b>{sayi(s.auc, 3)}</b></td>
                <td className="sayi">{sayi(s.brier, 4)} <span className="soluk">({sayi(s.tabanBrier, 4)})</span></td>
                <td className="sayi">{sayi(s.tahminSayisi)}</td>
                <td>{!s.aktif && <button className="kucuk ikincil" onClick={(e) => { e.stopPropagation(); void aktiflestir(s.id) }}>Aktifleştir</button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
        <p className="soluk kucuk-metin" style={{ marginBottom: 0 }}>
          AUC'ler farklı test dönemlerinde ölçüldüğü için doğrudan kıyaslanamaz. Bir model yayına girince riskli hastalar aranır;
          hatırlatma yapılan randevular etiket olarak kullanılmaz ve kalan test kümesi daha homojen (çoğu düşük riskli) olur, AUC doğal olarak düşer.
          Asıl ölçüt üretimdeki kalibrasyondur (Raporlar → model izleme).
        </p>
      </div>

      {d && (
        <>
          <div className="istatistikler kart">
            <div className="istatistik"><span className="deger">{sayi(d.test.auc, 3)}</span><span className="etiket">test AUC ({detay!.ad})</span></div>
            <div className="istatistik"><span className="deger">{sayi(d.basitKuralAuc, 3)}</span><span className="etiket">kıyas: yalnız geçmiş gelmeme oranı</span></div>
            <div className="istatistik"><span className="deger">{yuzde(1 - d.test.brier / d.test.tabanBrier, 1)}</span><span className="etiket">Brier iyileşmesi (taban orana göre)</span></div>
            <div className="istatistik"><span className="deger">{sayi(d.test.n)}</span><span className="etiket">test randevusu</span></div>
            <div className="istatistik"><span className="deger">{sayi(d.mudahaleHaric)}</span><span className="etiket">hatırlatma yapıldığı için etiket dışı</span></div>
          </div>

          <div className="izgara-2">
            <div className="kart">
              <h2>ROC eğrisi</h2>
              <XYGrafik aciklama="ROC eğrisi: yanlış alarm oranına karşı yakalama oranı"
                seriler={[{ ad: `${detay!.ad} (AUC ${sayi(d.test.auc, 3)})`, renk: 'var(--seri-1)', noktalar: d.test.roc.map((r) => ({ x: r.fpr, y: r.tpr, etiket: `eşik %${sayi(r.esik * 100, 1)}` })) }]}
                yukseklik={260} xAlan={[0, 1]} yAlan={[0, 1]} kosegen="rastgele tahmin" xEtiket="Yanlış alarm oranı (gelen hastayı riskli sanma)" yEtiket="Yakalama oranı"
                xBicim={(v) => yuzde(v)} yBicim={(v) => yuzde(v)} />
            </div>
            <div className="kart">
              <h2>Kalibrasyon (test dönemi, 10 eşit dilim)</h2>
              <XYGrafik aciklama="Kalibrasyon: her dilimde ortalama tahmine karşı gerçekleşen gelmeme oranı" tip="nokta"
                seriler={[{ ad: 'Dilim', renk: 'var(--seri-1)', noktalar: d.test.kalibrasyon.map((k, i) => ({ x: k.ortTahmin, y: k.gercekOran, etiket: `${i + 1}. dilim · ${k.n} randevu · tahmin ${yuzde(k.ortTahmin, 1)}` })) }]}
                xAlan={[0, Math.max(0.6, ...d.test.kalibrasyon.map((k) => k.ortTahmin))]} yAlan={[0, Math.max(0.6, ...d.test.kalibrasyon.map((k) => k.gercekOran))]}
                kosegen="mükemmel kalibrasyon" xEtiket="Ortalama tahmin" yEtiket="Gerçekleşen oran" xBicim={(v) => yuzde(v)} yBicim={(v) => yuzde(v)} />
            </div>
          </div>

          <div className="izgara-2">
            <div className="kart">
              <h2>Müdahale verimi (lift)</h2>
              <p className="soluk kucuk-metin">Sekreter günde ancak sınırlı sayıda hastayı arayabilir. En riskli %X arandığında gelmeyecek hastaların ne kadarına ulaşılır?</p>
              <table>
                <thead><tr><th className="sayi">En riskli</th><th className="sayi">Gelmeyenlerin yakalanan payı</th><th className="sayi">Rastgele seçimde</th><th className="sayi">Dilimdeki gelmeme oranı</th></tr></thead>
                <tbody>
                  {d.test.lift.map((l) => (
                    <tr key={l.dilimYuzde}><td className="sayi">%{l.dilimYuzde}</td><td className="sayi"><b>%{sayi(l.yakalananYuzde, 1)}</b></td><td className="sayi soluk">%{l.dilimYuzde}</td><td className="sayi">{yuzde(l.dilimdekiOran, 1)}</td></tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="kart">
              <h2>Katsayılar</h2>
              <p className="soluk kucuk-metin">Ağırlık standart ölçekte (birbiriyle kıyaslanabilir). Olasılık oranı: verilen birim değişimde gelmeme odds'unun çarpanı. Cinsiyet bilerek modelde yok.</p>
              <table className="kompakt">
                <thead><tr><th>Özellik</th><th style={{ width: '34%' }}>← azaltır · artırır →</th><th className="sayi">Olasılık oranı</th><th>Birim</th></tr></thead>
                <tbody>
                  {katsayilar.map((k) => (
                    <tr key={k.ad} title={`standart ağırlık ${k.agirlik.toFixed(3)}`}>
                      <td className="kucuk-metin">{k.etiket}</td>
                      <td>
                        <div className="iki-yon">
                          <div className="iy-orta" />
                          <div className={k.agirlik >= 0 ? 'iy-arti' : 'iy-eksi'} style={{ width: `${(Math.abs(k.agirlik) / enBuyukAgirlik) * 50}%` }} />
                        </div>
                      </td>
                      <td className="sayi">×{sayi(k.olasilikOrani, 2)}</td>
                      <td className="soluk kucuk-metin">{k.birim}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}
      {eleman}
    </div>
  )
}
