using System.Globalization;

namespace MiniLBYS.Simulator;

/// <summary>Cihazın kendi test tanımı: cihaz kodu ve birimi LBYS'dekinden farklı olabilir (eşleştirme LBYS'nin işi).</summary>
public sealed record CihazTesti(string Kod, string Ad, string Birim, decimal RefAlt, decimal RefUst,
    decimal Ortalama, decimal Sapma, decimal PanikAlt, decimal PanikUst, int Ondalik);

/// <summary>Numuneye uygulanacak senaryo: sonuçların nasıl üretileceğini belirler.</summary>
public enum Senaryo { Rastgele, Normal, Panik, Hemoliz, Yetersiz }

public static class Katalog
{
    // Biyokimya analizörü (serum). Birimler Türkiye'deki laboratuvarlarda yaygın kullanılanlar.
    public static readonly CihazTesti[] Biyokimya =
    [
        new("GLU", "Glukoz", "mg/dL", 70, 100, 92, 12, 40, 450, 0),
        new("UREA", "Üre", "mg/dL", 17, 43, 30, 7, 5, 200, 0),
        new("CREA", "Kreatinin", "mg/dL", 0.6m, 1.2m, 0.9m, 0.15m, 0.2m, 7, 2),
        new("ALT", "ALT", "U/L", 0, 41, 24, 9, 0, 1000, 0),
        new("AST", "AST", "U/L", 0, 40, 25, 8, 0, 1000, 0),
        new("NA", "Sodyum", "mmol/L", 136, 145, 140, 2, 120, 160, 0),
        new("K", "Potasyum", "mmol/L", 3.5m, 5.1m, 4.3m, 0.35m, 2.8m, 6.2m, 1),
        new("CRP", "C-reaktif protein", "mg/L", 0, 5, 3, 2.5m, 0, 400, 1),
        new("CHOL", "Total kolesterol", "mg/dL", 0, 200, 185, 30, 0, 600, 0),
    ];

    // Hemogram analizörü (EDTA'lı kan). HGB bilerek g/L gönderilir; LBYS g/dL'ye çevirmek zorunda.
    public static readonly CihazTesti[] Hemogram =
    [
        new("WBC", "Lökosit", "10*3/uL", 4, 10, 7, 1.5m, 2, 30, 2),
        new("RBC", "Eritrosit", "10*6/uL", 4.2m, 5.4m, 4.8m, 0.3m, 2, 8, 2),
        new("HGB", "Hemoglobin", "g/L", 120, 160, 138, 10, 70, 200, 0),
        new("HCT", "Hematokrit", "%", 36, 48, 42, 3, 20, 60, 1),
        new("MCV", "Ortalama eritrosit hacmi", "fL", 80, 100, 89, 4, 50, 130, 1),
        new("PLT", "Trombosit", "10*3/uL", 150, 400, 260, 55, 50, 1000, 0),
    ];
}

/// <summary>Senaryoya göre sonuç değeri üretir; cihazın kendi bayrağını (N/L/H/LL/HH) da hesaplar.</summary>
public sealed class DegerUretici(Random r)
{
    public (string Ham, decimal? Deger, string Bayrak, string? Not) Uret(CihazTesti t, Senaryo s, bool panikTesti)
    {
        if (s == Senaryo.Yetersiz && panikTesti) return ("----", null, "A", "Numune hacmi yetersiz (short sample)");

        decimal v;
        if (s == Senaryo.Panik && panikTesti)
            v = r.Next(2) == 0 && t.PanikAlt > 0 ? t.PanikAlt * 0.85m : t.PanikUst * 1.1m;
        else if (s == Senaryo.Hemoliz && t.Kod == "K")
            v = t.RefUst + 0.8m + (decimal)r.NextDouble(); // hemoliz potasyumu yalancı yükseltir
        else
        {
            // Rastgele senaryoda %15 olasılıkla referans dışı, %3 olasılıkla panik değer.
            var z = Normal();
            if (s == Senaryo.Rastgele)
            {
                var p = r.NextDouble();
                if (p < 0.03) z = r.Next(2) == 0 ? -5 : 7;
                else if (p < 0.18) z = r.Next(2) == 0 ? -2.6 : 2.8;
            }
            v = t.Ortalama + (decimal)z * t.Sapma;
        }
        v = Math.Max(0, Math.Round(v, t.Ondalik));
        var bayrak = v <= t.PanikAlt && t.PanikAlt > 0 ? "LL" : v >= t.PanikUst ? "HH" : v < t.RefAlt ? "L" : v > t.RefUst ? "H" : "N";
        var not = s == Senaryo.Hemoliz && t.Kod == "K" ? "HEMOLIZ: H-indeksi yüksek" : null;
        return (v.ToString(CultureInfo.InvariantCulture), v, bayrak, not);
    }

    private double Normal()
    {
        var u1 = 1.0 - r.NextDouble();
        var u2 = r.NextDouble();
        return Math.Clamp(Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2), -2, 2);
    }
}
