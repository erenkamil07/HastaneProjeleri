namespace MiniStok.Api.Alan;

public enum RiskSeviyesi { Yok, Orta, Yuksek, Kritik, MiadiGecmis }

public sealed record PartiRiski(
    int PartiId, string LotNo, DateOnly Skt, int Miktar, int KalanGun,
    int TahminiTuketim, int RiskliMiktar, double? TukenmeGunu, RiskSeviyesi Seviye);

/// <summary>Bir depodaki bir malzemenin durumu: partileri ve günlük tüketim (çıkış) hızı.</summary>
/// <param name="AnaDepo">Ana depo transfer hedefi olarak en sona bırakılır: ürün doğrudan tüketen servise gitmeli.</param>
public sealed record DepoMalzemeDurumu(int DepoId, string DepoAdi, double GunlukTuketim, IReadOnlyList<PartiStok> Partiler, bool AnaDepo = false);

public sealed record TransferOnerisi(
    int KaynakDepoId, string KaynakDepo, int HedefDepoId, string HedefDepo,
    int PartiId, string LotNo, DateOnly Skt, int Miktar, int KurtarilanMiktar);

/// <summary>
/// Tüketim hızına göre miat riski. "SKT'si 60 gün içinde" gibi sabit eşikler, hızlı tüketilen partiyi gereksiz yere
/// alarm listesine sokar; yavaş tüketilen büyük partiyi ise geç fark eder. Burada depo, FEFO sırasıyla ve sabit
/// hızla tüketiyormuş gibi simüle edilir: her partiden SKT'sine kadar ne kadar tüketilebileceği hesaplanır,
/// kalan miktar "riskli"dir (miadı dolup imha edilecek).
/// </summary>
public static class SktRiskHesabi
{
    public static IReadOnlyList<PartiRiski> Hesapla(IEnumerable<PartiStok> partiler, double gunlukTuketim, DateOnly bugun)
    {
        var sonuc = new List<PartiRiski>();
        var t = 0.0; // simülasyon saati (gün): o ana kadar önceki partiler tüketiliyordu
        foreach (var p in Fefo.Sirala(partiler.Where(x => x.Miktar > 0)))
        {
            var kalanGun = p.Skt.DayNumber - bugun.DayNumber;
            if (kalanGun < 0)
            {
                sonuc.Add(new PartiRiski(p.PartiId, p.LotNo, p.Skt, p.Miktar, kalanGun, 0, p.Miktar, null, RiskSeviyesi.MiadiGecmis));
                continue;
            }
            int tuketim;
            double? tukenme = null;
            if (gunlukTuketim <= 0 || t >= kalanGun) tuketim = 0;
            else
            {
                tuketim = (int)Math.Min(p.Miktar, Math.Floor(gunlukTuketim * (kalanGun - t)));
                t += tuketim / gunlukTuketim;
                if (tuketim == p.Miktar) tukenme = Math.Round(t, 1);
            }
            var riskli = p.Miktar - tuketim;
            var seviye = riskli == 0 ? RiskSeviyesi.Yok
                : kalanGun <= 30 ? RiskSeviyesi.Kritik
                : kalanGun <= 90 ? RiskSeviyesi.Yuksek
                : RiskSeviyesi.Orta;
            sonuc.Add(new PartiRiski(p.PartiId, p.LotNo, p.Skt, p.Miktar, kalanGun, tuketim, riskli, tukenme, seviye));
        }
        return sonuc;
    }

    /// <summary>Hedef depo, mevcut partilerine ek olarak bu partiden SKT'ye kadar ne kadar tüketebilir?</summary>
    public static int EkKapasite(DepoMalzemeDurumu hedef, PartiStok aday, DateOnly bugun)
    {
        if (hedef.GunlukTuketim <= 0) return 0;
        var sanal = hedef.Partiler.Append(aday with { PartiId = int.MaxValue }).ToList();
        return Hesapla(sanal, hedef.GunlukTuketim, bugun).First(r => r.PartiId == int.MaxValue).TahminiTuketim;
    }

    /// <summary>
    /// Servisler arası yeniden dağıtım önerisi: riskli miktarı, aynı malzemeyi daha hızlı tüketen depoya aktarmak.
    /// Açgözlü: en riskli (en yakın SKT) partiden başlar, her seferinde en çok kurtarabilecek hedefi seçer;
    /// aktarılan miktar hedefin parti listesine eklenir ki sonraki öneriler onu hesaba katsın.
    /// </summary>
    public static IReadOnlyList<TransferOnerisi> TransferOner(IReadOnlyList<DepoMalzemeDurumu> depolar, DateOnly bugun, int enAzKalanGun = 7)
    {
        var durum = depolar.ToDictionary(d => d.DepoId, d => d.Partiler.ToList());
        var oneriler = new List<TransferOnerisi>();

        var adaylar = depolar
            .SelectMany(d => Hesapla(d.Partiler, d.GunlukTuketim, bugun)
                .Where(r => r.RiskliMiktar > 0 && r.KalanGun >= enAzKalanGun)
                .Select(r => (Depo: d, Risk: r)))
            .OrderBy(x => x.Risk.Skt).ToList();

        foreach (var (kaynak, risk) in adaylar)
        {
            var kalanRiskli = risk.RiskliMiktar;
            while (kalanRiskli > 0)
            {
                var aday = new PartiStok(risk.PartiId, risk.LotNo, risk.Skt, kalanRiskli);
                var enIyi = depolar.Where(d => d.DepoId != kaynak.DepoId)
                    .Select(d => Degerlendir(d, durum[d.DepoId], aday, bugun))
                    .Where(x => x.Net > 0)
                    .OrderByDescending(x => x.Net).ThenBy(x => x.Hedef.AnaDepo).ThenByDescending(x => x.Hedef.GunlukTuketim)
                    .FirstOrDefault();
                if (enIyi.Hedef is null) break;

                oneriler.Add(new TransferOnerisi(kaynak.DepoId, kaynak.DepoAdi, enIyi.Hedef.DepoId, enIyi.Hedef.DepoAdi,
                    risk.PartiId, risk.LotNo, risk.Skt, enIyi.Miktar, enIyi.Net));
                durum[enIyi.Hedef.DepoId].Add(new PartiStok(risk.PartiId, risk.LotNo, risk.Skt, enIyi.Miktar));
                kalanRiskli -= enIyi.Miktar;
            }
        }
        return oneriler;
    }

    /// <summary>
    /// Aktarılacak miktar = hedefin bu partiden SKT'ye kadar tüketebileceği kadar. Ancak erken SKT'li parti eklemek
    /// hedefin kendi geç partilerinin tüketimini öteler; onlarda doğan yeni risk kazançtan düşülür (net kurtarılan).
    /// </summary>
    private static (DepoMalzemeDurumu Hedef, int Miktar, int Net) Degerlendir(
        DepoMalzemeDurumu hedef, List<PartiStok> mevcut, PartiStok aday, DateOnly bugun)
    {
        var miktar = EkKapasite(hedef with { Partiler = mevcut }, aday, bugun);
        if (miktar <= 0) return (hedef, 0, 0);
        var once = Hesapla(mevcut, hedef.GunlukTuketim, bugun).Sum(r => r.RiskliMiktar);
        var sonra = Hesapla(mevcut.Append(aday with { PartiId = int.MaxValue, Miktar = miktar }), hedef.GunlukTuketim, bugun)
            .Sum(r => r.RiskliMiktar);
        return (hedef, miktar, miktar - (sonra - once));
    }
}
