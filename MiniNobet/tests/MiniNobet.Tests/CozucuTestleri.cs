using MiniNobet.Api.Alan;
using MiniNobet.Api.Veri;

namespace MiniNobet.Tests;

internal static class Ornek
{
    /// <summary>Acil benzeri birim: her gün 3 asistan 24 saat nöbet + 1 uzman icap; 31 gün.</summary>
    public static Problem Birim(int asistan = 14, int uzman = 5, int asistanGunluk = 3, bool kidemli = true, int gun = 31,
        HashSet<(int, int)>? izin = null, Dictionary<(int, int), TercihTuru>? tercih = null, Dictionary<int, int>? kilitli = null,
        Func<int, KisiTanimi, KisiTanimi>? kisiDuzelt = null)
    {
        var bas = new DateOnly(2027, 1, 1);
        var kisiler = new List<KisiTanimi>();
        for (var i = 0; i < asistan; i++) kisiler.Add(new KisiTanimi(i + 1, $"Asistan {i + 1}", Unvan.Asistan, Kidem: 1 + i % 4, 1, false, 8));
        for (var i = 0; i < uzman; i++) kisiler.Add(new KisiTanimi(100 + i, $"Uzman {i + 1}", Unvan.Uzman, 5, 1, false, 10));
        if (kisiDuzelt is not null) kisiler = kisiler.Select((k, i) => kisiDuzelt(i, k)).ToList();
        var slotlar = new List<SlotTanimi>();
        for (var g = 0; g < gun; g++)
        {
            var t = bas.AddDays(g);
            var no = 0;
            var puan = (double)Puanlama.GunPuani(t, g == 0 ? new Tatil { Tarih = t, Ad = "Yılbaşı" } : null);
            var ozel = g == 0 || t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            for (var i = 0; i < asistanGunluk; i++) slotlar.Add(new SlotTanimi(g, no++, NobetTuru.Nobet, Unvan.Asistan, puan, ozel));
            slotlar.Add(new SlotTanimi(g, no++, NobetTuru.Icap, Unvan.Uzman, puan / 2, ozel));
        }
        return new Problem
        {
            Baslangic = bas, GunSayisi = gun, Kisiler = kisiler, Slotlar = slotlar, KidemliGerekli = kidemli,
            Izinli = izin ?? [], Tercihler = tercih ?? [], Kilitli = kilitli ?? [],
        };
    }
}

public class CozucuTestleri
{
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(2026)]
    public void Cozum_hic_sert_kural_ihlal_etmez_ve_tum_gorevler_dolar(int tohum)
    {
        var rnd = new Random(tohum);
        var izin = Enumerable.Range(0, 6).SelectMany(_ => { var k = rnd.Next(14); var g = rnd.Next(25); return Enumerable.Range(g, 5).Select(x => (k, x)); }).ToHashSet();
        var p = Ornek.Birim(izin: izin);
        var s = Cozucu.Coz(p, tohum, 80_000);
        Assert.DoesNotContain(s.Ihlaller, i => i.Sert);
        Assert.All(s.Atamalar, a => Assert.True(a >= 0));
        // Çözücünün kendi hesabı ile bağımsız denetçi aynı fikirde
        Assert.Equal(0, s.Son.Acik + s.Son.Kidem);
    }

    [Fact]
    public void Yuk_adil_dagitilir_ve_maliyet_iyilesir()
    {
        var p = Ornek.Birim();
        var s = Cozucu.Coz(p, 3, 120_000);
        Assert.True(s.Son.Toplam < s.Baslangic.Toplam);
        var asistanlar = s.Kisiler.Where(k => k.Unvan == Unvan.Asistan).ToList();
        Assert.All(asistanlar, k => Assert.InRange(k.Puan - k.Hedef, -1.5, 1.5));
        // Özel gün (hafta sonu + tatil) sayısı da dengeli
        Assert.True(asistanlar.Max(k => k.OzelGun) - asistanlar.Min(k => k.OzelGun) <= 2);
    }

    [Fact]
    public void Ayni_tohum_ayni_sonucu_verir()
    {
        var p = Ornek.Birim();
        Assert.Equal(Cozucu.Coz(p, 5, 30_000).Atamalar, Cozucu.Coz(p, 5, 30_000).Atamalar);
    }

    [Fact]
    public void Istenmeyen_gunler_buyuk_olcude_korunur()
    {
        var tercih = new Dictionary<(int, int), TercihTuru>();
        for (var k = 0; k < 14; k++) for (var j = 0; j < 4; j++) tercih[(k, (k * 3 + j * 7) % 31)] = TercihTuru.Istemiyor;
        var s = Cozucu.Coz(Ornek.Birim(tercih: tercih), 11, 120_000);
        Assert.True(s.Kisiler.Sum(k => k.IstemedigiGunAtanan) <= 2, $"İhlal: {s.Kisiler.Sum(k => k.IstemedigiGunAtanan)} / 56");
    }

    [Fact]
    public void Kilitli_atama_korunur()
    {
        // Asistan 1 (indeks 0) 10. günün ilk nöbet slotuna kilitli
        var slot = 9 * 4;
        var s = Cozucu.Coz(Ornek.Birim(kilitli: new() { [slot] = 0 }), 1, 50_000);
        Assert.Equal(0, s.Atamalar[slot]);
    }

    [Fact]
    public void Yetersiz_personelde_acik_slot_raporlanir_ama_kurallar_bozulmaz()
    {
        // 4 asistan × en fazla 8 nöbet = 32 < 93 gerekli
        var p = Ornek.Birim(asistan: 4);
        var s = Cozucu.Coz(p, 1, 30_000);
        Assert.Contains(s.Ihlaller, i => i.Kod == "ACIK_SLOT");
        Assert.DoesNotContain(s.Ihlaller, i => i.Sert && i.Kod is not ("ACIK_SLOT" or "KIDEMLI_YOK"));
    }

    [Fact]
    public void Bakiyesi_fazla_olanin_hedefi_duser_yari_yuklunun_yarisi()
    {
        var p = Ornek.Birim(kisiDuzelt: (i, k) => i switch
        {
            0 => k with { Bakiye = 4 },
            1 => k with { YukKatsayisi = 0.5 },
            2 => k with { Muaf = true },
            _ => k,
        });
        var h = p.HedefPuan;
        var normal = h[5];
        Assert.Equal(0, h[2]);
        Assert.True(h[0] < normal - 1.5, $"bakiye: {h[0]} vs {normal}");
        Assert.InRange(h[1] / normal, 0.45, 0.55);
        // Toplam iş korunur
        Assert.Equal(p.Slotlar.Where(s => s.Unvan == Unvan.Asistan).Sum(s => s.Puan), h.Take(14).Sum(), 6);
    }

    [Fact]
    public void Izinli_gunler_hedefi_orantili_azaltir()
    {
        var izin = Enumerable.Range(0, 10).Select(g => (0, g)).ToHashSet();
        var h = Ornek.Birim(izin: izin).HedefPuan;
        Assert.InRange(h[0] / h[5], 21.0 / 31 - 0.03, 21.0 / 31 + 0.03);
    }
}

public class KuralTestleri
{
    private static int[] Bos(Problem p) => Enumerable.Repeat(-1, p.Slotlar.Count).ToArray();
    private static int Slot(int gun, int no) => gun * 4 + no;

    [Fact]
    public void Nobet_ertesi_gorev_yakalanir_icap_ertesi_serbest()
    {
        var p = Ornek.Birim(kidemli: false);
        var a = Bos(p);
        a[Slot(3, 0)] = 0; a[Slot(4, 1)] = 0;                // nöbet + ertesi gün nöbet
        a[Slot(10, 3)] = 14; a[Slot(11, 3)] = 14;            // uzman icap + ertesi gün icap: serbest
        var l = Kurallar.Denetle(p, a);
        Assert.Single(l, i => i.Kod == "NOBET_SONRASI");
        Assert.DoesNotContain(l, i => i.Kod == "NOBET_SONRASI" && i.KisiId == 100);
    }

    [Fact]
    public void Onceki_ayin_son_gunu_nobet_ayin_birinde_gorev_yasak()
    {
        var p = Ornek.Birim(kidemli: false, kisiDuzelt: (i, k) => i == 0 ? k with { OncekiAySonGunNobet = true, OncekiAySonNobetUzakligi = 0 } : k);
        var a = Bos(p);
        a[Slot(0, 0)] = 0;
        Assert.Contains(Kurallar.Denetle(p, a), i => i.Kod == "NOBET_SONRASI" && i.Gun == 0);
    }

    [Fact]
    public void Izin_unvan_ayni_gun_aylik_sinir_ve_kidem_yakalanir()
    {
        var p = Ornek.Birim(izin: [(1, 5)], kisiDuzelt: (i, k) => i == 2 ? k with { AylikEnFazla = 1 } : k);
        var a = Bos(p);
        a[Slot(5, 0)] = 1;                                    // izinli
        a[Slot(6, 3)] = 3;                                    // asistan uzman görevinde
        a[Slot(7, 0)] = 4; a[Slot(7, 1)] = 4;                 // aynı gün iki görev
        a[Slot(12, 0)] = 2; a[Slot(20, 0)] = 2;               // aylık sınır 1
        a[Slot(15, 0)] = 0; a[Slot(15, 1)] = 4; a[Slot(15, 2)] = 8; // kıdem 1,1,1 → kıdemli yok
        var kodlar = Kurallar.Denetle(p, a).Select(i => i.Kod).ToHashSet();
        Assert.Superset(new HashSet<string> { "IZINLI", "UNVAN_UYUMSUZ", "AYNI_GUN", "AYLIK_SINIR", "KIDEMLI_YOK", "ACIK_SLOT" }, kodlar);
    }

    [Fact]
    public void Sik_nobet_ve_istemedigi_gun_yalnizca_uyari()
    {
        var p = Ornek.Birim(kidemli: false, tercih: new() { [(0, 9)] = TercihTuru.Istemiyor });
        var a = Bos(p);
        a[Slot(5, 0)] = 0; a[Slot(7, 0)] = 0; a[Slot(9, 0)] = 0;
        var l = Kurallar.Denetle(p, a).Where(i => i.KisiId == 1).ToList();
        Assert.Equal(2, l.Count(i => i.Kod == "SIK_NOBET"));
        Assert.Single(l, i => i.Kod == "ISTEMEDIGI_GUN");
        Assert.All(l.Where(i => i.Kod is "SIK_NOBET" or "ISTEMEDIGI_GUN"), i => Assert.False(i.Sert));
    }

    [Theory]
    [InlineData("2027-01-04", 1.0)]   // pazartesi
    [InlineData("2027-01-08", 1.25)]  // cuma
    [InlineData("2027-01-09", 1.5)]   // cumartesi
    public void Gun_puani(string tarih, double beklenen) =>
        Assert.Equal((decimal)beklenen, Puanlama.GunPuani(DateOnly.Parse(tarih), null));

    [Fact]
    public void Tatil_ve_arife_puani_icap_yarisi()
    {
        var gun = new DateOnly(2027, 3, 9); // salı
        Assert.Equal(2.0m, Puanlama.Puan(gun, new Tatil { Tarih = gun, Ad = "Bayram" }, NobetTuru.Nobet));
        Assert.Equal(1.0m, Puanlama.Puan(gun, new Tatil { Tarih = gun, Ad = "Bayram" }, NobetTuru.Icap));
        Assert.Equal(1.5m, Puanlama.Puan(gun, new Tatil { Tarih = gun, Ad = "Arife", YarimGun = true }, NobetTuru.Nobet));
        Assert.False(Puanlama.OzelGun(gun, new Tatil { Tarih = gun, Ad = "Arife", YarimGun = true }));
    }
}
