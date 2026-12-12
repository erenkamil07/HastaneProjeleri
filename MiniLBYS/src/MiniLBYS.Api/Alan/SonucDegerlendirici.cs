using MiniLBYS.Api.Veri;

namespace MiniLBYS.Api.Alan;

/// <summary>Hastanın aynı testteki bir önceki ONAYLI sonucu (delta kontrolü için).</summary>
public sealed record OncekiSonuc(decimal Deger, DateTime Zaman);

public sealed record Degerlendirme(
    string Bayrak, bool Panik, decimal? OncekiDeger, decimal? DeltaYuzde, bool DeltaAsildi,
    bool OtomatikOnay, IReadOnlyList<string> Engeller);

/// <summary>
/// Cihazdan gelen sonucu laboratuvarın kendi kurallarıyla değerlendirir. Saf mantık: veritabanı, saat, ağ yok.
///
/// Bayrak: LBYS'nin referans/panik aralığına göre hesaplanır; cihazın gönderdiği bayrak bilgi amaçlıdır
/// (cihazın referans aralığı laboratuvarınkiyle aynı olmayabilir).
///
/// Otomatik onay (CLSI AUTO10 yaklaşımı): sonuç aşağıdaki kuralların HİÇBİRİNE takılmazsa teknisyen onayı beklemeden
/// teknik onaylı sayılır; uzman onayı yine gerekir. Takıldığı kurallar kodlarıyla kaydedilir.
/// </summary>
public static class SonucDegerlendirici
{
    /// <summary>Delta kontrolünde bu süreden eski önceki sonuç dikkate alınmaz.</summary>
    public static readonly TimeSpan DeltaPenceresi = TimeSpan.FromDays(30);

    public static class Kural
    {
        public const string SayisalDegil = "OO1 Sayısal sonuç yok";
        public const string PanikDeger = "OO2 Panik değer";
        public const string ReferansDisi = "OO3 Referans dışı";
        public const string Delta = "OO4 Delta kontrolü aşıldı";
        public const string CihazUyarisi = "OO5 Cihaz uyarısı";
        public const string TestKapali = "OO6 Test otomatik onaya kapalı";
    }

    public static Degerlendirme Degerlendir(Test t, decimal? deger, string cihazBayragi, string? cihazNotu,
        OncekiSonuc? onceki, DateTime olcumZamani)
    {
        var engeller = new List<string>();
        if (!t.OtomatikOnay) engeller.Add(Kural.TestKapali);

        if (deger is not { } v)
        {
            engeller.Add(Kural.SayisalDegil);
            if (!string.IsNullOrEmpty(cihazNotu)) engeller.Add(Kural.CihazUyarisi);
            return new Degerlendirme("A", false, onceki?.Deger, null, false, false, engeller);
        }

        var panik = (t.PanikAlt is { } pa && v <= pa) || (t.PanikUst is { } pu && v >= pu);
        var bayrak =
            t.PanikAlt is { } pa2 && v <= pa2 ? "LL" :
            t.PanikUst is { } pu2 && v >= pu2 ? "HH" :
            t.RefAlt is { } ra && v < ra ? "L" :
            t.RefUst is { } ru && v > ru ? "H" : "N";

        if (panik) engeller.Add(Kural.PanikDeger);
        else if (bayrak != "N") engeller.Add(Kural.ReferansDisi);

        decimal? deltaYuzde = null;
        var deltaAsildi = false;
        if (onceki is not null && olcumZamani - onceki.Zaman <= DeltaPenceresi && onceki.Deger != 0)
        {
            deltaYuzde = Math.Round((v - onceki.Deger) / Math.Abs(onceki.Deger) * 100, 1);
            // İki değer de referans aralığındaysa yüzde değişim klinik olarak anlamsızdır
            // (ALT 5 → 26 U/L "%420" görünür ama ikisi de normal). Bu durumda delta uyarısı verilmez.
            var ikisiNormal = ReferanstaMi(t, v) && ReferanstaMi(t, onceki.Deger);
            if (t.DeltaEsikYuzde is { } esik && Math.Abs(deltaYuzde.Value) > esik && !ikisiNormal)
            {
                deltaAsildi = true;
                engeller.Add(Kural.Delta);
            }
        }

        // Cihaz bir uyarı notu gönderdiyse (hemoliz, lipemi, yetersiz numune...) veya kendi bayrağı "A" (anormal/hata) ise.
        if (!string.IsNullOrEmpty(cihazNotu) || cihazBayragi == "A") engeller.Add(Kural.CihazUyarisi);

        return new Degerlendirme(bayrak, panik, onceki?.Deger, deltaYuzde, deltaAsildi, engeller.Count == 0, engeller);
    }

    private static bool ReferanstaMi(Test t, decimal v) => (t.RefAlt is not { } a || v >= a) && (t.RefUst is not { } u || v <= u);
}
