using System.Text;

namespace MiniLBYS.Protokol.Astm;

/// <summary>ASTM E1381 / CLSI LIS1-A kontrol karakterleri.</summary>
public static class Kontrol
{
    public const byte STX = 0x02, ETX = 0x03, EOT = 0x04, ENQ = 0x05, ACK = 0x06, NAK = 0x15, ETB = 0x17, CR = 0x0D, LF = 0x0A;

    private static readonly Dictionary<char, string> Adlar = new()
    {
        [(char)STX] = "<STX>", [(char)ETX] = "<ETX>", [(char)EOT] = "<EOT>", [(char)ENQ] = "<ENQ>",
        [(char)ACK] = "<ACK>", [(char)NAK] = "<NAK>", [(char)ETB] = "<ETB>", [(char)CR] = "<CR>", [(char)LF] = "<LF>",
        ['\x0B'] = "<VT>", ['\x1C'] = "<FS>",
    };

    /// <summary>Kontrol karakterlerini okunur hale getirir: "\x02" → "&lt;STX&gt;". İletişim logu ekranı için.</summary>
    public static string Gorunur(string s)
    {
        var sb = new StringBuilder(s.Length + 16);
        foreach (var c in s) sb.Append(Adlar.TryGetValue(c, out var ad) ? ad : c.ToString());
        return sb.ToString();
    }

    public static string Gorunur(ReadOnlySpan<byte> b) => Gorunur(AstmCerceve.Kodlama.GetString(b));
}

public readonly record struct CozulmusCerceve(bool Gecerli, int Numara, string Metin, bool Son, string? Hata);

/// <summary>
/// ASTM E1381 çerçevesi: &lt;STX&gt; FN metin &lt;ETB|ETX&gt; C1 C2 &lt;CR&gt;&lt;LF&gt;
/// FN: 1..7, 0, 1... diye dönen çerçeve numarası. C1C2: FN'den ETB/ETX'e kadar (dahil) baytların toplamı mod 256, iki hane hex.
/// Metin en fazla 240 karakter; uzun kayıt ETB ile ara çerçevelere bölünür, son parça ETX ile biter.
/// </summary>
public static class AstmCerceve
{
    public const int MaxMetin = 240;

    /// <summary>ASTM cihazları 8 bit tek baytlık metin bekler. Türkçe karakterler mesaj oluşturulurken ASCII'ye indirgenir.</summary>
    public static readonly Encoding Kodlama = Encoding.Latin1;

    public static string Saglama(ReadOnlySpan<byte> fnDahilEtxDahil)
    {
        var toplam = 0;
        foreach (var b in fnDahilEtxDahil) toplam += b;
        return (toplam % 256).ToString("X2");
    }

    public static byte[] Olustur(int numara, string metin, bool son)
    {
        if (metin.Length > MaxMetin) throw new ArgumentException($"Çerçeve metni en fazla {MaxMetin} karakter olabilir.", nameof(metin));
        var govde = Kodlama.GetBytes($"{numara % 8}{metin}{(char)(son ? Kontrol.ETX : Kontrol.ETB)}");
        var c = Kodlama.GetBytes(Saglama(govde));
        return [Kontrol.STX, .. govde, c[0], c[1], Kontrol.CR, Kontrol.LF];
    }

    /// <summary>Kayıtları (her biri CR ile sonlanır) çerçevelere böler. Çerçeve numarası 1'den başlar.</summary>
    public static List<byte[]> Cercevele(IEnumerable<string> kayitlar)
    {
        var liste = new List<byte[]>();
        var fn = 1;
        foreach (var kayit in kayitlar)
        {
            var metin = kayit + "\r";
            for (var i = 0; i < metin.Length; i += MaxMetin)
            {
                var parca = metin.Substring(i, Math.Min(MaxMetin, metin.Length - i));
                liste.Add(Olustur(fn, parca, son: i + MaxMetin >= metin.Length));
                fn = (fn + 1) % 8;
            }
        }
        return liste;
    }

    public static CozulmusCerceve Coz(ReadOnlySpan<byte> c)
    {
        // En kısa çerçeve: STX FN ETX C1 C2 CR LF = 7 bayt
        if (c.Length < 7 || c[0] != Kontrol.STX) return Hatali("Çerçeve STX ile başlamıyor.");
        if (c[^2] != Kontrol.CR || c[^1] != Kontrol.LF) return Hatali("Çerçeve CR LF ile bitmiyor.");
        var bitis = c[^5];
        if (bitis != Kontrol.ETX && bitis != Kontrol.ETB) return Hatali("ETX/ETB bulunamadı.");
        var govde = c[1..^4]; // FN ... ETX
        var beklenen = Saglama(govde);
        var gelen = Kodlama.GetString(c[^4..^2]);
        if (!string.Equals(beklenen, gelen, StringComparison.OrdinalIgnoreCase))
            return Hatali($"Sağlama toplamı uyuşmuyor (beklenen {beklenen}, gelen {gelen}).");
        var fn = govde[0] - '0';
        if (fn is < 0 or > 7) return Hatali("Çerçeve numarası 0-7 arasında olmalı.");
        return new CozulmusCerceve(true, fn, Kodlama.GetString(govde[1..^1]), bitis == Kontrol.ETX, null);
    }

    private static CozulmusCerceve Hatali(string hata) => new(false, -1, "", false, hata);
}
