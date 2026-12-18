using System.Security.Cryptography;
using DozKalkan.Api.Alan;
using DozKalkan.Api.Guvenlik;
using Microsoft.EntityFrameworkCore;

namespace DozKalkan.Api.Veri;

/// <summary>
/// Sentetik servis: Dahiliye 3. kat, 6 hasta, 8 ilaç. Dozlar sabit saatlere değil "şu an"a göre planlanır; böylece
/// demo her açılışta aynı hikâyeyi anlatır (zamanında, geç, kaçırılmış, yüksek riskli, alerji, bölünmüş doz).
/// Tüm kişiler ve ilaç GTIN'leri uydurmadır (GTIN'ler 869 önekli, kontrol basamağı geçerli).
/// </summary>
public sealed class BaslangicVerisi(DozDbContext db, TimeProvider zaman)
{
    public const string DemoSifre = "Demo123!";

    public async Task YukleAsync()
    {
        if (await db.Kullanicilar.AnyAsync()) return;
        Kullanicilar();
        var ilac = Ilaclar();
        var hasta = Hastalar();
        await db.SaveChangesAsync();
        GeriCagirmalar(ilac);
        Orderlar(hasta, ilac);
        await db.SaveChangesAsync();
        await DozlariPlanlaAsync();
    }

    /// <summary>Demo sıfırlama: uygulamaları ve incelemeleri siler, order'ları ilk sürüme döndürür, dozları yeniden planlar.</summary>
    public async Task SifirlaAsync()
    {
        await db.Incelemeler.ExecuteDeleteAsync();
        await db.Uygulamalar.ExecuteDeleteAsync();
        await db.PlanliDozlar.ExecuteDeleteAsync();
        await db.OrderSurumleri.Where(s => s.Surum > 1).ExecuteDeleteAsync();
        foreach (var s in await db.OrderSurumleri.ToListAsync())
            await db.Orderlar.Where(o => o.Id == s.OrderId).ExecuteUpdateAsync(u => u
                .SetProperty(o => o.Doz, s.Doz).SetProperty(o => o.Yol, s.Yol).SetProperty(o => o.Durum, s.Durum)
                .SetProperty(o => o.Surum, 1).SetProperty(o => o.HekimAdi, s.HekimAdi));
        await DozlariPlanlaAsync();
    }

    private void Kullanicilar()
    {
        foreach (var (ad, adSoyad, rol) in new[]
        {
            ("elif", "Elif Aydın", Roller.Hemsire),
            ("burak", "Burak Koç", Roller.Hemsire),
            ("murat", "Dr. Murat Öztürk", Roller.Hekim),
            ("sevgi", "Sevgi Yıldız", Roller.Sorumlu),
        })
        {
            var k = new Kullanici { KullaniciAdi = ad, AdSoyad = adSoyad, Rol = rol, OnayAnahtari = rol == Roller.Hemsire ? RandomNumberGenerator.GetBytes(32) : [] };
            k.SifreHash = GirisUclari.Hashle(k, DemoSifre);
            db.Kullanicilar.Add(k);
        }
    }

    private Dictionary<string, Ilac> Ilaclar()
    {
        Ilac Yeni(string kod, string gtin13, string ad, string etken, string form, decimal kuvvet, string birim, string yollar, string? risk = null) =>
            new() { Gtin = KarekodCozucu.GtinTamamla(gtin13), Ad = ad, EtkenMadde = etken, Form = form, Kuvvet = kuvvet, KuvvetBirim = birim,
                UygunYollar = yollar, YuksekRiskli = risk is not null, YuksekRiskNedeni = risk };
        var liste = new Dictionary<string, Ilac>
        {
            ["parasetamol"] = Yeni("parasetamol", "8690000100015", "Parasetamol 500 mg tablet", "Parasetamol", "Tablet", 500, "mg", "PO"),
            ["metamizol"] = Yeni("metamizol", "8690000100022", "Metamizol sodyum 1 g/2 ml ampul", "Metamizol", "Ampul", 1000, "mg", "IV,IM"),
            ["insulin"] = Yeni("insulin", "8690000100039", "İnsülin lispro 100 IU/ml kalem", "İnsülin lispro", "Kalem", 300, "IU", "SC", "İnsülin: hipoglisemi riski"),
            ["enoksaparin"] = Yeni("enoksaparin", "8690000100046", "Enoksaparin 40 mg/0,4 ml enjektör", "Enoksaparin", "Enjektor", 40, "mg", "SC", "Antikoagülan: kanama riski"),
            ["kcl"] = Yeni("kcl", "8690000100053", "Potasyum klorür %7,5 10 ml ampul", "Potasyum klorür", "Ampul", 10, "mEq", "IV", "Konsantre elektrolit: aritmi riski"),
            ["seftriakson"] = Yeni("seftriakson", "8690000100060", "Seftriakson 1 g flakon", "Seftriakson", "Flakon", 1000, "mg", "IV,IM"),
            ["pantoprazol"] = Yeni("pantoprazol", "8690000100077", "Pantoprazol 40 mg flakon", "Pantoprazol", "Flakon", 40, "mg", "IV"),
            ["metoprolol"] = Yeni("metoprolol", "8690000100084", "Metoprolol 50 mg tablet", "Metoprolol", "Tablet", 50, "mg", "PO"),
        };
        db.Ilaclar.AddRange(liste.Values);
        return liste;
    }

    private Dictionary<string, Hasta> Hastalar()
    {
        var liste = new Dictionary<string, Hasta>
        {
            ["ayse"] = new() { ProtokolNo = "2026120401", AdSoyad = "Ayşe Yılmaz", DogumTarihi = new(1954, 3, 12), Cinsiyet = "K", Yatak = "301-1", KiloKg = 68, Tani = "Tip 2 DM, toplum kökenli pnömoni" },
            ["mehmet"] = new() { ProtokolNo = "2026120402", AdSoyad = "Mehmet Kaya", DogumTarihi = new(1961, 8, 2), Cinsiyet = "E", Yatak = "301-2", KiloKg = 84, Tani = "Atriyal fibrilasyon, immobilizasyon" },
            ["fatma"] = new() { ProtokolNo = "2026120403", AdSoyad = "Fatma Demir", DogumTarihi = new(1968, 11, 23), Cinsiyet = "K", Yatak = "302-1", KiloKg = 61, Alerjiler = "Metamizol", Tani = "Akut pankreatit" },
            ["ali"] = new() { ProtokolNo = "2026120404", AdSoyad = "Ali Çelik", DogumTarihi = new(1979, 1, 5), Cinsiyet = "E", Yatak = "302-2", KiloKg = 77, Tani = "Hipokalemi, gastroenterit" },
            ["zeynep"] = new() { ProtokolNo = "2026120405", AdSoyad = "Zeynep Arslan", DogumTarihi = new(1992, 6, 17), Cinsiyet = "K", Yatak = "303-1", KiloKg = 58, Alerjiler = "Penisilin", Tani = "Piyelonefrit" },
            ["hasan"] = new() { ProtokolNo = "2026120406", AdSoyad = "Hasan Şahin", DogumTarihi = new(1945, 9, 30), Cinsiyet = "E", Yatak = "303-2", KiloKg = 70, Tani = "Kalp yetmezliği, üst GİS kanama öyküsü" },
        };
        db.Hastalar.AddRange(liste.Values);
        return liste;
    }

    private void GeriCagirmalar(Dictionary<string, Ilac> ilac) =>
        db.GeriCagirmalar.Add(new GeriCagirma
        {
            Gtin = ilac["seftriakson"].Gtin, LotNo = Etiketler.GeriCagrilanLot, Neden = "Partikül kontaminasyonu şüphesi (örnek duyuru)",
            Tarih = zaman.GetUtcNow().AddDays(-3),
        });

    /// <summary>Order tanımları ve ilk dozun "şu an"a göre dakika farkı.</summary>
    public static readonly (string Hasta, string Ilac, decimal Doz, string Birim, string Yol, int SiklikSaat, int IlkDozDk, string? Not)[] OrderTanimlari =
    [
        ("ayse", "insulin", 6, "IU", "SC", 8, -5, "Yemek öncesi; KŞ < 70 ise uygulama, hekime bildir"),
        ("ayse", "seftriakson", 1000, "mg", "IV", 12, 20, null),
        ("mehmet", "enoksaparin", 40, "mg", "SC", 24, 10, "Trombosit takibi"),
        ("mehmet", "metoprolol", 50, "mg", "PO", 12, -40, "Nabız < 55 ise uygulama"),
        ("fatma", "metamizol", 1000, "mg", "IV", 8, 0, null),
        ("fatma", "pantoprazol", 40, "mg", "IV", 24, 60, null),
        ("ali", "kcl", 10, "mEq", "IV", 12, 5, "En az 250 ml SF içinde, 1 saatte"),
        ("ali", "parasetamol", 1000, "mg", "PO", 8, -150, null),
        ("zeynep", "parasetamol", 500, "mg", "PO", 8, -15, null),
        ("zeynep", "seftriakson", 1000, "mg", "IV", 24, 120, null),
        ("hasan", "pantoprazol", 40, "mg", "IV", 24, -90, null),
        ("hasan", "metoprolol", 25, "mg", "PO", 12, 15, null),
    ];

    private void Orderlar(Dictionary<string, Hasta> hasta, Dictionary<string, Ilac> ilac)
    {
        var simdi = zaman.GetUtcNow();
        foreach (var t in OrderTanimlari)
        {
            var o = new Order
            {
                Hasta = hasta[t.Hasta], Ilac = ilac[t.Ilac], Doz = t.Doz, DozBirim = t.Birim, Yol = t.Yol, SiklikSaat = t.SiklikSaat,
                HekimAdi = "Dr. Murat Öztürk", Not = t.Not, Durum = OrderDurumu.Aktif, Surum = 1, GuncellemeZamani = simdi,
            };
            db.Orderlar.Add(o);
        }
    }

    private async Task DozlariPlanlaAsync()
    {
        var simdi = zaman.GetUtcNow();
        // 5 dakikaya yuvarla: "Planlanan 14:35" gibi okunur saatler.
        var taban = new DateTimeOffset(simdi.Ticks - simdi.Ticks % TimeSpan.FromMinutes(5).Ticks, TimeSpan.Zero);
        var orderlar = await db.Orderlar.Include(o => o.Hasta).Include(o => o.Ilac).OrderBy(o => o.Id).ToListAsync();
        if (!await db.OrderSurumleri.AnyAsync())
            db.OrderSurumleri.AddRange(orderlar.Select(o => new OrderSurumu
            {
                OrderId = o.Id, Surum = 1, Doz = o.Doz, DozBirim = o.DozBirim, Yol = o.Yol, Durum = o.Durum, HekimAdi = o.HekimAdi, Zaman = simdi,
            }));
        for (var i = 0; i < orderlar.Count && i < OrderTanimlari.Length; i++)
        {
            var t = OrderTanimlari[i];
            for (var z = taban.AddMinutes(t.IlkDozDk); z < simdi.AddHours(24); z = z.AddHours(t.SiklikSaat))
                db.PlanliDozlar.Add(new PlanliDoz { OrderId = orderlar[i].Id, PlanlananZaman = z, Durum = DozDurumu.Bekliyor });
        }
        await db.SaveChangesAsync();
    }
}

/// <summary>Basılabilir test etiketleri: hasta bileklikleri ve ilaç kutusu karekodları.</summary>
public static class Etiketler
{
    public const string GeriCagrilanLot = "SF24K07";
    public const string MiadiGecmisLot = "PR23E01";

    public sealed record IlacEtiketi(string Ilac, string Gtin, string LotNo, DateOnly Skt, string SeriNo, string Ham, string InsanOkunur, string Not);

    public static IEnumerable<IlacEtiketi> Ilaclar(IEnumerable<Ilac> ilaclar, DateOnly bugun)
    {
        foreach (var i in ilaclar.OrderBy(x => x.Id))
        {
            yield return Etiket(i, $"L{i.Id:00}A26", bugun.AddDays(420), $"{i.Id:00}00{bugun:MMdd}01", "Uygun kutu");
            if (i.Gtin == KarekodCozucu.GtinTamamla("8690000100060"))
                yield return Etiket(i, GeriCagrilanLot, bugun.AddDays(300), $"{i.Id:00}00{bugun:MMdd}66", "Geri çağrılmış parti");
            if (i.Gtin == KarekodCozucu.GtinTamamla("8690000100015"))
                yield return Etiket(i, MiadiGecmisLot, bugun.AddDays(-20), $"{i.Id:00}00{bugun:MMdd}77", "Miadı geçmiş");
        }
    }

    private static IlacEtiketi Etiket(Ilac i, string lot, DateOnly skt, string seri, string not)
    {
        var k = new Karekod(i.Gtin, seri, skt, lot, null);
        return new IlacEtiketi(i.Ad, i.Gtin, lot, skt, seri, KarekodCozucu.Olustur(i.Gtin, seri, skt, lot), k.InsanOkunur(), not);
    }
}
