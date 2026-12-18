using System.Security.Cryptography;
using System.Text;
using DozKalkan.Api.Veri;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DozKalkan.Api.Alan;

public sealed class IslemHatasi(int durum, string mesaj, string? kod = null, object? ek = null) : Exception(mesaj)
{
    public int Durum { get; } = durum;
    public string? Kod { get; } = kod;
    public object? Ek { get; } = ek;
}

/// <summary>Telefondan gelen ham olay. Sunucu taramaları (bileklik, karekod, onay QR) kendisi yeniden çözer.</summary>
public sealed record UygulamaOlayi(
    Guid Id,
    int PlanliDozId,
    int OrderSurum,
    string BileklikKodu,
    string Karekod,
    string? OnayQr,
    string CihazId,
    long CihazSira,
    DateTimeOffset CihazZamani,
    string? Gerekce);

public sealed record OlaySonucu(
    Guid Id,
    UygulamaSonucu Sonuc,
    string? Neden,
    string? Aciklama,
    DateTimeOffset SunucuZamani,
    bool Tekrar,
    IReadOnlyList<Kontrol>? Kontroller = null,
    string? Ozet = null);

/// <summary>Tek süreçlik dağıtım için yazma kilidi: hash zinciri ve "tek kabul" kararı sırayla verilir.</summary>
public sealed class YazmaKilidi
{
    public SemaphoreSlim Kilit { get; } = new(1, 1);
}

/// <summary>
/// Başucu uygulamalarını kaydeder. İki kanal var:
/// <list type="bullet">
/// <item><b>Anlık</b>: telefon çevrimiçi, hemşire "uygula"ya basıyor. Sorun varsa kayıt reddedilir, ilaç henüz
/// verilmemiştir; telefon engel ekranı gösterir.</item>
/// <item><b>Kuyruk</b>: telefon çevrimdışıyken uygulanmış, sonradan senkron ediliyor. İlaç zaten verilmiştir; sorun
/// varsa kayıt silinmez, karantinaya alınır ve inceleme kuyruğuna düşer.</item>
/// </list>
/// Cihaz saati beyan olarak saklanır ama "kim önce" kararını sunucu verir: aynı doz için ilk kabul edilen kayıt
/// sunucuya ilk ulaşandır, ikincisi mükerrer şüphesiyle karantinaya gider.
/// </summary>
public sealed class UygulamaServisi(DozDbContext db, TimeProvider zaman, YazmaKilidi kilit, ILogger<UygulamaServisi> log)
{
    /// <summary>Cihaz saati sunucunun bu kadar ilerisindeyse beyan şüphelidir.</summary>
    public static readonly TimeSpan SaatToleransi = TimeSpan.FromMinutes(2);

    public async Task<IReadOnlyList<OlaySonucu>> KaydetAsync(IReadOnlyList<UygulamaOlayi> olaylar, Kanal kanal, int hemsireId, CancellationToken ct = default)
    {
        if (olaylar.Count is 0 or > 200) throw new IslemHatasi(400, "Bir istekte 1–200 olay gönderilebilir.");
        var sonuclar = new List<OlaySonucu>(olaylar.Count);
        await kilit.Kilit.WaitAsync(ct);
        try
        {
            // Cihaz sırasına göre işle: aynı cihazın olayları ürettiği sırayla zincire girer.
            foreach (var o in olaylar.OrderBy(x => x.CihazId).ThenBy(x => x.CihazSira))
                sonuclar.Add(await TekOlayAsync(o, kanal, hemsireId, ct));
        }
        finally { kilit.Kilit.Release(); }
        return sonuclar;
    }

    private async Task<OlaySonucu> TekOlayAsync(UygulamaOlayi o, Kanal kanal, int hemsireId, CancellationToken ct)
    {
        var onceki = await db.Uygulamalar.AsNoTracking().FirstOrDefaultAsync(x => x.Id == o.Id, ct);
        if (onceki is not null)
        {
            if (onceki.HemsireId != hemsireId) throw new IslemHatasi(409, "Bu olay kimliği başka bir kullanıcıya ait.", "OLAY_CAKISMA");
            return new OlaySonucu(onceki.Id, onceki.Sonuc, onceki.Neden, onceki.NedenAciklama, onceki.SunucuZamani, Tekrar: true, Ozet: onceki.Ozet);
        }
        if (o.Id == Guid.Empty || string.IsNullOrWhiteSpace(o.CihazId)) throw new IslemHatasi(400, "Olay kimliği ve cihaz kimliği zorunlu.");

        var simdi = zaman.GetUtcNow();
        var doz = await db.PlanliDozlar.Include(d => d.Order).ThenInclude(x => x.Ilac).Include(d => d.Order).ThenInclude(x => x.Hasta)
            .FirstOrDefaultAsync(d => d.Id == o.PlanliDozId, ct)
            ?? throw new IslemHatasi(404, $"Planlı doz bulunamadı: {o.PlanliDozId}", "DOZ_YOK");
        var order = doz.Order;

        Karekod karekod;
        try { karekod = KarekodCozucu.Coz(o.Karekod); }
        catch (KarekodHatasi e) { throw new IslemHatasi(400, e.Message, "KAREKOD_HATALI"); }

        var bileklikHasta = await BileklikHastasiAsync(o.BileklikKodu, ct)
            ?? throw new IslemHatasi(400, "Bileklik tanınmadı.", "BILEKLIK_TANINMADI");

        // Anlık kanalda saat sunucunundur; kuyrukta uygulama anı cihazın beyanıdır (ama gelecekten olamaz).
        var uygulamaAni = kanal == Kanal.Anlik ? simdi : o.CihazZamani;
        var geriCagrili = karekod.LotNo is { } lot && await db.GeriCagirmalar.AnyAsync(g => g.Gtin == karekod.Gtin && g.LotNo == lot, ct);
        var denetim = BesDogruDenetcisi.Denetle(new DenetimGirdisi(
            Bilgi(bileklikHasta), Bilgi(order.Hasta), Bilgi(order), Bilgi(order.Ilac), karekod,
            doz.PlanlananZaman, uygulamaAni, geriCagrili, DozZatenUygulandi: false));

        var u = new Uygulama
        {
            Id = o.Id, PlanliDozId = doz.Id, OrderId = order.Id, OrderSurum = o.OrderSurum, HastaId = bileklikHasta.Id,
            Gtin = karekod.Gtin, SeriNo = karekod.SeriNo, LotNo = karekod.LotNo, Skt = karekod.Skt, Adet = denetim.Adet,
            HemsireId = hemsireId, CihazId = o.CihazId.Trim(), CihazSira = o.CihazSira, CihazZamani = o.CihazZamani,
            SunucuZamani = simdi, Kanal = kanal, Gerekce = string.IsNullOrWhiteSpace(o.Gerekce) ? null : o.Gerekce.Trim(),
        };

        var (neden, aciklama) = await SorunBulAsync(o, kanal, simdi, doz, order, denetim, u, ct);
        u.Sonuc = neden is null ? UygulamaSonucu.Kabul : kanal == Kanal.Anlik ? UygulamaSonucu.Reddedildi : UygulamaSonucu.Karantina;
        u.Neden = neden;
        u.NedenAciklama = aciklama;

        if (u.Sonuc == UygulamaSonucu.Kabul) doz.Durum = DozDurumu.Uygulandi;
        await ZincireEkleAsync(u, ct);
        db.Uygulamalar.Add(u);
        if (u.Sonuc == UygulamaSonucu.Karantina) IncelemeAc(u);

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (TekKabulIhlali(e))
        {
            // Kilit tek süreçte bunu önler; birden fazla API örneği çalışırsa veritabanı indeksi son sözü söyler.
            log.LogWarning("Tek kabul indeksi devreye girdi: doz {Doz}, olay {Olay}", doz.Id, u.Id);
            db.ChangeTracker.Clear();
            u.Sonuc = kanal == Kanal.Anlik ? UygulamaSonucu.Reddedildi : UygulamaSonucu.Karantina;
            u.Neden = kanal == Kanal.Anlik ? "ZATEN_UYGULANDI" : "MUKERRER";
            u.NedenAciklama = "Bu doz için aynı anda başka bir uygulama kabul edildi.";
            u.PlanliDoz = null!;
            await ZincireEkleAsync(u, ct);
            db.Uygulamalar.Add(u);
            if (u.Sonuc == UygulamaSonucu.Karantina) IncelemeAc(u);
            await db.SaveChangesAsync(ct);
        }

        return new OlaySonucu(u.Id, u.Sonuc, u.Neden, u.NedenAciklama, u.SunucuZamani, Tekrar: false, denetim.Kontroller, u.Ozet);
    }

    /// <summary>İlk bulunan sorun kaydın kaderini belirler; sıra önemlidir (en ağır klinik anlam önce).</summary>
    private async Task<(string? Neden, string? Aciklama)> SorunBulAsync(UygulamaOlayi o, Kanal kanal, DateTimeOffset simdi,
        PlanliDoz doz, Order order, DenetimSonucu denetim, Uygulama u, CancellationToken ct)
    {
        if (kanal == Kanal.Kuyruk && o.CihazZamani > simdi + SaatToleransi)
            return ("SAAT_SUPHELI", $"Cihaz saati sunucudan {(o.CihazZamani - simdi).TotalMinutes:0} dk ileride.");

        if (o.OrderSurum != order.Surum)
        {
            var yeni = order.Durum == OrderDurumu.Iptal ? "order iptal edildi" : $"güncel order {order.Doz:0.##} {order.DozBirim} {order.Yol}";
            return (kanal == Kanal.Anlik ? "ORDER_DEGISTI" : "ESKI_ORDER",
                $"Uygulama order sürüm {o.OrderSurum} ile yapıldı; hekim sürüm {order.Surum} yayımladı ({yeni}).");
        }

        var kabul = await db.Uygulamalar.AsNoTracking().Include(x => x.Hemsire)
            .FirstOrDefaultAsync(x => x.PlanliDozId == doz.Id && x.Sonuc == UygulamaSonucu.Kabul, ct);
        if (kabul is not null)
        {
            var saat = kabul.CihazZamani.ToOffset(BesDogruDenetcisi.Turkiye).ToString("HH:mm");
            return (kanal == Kanal.Anlik ? "ZATEN_UYGULANDI" : "MUKERRER",
                $"Bu doz {saat}'te {kabul.Hemsire.AdSoyad} tarafından uygulandı (cihaz {kabul.CihazId}, sunucuya {kabul.SunucuZamani.ToOffset(BesDogruDenetcisi.Turkiye):HH:mm:ss}'de ulaştı).");
        }

        if (denetim.IlkEngel is { } engel)
            return (kanal == Kanal.Anlik ? engel.Kod : "SUNUCU_ENGEL", engel.Mesaj);

        if (denetim.CiftOnayGerekli)
        {
            var (ikinci, hata) = await IkinciOnayAsync(o, u.HemsireId, kanal == Kanal.Anlik ? simdi : o.CihazZamani, simdi, ct);
            if (hata is not null) return ("ONAY_GECERSIZ", hata);
            u.IkinciHemsireId = ikinci;
        }

        if (denetim.GerekceGerekli && u.Gerekce is null)
            return ("GEREKCE_GEREKLI", "Zaman penceresi dışındaki uygulama için gerekçe yazılmalı.");

        return (null, null);
    }

    private async Task<(int? Id, string? Hata)> IkinciOnayAsync(UygulamaOlayi o, int hemsireId, DateTimeOffset okumaAni, DateTimeOffset simdi, CancellationToken ct)
    {
        if (OnayQr.Coz(o.OnayQr) is not { } qr) return (null, "Yüksek riskli ilaç: ikinci hemşire onay QR'ı yok ya da biçimsiz.");
        if (qr.KullaniciId == hemsireId) return (null, "İkinci onay, uygulayan hemşireden farklı biri olmalı.");
        var ikinci = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == qr.KullaniciId, ct);
        if (ikinci is null || ikinci.Rol != Guvenlik.Roller.Hemsire) return (null, "Onay QR'ı bir hemşireye ait değil.");
        return OnayQr.Dogrula(qr, ikinci.OnayAnahtari, okumaAni, simdi) switch
        {
            OnayQrDurumu.Gecerli => (ikinci.Id, null),
            OnayQrDurumu.ImzaHatali => (null, "Onay QR'ının imzası geçersiz."),
            OnayQrDurumu.Gelecekten => (null, "Onay QR'ı sunucu saatine göre gelecekten."),
            OnayQrDurumu.SuresiGecmis => (null, "Onay QR'ının süresi dolmuş (30 sn'lik dilim dışında okunmuş)."),
            _ => (null, "Onay QR'ı okunamadı."),
        };
    }

    private async Task<Hasta?> BileklikHastasiAsync(string? kod, CancellationToken ct)
    {
        var k = (kod ?? "").Trim();
        if (!k.StartsWith("DKH:", StringComparison.Ordinal)) return null;
        var protokol = k[4..];
        return await db.Hastalar.AsNoTracking().FirstOrDefaultAsync(h => h.ProtokolNo == protokol, ct);
    }

    private void IncelemeAc(Uygulama u) => db.Incelemeler.Add(new Inceleme
    {
        UygulamaId = u.Id, Tur = u.Neden!, Aciklama = u.NedenAciklama ?? "", Durum = IncelemeDurumu.Acik, AcilisZamani = u.SunucuZamani,
    });

    /// <summary>Her kayıt bir öncekinin özetini taşır: geçmişte bir satır değişirse zincir kırılır.</summary>
    private async Task ZincireEkleAsync(Uygulama u, CancellationToken ct)
    {
        u.OncekiOzet = await db.Uygulamalar.AsNoTracking().OrderByDescending(x => x.SunucuZamani).ThenByDescending(x => x.Id)
            .Select(x => x.Ozet).FirstOrDefaultAsync(ct) ?? new string('0', 64);
        u.Ozet = Ozetle(u);
    }

    public static string Ozetle(Uygulama u)
    {
        var metin = string.Join('|', u.OncekiOzet, u.Id, u.PlanliDozId, u.OrderSurum, u.HastaId, u.Gtin, u.SeriNo, u.LotNo,
            u.HemsireId, u.IkinciHemsireId, u.CihazId, u.CihazSira, u.CihazZamani.ToUnixTimeMilliseconds(),
            u.SunucuZamani.ToUnixTimeMilliseconds(), u.Kanal, u.Sonuc, u.Neden, u.Gerekce);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(metin)));
    }

    private static bool TekKabulIhlali(DbUpdateException e) =>
        e.InnerException is SqlException { Number: 2601 or 2627 } s && s.Message.Contains("UX_Uygulama_TekKabul");

    public static HastaBilgi Bilgi(Hasta h) => new(h.Id, h.ProtokolNo, h.AdSoyad, h.AlerjiListesi);
    public static OrderBilgi Bilgi(Order o) => new(o.Id, o.HastaId, o.Surum, o.Doz, o.DozBirim, o.Yol, o.Durum == OrderDurumu.Iptal);
    public static IlacBilgi Bilgi(Ilac i) => new(i.Id, i.Gtin, i.Ad, i.EtkenMadde, i.Form, i.Kuvvet, i.KuvvetBirim, i.YolListesi, i.YuksekRiskli);
}
