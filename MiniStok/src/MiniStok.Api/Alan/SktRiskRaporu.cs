using Microsoft.EntityFrameworkCore;
using MiniStok.Api.Veri;

namespace MiniStok.Api.Alan;

/// <summary>Veritabanından stok ve tüketim hızlarını okuyup SktRiskHesabi'nı tüm depolar için çalıştırır.</summary>
public static class SktRiskRaporu
{
    public static async Task<object> HazirlaAsync(StokDbContext db, DepoServisi ds, int? depoId)
    {
        var bugun = ds.Bugun;
        var stoklar = await db.Stoklar.AsNoTracking().Where(s => s.Miktar > 0)
            .Select(s => new { s.DepoId, Depo = s.Depo!.Ad, s.PartiId, s.Parti!.LotNo, s.Parti.Skt, s.Miktar, s.Parti.MalzemeId })
            .ToListAsync();
        var hizlar = await ds.TuketimHizlariAsync();
        var depolar = await db.Depolar.AsNoTracking().ToDictionaryAsync(d => d.Id);
        var malzemeler = await db.Malzemeler.AsNoTracking().ToDictionaryAsync(m => m.Id);

        var partiSatirlari = new List<object>();
        var oneriSatirlari = new List<object>();
        decimal riskDegeri = 0, gecmisDeger = 0, kurtarilabilir = 0;

        var malzemeIdleri = stoklar.Select(s => s.MalzemeId).Distinct();
        foreach (var mId in malzemeIdleri)
        {
            var m = malzemeler[mId];
            // Bu malzemeyi tutan veya tüketen tüm depolar (stoğu olmayan ama tüketen depo, transfer hedefi olabilir).
            var ilgiliDepolar = stoklar.Where(s => s.MalzemeId == mId).Select(s => s.DepoId)
                .Union(hizlar.Keys.Where(k => k.MalzemeId == mId).Select(k => k.DepoId)).Distinct();
            var durumlar = ilgiliDepolar.Select(d => new DepoMalzemeDurumu(d, depolar[d].Ad, hizlar.GetValueOrDefault((d, mId)),
                stoklar.Where(s => s.DepoId == d && s.MalzemeId == mId).Select(s => new PartiStok(s.PartiId, s.LotNo, s.Skt, s.Miktar)).ToList(), depolar[d].Tur == DepoTuru.Ana)).ToList();

            foreach (var d in durumlar.Where(d => depoId is null || d.DepoId == depoId))
            {
                foreach (var r in SktRiskHesabi.Hesapla(d.Partiler, d.GunlukTuketim, bugun))
                {
                    var deger = r.RiskliMiktar * m.BirimFiyat;
                    if (r.Seviye == RiskSeviyesi.MiadiGecmis) gecmisDeger += deger; else riskDegeri += deger;
                    partiSatirlari.Add(new
                    {
                        d.DepoId, Depo = d.DepoAdi, MalzemeId = m.Id, Malzeme = m.Ad, m.Birim, m.BirimFiyat,
                        GunlukTuketim = Math.Round(d.GunlukTuketim, 2), r.PartiId, r.LotNo, r.Skt, r.Miktar, r.KalanGun,
                        r.TahminiTuketim, r.RiskliMiktar, r.TukenmeGunu, r.Seviye, RiskDegeri = deger,
                    });
                }
            }

            foreach (var o in SktRiskHesabi.TransferOner(durumlar, bugun)
                         .Where(o => depoId is null || o.KaynakDepoId == depoId || o.HedefDepoId == depoId))
            {
                var deger = o.KurtarilanMiktar * m.BirimFiyat;
                kurtarilabilir += deger;
                oneriSatirlari.Add(new
                {
                    o.KaynakDepoId, o.KaynakDepo, o.HedefDepoId, o.HedefDepo, MalzemeId = m.Id, Malzeme = m.Ad, m.Birim,
                    o.PartiId, o.LotNo, o.Skt, o.Miktar, o.KurtarilanMiktar, KurtarilanDeger = deger,
                    KaynakHiz = Math.Round(hizlar.GetValueOrDefault((o.KaynakDepoId, mId)), 2),
                    HedefHiz = Math.Round(hizlar.GetValueOrDefault((o.HedefDepoId, mId)), 2),
                });
            }
        }

        return new
        {
            Bugun = bugun, PencereGun = DepoServisi.TuketimPenceresiGun,
            Ozet = new { RiskDegeri = riskDegeri, MiadiGecmisDeger = gecmisDeger, KurtarilabilirDeger = kurtarilabilir, OneriSayisi = oneriSatirlari.Count },
            Partiler = partiSatirlari, Oneriler = oneriSatirlari,
        };
    }
}
