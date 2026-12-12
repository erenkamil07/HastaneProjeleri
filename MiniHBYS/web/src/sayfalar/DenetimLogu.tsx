import { useState } from 'react'
import { api, tarihSaat } from '../api'
import { useVeri } from '../ortak'

interface Kayit { id: number; zaman: string; kullanici: string; islem: string; varlik: string; varlikId: string; detay?: string; oncekiHash: string; hash: string }
interface Dogrulama { gecerli: boolean; kayitSayisi: number; bozukKayitId?: number }

export default function DenetimLogu() {
  const [varlikId, setVarlikId] = useState('')
  const liste = useVeri(() => api<Kayit[]>(`/api/denetim?take=200${varlikId ? `&varlikId=${encodeURIComponent(varlikId)}` : ''}`), [varlikId])
  const [dogrulama, setDogrulama] = useState<Dogrulama>()

  return (
    <div className="sayfa">
      <div className="sayfa-baslik">
        <div>
          <h1>Denetim Logu</h1>
          <p>
            Her kayıt bir öncekinin SHA-256 hash'ini içerir (hash zinciri). Kayıtlar veritabanında trigger ile korunur;
            biri trigger'ı kapatıp kaydı değiştirse bile zincir doğrulaması bozulan kaydı gösterir.
          </p>
        </div>
        <div className="satir">
          <input placeholder="Kayıt no (ör. başvuru id)" value={varlikId} onChange={(e) => setVarlikId(e.target.value)} />
          <button onClick={() => void api<Dogrulama>('/api/denetim/dogrula').then(setDogrulama)}>Zinciri doğrula</button>
        </div>
      </div>

      {dogrulama && (
        <div className={`uyari-kutu ${dogrulama.gecerli ? 'yesil' : 'kirmizi'}`}>
          {dogrulama.gecerli
            ? `Zincir sağlam: ${dogrulama.kayitSayisi} kaydın tamamı doğrulandı.`
            : `ZİNCİR BOZUK: #${dogrulama.bozukKayitId} numaralı kayıt değiştirilmiş veya araya kayıt eklenmiş/silinmiş.`}
        </div>
      )}

      <div className="kart">
        <table>
          <thead><tr><th>#</th><th>Zaman</th><th>Kullanıcı</th><th>İşlem</th><th>Kayıt</th><th>Detay</th><th>Hash</th></tr></thead>
          <tbody>
            {liste.veri?.map((k) => (
              <tr key={k.id} style={dogrulama?.bozukKayitId === k.id ? { background: 'var(--kirmizi-acik)' } : undefined}>
                <td className="mono">{k.id}</td>
                <td className="kucuk-metin">{tarihSaat(k.zaman)}</td>
                <td>{k.kullanici}</td>
                <td className="mono">{k.islem}</td>
                <td className="mono">{k.varlik} {k.varlikId}</td>
                <td className="mono kucuk-metin" style={{ maxWidth: 280, wordBreak: 'break-all' }}>{k.detay}</td>
                <td className="mono soluk" title={`Önceki: ${k.oncekiHash}\nBu: ${k.hash}`}>{k.hash.slice(0, 12)}…</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
