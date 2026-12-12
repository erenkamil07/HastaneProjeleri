using System.Globalization;
using System.Text;

namespace MiniLBYS.Protokol.Astm;

/// <summary>
/// ASTM E1394 / CLSI LIS2-A2 kaydı. Ayraçlar: alan |, tekrar \, bileşen ^, kaçış &amp;.
/// Alan numaraları standarttaki gibi 1'den başlar; 1. alan kayıt tipidir (H, P, O, R, C, Q, L).
/// </summary>
public sealed class AstmKayit
{
    private readonly string[] _alanlar;
    private AstmKayit(string[] alanlar) => _alanlar = alanlar;

    public char Tip => _alanlar[0].Length > 0 ? char.ToUpperInvariant(_alanlar[0][^1]) : '?';

    /// <summary>1 tabanlı alan; yoksa boş metin.</summary>
    public string this[int alan] => alan >= 1 && alan <= _alanlar.Length ? _alanlar[alan - 1] : "";

    public string Bilesen(int alan, int bilesen)
    {
        var p = this[alan].Split('^');
        return bilesen >= 1 && bilesen <= p.Length ? AstmKacis.Coz(p[bilesen - 1]) : "";
    }

    public IReadOnlyList<string> Tekrarlar(int alan) => this[alan].Split('\\', StringSplitOptions.RemoveEmptyEntries);

    public static AstmKayit Coz(string satir) => new(satir.TrimEnd('\r', '\n').Split('|'));

    public override string ToString() => string.Join('|', _alanlar);
}

public static class AstmKacis
{
    // E1394: &F& alan, &S& bileşen, &R& tekrar, &E& kaçış
    public static string Kacir(string? s) => string.IsNullOrEmpty(s) ? "" :
        s.Replace("&", "&E&").Replace("|", "&F&").Replace("^", "&S&").Replace("\\", "&R&");

    public static string Coz(string s) =>
        s.Replace("&F&", "|").Replace("&S&", "^").Replace("&R&", "\\").Replace("&E&", "&");

    /// <summary>Cihazlar 8 bit ASCII bekler: "Şükrü IŞIK" → "Sukru ISIK".</summary>
    public static string Ascii(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
            sb.Append(c switch
            {
                'ç' => 'c', 'Ç' => 'C', 'ğ' => 'g', 'Ğ' => 'G', 'ı' => 'i', 'İ' => 'I',
                'ö' => 'o', 'Ö' => 'O', 'ş' => 's', 'Ş' => 'S', 'ü' => 'u', 'Ü' => 'U',
                _ when c < 128 => c,
                _ => '?',
            });
        return sb.ToString();
    }
}

// ---------------- Yüksek düzey mesaj modelleri ----------------

public sealed record AstmHasta(string HastaNo, string Soyad, string Ad, DateOnly? DogumTarihi, char Cinsiyet);

public sealed record AstmSiparis(string Barkod, IReadOnlyList<string> TestKodlari, string NumuneTipi, AstmHasta? Hasta);

/// <summary>Cihazdan gelen tek sonuç. Bayrak: N normal, H yüksek, L düşük, HH/LL kritik, A anormal (E1394 R-7).</summary>
public sealed record AstmSonuc(string Barkod, string TestKodu, string HamDeger, decimal? Deger, string Birim,
    string ReferansAraligi, string Bayrak, char SonucDurumu, DateTime? Zaman, string? CihazNotu);

/// <summary>Bir ASTM mesajının yorumlanmış hali.</summary>
public sealed record AstmMesaj(string Gonderen, IReadOnlyList<string> SorguBarkodlari,
    IReadOnlyList<AstmSiparis> Siparisler, IReadOnlyList<AstmSonuc> Sonuclar);

public static class AstmMesajlari
{
    private const string Ayraclar = @"\^&";
    public const string ZamanBicimi = "yyyyMMddHHmmss";

    private static string Zaman(DateTime t) => t.ToString(ZamanBicimi, CultureInfo.InvariantCulture);
    private static string H(string gonderen, DateTime zaman) => $"H|{Ayraclar}|||{gonderen}|||||||P|1394-97|{Zaman(zaman)}";

    /// <summary>Cihaz → LBYS: "bu barkodun istemleri ne?" (host query, Q kaydı).</summary>
    public static List<string> Sorgu(string cihaz, string barkod, DateTime zaman) =>
    [
        H(cihaz, zaman),
        $"Q|1|^{AstmKacis.Kacir(barkod)}||ALL||||||||O",
        "L|1|N",
    ];

    /// <summary>LBYS → cihaz: sorguya cevap (iş listesi). Test yoksa O kaydında istem boş gider, cihaz numuneyi atlar.</summary>
    public static List<string> SiparisCevabi(string lbys, AstmSiparis s, DateTime zaman)
    {
        var testler = string.Join('\\', s.TestKodlari.Select(k => $"^^^{AstmKacis.Kacir(k)}"));
        var liste = new List<string> { H(lbys, zaman) };
        var h = s.Hasta;
        liste.Add(h is null
            ? "P|1"
            : $"P|1||{AstmKacis.Kacir(h.HastaNo)}||{AstmKacis.Kacir(AstmKacis.Ascii(h.Soyad))}^{AstmKacis.Kacir(AstmKacis.Ascii(h.Ad))}||" +
              $"{h.DogumTarihi?.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}|{h.Cinsiyet}");
        // O-12 (Action Code) "N": yeni istem. O-26 (Report Type) "O": sipariş.
        liste.Add($"O|1|{AstmKacis.Kacir(s.Barkod)}||{testler}|R||||||N||||{AstmKacis.Kacir(s.NumuneTipi)}||||||||||O");
        liste.Add("L|1|N");
        return liste;
    }

    /// <summary>Cihaz → LBYS: sonuç mesajı.</summary>
    public static List<string> SonucMesaji(string cihaz, string barkod, IEnumerable<AstmSonuc> sonuclar, DateTime zaman)
    {
        var liste = new List<string> { H(cihaz, zaman), "P|1", $"O|1|{AstmKacis.Kacir(barkod)}|||R{new string('|', 20)}F" };
        var i = 1;
        foreach (var s in sonuclar)
        {
            liste.Add($"R|{i++}|^^^{AstmKacis.Kacir(s.TestKodu)}|{AstmKacis.Kacir(s.HamDeger)}|{AstmKacis.Kacir(s.Birim)}|" +
                      $"{AstmKacis.Kacir(s.ReferansAraligi)}|{s.Bayrak}||{s.SonucDurumu}||||{(s.Zaman is { } z ? Zaman(z) : "")}");
            if (!string.IsNullOrEmpty(s.CihazNotu)) liste.Add($"C|1|I|{AstmKacis.Kacir(s.CihazNotu)}|G");
        }
        liste.Add("L|1|N");
        return liste;
    }

    /// <summary>
    /// Kayıt listesini yorumlar. Sonuçlar, kendilerinden önceki O kaydının barkoduna bağlanır;
    /// C (yorum) kaydı bir önceki sonuca eklenir.
    /// </summary>
    public static AstmMesaj Yorumla(IEnumerable<string> satirlar)
    {
        var gonderen = "";
        var sorgular = new List<string>();
        var siparisler = new List<AstmSiparis>();
        var sonuclar = new List<AstmSonuc>();
        AstmHasta? hasta = null;
        string? barkod = null;

        foreach (var satir in satirlar)
        {
            var k = AstmKayit.Coz(satir);
            switch (k.Tip)
            {
                case 'H':
                    gonderen = k.Bilesen(5, 1);
                    break;
                case 'P':
                    hasta = string.IsNullOrEmpty(k[4]) && string.IsNullOrEmpty(k[6]) ? null : new AstmHasta(
                        AstmKacis.Coz(k[4]), k.Bilesen(6, 1), k.Bilesen(6, 2),
                        DateOnly.TryParseExact(k[8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null,
                        k[9].Length > 0 ? k[9][0] : 'U');
                    break;
                case 'O':
                    barkod = AstmKacis.Coz(k[3]);
                    var testler = k.Tekrarlar(5).Select(t => AstmKacis.Coz(t.Split('^').ElementAtOrDefault(3) ?? "")).Where(t => t.Length > 0).ToList();
                    if (testler.Count > 0) siparisler.Add(new AstmSiparis(barkod, testler, AstmKacis.Coz(k[16]), hasta));
                    break;
                case 'R':
                    var ham = AstmKacis.Coz(k[4]);
                    sonuclar.Add(new AstmSonuc(
                        barkod ?? "", k.Bilesen(3, 4), ham,
                        decimal.TryParse(ham, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null,
                        AstmKacis.Coz(k[5]), AstmKacis.Coz(k[6]), k[7],
                        k[9].Length > 0 ? k[9][0] : 'F',
                        DateTime.TryParseExact(k[13], ZamanBicimi, CultureInfo.InvariantCulture, DateTimeStyles.None, out var z) ? z : null,
                        null));
                    break;
                case 'C' when sonuclar.Count > 0:
                    sonuclar[^1] = sonuclar[^1] with { CihazNotu = AstmKacis.Coz(k[4]) };
                    break;
                case 'Q':
                    // Q-3: başlangıç aralığı "^barkod" (bileşen 2), birden fazla barkod tekrar ayracıyla gelebilir.
                    sorgular.AddRange(k.Tekrarlar(3).Select(t => AstmKacis.Coz(t.Split('^').ElementAtOrDefault(1) ?? "")).Where(t => t.Length > 0));
                    break;
            }
        }
        return new AstmMesaj(gonderen, sorgular, siparisler, sonuclar);
    }
}
