using MiniEpikriz.Api.Alan;
using MiniEpikriz.Api.Veri;

namespace MiniEpikriz.Tests;

/// <summary>Veritabanısız örnek yatış: diyabetik ketoasidoz (tanı adında ve birimlerde rakam var).</summary>
public static class Ornek
{
    public static readonly DateTime Yatis = new(2026, 11, 10, 14, 20, 0);
    private static readonly LabTest Glu = new() { Kod = "GLU", Ad = "Glukoz", Birim = "mg/dL", RefAlt = 70, RefUst = 100 };
    private static readonly LabTest K = new() { Kod = "K", Ad = "Potasyum", Birim = "mmol/L", RefAlt = 3.5m, RefUst = 5.1m };
    private static readonly LabTest Wbc = new() { Kod = "WBC", Ad = "Lökosit", Birim = "10³/µL", RefAlt = 4, RefUst = 10 };
    public static readonly IcdKod[] Katalog =
    [
        new() { Kod = "E11.1", Ad = "Tip 2 diyabet, ketoasidoz ile", Anahtarlar = "ketoasidoz" },
        new() { Kod = "E87.6", Ad = "Hipokalemi", Anahtarlar = "hipokalemi" },
    ];

    public static Yatis Dosya(bool taburcu = true, bool kesinTani = true, bool oneri = true)
    {
        var y = new Yatis
        {
            Id = 7, Hasta = new Hasta { Id = 1, ProtokolNo = "1", AdSoyad = "Gizli Hasta", DogumTarihi = new DateOnly(1980, 3, 1), Cinsiyet = Cinsiyet.Kadin },
            Servis = new Servis { Id = 1, Kod = "DAH", Ad = "Dahiliye" }, ServisId = 1, SorumluHekim = "Dr. X",
            YatisZamani = Yatis, TaburcuZamani = taburcu ? Yatis.Date.AddDays(4).AddHours(12) : null,
            Durum = taburcu ? YatisDurumu.Taburcu : YatisDurumu.Yatan, Sikayet = "bulantı ve kusma",
        };
        y.Tanilar.Add(new Tani { Id = 1, IcdKod = "E11.1", Icd = Katalog[0], Tur = kesinTani ? TaniTuru.Kesin : TaniTuru.On, Zaman = Yatis.AddHours(1) });
        y.Vitaller.AddRange([
            new Vital { Id = 1, Zaman = Yatis.AddMinutes(30), Ates = 38.2m, Nabiz = 118, Sistolik = 98, Diastolik = 60, SpO2 = 97 },
            new Vital { Id = 2, Zaman = Yatis.Date.AddDays(1).AddHours(8), Ates = 37.8m, Nabiz = 104, Sistolik = 110, Diastolik = 68, SpO2 = 97 },
            new Vital { Id = 3, Zaman = Yatis.Date.AddDays(2).AddHours(8), Ates = 36.9m, Nabiz = 86, Sistolik = 118, Diastolik = 74, SpO2 = 98 },
            new Vital { Id = 4, Zaman = Yatis.Date.AddDays(4).AddHours(8), Ates = 36.6m, Nabiz = 78, Sistolik = 120, Diastolik = 76, SpO2 = 98 }]);
        y.Labler.AddRange([
            new LabSonuc { Id = 1, TestKod = "GLU", Test = Glu, Zaman = Yatis.AddMinutes(50), Deger = 486 },
            new LabSonuc { Id = 2, TestKod = "GLU", Test = Glu, Zaman = Yatis.Date.AddDays(4).AddHours(6), Deger = 142 },
            new LabSonuc { Id = 3, TestKod = "K", Test = K, Zaman = Yatis.AddMinutes(50), Deger = 5.6m },
            new LabSonuc { Id = 4, TestKod = "K", Test = K, Zaman = Yatis.Date.AddDays(4).AddHours(6), Deger = 3.2m },
            new LabSonuc { Id = 5, TestKod = "WBC", Test = Wbc, Zaman = Yatis.AddMinutes(50), Deger = 8.1m }]);
        y.Orderlar.AddRange([
            new Order { Id = 1, Ilac = "İnsülin infüzyonu", Doz = "0,1 U/kg/saat", Yol = "IV", Siklik = "sürekli", Baslangic = Yatis.AddHours(1), Bitis = Yatis.AddDays(1) },
            new Order { Id = 2, Ilac = "İnsülin glarjin", Doz = "20 U", Yol = "SC", Siklik = "1x1", Baslangic = Yatis.AddDays(1), TaburcudaDevam = taburcu },
            new Order { Id = 3, Ilac = "Potasyum klorür", Doz = "20 mEq", Yol = "PO", Siklik = "2x1", Baslangic = Yatis.AddDays(2), TaburcudaDevam = taburcu }]);
        y.Notlar.AddRange([
            new KlinikNot { Id = 1, Tur = NotTuru.Muayene, Zaman = Yatis.AddMinutes(40), Yazar = "Dr. Asistan", Metin = "On yıllık tip 2 diyabet öyküsü var. Kusma ve karın ağrısı mevcut." },
            new KlinikNot { Id = 2, Tur = NotTuru.Vizit, Zaman = Yatis.Date.AddDays(2).AddHours(9), Yazar = "Dr. X", Metin = "Asidozu düzeldi, hipokalemi gelişti." },
            new KlinikNot { Id = 3, Tur = NotTuru.Vizit, Zaman = Yatis.Date.AddDays(4).AddHours(9), Yazar = "Dr. X",
                Metin = "Oral alımı iyi." + (oneri ? " Öneri: Günde 4 kez kan şekeri ölçmesi önerildi. 1 hafta sonra endokrinoloji kontrolü." : "") }]);
        y.Islemler.Add(new Islem { Id = 1, Ad = "Arter kan gazı", Zaman = Yatis.AddHours(1), Sonuc = "pH 7,16" });
        return y;
    }

    public static List<Bulgu> Denetle(Yatis y, EpikrizIcerik i) => Dogrulayici.Denetle(y, i, OlguKatalogu.Kur(y), Katalog);
}

public class UreticiTestleri
{
    [Fact]
    public void Kural_taslagi_kendi_dogrulamasindan_hatasiz_gecer()
    {
        var y = Ornek.Dosya();
        var bulgular = Ornek.Denetle(y, KuralUretici.Uret(y));
        Assert.DoesNotContain(bulgular, b => b.Seviye == Seviye.Hata);
        Assert.DoesNotContain(bulgular, b => b.Kod is "SAYI_DESTEKSIZ" or "KAYNAKSIZ_CUMLE" or "GECERSIZ_KAYNAK");
    }

    [Fact]
    public void Her_cumle_dosyadaki_bir_kayda_dayanir()
    {
        var y = Ornek.Dosya();
        var olgular = OlguKatalogu.Kur(y);
        var icerik = KuralUretici.Uret(y);
        Assert.All(icerik.TumCumleler, c => Assert.True(c.Kaynaklar.Count > 0 && c.Kaynaklar.All(olgular.ContainsKey), c.Metin));
    }

    [Fact]
    public void Ayni_girdi_ayni_metni_uretir()
    {
        var a = System.Text.Json.JsonSerializer.Serialize(KuralUretici.Uret(Ornek.Dosya()), EpikrizServisi.Json);
        var b = System.Text.Json.JsonSerializer.Serialize(KuralUretici.Uret(Ornek.Dosya()), EpikrizServisi.Json);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Lab_egilimi_ve_ates_seyri_yazilir()
    {
        var i = KuralUretici.Uret(Ornek.Dosya());
        var lab = string.Join(" ", i["LAB"]!.Cumleler.Select(c => c.Metin));
        Assert.Contains("Glukoz başvuruda 486 mg/dL (yüksek), son ölçümde 142 mg/dL (yüksek); geriledi.", lab);
        Assert.Contains("Potasyum başvuruda 5,6 mmol/L (yüksek), son ölçümde 3,2 mmol/L (düşük)", lab);
        Assert.Contains("Bakılan diğer testler (Lökosit) referans aralığındaydı.", lab);
        Assert.Contains(i["SEYIR"]!.Cumleler, c => c.Metin.StartsWith("Ateşi yatışın 3. gününde 36,9 °C"));
        Assert.Equal(2, i["ILAC"]!.Cumleler.Count);
        Assert.Equal(2, i["ONERI"]!.Cumleler.Count);
    }

    [Fact]
    public void Hasta_adi_olgulara_ve_taslaga_girmez()
    {
        var y = Ornek.Dosya();
        Assert.DoesNotContain(OlguKatalogu.Kur(y).Values, o => o.Etiket.Contains("Gizli"));
        Assert.DoesNotContain(KuralUretici.Uret(y).TumCumleler, c => c.Metin.Contains("Gizli"));
        Assert.DoesNotContain("Gizli", ClaudeUretici.KullaniciMesaji(y, OlguKatalogu.Kur(y)));
    }
}

public class DogrulayiciTestleri
{
    private static EpikrizIcerik Degistir(EpikrizIcerik i, string bolum, Func<List<Cumle>, List<Cumle>> f) =>
        new(i.Bolumler.Select(b => b.Kod == bolum ? b with { Cumleler = f(b.Cumleler) } : b).ToList());

    [Fact]
    public void Kaynakta_olmayan_sayi_makine_cumlesinde_hata_hekim_cumlesinde_uyari()
    {
        var y = Ornek.Dosya();
        var i = KuralUretici.Uret(y);
        var uydurma = Degistir(i, "LAB", c => [new Cumle("Glukoz başvuruda 520 mg/dL idi.", ["lab:1"], Uretici.Claude)]);
        Assert.Contains(Ornek.Denetle(y, uydurma), b => b is { Kod: "SAYI_DESTEKSIZ", Seviye: Seviye.Hata, Bolum: "LAB", Cumle: 0 });
        var hekim = Degistir(i, "LAB", c => [new Cumle("Glukoz başvuruda 520 mg/dL idi.", ["lab:1"], Uretici.Hekim)]);
        Assert.Contains(Ornek.Denetle(y, hekim), b => b is { Kod: "SAYI_DESTEKSIZ", Seviye: Seviye.Uyari });
    }

    [Theory]
    [InlineData("38,2", true)]
    [InlineData("38.2", true)]
    [InlineData("38,3", false)]
    public void Ondalik_ayirici_fark_etmez(string deger, bool gecerli)
    {
        var y = Ornek.Dosya();
        var i = Degistir(KuralUretici.Uret(y), "OYKU", c => [new Cumle($"Başvuruda ateş {deger} °C idi.", ["vital:1"], Uretici.Claude)]);
        Assert.Equal(gecerli, !Ornek.Denetle(y, i).Any(b => b.Kod == "SAYI_DESTEKSIZ"));
    }

    [Fact]
    public void Tarih_ve_saat_sayi_sayilmaz() =>
        Assert.Equal([118m], Metin.Sayilar("10.11.2026 14:20'de nabız 118, 11.11 tarihinde SpO2 normal"));

    [Fact]
    public void Kaynaksiz_ve_gecersiz_atif()
    {
        var y = Ornek.Dosya();
        var i = Degistir(KuralUretici.Uret(y), "SEYIR", c => [.. c, new Cumle("Komplikasyon gelişmedi.", [], Uretici.Claude), new Cumle("EKG normaldi.", ["islem:99"], Uretici.Claude)]);
        var b = Ornek.Denetle(y, i);
        Assert.Contains(b, x => x is { Kod: "KAYNAKSIZ_CUMLE", Seviye: Seviye.Hata });
        Assert.Contains(b, x => x is { Kod: "GECERSIZ_KAYNAK", Seviye: Seviye.Hata });
    }

    [Fact]
    public void Taburcu_ilaci_eksik_veya_kesilmis_ilac_listede()
    {
        var y = Ornek.Dosya();
        var eksik = Degistir(KuralUretici.Uret(y), "ILAC", c => c.Take(1).ToList());
        Assert.Single(Ornek.Denetle(y, eksik), b => b is { Kod: "ILAC_EKSIK", Seviye: Seviye.Hata });
        var kesilmis = Degistir(KuralUretici.Uret(y), "ILAC", c => [.. c, new Cumle("İnsülin infüzyonu.", ["order:1"])]);
        Assert.Contains(Ornek.Denetle(y, kesilmis), b => b.Kod == "ILAC_KESILMIS");
    }

    [Fact]
    public void Anormal_son_lab_atlanirsa_uyari()
    {
        var y = Ornek.Dosya();
        var i = Degistir(KuralUretici.Uret(y), "LAB", c => c.Where(x => !x.Metin.StartsWith("Potasyum")).ToList());
        Assert.Contains(Ornek.Denetle(y, i), b => b is { Kod: "ANORMAL_LAB_ATLANMIS", Kaynak: "lab:4" });
    }

    [Fact]
    public void Notlardan_icd_onerisi_ve_kodlu_tani_tekrar_onerilmez()
    {
        var y = Ornek.Dosya();
        var b = Ornek.Denetle(y, KuralUretici.Uret(y));
        Assert.Contains(b, x => x is { Kod: "ICD_ONERI", Oneri: "E87.6", Kaynak: "not:2" });
        Assert.DoesNotContain(b, x => x is { Kod: "ICD_ONERI", Oneri: "E11.1" });
    }

    [Fact]
    public void Kesin_tani_yoksa_ve_yatan_hastada_onay_engeli()
    {
        var y = Ornek.Dosya(taburcu: false, kesinTani: false);
        var b = Ornek.Denetle(y, KuralUretici.Uret(y));
        Assert.Contains(b, x => x is { Kod: "KESIN_TANI_YOK", Seviye: Seviye.Hata });
        Assert.Contains(b, x => x is { Kod: "TABURCU_OLMADI", Seviye: Seviye.Hata });
    }

    [Fact]
    public void Oneri_yoksa_bolum_eksik_uyarisi()
    {
        var y = Ornek.Dosya(oneri: false);
        Assert.Contains(Ornek.Denetle(y, KuralUretici.Uret(y)), b => b is { Kod: "EKSIK_BOLUM", Bolum: "ONERI", Seviye: Seviye.Uyari });
    }

    [Fact]
    public void Degisim_orani_kural_taslagina_gore()
    {
        var k = KuralUretici.Uret(Ornek.Dosya());
        Assert.Equal(0m, EpikrizServisi.DegisimOrani(k, k));
        var n = k.TumCumleler.Count();
        var bir = Degistir(k, "SEYIR", c => [.. c, new Cumle("Ek cümle.", [], Uretici.Hekim)]);
        Assert.Equal(Math.Round(1m / (2 * n + 1), 4), EpikrizServisi.DegisimOrani(k, bir));
    }

    [Fact]
    public void Bilinmeyen_bolum_reddedilir() =>
        Assert.Equal("BILINMEYEN_BOLUM", Assert.Throws<IslemHatasi>(() => Bolumler.Normallestir([new Bolum("XYZ", "", [])])).Kod);
}

public class ClaudeCiktisiTestleri
{
    [Fact]
    public void Yapilandirilmis_cikti_cozumlenir_ve_ayni_dogrulamadan_gecer()
    {
        var y = Ornek.Dosya();
        const string json = """
            {"bolumler":[
              {"kod":"TANI","cumleler":[{"metin":"Kesin tanı: Tip 2 diyabet, ketoasidoz ile (E11.1).","kaynaklar":["tani:1"]}]},
              {"kod":"LAB","cumleler":[{"metin":"Glukoz 486 mg/dL'den 142 mg/dL'ye geriledi.","kaynaklar":["lab:1","lab:2"]},
                                       {"metin":"Potasyum en düşük 2,9 mmol/L ölçüldü.","kaynaklar":["lab:4"]}]}]}
            """;
        var i = ClaudeUretici.Cozumle(json);
        Assert.Equal(Bolumler.Liste.Length, i.Bolumler.Count);
        Assert.All(i.TumCumleler, c => Assert.Equal(Uretici.Claude, c.Yazan));
        var b = Ornek.Denetle(y, i);
        var uydurma = Assert.Single(b, x => x.Kod == "SAYI_DESTEKSIZ");
        Assert.Equal(("LAB", 1, Seviye.Hata), (uydurma.Bolum, uydurma.Cumle, uydurma.Seviye));
        Assert.Contains(b, x => x is { Kod: "EKSIK_BOLUM", Bolum: "YATIS" });
    }

    [Theory]
    [InlineData("bu json değil")]
    [InlineData("""{"baska":1}""")]
    public void Bozuk_cikti_reddedilir(string json) =>
        Assert.Equal("CLAUDE_BICIM", Assert.Throws<IslemHatasi>(() => ClaudeUretici.Cozumle(json)).Kod);
}
