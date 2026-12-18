namespace DozKalkan.Api.Alan;

/// <summary>Başucu ilaç uygulamasındaki beş doğru: hasta, ilaç, doz, yol, zaman.</summary>
public enum Adim { Hasta, Ilac, Doz, Yol, Zaman }

public enum KontrolDurumu { Gecti, Uyari, Engel }

/// <summary>Bir adımın sonucu. <see cref="Kod"/> makine okunur nedendir (YANLIS_HASTA, ALERJI, SKT_GECTI…).</summary>
public sealed record Kontrol(Adim Adim, KontrolDurumu Durum, string Kod, string Mesaj);

public sealed record HastaBilgi(int Id, string ProtokolNo, string AdSoyad, IReadOnlyCollection<string> Alerjiler);

public sealed record IlacBilgi(int Id, string Gtin, string Ad, string EtkenMadde, string Form, decimal Kuvvet, string KuvvetBirim,
    IReadOnlyCollection<string> UygunYollar, bool YuksekRiskli);

public sealed record OrderBilgi(int Id, int HastaId, int Surum, decimal Doz, string DozBirim, string Yol, bool Iptal);

public sealed record DenetimGirdisi(
    HastaBilgi BileklikHastasi,
    HastaBilgi OrderHastasi,
    OrderBilgi Order,
    IlacBilgi OrderIlaci,
    Karekod Karekod,
    DateTimeOffset Planlanan,
    DateTimeOffset Simdi,
    bool GeriCagrili,
    bool DozZatenUygulandi);

public sealed record DenetimSonucu(IReadOnlyList<Kontrol> Kontroller, bool CiftOnayGerekli, bool GerekceGerekli, decimal? Adet)
{
    public bool Engelli => Kontroller.Any(k => k.Durum == KontrolDurumu.Engel);

    /// <summary>Ekranda tek kelimeyle gösterilecek ilk engel (adım sırasına göre).</summary>
    public Kontrol? IlkEngel => Kontroller.FirstOrDefault(k => k.Durum == KontrolDurumu.Engel);
}

/// <summary>
/// Beş doğru denetçisi. Saf fonksiyon: veritabanı ve saat okumaz, her şeyi girdiden alır. Aynı kurallar mobil
/// uygulamada çevrimdışı çalışır (mobile/src/alan/besDogru.ts); sunucu senkronda bu sürümle yeniden denetler ve
/// son sözü o söyler.
/// </summary>
public static class BesDogruDenetcisi
{
    /// <summary>Planlanan saatin bu kadar öncesi/sonrası "zamanında" sayılır.</summary>
    public static readonly TimeSpan Pencere = TimeSpan.FromMinutes(30);
    /// <summary>Bundan daha erken uygulama engellenir.</summary>
    public static readonly TimeSpan EnErken = TimeSpan.FromMinutes(60);
    /// <summary>Bundan daha geç uygulama "kaçırılmış doz" olarak işaretlenir (yine gerekçeyle uygulanabilir).</summary>
    public static readonly TimeSpan Kacirildi = TimeSpan.FromMinutes(120);
    /// <summary>Türkiye saati (UTC+3, yaz saati uygulanmıyor).</summary>
    public static readonly TimeSpan Turkiye = TimeSpan.FromHours(3);

    public static DenetimSonucu Denetle(DenetimGirdisi g)
    {
        var kontroller = new List<Kontrol> { HastaAdimi(g), IlacAdimi(g) };
        var (doz, adet) = DozAdimi(g);
        kontroller.Add(doz);
        kontroller.Add(YolAdimi(g));
        kontroller.Add(ZamanAdimi(g));
        var gerekce = kontroller.Any(k => k.Durum == KontrolDurumu.Uyari && k.Adim == Adim.Zaman);
        return new DenetimSonucu(kontroller, g.OrderIlaci.YuksekRiskli, gerekce, adet);
    }

    private static Kontrol HastaAdimi(DenetimGirdisi g)
    {
        if (g.BileklikHastasi.Id != g.OrderHastasi.Id)
            return new(Adim.Hasta, KontrolDurumu.Engel, "YANLIS_HASTA",
                $"Bileklik {g.BileklikHastasi.AdSoyad} ({g.BileklikHastasi.ProtokolNo}); order {g.OrderHastasi.AdSoyad} için.");
        var alerji = g.OrderHastasi.Alerjiler.FirstOrDefault(a => Esit(a, g.OrderIlaci.EtkenMadde));
        if (alerji is not null)
            return new(Adim.Hasta, KontrolDurumu.Engel, "ALERJI", $"Hastanın kayıtlı {alerji} alerjisi var.");
        return new(Adim.Hasta, KontrolDurumu.Gecti, "DOGRU_HASTA", $"{g.OrderHastasi.AdSoyad} · {g.OrderHastasi.ProtokolNo}");
    }

    private static Kontrol IlacAdimi(DenetimGirdisi g)
    {
        if (g.Order.Iptal)
            return new(Adim.Ilac, KontrolDurumu.Engel, "ORDER_IPTAL", "Hekim bu order'ı iptal etti.");
        if (g.Karekod.Gtin != g.OrderIlaci.Gtin)
            return new(Adim.Ilac, KontrolDurumu.Engel, "YANLIS_ILAC", $"Okutulan GTIN {g.Karekod.Gtin}; order {g.OrderIlaci.Ad} ({g.OrderIlaci.Gtin}).");
        if (g.GeriCagrili)
            return new(Adim.Ilac, KontrolDurumu.Engel, "GERI_CAGRILI", $"Parti {g.Karekod.LotNo} geri çağrıldı.");
        var bugun = DateOnly.FromDateTime(g.Simdi.ToOffset(Turkiye).DateTime);
        if (g.Karekod.Skt is not { } skt)
            return new(Adim.Ilac, KontrolDurumu.Uyari, "SKT_YOK", "Karekodda son kullanma tarihi yok; kutuyu elle kontrol edin.");
        if (skt < bugun)
            return new(Adim.Ilac, KontrolDurumu.Engel, "SKT_GECTI", $"Son kullanma tarihi {skt:dd.MM.yyyy} geçmiş.");
        return new(Adim.Ilac, KontrolDurumu.Gecti, "DOGRU_ILAC", $"{g.OrderIlaci.Ad} · SKT {skt:dd.MM.yyyy}");
    }

    private static (Kontrol, decimal?) DozAdimi(DenetimGirdisi g)
    {
        var i = g.OrderIlaci;
        var dozMetni = $"{g.Order.Doz:0.##} {g.Order.DozBirim}";
        if (!Esit(g.Order.DozBirim, i.KuvvetBirim) || i.Kuvvet <= 0)
            return (new(Adim.Doz, KontrolDurumu.Uyari, "BIRIM_UYUSMAZ", $"Order {dozMetni}, ilaç {i.Kuvvet:0.##} {i.KuvvetBirim}: birimleri elle doğrulayın."), null);
        var adet = Math.Round(g.Order.Doz / i.Kuvvet, 3);
        // Kalem/flakon gibi çok dozluk formlarda kesirli miktar olağandır; tablet ve ampulde bölme uyarı gerektirir.
        var tekDozluk = i.Form is "Tablet" or "Kapsul" or "Ampul" or "Enjektor";
        if (tekDozluk && adet != Math.Floor(adet))
            return (new(Adim.Doz, KontrolDurumu.Uyari, "BOLUNMUS_DOZ", $"{dozMetni} = {adet:0.###} {FormAdi(i.Form)}: bölünmüş doz."), adet);
        if (i.YuksekRiskli)
            return (new(Adim.Doz, KontrolDurumu.Uyari, "YUKSEK_RISK", $"{dozMetni} · yüksek riskli ilaç, ikinci hemşire onayı gerekli."), adet);
        var miktar = tekDozluk ? $" = {adet:0.###} {FormAdi(i.Form)}" : "";
        return (new(Adim.Doz, KontrolDurumu.Gecti, "DOGRU_DOZ", dozMetni + miktar), adet);
    }

    private static Kontrol YolAdimi(DenetimGirdisi g) =>
        g.OrderIlaci.UygunYollar.Any(y => Esit(y, g.Order.Yol))
            ? new(Adim.Yol, KontrolDurumu.Gecti, "DOGRU_YOL", YolAdi(g.Order.Yol))
            : new(Adim.Yol, KontrolDurumu.Engel, "YANLIS_YOL", $"{g.OrderIlaci.Ad} {YolAdi(g.Order.Yol)} uygulanamaz.");

    private static Kontrol ZamanAdimi(DenetimGirdisi g)
    {
        if (g.DozZatenUygulandi)
            return new(Adim.Zaman, KontrolDurumu.Engel, "ZATEN_UYGULANDI", "Bu doz daha önce uygulandı olarak kayıtlı.");
        var fark = g.Simdi - g.Planlanan;
        var dk = (int)Math.Round(Math.Abs(fark.TotalMinutes));
        var saat = g.Planlanan.ToOffset(Turkiye).ToString("HH:mm");
        if (fark.Duration() <= Pencere)
            return new(Adim.Zaman, KontrolDurumu.Gecti, "ZAMANINDA", $"Planlanan {saat} · pencere ±{Pencere.TotalMinutes:0} dk");
        if (fark < TimeSpan.Zero)
            return fark < -EnErken
                ? new(Adim.Zaman, KontrolDurumu.Engel, "COK_ERKEN", $"Planlanan {saat}; {dk} dk erken. En fazla {EnErken.TotalMinutes:0} dk önce uygulanabilir.")
                : new(Adim.Zaman, KontrolDurumu.Uyari, "ERKEN", $"Planlanan {saat}; {dk} dk erken. Gerekçe gerekli.");
        return fark > Kacirildi
            ? new(Adim.Zaman, KontrolDurumu.Uyari, "KACIRILDI", $"Planlanan {saat}; {dk} dk geçti. Kaçırılmış doz, gerekçe gerekli.")
            : new(Adim.Zaman, KontrolDurumu.Uyari, "GEC", $"Planlanan {saat}; {dk} dk geç. Gerekçe gerekli.");
    }

    private static bool Esit(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    public static string FormAdi(string form) => form switch
    {
        "Tablet" => "tablet", "Kapsul" => "kapsül", "Ampul" => "ampul", "Flakon" => "flakon", "Kalem" => "kalem", "Enjektor" => "enjektör", "Serum" => "serum", _ => form,
    };

    public static string YolAdi(string yol) => yol.ToUpperInvariant() switch
    {
        "PO" => "Ağızdan (PO)", "IV" => "Damar içi (IV)", "IM" => "Kas içi (IM)", "SC" => "Deri altı (SC)", _ => yol,
    };
}
