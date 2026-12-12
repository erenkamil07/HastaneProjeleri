using System.Globalization;
using System.Text;

namespace MiniLBYS.Protokol.Hl7;

/// <summary>
/// HL7 v2 mesajı. Segmentler CR ile, alanlar | ile, bileşenler ^ ile, tekrarlar ~ ile ayrılır.
/// Alan numaraları standarttaki gibidir: PID-3, OBX-5 ... MSH'de MSH-1 alan ayracının kendisidir, MSH-2 kodlama karakterleridir.
/// </summary>
public sealed class Hl7Mesaj
{
    private readonly List<string[]> _segmentler;
    private Hl7Mesaj(List<string[]> s) => _segmentler = s;

    public static Hl7Mesaj Coz(string metin)
    {
        var satirlar = metin.Replace("\r\n", "\r").Replace('\n', '\r').Split('\r', StringSplitOptions.RemoveEmptyEntries);
        if (satirlar.Length == 0 || !satirlar[0].StartsWith("MSH|", StringComparison.Ordinal))
            throw new FormatException("HL7 mesajı MSH segmentiyle başlamalı.");
        return new Hl7Mesaj(satirlar.Select(s => s.Split('|')).ToList());
    }

    public IEnumerable<Hl7Segment> Segmentler(string? ad = null) =>
        _segmentler.Where(s => ad is null || s[0] == ad).Select(s => new Hl7Segment(s));

    public Hl7Segment? Segment(string ad) => Segmentler(ad).Select(s => (Hl7Segment?)s).FirstOrDefault();

    public Hl7Segment Msh => Segment("MSH")!.Value;

    /// <summary>MSH-9: örn. "ORU^R01".</summary>
    public string MesajTipi => $"{Msh.Bilesen(9, 1)}^{Msh.Bilesen(9, 2)}";
    public string KontrolNo => Msh[10];
}

public readonly struct Hl7Segment(string[] alanlar)
{
    public string Ad => alanlar[0];

    public string this[int alan]
    {
        get
        {
            // MSH: split sonrası [0]="MSH", [1]="^~\&" (MSH-2). MSH-1 ayracın kendisi.
            if (Ad == "MSH")
            {
                if (alan == 1) return "|";
                return alan - 1 < alanlar.Length ? alanlar[alan - 1] : "";
            }
            return alan < alanlar.Length ? alanlar[alan] : "";
        }
    }

    public string Bilesen(int alan, int bilesen)
    {
        var p = this[alan].Split('~')[0].Split('^');
        return bilesen >= 1 && bilesen <= p.Length ? Hl7Kacis.Coz(p[bilesen - 1]) : "";
    }
}

public static class Hl7Kacis
{
    public static string Kacir(string? s) => string.IsNullOrEmpty(s) ? "" :
        s.Replace("\\", "\\E\\").Replace("|", "\\F\\").Replace("^", "\\S\\").Replace("~", "\\R\\").Replace("&", "\\T\\");

    public static string Coz(string s) =>
        s.Replace("\\F\\", "|").Replace("\\S\\", "^").Replace("\\R\\", "~").Replace("\\T\\", "&").Replace("\\E\\", "\\");
}

/// <summary>Hemogram cihazından gelen bir OBX sonucu.</summary>
public sealed record Hl7Gozlem(string TestKodu, string TestAdi, string KodSistemi, string HamDeger, decimal? Deger,
    string Birim, string ReferansAraligi, string Bayrak, string Durum);

public sealed record Hl7SonucMesaji(string KontrolNo, string GonderenUygulama, string Barkod, string? HastaNo,
    DateTime? GozlemZamani, IReadOnlyList<Hl7Gozlem> Gozlemler);

public static class Hl7Mesajlari
{
    public const string ZamanBicimi = "yyyyMMddHHmmss";
    private static string Z(DateTime t) => t.ToString(ZamanBicimi, CultureInfo.InvariantCulture);

    private static string Msh(string gonderen, string alici, string tip, string kontrolNo, DateTime zaman) =>
        $"MSH|^~\\&|{gonderen}|LAB|{alici}|LAB|{Z(zaman)}||{tip}|{kontrolNo}|P|2.5|||NE|AL||UNICODE UTF-8";

    /// <summary>Cihaz → LBYS: ORU^R01 (gözlem sonucu). Numune barkodu OBR-3'te (filler order number).</summary>
    public static string Oru(string cihaz, string kontrolNo, string barkod, DateTime zaman, IEnumerable<Hl7Gozlem> gozlemler)
    {
        var sb = new StringBuilder();
        sb.Append(Msh(cihaz, "MINILBYS", "ORU^R01^ORU_R01", kontrolNo, zaman)).Append('\r');
        sb.Append("PID|1||").Append('\r');
        sb.Append($"OBR|1||{Hl7Kacis.Kacir(barkod)}|58410-2^CBC panel^LN|||{Z(zaman)}").Append('\r');
        var i = 1;
        foreach (var g in gozlemler)
            sb.Append($"OBX|{i++}|NM|{Hl7Kacis.Kacir(g.TestKodu)}^{Hl7Kacis.Kacir(g.TestAdi)}^{g.KodSistemi}||{Hl7Kacis.Kacir(g.HamDeger)}|" +
                      $"{Hl7Kacis.Kacir(g.Birim)}|{Hl7Kacis.Kacir(g.ReferansAraligi)}|{g.Bayrak}|||{g.Durum}|||{Z(zaman)}").Append('\r');
        return sb.ToString();
    }

    public static Hl7SonucMesaji OruYorumla(Hl7Mesaj m)
    {
        if (m.MesajTipi != "ORU^R01") throw new FormatException($"Beklenen ORU^R01, gelen {m.MesajTipi}.");
        var obr = m.Segment("OBR") ?? throw new FormatException("OBR segmenti yok.");
        var barkod = obr.Bilesen(3, 1);
        if (string.IsNullOrEmpty(barkod)) barkod = obr.Bilesen(2, 1); // bazı cihazlar placer alanını kullanır
        var hastaNo = m.Segment("PID")?.Bilesen(3, 1);
        var gozlemler = m.Segmentler("OBX").Select(o =>
        {
            var ham = o.Bilesen(5, 1);
            return new Hl7Gozlem(o.Bilesen(3, 1), o.Bilesen(3, 2), o.Bilesen(3, 3), ham,
                decimal.TryParse(ham, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null,
                o.Bilesen(6, 1), o[7], o[8], o[11]);
        }).ToList();
        return new Hl7SonucMesaji(m.KontrolNo, m.Msh.Bilesen(3, 1), barkod, string.IsNullOrEmpty(hastaNo) ? null : hastaNo,
            DateTime.TryParseExact(obr[7], ZamanBicimi, CultureInfo.InvariantCulture, DateTimeStyles.None, out var z) ? z : null,
            gozlemler);
    }

    /// <summary>
    /// Kabul onayı (ACK). AA: kabul, AE: hata (cihaz tekrar göndermesin, insan baksın), AR: red (tekrar gönderebilir).
    /// </summary>
    public static string Ack(Hl7Mesaj gelen, string kod, string? metin, string kontrolNo, DateTime zaman) =>
        Msh("MINILBYS", gelen.Msh.Bilesen(3, 1), "ACK^R01^ACK", kontrolNo, zaman) + "\r" +
        $"MSA|{kod}|{gelen.KontrolNo}|{Hl7Kacis.Kacir(metin)}\r";
}

/// <summary>
/// MLLP (Minimal Lower Layer Protocol): &lt;VT&gt; mesaj &lt;FS&gt;&lt;CR&gt;. HL7'nin TCP üzerinde taşınma biçimi.
/// </summary>
public static class Mllp
{
    public const byte VT = 0x0B, FS = 0x1C, CR = 0x0D;
    public const int MaxBoyut = 1 << 20;

    public static byte[] Cercevele(string mesaj) => [VT, .. Encoding.UTF8.GetBytes(mesaj), FS, CR];

    public static async Task YazAsync(Stream akis, string mesaj, CancellationToken ct = default)
    {
        await akis.WriteAsync(Cercevele(mesaj), ct);
        await akis.FlushAsync(ct);
    }

    /// <summary>Bir sonraki mesajı okur; bağlantı kapanırsa null. VT'den önceki baytlar yok sayılır.</summary>
    public static async Task<string?> OkuAsync(Stream akis, CancellationToken ct = default)
    {
        var tek = new byte[1];
        // VT bekle
        while (true)
        {
            if (await akis.ReadAsync(tek, ct) == 0) return null;
            if (tek[0] == VT) break;
        }
        var tampon = new MemoryStream();
        while (true)
        {
            if (await akis.ReadAsync(tek, ct) == 0) throw new IOException("MLLP mesajı ortasında bağlantı kapandı.");
            if (tek[0] == FS)
            {
                if (await akis.ReadAsync(tek, ct) == 0 || tek[0] != CR) throw new IOException("MLLP: FS'den sonra CR bekleniyordu.");
                return Encoding.UTF8.GetString(tampon.GetBuffer(), 0, (int)tampon.Length);
            }
            tampon.WriteByte(tek[0]);
            if (tampon.Length > MaxBoyut) throw new IOException("MLLP mesajı çok büyük.");
        }
    }
}
