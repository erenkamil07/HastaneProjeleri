using MiniHBYS.Core.Faturalama;
using Xunit.Abstractions;

namespace MiniHBYS.Tests;

/// <summary>
/// Kural motorunun "yakalama oranı" ölçümü: bilerek hatalı üretilmiş sentetik faturalar
/// motora verilir ve her hata tipinin doğru kuralla yakalanıp yakalanmadığı sayılır.
/// Temiz faturalarda yanlış alarm (false positive) da ölçülür.
/// </summary>
public class KesintiSenaryoTestleri(ITestOutputHelper cikti)
{
    private enum HataTipi { Yok, MuayeneNotu, Tani, Endikasyon, TaniUyumu, Mukerrer, Provizyon, Cinsiyet, Basamak, Sonuc }

    private static readonly Dictionary<HataTipi, string> BeklenenKural = new()
    {
        [HataTipi.MuayeneNotu] = "R01", [HataTipi.Tani] = "R02", [HataTipi.Endikasyon] = "R03",
        [HataTipi.TaniUyumu] = "R04", [HataTipi.Mukerrer] = "R05", [HataTipi.Provizyon] = "R06",
        [HataTipi.Cinsiyet] = "R07", [HataTipi.Basamak] = "R08", [HataTipi.Sonuc] = "R09",
    };

    private static FaturaBaglami Uret(HataTipi hata, Random r)
    {
        var b = KuralMotoruTestleri.TemizBaglam() with { BasvuruId = r.Next() };
        var z = new DateTime(2026, 12, 6, 9, 0, 0).AddMinutes(r.Next(0, 480));
        return hata switch
        {
            HataTipi.Yok => b,
            HataTipi.MuayeneNotu => b with { Muayene = r.Next(2) == 0 ? null : new MuayeneOzeti("Halsizlik", "") },
            HataTipi.Tani => b with { TaniKodlari = [] },
            HataTipi.Endikasyon => b with { Kalemler = b.Kalemler.Select(k => k.Islem.EndikasyonZorunlu ? k with { Endikasyon = r.Next(2) == 0 ? null : "ktrl" } : k).ToList() },
            HataTipi.TaniUyumu => b with { TaniKodlari = ["J06.9"] },
            HataTipi.Mukerrer => b with { Kalemler = [.. b.Kalemler, new FaturaKalemi(99, KuralMotoruTestleri.Hemogram, 1, null, z.Date.AddHours(10), true)] },
            HataTipi.Provizyon => b with { ProvizyonTakipNo = null },
            HataTipi.Cinsiyet => b with { HastaCinsiyeti = Cinsiyet.Kadin, Kalemler = [.. b.Kalemler, new FaturaKalemi(98, KuralMotoruTestleri.Psa, 1, "Prostat değerlendirmesi için", z, true)] },
            HataTipi.Basamak => b with { Kalemler = [.. b.Kalemler, new FaturaKalemi(97, KuralMotoruTestleri.BeyinMr, 1, null, z, true)] },
            HataTipi.Sonuc => b with { Kalemler = b.Kalemler.Select(k => k.Islem.Kategori == IslemKategorisi.Laboratuvar ? k with { SonucVar = false } : k).ToList() },
            _ => throw new ArgumentOutOfRangeException(nameof(hata)),
        };
    }

    [Fact]
    public void Sentetik_300_faturada_tum_hata_tipleri_yakalanir_ve_temizlerde_yanlis_alarm_yok()
    {
        var r = new Random(2026);
        var motor = FaturaKuralMotoru.Varsayilan();
        var tipler = Enum.GetValues<HataTipi>();
        var sayac = tipler.ToDictionary(t => t, _ => (Toplam: 0, Yakalanan: 0));

        for (var i = 0; i < 300; i++)
        {
            // %30 temiz, %70 hatalı fatura
            var tip = r.NextDouble() < 0.3 ? HataTipi.Yok : tipler[1 + r.Next(tipler.Length - 1)];
            var sonuc = motor.Denetle(Uret(tip, r));
            var dogru = tip == HataTipi.Yok
                ? sonuc.Bulgular.Count == 0
                : sonuc.Bulgular.Any(b => b.KuralKodu == BeklenenKural[tip]);
            var (t, y) = sayac[tip];
            sayac[tip] = (t + 1, y + (dogru ? 1 : 0));
        }

        cikti.WriteLine($"{"Senaryo",-14} {"Adet",5} {"Doğru",6} {"Oran",7}");
        foreach (var (tip, (t, y)) in sayac)
            cikti.WriteLine($"{tip,-14} {t,5} {y,6} {(t == 0 ? 0 : 100.0 * y / t),6:0.0}%");

        Assert.All(sayac, kv => Assert.Equal(kv.Value.Toplam, kv.Value.Yakalanan));
    }
}
