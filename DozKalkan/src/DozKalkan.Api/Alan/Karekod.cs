using System.Globalization;
using System.Text;

namespace DozKalkan.Api.Alan;

/// <summary>İlaç kutusundaki GS1 DataMatrix karekodunun çözülmüş hali (İTS).</summary>
public sealed record Karekod(string Gtin, string? SeriNo, DateOnly? Skt, string? LotNo, DateOnly? UretimTarihi)
{
    /// <summary>İnsan okunur biçim: (01)…(21)…(17)…(10)…</summary>
    public string InsanOkunur()
    {
        var sb = new StringBuilder($"(01){Gtin}");
        if (SeriNo is not null) sb.Append($"(21){SeriNo}");
        if (Skt is { } s) sb.Append($"(17){s:yyMMdd}");
        if (UretimTarihi is { } u) sb.Append($"(11){u:yyMMdd}");
        if (LotNo is not null) sb.Append($"(10){LotNo}");
        return sb.ToString();
    }
}

public sealed class KarekodHatasi(string mesaj) : Exception(mesaj);

/// <summary>
/// GS1 Uygulama Tanımlayıcısı (AI) ayrıştırıcı. Desteklenen alanlar: 01 GTIN, 21 seri no, 17 son kullanma tarihi,
/// 11 üretim tarihi, 10 parti/lot. Sabit uzunluklu alanlardan (01, 11, 17) sonra ayırıcı gerekmez; değişken
/// uzunluklu alanlar (10, 21) GS (ASCII 29, FNC1) ile ya da metin sonuyla biter.
/// Okuyucunun eklediği sembol tanımlayıcısı (]d2) ve parantezli insan okunur biçim de kabul edilir.
/// </summary>
public static class KarekodCozucu
{
    public const char GS = '\u001d';
    private static readonly Dictionary<string, int> Sabit = new() { ["01"] = 14, ["11"] = 6, ["17"] = 6 };
    private static readonly Dictionary<string, int> Degisken = new() { ["10"] = 20, ["21"] = 20 };

    public static Karekod Coz(string? metin)
    {
        if (string.IsNullOrWhiteSpace(metin)) throw new KarekodHatasi("Karekod boş.");
        var m = metin.Trim().Replace("\r", "").Replace("\n", "");
        // Klavye öykünmeli okuyucular GS'yi göndermeyebilir; elle girişte <GS> veya {GS} yazılabilir.
        m = m.Replace("<GS>", GS.ToString()).Replace("{GS}", GS.ToString());
        if (m.StartsWith("]d2") || m.StartsWith("]C1") || m.StartsWith("]Q3")) m = m[3..];
        var alanlar = m.StartsWith('(') ? ParantezliOku(m) : HamOku(m);

        if (!alanlar.TryGetValue("01", out var gtin)) throw new KarekodHatasi("GTIN (01) alanı yok.");
        if (!GtinGecerliMi(gtin)) throw new KarekodHatasi($"GTIN kontrol basamağı hatalı: {gtin}");
        return new Karekod(gtin,
            alanlar.GetValueOrDefault("21"),
            alanlar.TryGetValue("17", out var skt) ? Tarih(skt, "17") : null,
            alanlar.GetValueOrDefault("10"),
            alanlar.TryGetValue("11", out var ur) ? Tarih(ur, "11") : null);
    }

    private static Dictionary<string, string> HamOku(string m)
    {
        var sonuc = new Dictionary<string, string>();
        var i = 0;
        while (i < m.Length)
        {
            if (m[i] == GS) { i++; continue; }
            if (i + 2 > m.Length) throw new KarekodHatasi($"Konum {i}: eksik uygulama tanımlayıcısı.");
            var ai = m.Substring(i, 2);
            i += 2;
            string deger;
            if (Sabit.TryGetValue(ai, out var n))
            {
                if (i + n > m.Length) throw new KarekodHatasi($"({ai}) alanı {n} karakter olmalı.");
                deger = m.Substring(i, n);
                i += n;
            }
            else if (Degisken.TryGetValue(ai, out var enCok))
            {
                var son = m.IndexOf(GS, i);
                if (son < 0) son = m.Length;
                deger = m[i..son];
                if (deger.Length == 0 || deger.Length > enCok) throw new KarekodHatasi($"({ai}) alanı 1–{enCok} karakter olmalı.");
                i = son;
            }
            else throw new KarekodHatasi($"Desteklenmeyen uygulama tanımlayıcısı: ({ai}).");
            if (!sonuc.TryAdd(ai, deger)) throw new KarekodHatasi($"({ai}) alanı iki kez geçiyor.");
        }
        return sonuc;
    }

    private static Dictionary<string, string> ParantezliOku(string m)
    {
        var sonuc = new Dictionary<string, string>();
        var i = 0;
        while (i < m.Length)
        {
            if (m[i] != '(') throw new KarekodHatasi($"Konum {i}: '(' bekleniyordu.");
            var kapa = m.IndexOf(')', i);
            if (kapa < 0) throw new KarekodHatasi("Kapanmayan parantez.");
            var ai = m[(i + 1)..kapa];
            var sonraki = m.IndexOf('(', kapa);
            var deger = m[(kapa + 1)..(sonraki < 0 ? m.Length : sonraki)];
            if (Sabit.TryGetValue(ai, out var n) && deger.Length != n) throw new KarekodHatasi($"({ai}) alanı {n} karakter olmalı.");
            if (Degisken.TryGetValue(ai, out var enCok) && (deger.Length == 0 || deger.Length > enCok)) throw new KarekodHatasi($"({ai}) alanı 1–{enCok} karakter olmalı.");
            if (!Sabit.ContainsKey(ai) && !Degisken.ContainsKey(ai)) throw new KarekodHatasi($"Desteklenmeyen uygulama tanımlayıcısı: ({ai}).");
            if (!sonuc.TryAdd(ai, deger)) throw new KarekodHatasi($"({ai}) alanı iki kez geçiyor.");
            i = sonraki < 0 ? m.Length : sonraki;
        }
        return sonuc;
    }

    /// <summary>GS1 tarihi YYMMDD. Gün "00" ise ayın son günü kastedilir.</summary>
    public static DateOnly Tarih(string yymmdd, string ai)
    {
        if (yymmdd.Length != 6 || !yymmdd.All(char.IsAsciiDigit)) throw new KarekodHatasi($"({ai}) tarihi YYMMDD olmalı: {yymmdd}");
        int yil = 2000 + int.Parse(yymmdd[..2]), ay = int.Parse(yymmdd[2..4]), gun = int.Parse(yymmdd[4..]);
        if (ay is < 1 or > 12) throw new KarekodHatasi($"({ai}) tarihinde ay geçersiz: {yymmdd}");
        var ayinSonGunu = DateTime.DaysInMonth(yil, ay);
        if (gun == 0) gun = ayinSonGunu;
        if (gun > ayinSonGunu) throw new KarekodHatasi($"({ai}) tarihinde gün geçersiz: {yymmdd}");
        return new DateOnly(yil, ay, gun);
    }

    /// <summary>GS1 mod-10 kontrol basamağı: sağdan başlayarak 3,1,3,1… ağırlıklar.</summary>
    public static int KontrolBasamagi(string ilk13)
    {
        var toplam = 0;
        for (var i = 0; i < ilk13.Length; i++)
            toplam += (ilk13[ilk13.Length - 1 - i] - '0') * (i % 2 == 0 ? 3 : 1);
        return (10 - toplam % 10) % 10;
    }

    public static bool GtinGecerliMi(string gtin) =>
        gtin.Length == 14 && gtin.All(char.IsAsciiDigit) && KontrolBasamagi(gtin[..13]) == gtin[13] - '0';

    /// <summary>13 haneye kontrol basamağı ekleyerek GTIN-14 üretir (örnek veri için).</summary>
    public static string GtinTamamla(string ilk13) => ilk13 + KontrolBasamagi(ilk13).ToString(CultureInfo.InvariantCulture);

    /// <summary>Okuyucunun göndereceği ham metni üretir (simülasyon ve testler için). İTS sırası: 01, 21, 17, 10.</summary>
    public static string Olustur(string gtin, string seriNo, DateOnly skt, string lotNo) =>
        $"01{gtin}21{seriNo}{GS}17{skt:yyMMdd}10{lotNo}";
}
