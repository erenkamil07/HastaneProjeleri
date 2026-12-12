namespace MiniRandevu.Api.Alan;

public sealed record EkRandevuSecenegi(int Ek, double BeklenenGelen, double BeklenenBosSlot, double BeklenenTasma, double TasmaOlasiligi, double Maliyet);

public sealed record EkRandevuAnalizi(
    int Kapasite, int Planli, int BosSlot, double BeklenenGelmeme, int Onerilen, int KapasiteUstu, string Gerekce,
    IReadOnlyList<EkRandevuSecenegi> Secenekler);

/// <summary>
/// Kapasite üstü randevu (overbooking) kararı. "Beklenen gelmeme 3,2 → 3 ek ver" demek yanlıştır:
/// gelen hasta sayısı Poisson-binom dağılır ve taşma (bekleyen hasta, mesai uzaması) boş slottan daha pahalıdır.
/// Her k için gelen hasta dağılımı tam hesaplanır; beklenen maliyet = boş×c_boş + taşma×c_taşma; en düşük k önerilir.
/// </summary>
public static class EkRandevu
{
    /// <summary>Bağımsız Bernoulli'lerin toplamının tam dağılımı (dinamik programlama, O(n²)).</summary>
    public static double[] PoissonBinom(IEnumerable<double> gelmeOlasiliklari)
    {
        var d = new double[] { 1 };
        foreach (var q in gelmeOlasiliklari)
        {
            var y = new double[d.Length + 1];
            for (var k = 0; k < d.Length; k++)
            {
                y[k] += d[k] * (1 - q);
                y[k + 1] += d[k] * q;
            }
            d = y;
        }
        return d;
    }

    public static EkRandevuAnalizi Hesapla(int kapasite, IReadOnlyList<double> gelmemeRiskleri,
        double ekGelisOlasiligi = 0.9, double bosMaliyet = 1.0, double tasmaMaliyet = 2.0, int enFazlaEk = 6)
    {
        if (kapasite <= 0) throw new ArgumentOutOfRangeException(nameof(kapasite));
        var gelme = gelmemeRiskleri.Select(r => 1 - Math.Clamp(r, 0, 1)).ToList();
        var secenekler = new List<EkRandevuSecenegi>();
        for (var k = 0; k <= enFazlaEk; k++)
        {
            var dag = PoissonBinom(gelme.Concat(Enumerable.Repeat(ekGelisOlasiligi, k)));
            double gelen = 0, bos = 0, tasma = 0, pTasma = 0;
            for (var a = 0; a < dag.Length; a++)
            {
                gelen += a * dag[a];
                bos += Math.Max(0, kapasite - a) * dag[a];
                tasma += Math.Max(0, a - kapasite) * dag[a];
                if (a > kapasite) pTasma += dag[a];
            }
            secenekler.Add(new(k, Math.Round(gelen, 2), Math.Round(bos, 2), Math.Round(tasma, 2), Math.Round(pTasma, 3),
                Math.Round(bos * bosMaliyet + tasma * tasmaMaliyet, 3)));
        }

        var bosSlot = Math.Max(0, kapasite - gelmemeRiskleri.Count);
        var enIyi = secenekler.MinBy(s => s.Maliyet)!;
        var ustu = Math.Max(0, enIyi.Ek - bosSlot);
        var beklenenGelmeme = Math.Round(gelmemeRiskleri.Sum(), 2);
        var etki = $"beklenen boş slot {secenekler[0].BeklenenBosSlot:0.0} → {enIyi.BeklenenBosSlot:0.0}, taşma olasılığı %{enIyi.TasmaOlasiligi * 100:0}";
        var gerekce = (bosSlot, ustu) switch
        {
            (_, 0) when enIyi.Ek == 0 => $"Beklenen gelmeme {beklenenGelmeme:0.0}; ek randevunun taşma maliyeti kazancından büyük.",
            (> 0, 0) => $"{bosSlot} boş slottan {enIyi.Ek} tanesini doldurmak yeterli; kapasite üstü randevu önerilmez ({etki}).",
            (> 0, _) => $"Önce {bosSlot} boş slot doldurulmalı, ardından {ustu} kapasite üstü randevu ({etki}).",
            _ => $"Beklenen gelmeme {beklenenGelmeme:0.0}: {ustu} kapasite üstü randevu ({etki}).",
        };
        return new(kapasite, gelmemeRiskleri.Count, bosSlot, beklenenGelmeme, enIyi.Ek, ustu, gerekce, secenekler);
    }
}
