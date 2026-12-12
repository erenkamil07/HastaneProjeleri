using MiniHBYS.Contracts.Medula;

namespace MiniHBYS.MockServices;

/// <summary>
/// MEDULA provizyon servisinin taklidi. Deterministik test senaryoları:
///  - Algoritmik olarak geçersiz TCKN          → 1001
///  - TCKN'nin 9. hanesi 0 ise                  → 1201 (müstehaklık yok — SGK kapsamında değil)
///  - Branş kodu boşsa                          → 1301
///  - Rastgele (IsKuraliHataOrani)              → 9001 (sistem yoğun)
///  - Diğer tüm durumlar                        → 0000 + 7 haneli takip numarası
/// </summary>
public class MedulaMockServisi(MockDurumu durum) : IHastaKabulIslemleri
{
    private const string Harfler = "ABCDEFGHJKLMNPRSTUVYZ0123456789";

    public ProvizyonCevapDVO hastaKabul(ProvizyonGirisDVO g)
    {
        ProvizyonCevapDVO Hata(string kod, string mesaj)
        {
            durum.Kaydet("MEDULA hastaKabul", $"{Maskele(g.hastaTCKimlikNo)} → {kod} {mesaj}");
            return new ProvizyonCevapDVO { sonucKodu = kod, sonucMesaji = mesaj };
        }

        if (!Core.Tckn.GecerliMi(g.hastaTCKimlikNo)) return Hata("1001", "T.C. kimlik numarası geçersiz.");
        if (g.hastaTCKimlikNo[8] == '0') return Hata("1201", "Hastanın SGK müstehaklığı bulunmamaktadır.");
        if (string.IsNullOrWhiteSpace(g.bransKodu)) return Hata("1301", "Branş kodu boş olamaz.");
        if (durum.IsKuraliHatasiUret()) return Hata("9001", "MEDULA sistemi yoğun, lütfen tekrar deneyiniz.");

        var takipNo = new string(Enumerable.Range(0, 7).Select(_ => Harfler[Random.Shared.Next(Harfler.Length)]).ToArray());
        durum.AktifTakipler[takipNo] = g.hastaTCKimlikNo;
        durum.Kaydet("MEDULA hastaKabul", $"{Maskele(g.hastaTCKimlikNo)} → 0000 takipNo={takipNo}");

        return new ProvizyonCevapDVO
        {
            sonucKodu = MedulaSabitleri.BasariKodu,
            sonucMesaji = "İşlem başarılı (MOCK)",
            takipNo = takipNo,
            hastaBasvuruNo = Random.Shared.NextInt64(10_000_000, 99_999_999).ToString(),
            hastaBilgileri = new HastaBilgileriDVO
            {
                tcKimlikNo = g.hastaTCKimlikNo,
                sigortaliTuru = (g.hastaTCKimlikNo[7] % 3 + 1).ToString(),
                katilimPayindanMuaf = g.hastaTCKimlikNo[6] == '9' ? "E" : "H",
            },
        };
    }

    public TakipSilCevapDVO takipSil(TakipSilGirisDVO g)
    {
        var silindi = durum.AktifTakipler.TryRemove(g.takipNo, out _);
        durum.Kaydet("MEDULA takipSil", $"{g.takipNo} → {(silindi ? "0000" : "2001")}");
        return silindi
            ? new TakipSilCevapDVO { sonucKodu = MedulaSabitleri.BasariKodu, sonucMesaji = "Takip silindi (MOCK)" }
            : new TakipSilCevapDVO { sonucKodu = "2001", sonucMesaji = "Takip numarası bulunamadı." };
    }

    /// <summary>Loglarda TCKN'nin tamamı yazılmaz (KVKK alışkanlığı).</summary>
    private static string Maskele(string tckn) => tckn.Length == 11 ? $"{tckn[..3]}*****{tckn[^3..]}" : "???";
}
