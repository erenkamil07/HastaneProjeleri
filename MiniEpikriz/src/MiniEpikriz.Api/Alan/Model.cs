using System.Globalization;
using System.Text.RegularExpressions;
using MiniEpikriz.Api.Veri;

namespace MiniEpikriz.Api.Alan;

public sealed class IslemHatasi(int durum, string mesaj, string? kod = null, object? ek = null) : Exception(mesaj)
{
    public int Durum => durum;
    public string? Kod => kod;
    public object? Ek => ek;
}

/// <summary>Epikrizdeki bir cümle. Kaynaklar olgu anahtarlarıdır ("lab:12", "order:4" ...).</summary>
public sealed record Cumle(string Metin, List<string> Kaynaklar, Uretici Yazan = Uretici.Kural);

public sealed record Bolum(string Kod, string Baslik, List<Cumle> Cumleler);

public sealed record EpikrizIcerik(List<Bolum> Bolumler)
{
    public IEnumerable<Cumle> TumCumleler => Bolumler.SelectMany(b => b.Cumleler);
    public Bolum? this[string kod] => Bolumler.FirstOrDefault(b => b.Kod == kod);
}

public static class Bolumler
{
    public static readonly (string Kod, string Baslik, bool Zorunlu)[] Liste =
    [
        ("YATIS", "Yatış nedeni", true),
        ("OYKU", "Öykü ve başvuru bulguları", true),
        ("TANI", "Tanılar", true),
        ("LAB", "Laboratuvar", false),
        ("SEYIR", "Klinik seyir ve tedavi", true),
        ("ILAC", "Taburcu ilaçları", true),
        ("ONERI", "Öneriler ve kontrol", true),
    ];

    public static string Baslik(string kod) => Liste.FirstOrDefault(x => x.Kod == kod).Baslik ?? kod;

    /// <summary>İstemciden gelen bölümleri sabit sıraya ve başlıklara oturtur; bilinmeyen bölüm kabul edilmez.</summary>
    public static EpikrizIcerik Normallestir(IEnumerable<Bolum> gelen)
    {
        var sozluk = gelen.GroupBy(b => b.Kod).ToDictionary(g => g.Key, g => g.SelectMany(b => b.Cumleler).ToList());
        var bilinmeyen = sozluk.Keys.Except(Liste.Select(x => x.Kod)).ToList();
        if (bilinmeyen.Count > 0) throw new IslemHatasi(400, $"Bilinmeyen bölüm: {string.Join(", ", bilinmeyen)}", "BILINMEYEN_BOLUM");
        return new(Liste.Select(x => new Bolum(x.Kod, x.Baslik,
            (sozluk.GetValueOrDefault(x.Kod) ?? []).Where(c => !string.IsNullOrWhiteSpace(c.Metin))
                .Select(c => c with { Metin = c.Metin.Trim(), Kaynaklar = c.Kaynaklar.Distinct().ToList() }).ToList())).ToList());
    }
}

/// <summary>Dosyadaki tek bir yapılandırılmış kayıt: cümlelerin dayanabileceği kanıt.</summary>
public sealed record Olgu(string Anahtar, string Tur, DateTime Zaman, string Etiket, HashSet<decimal> Sayilar);

public static partial class Metin
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string Sayi(decimal d) => d.ToString("0.##", Tr);
    public static string Olcum(decimal d, string birim) => string.IsNullOrEmpty(birim) ? Sayi(d) : $"{Sayi(d)} {birim}";
    public static string Gun(DateTime t) => t.ToString("dd.MM", Tr);
    public static string Tarih(DateTime t) => t.ToString("dd.MM.yyyy", Tr);
    public static string Kucuk(string s) => s.ToLower(Tr);

    [GeneratedRegex(@"\b\d{1,2}\.\d{2}(\.\d{4})?\b|\b\d{1,2}:\d{2}\b")]
    private static partial Regex TarihSaat();

    [GeneratedRegex(@"(?<![\p{L}\d.,])\d+(?:[.,]\d+)?")]
    private static partial Regex SayiDeseni();

    /// <summary>Metindeki sayısal değerler (tarih ve saatler hariç). "38,6" ve "38.6" aynı sayıdır.</summary>
    public static HashSet<decimal> Sayilar(string metin)
    {
        var temiz = TarihSaat().Replace(metin, " ");
        var set = new HashSet<decimal>();
        foreach (Match m in SayiDeseni().Matches(temiz))
            if (decimal.TryParse(m.Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) set.Add(d);
        return set;
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex CumleSonu();

    public static List<string> Cumleler(string metin) =>
        CumleSonu().Split(metin.Trim()).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

    /// <summary>"Öneri:" ile başlayan kısmı ayırır (not şablonu).</summary>
    public static (string Govde, string? Oneri) OneriAyir(string metin)
    {
        var i = metin.IndexOf("Öneri:", StringComparison.OrdinalIgnoreCase);
        return i < 0 ? (metin.Trim(), null) : (metin[..i].Trim(), metin[(i + 6)..].Trim());
    }
}

public static class OlguKatalogu
{
    public static int Yas(Hasta h, DateTime an) =>
        an.Year - h.DogumTarihi.Year - (DateOnly.FromDateTime(an) < h.DogumTarihi.AddYears(an.Year - h.DogumTarihi.Year) ? 1 : 0);

    public static int YatisGunu(Yatis y, DateTime t) => (t.Date - y.YatisZamani.Date).Days + 1;

    public static int YatisSuresi(Yatis y) => ((y.TaburcuZamani ?? y.YatisZamani).Date - y.YatisZamani.Date).Days;

    public static string Kisa(string tur, int id) => $"{tur}:{id}";

    public static string LabYon(LabSonuc l) =>
        l.Test.RefUst is { } u && l.Deger > u ? "yüksek" : l.Test.RefAlt is { } a && l.Deger < a ? "düşük" : "normal";

    public static bool Anormal(LabSonuc l) => LabYon(l) != "normal";

    public static string VitalMetni(Vital v) =>
        $"ateş {Metin.Sayi(v.Ates)} °C, nabız {v.Nabiz}/dk, TA {v.Sistolik}/{v.Diastolik} mmHg, SpO2 %{v.SpO2}";

    public static string OrderMetni(Order o) => $"{o.Ilac} {o.Doz} {o.Yol} {o.Siklik}";

    /// <summary>Yatış dosyasındaki tüm kayıtları anahtarlı olgulara çevirir. Hasta adı ve protokol numarası dahil edilmez.</summary>
    public static Dictionary<string, Olgu> Kur(Yatis y)
    {
        var d = new Dictionary<string, Olgu>();
        void Ekle(string tur, int id, DateTime z, string etiket, IEnumerable<decimal> sayilar) =>
            d[Kisa(tur, id)] = new Olgu(Kisa(tur, id), tur, z, etiket, sayilar.ToHashSet());

        var yas = Yas(y.Hasta, y.YatisZamani);
        var sure = YatisSuresi(y);
        Ekle("yatis", y.Id, y.YatisZamani,
            $"{Metin.Tarih(y.YatisZamani)} yatış, {y.Servis.Ad}, {yas} yaş {(y.Hasta.Cinsiyet == Cinsiyet.Kadin ? "kadın" : "erkek")}, şikayet: {y.Sikayet}"
            + (y.TaburcuZamani is { } tb ? $", taburcu {Metin.Tarih(tb)} ({sure} gün)" : ", halen yatıyor"),
            [yas, sure, .. Metin.Sayilar(y.Sikayet)]);

        foreach (var t in y.Tanilar)
            Ekle("tani", t.Id, t.Zaman, $"{t.IcdKod} {t.Icd.Ad} ({t.Tur})", Metin.Sayilar(t.Icd.Ad));
        foreach (var v in y.Vitaller)
            Ekle("vital", v.Id, v.Zaman, $"{Metin.Gun(v.Zaman)} {v.Zaman:HH:mm} (yatışın {YatisGunu(y, v.Zaman)}. günü): {VitalMetni(v)}",
                [v.Ates, v.Nabiz, v.Sistolik, v.Diastolik, v.SpO2, YatisGunu(y, v.Zaman)]);
        foreach (var l in y.Labler)
            Ekle("lab", l.Id, l.Zaman,
                $"{Metin.Gun(l.Zaman)} {l.Test.Ad} {Metin.Olcum(l.Deger, l.Test.Birim)} (ref {Ref(l.Test)}; {LabYon(l)})",
                [l.Deger, .. new[] { l.Test.RefAlt, l.Test.RefUst }.OfType<decimal>(), .. Metin.Sayilar($"{l.Test.Ad} {l.Test.Birim}")]);
        foreach (var o in y.Orderlar)
            Ekle("order", o.Id, o.Baslangic,
                $"{OrderMetni(o)}; {Metin.Gun(o.Baslangic)}–{(o.Bitis is { } b ? Metin.Gun(b) : "devam")}{(o.TaburcudaDevam ? "; taburcuda devam" : "")}",
                Metin.Sayilar(OrderMetni(o)));
        foreach (var n in y.Notlar)
            Ekle("not", n.Id, n.Zaman, $"{Metin.Gun(n.Zaman)} {n.Tur} — {n.Yazar}: {n.Metin}", Metin.Sayilar(n.Metin));
        foreach (var i in y.Islemler)
            Ekle("islem", i.Id, i.Zaman, $"{Metin.Gun(i.Zaman)} {i.Ad}: {i.Sonuc}", Metin.Sayilar(i.Sonuc));
        return d;
    }

    private static string Ref(LabTest t) => (t.RefAlt, t.RefUst) switch
    {
        ({ } a, { } u) => $"{Metin.Sayi(a)}–{Metin.Sayi(u)}",
        (null, { } u) => $"<{Metin.Sayi(u)}",
        ({ } a, null) => $">{Metin.Sayi(a)}",
        _ => "-",
    };
}
