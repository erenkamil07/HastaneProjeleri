namespace MiniRandevu.Api.Alan;

/// <summary>
/// L2 cezalı lojistik regresyon; Newton–Raphson (IRLS) ile eğitilir. Harici ML kütüphanesi yok:
/// ~20 özellik için Hessian 21×21, birkaç iterasyonda yakınsar ve sonuç belirlenimci (aynı veri → aynı model).
/// Özellikler eğitim ortalaması/sapmasıyla standartlaştırılır; böylece katsayılar karşılaştırılabilir
/// ve "katkı" = ağırlık × standart sapma cinsinden uzaklık, ortalama hastaya göre logit farkıdır.
/// </summary>
public sealed class LojistikModel
{
    public required string[] Ozellikler { get; init; }
    public required double[] Ortalama { get; init; }
    public required double[] Sapma { get; init; }
    public required double[] Agirlik { get; init; }
    public required double Kesisim { get; init; }
    public double Lambda { get; init; }
    public int Iterasyon { get; init; }

    public static double Sigmoid(double z) => z >= 0 ? 1 / (1 + Math.Exp(-z)) : Math.Exp(z) / (1 + Math.Exp(z));

    private double[] Standart(double[] x)
    {
        var z = new double[x.Length];
        for (var j = 0; j < x.Length; j++) z[j] = (x[j] - Ortalama[j]) / Sapma[j];
        return z;
    }

    public double Logit(double[] x)
    {
        if (x.Length != Agirlik.Length) throw new ArgumentException($"Özellik sayısı {x.Length}, model {Agirlik.Length} bekliyor.");
        var z = Standart(x);
        var s = Kesisim;
        for (var j = 0; j < z.Length; j++) s += Agirlik[j] * z[j];
        return s;
    }

    public double Olasilik(double[] x) => Sigmoid(Logit(x));

    /// <summary>Her özelliğin logit'e katkısı (ortalama hastaya göre). Toplamı + kesişim = logit.</summary>
    public double[] Katkilar(double[] x)
    {
        var z = Standart(x);
        return z.Select((v, j) => Agirlik[j] * v).ToArray();
    }

    /// <summary>Standartlaştırılmamış ölçekte olasılık oranı: özellik 1 birim artınca gelmeme odds'u kaç katına çıkar.</summary>
    public double OlasilikOrani(int j) => Math.Exp(Agirlik[j] / Sapma[j]);

    public static LojistikModel Egit(string[] ozellikler, IReadOnlyList<double[]> X, IReadOnlyList<int> y,
        double lambda = 1.0, int enFazlaIterasyon = 50, double tolerans = 1e-8)
    {
        var n = X.Count;
        if (n == 0 || n != y.Count) throw new ArgumentException("Eğitim verisi boş veya boyutlar uyuşmuyor.");
        var d = ozellikler.Length;
        if (X.Any(r => r.Length != d)) throw new ArgumentException("Satırların özellik sayısı tutarsız.");

        var ort = new double[d];
        var sap = new double[d];
        for (var j = 0; j < d; j++)
        {
            double t = 0;
            for (var i = 0; i < n; i++) t += X[i][j];
            ort[j] = t / n;
            double v = 0;
            for (var i = 0; i < n; i++) v += (X[i][j] - ort[j]) * (X[i][j] - ort[j]);
            var s = Math.Sqrt(v / n);
            sap[j] = s < 1e-9 ? 1 : s; // sabit sütun: bölme hatası yerine etkisiz bırak
        }

        // Z: [1, standart özellikler]
        var Z = new double[n][];
        for (var i = 0; i < n; i++)
        {
            var r = new double[d + 1];
            r[0] = 1;
            for (var j = 0; j < d; j++) r[j + 1] = (X[i][j] - ort[j]) / sap[j];
            Z[i] = r;
        }

        var p = d + 1;
        var w = new double[p];
        var oran = y.Average();
        w[0] = Math.Log(Math.Clamp(oran, 1e-6, 1 - 1e-6) / (1 - Math.Clamp(oran, 1e-6, 1 - 1e-6)));

        var it = 0;
        for (; it < enFazlaIterasyon; it++)
        {
            var g = new double[p];
            var H = new double[p, p];
            for (var i = 0; i < n; i++)
            {
                var zi = Z[i];
                double s = 0;
                for (var k = 0; k < p; k++) s += w[k] * zi[k];
                var mu = Sigmoid(s);
                var hata = mu - y[i];
                var agr = Math.Max(mu * (1 - mu), 1e-10);
                for (var a = 0; a < p; a++)
                {
                    g[a] += hata * zi[a];
                    var za = agr * zi[a];
                    for (var b = a; b < p; b++) H[a, b] += za * zi[b];
                }
            }
            for (var a = 0; a < p; a++) for (var b = 0; b < a; b++) H[a, b] = H[b, a];
            // L2 cezası (kesişim hariç): amaç = -logL + λ/2·||w||²
            for (var a = 1; a < p; a++) { g[a] += lambda * w[a]; H[a, a] += lambda; }

            var adim = Coz(H, g);
            double buyukluk = 0;
            for (var a = 0; a < p; a++) { w[a] -= adim[a]; buyukluk = Math.Max(buyukluk, Math.Abs(adim[a])); }
            if (buyukluk < tolerans) { it++; break; }
        }

        return new LojistikModel
        {
            Ozellikler = ozellikler, Ortalama = ort, Sapma = sap, Agirlik = w[1..], Kesisim = w[0], Lambda = lambda, Iterasyon = it,
        };
    }

    /// <summary>Simetrik pozitif tanımlı sistem: Cholesky ile H·x = g.</summary>
    internal static double[] Coz(double[,] H, double[] g)
    {
        var n = g.Length;
        var L = new double[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j <= i; j++)
            {
                var s = H[i, j];
                for (var k = 0; k < j; k++) s -= L[i, k] * L[j, k];
                if (i == j)
                {
                    if (s <= 0) throw new InvalidOperationException("Hessian pozitif tanımlı değil (lambda artırılmalı).");
                    L[i, i] = Math.Sqrt(s);
                }
                else L[i, j] = s / L[j, j];
            }
        }
        var y = new double[n];
        for (var i = 0; i < n; i++)
        {
            var s = g[i];
            for (var k = 0; k < i; k++) s -= L[i, k] * y[k];
            y[i] = s / L[i, i];
        }
        var x = new double[n];
        for (var i = n - 1; i >= 0; i--)
        {
            var s = y[i];
            for (var k = i + 1; k < n; k++) s -= L[k, i] * x[k];
            x[i] = s / L[i, i];
        }
        return x;
    }
}
