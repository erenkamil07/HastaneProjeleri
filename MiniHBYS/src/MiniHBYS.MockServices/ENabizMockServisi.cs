using System.Xml.Linq;
using MiniHBYS.Contracts.ENabiz;

namespace MiniHBYS.MockServices;

/// <summary>
/// e-Nabız SYS paket alıcısının taklidi. Paketi XML olarak doğrular:
///  - XML bozuksa / paket kodu bilinmiyorsa → hata
///  - HastaTCKimlikNo geçersizse          → hata
///  - 103 pakette Tani yoksa              → hata
///  - 105 pakette LoincKodu yoksa         → hata
///  - Rastgele (IsKuraliHataOrani)        → geçici hata
/// Başarılı pakete SYS takip numarası döner.
/// </summary>
public class ENabizMockServisi(MockDurumu durum) : ISysServis
{
    private static readonly HashSet<string> BilinenPaketler = ["103", "105", "106"];

    public SysMesajCevap SYSSendMessage(SysMesajGiris g)
    {
        SysMesajCevap Hata(string kod, string mesaj)
        {
            durum.Kaydet($"e-Nabız {g.paketKodu}", $"{kod} {mesaj}");
            return new SysMesajCevap { sonucKodu = kod, sonucMesaji = mesaj };
        }

        if (!BilinenPaketler.Contains(g.paketKodu)) return Hata("E100", $"Bilinmeyen paket kodu: {g.paketKodu}");

        XDocument xml;
        try { xml = XDocument.Parse(g.icerik); }
        catch (Exception ex) { return Hata("E101", $"Paket XML'i okunamadı: {ex.Message}"); }

        var tckn = xml.Descendants("HastaTCKimlikNo").FirstOrDefault()?.Value;
        if (!Core.Tckn.GecerliMi(tckn)) return Hata("E201", "Paketteki HastaTCKimlikNo geçersiz.");

        switch (g.paketKodu)
        {
            case "103" when !xml.Descendants("Tani").Any():
                return Hata("E301", "Muayene paketinde en az bir tanı olmalı.");
            case "105" when !xml.Descendants("LoincKodu").Any(e => !string.IsNullOrWhiteSpace(e.Value)):
                return Hata("E302", "Laboratuvar sonuç paketinde LOINC kodu zorunlu.");
        }

        if (durum.IsKuraliHatasiUret()) return Hata("E900", "e-Nabız servisi geçici olarak yanıt veremiyor.");

        var sysTakipNo = $"SYS{DateTime.Now:yyMMdd}{Random.Shared.Next(100000, 999999)}";
        durum.Kaydet($"e-Nabız {g.paketKodu}", $"Kabul edildi → {sysTakipNo}");
        return new SysMesajCevap
        {
            sonucKodu = ENabizSabitleri.BasariKodu,
            sonucMesaji = "Paket kabul edildi (MOCK)",
            sysTakipNo = sysTakipNo,
        };
    }
}
