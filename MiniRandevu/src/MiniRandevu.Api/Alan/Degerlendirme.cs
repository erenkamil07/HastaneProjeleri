namespace MiniRandevu.Api.Alan;

public sealed record RocNoktasi(double Esik, double Fpr, double Tpr);
public sealed record KalibrasyonKutusu(int N, double OrtTahmin, double GercekOran);
public sealed record LiftNoktasi(double DilimYuzde, double YakalananYuzde, double DilimdekiOran);

public sealed record DegerlendirmeSonucu(
    int N, double TabanOran, double Auc, double Brier, double TabanBrier, double LogLoss,
    IReadOnlyList<RocNoktasi> Roc, IReadOnlyList<KalibrasyonKutusu> Kalibrasyon, IReadOnlyList<LiftNoktasi> Lift);

/// <summary>İkili sınıflandırıcı metrikleri. y=1: hasta gelmedi.</summary>
public static class Degerlendirme
{
    /// <summary>AUC = rastgele bir "gelmedi" hastasının, rastgele bir "geldi" hastasından yüksek skor alma olasılığı (Mann–Whitney; eşitlikler yarım).</summary>
    public static double Auc(IReadOnlyList<double> p, IReadOnlyList<int> y)
    {
        var poz = y.Count(v => v == 1);
        var neg = y.Count - poz;
        if (poz == 0 || neg == 0) return double.NaN;
        var sirali = p.Select((s, i) => (s, y: y[i])).OrderBy(t => t.s).ToArray();
        double rankToplam = 0;
        var i0 = 0;
        while (i0 < sirali.Length)
        {
            var i1 = i0;
            while (i1 + 1 < sirali.Length && sirali[i1 + 1].s == sirali[i0].s) i1++;
            var ortRank = (i0 + i1) / 2.0 + 1; // eşit skorlar ortalama rank alır
            for (var k = i0; k <= i1; k++) if (sirali[k].y == 1) rankToplam += ortRank;
            i0 = i1 + 1;
        }
        return (rankToplam - poz * (poz + 1) / 2.0) / ((double)poz * neg);
    }

    public static double Brier(IReadOnlyList<double> p, IReadOnlyList<int> y) => p.Select((s, i) => (s - y[i]) * (s - y[i])).Average();

    public static double LogLoss(IReadOnlyList<double> p, IReadOnlyList<int> y) =>
        -p.Select((s, i) => { var q = Math.Clamp(s, 1e-12, 1 - 1e-12); return y[i] == 1 ? Math.Log(q) : Math.Log(1 - q); }).Average();

    public static IReadOnlyList<RocNoktasi> Roc(IReadOnlyList<double> p, IReadOnlyList<int> y, int nokta = 60)
    {
        var poz = Math.Max(1, y.Count(v => v == 1));
        var neg = Math.Max(1, y.Count - y.Count(v => v == 1));
        var sirali = p.Select((s, i) => (s, y: y[i])).OrderByDescending(t => t.s).ToArray();
        var liste = new List<RocNoktasi> { new(1, 0, 0) };
        int tp = 0, fp = 0;
        var adim = Math.Max(1, sirali.Length / nokta);
        for (var i = 0; i < sirali.Length; i++)
        {
            if (sirali[i].y == 1) tp++; else fp++;
            var sonEsit = i + 1 < sirali.Length && sirali[i + 1].s == sirali[i].s;
            if (!sonEsit && ((i + 1) % adim == 0 || i == sirali.Length - 1))
                liste.Add(new(Math.Round(sirali[i].s, 4), Math.Round((double)fp / neg, 4), Math.Round((double)tp / poz, 4)));
        }
        return liste;
    }

    /// <summary>Eşit frekanslı kutular: her kutuda ortalama tahmin ≈ gerçek oran ise model kalibre.</summary>
    public static IReadOnlyList<KalibrasyonKutusu> Kalibrasyon(IReadOnlyList<double> p, IReadOnlyList<int> y, int kutu = 10)
    {
        var sirali = p.Select((s, i) => (s, y: y[i])).OrderBy(t => t.s).ToArray();
        var sonuc = new List<KalibrasyonKutusu>();
        for (var k = 0; k < kutu; k++)
        {
            var bas = sirali.Length * k / kutu;
            var son = sirali.Length * (k + 1) / kutu;
            if (son <= bas) continue;
            var dilim = sirali[bas..son];
            sonuc.Add(new(dilim.Length, Math.Round(dilim.Average(t => t.s), 4), Math.Round(dilim.Average(t => (double)t.y), 4)));
        }
        return sonuc;
    }

    /// <summary>En riskli %X'e müdahale edilirse gelmeyenlerin yüzde kaçına ulaşılır.</summary>
    public static IReadOnlyList<LiftNoktasi> Lift(IReadOnlyList<double> p, IReadOnlyList<int> y, int[]? dilimler = null)
    {
        var poz = Math.Max(1, y.Count(v => v == 1));
        var sirali = p.Select((s, i) => (s, y: y[i])).OrderByDescending(t => t.s).ToArray();
        return (dilimler ?? [5, 10, 20, 30, 50]).Select(d =>
        {
            var k = Math.Max(1, (int)Math.Round(sirali.Length * d / 100.0));
            var yakalanan = sirali.Take(k).Count(t => t.y == 1);
            return new LiftNoktasi(d, Math.Round(100.0 * yakalanan / poz, 1), Math.Round((double)yakalanan / k, 4));
        }).ToList();
    }

    public static DegerlendirmeSonucu Hesapla(IReadOnlyList<double> p, IReadOnlyList<int> y)
    {
        var taban = y.Average();
        return new(y.Count, Math.Round(taban, 4),
            Math.Round(Auc(p, y), 4), Math.Round(Brier(p, y), 5), Math.Round(Brier(y.Select(_ => taban).ToArray(), y), 5),
            Math.Round(LogLoss(p, y), 5), Roc(p, y), Kalibrasyon(p, y), Lift(p, y));
    }
}
