using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using MiniEpikriz.Api.Guvenlik;
using MiniEpikriz.Api.Veri;

namespace MiniEpikriz.Api.Alan;

public sealed record SurumOzeti(int No, Uretici Uretici, string Olusturan, DateTime Zaman, int Hata, int Uyari, decimal DegisimOrani, string? Not, string Ozet);
public sealed record OlguGorunumu(string Tur, DateTime Zaman, string Etiket);
public sealed record EpikrizGorunumu(
    int Id, int YatisId, EpikrizDurumu Durum, int AktifSurum, string? Onaylayan, DateTime? OnayZamani,
    SurumOzeti Surum, EpikrizIcerik Icerik, List<Bulgu> Bulgular, Dictionary<string, OlguGorunumu> Olgular, List<SurumOzeti> Surumler, bool OnaylanabilirMi);

public sealed class EpikrizServisi(EpikrizDbContext db, ClaudeUretici claude, TimeProvider zaman)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<Yatis> YatisYukleAsync(int yatisId, ClaimsPrincipal u)
    {
        var y = await db.Yatislar.AsSplitQuery()
            .Include(x => x.Hasta).Include(x => x.Servis)
            .Include(x => x.Tanilar).ThenInclude(t => t.Icd)
            .Include(x => x.Labler).ThenInclude(l => l.Test)
            .Include(x => x.Vitaller).Include(x => x.Orderlar).Include(x => x.Notlar).Include(x => x.Islemler)
            .FirstOrDefaultAsync(x => x.Id == yatisId) ?? throw new IslemHatasi(404, "Yatış bulunamadı.");
        if (!u.ServiseErisebilir(y.ServisId)) throw new IslemHatasi(403, "Bu servise erişim yetkiniz yok.");
        return y;
    }

    private async Task<List<IcdKod>> KatalogAsync() => await db.IcdKodlari.AsNoTracking().ToListAsync();

    public static EpikrizIcerik Icerik(EpikrizSurum s) => JsonSerializer.Deserialize<EpikrizIcerik>(s.IcerikJson, Json)!;

    /// <summary>Kural taslağına göre değişmiş (birebir aynı olmayan) cümle oranı.</summary>
    public static decimal DegisimOrani(EpikrizIcerik kural, EpikrizIcerik yeni)
    {
        var temel = kural.TumCumleler.Select(c => c.Metin).ToHashSet();
        var tum = yeni.TumCumleler.Select(c => c.Metin).ToList();
        // (eklenen + silinen) / (yeni + kural) → 0: kural taslağı aynen, 1: tamamen yeniden yazılmış
        var degisen = tum.Count(m => !temel.Contains(m)) + temel.Count(t => !tum.Contains(t));
        return tum.Count + temel.Count == 0 ? 0 : Math.Round((decimal)degisen / (tum.Count + temel.Count), 4);
    }

    private EpikrizSurum SurumOlustur(Epikriz e, Yatis y, EpikrizIcerik icerik, Uretici uretici, string kullanici, List<Bulgu> bulgular, string? not)
    {
        var json = JsonSerializer.Serialize(icerik, Json);
        var s = new EpikrizSurum
        {
            SurumNo = e.AktifSurum + 1, Uretici = uretici, Olusturan = kullanici, Zaman = zaman.GetUtcNow().UtcDateTime,
            IcerikJson = json, Ozet = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json))),
            HataSayisi = bulgular.Count(b => b.Seviye == Seviye.Hata), UyariSayisi = bulgular.Count(b => b.Seviye == Seviye.Uyari),
            DegisimOrani = DegisimOrani(KuralUretici.Uret(y), icerik), Not = not,
            Bulgular = bulgular.Select(b => new SurumBulgu { Kod = b.Kod, Seviye = b.Seviye, Bolum = b.Bolum }).ToList(),
        };
        e.Surumler.Add(s);
        e.AktifSurum = s.SurumNo;
        return s;
    }

    public async Task<int> UretAsync(int yatisId, Uretici tur, ClaimsPrincipal u, CancellationToken ct = default)
    {
        var y = await YatisYukleAsync(yatisId, u);
        var e = await db.Epikrizler.FirstOrDefaultAsync(x => x.YatisId == yatisId, ct);
        if (e?.Durum == EpikrizDurumu.Onaylandi) throw new IslemHatasi(409, "Onaylı epikriz yeniden üretilemez; önce onayı geri alın.", "ONAYLI");
        if (e is null) db.Epikrizler.Add(e = new Epikriz { YatisId = yatisId, Durum = EpikrizDurumu.Taslak });

        var olgular = OlguKatalogu.Kur(y);
        var icerik = tur switch
        {
            Uretici.Kural => KuralUretici.Uret(y),
            Uretici.Claude => await claude.UretAsync(y, olgular, ct),
            _ => throw new IslemHatasi(400, "Üretici Kural veya Claude olmalı."),
        };
        SurumOlustur(e, y, icerik, tur, u.Ad(), Dogrulayici.Denetle(y, icerik, olgular, await KatalogAsync()), null);
        await KaydetAsync();
        return e.Id;
    }

    public async Task DuzenleAsync(int epikrizId, int surumNo, List<Bolum> bolumler, ClaimsPrincipal u)
    {
        var e = await db.Epikrizler.Include(x => x.Surumler.Where(s => s.SurumNo == surumNo)).FirstOrDefaultAsync(x => x.Id == epikrizId)
                ?? throw new IslemHatasi(404, "Epikriz bulunamadı.");
        var y = await YatisYukleAsync(e.YatisId, u);
        if (e.Durum == EpikrizDurumu.Onaylandi) throw new IslemHatasi(409, "Onaylı epikriz düzenlenemez.", "ONAYLI");
        if (e.AktifSurum != surumNo) throw new IslemHatasi(409, $"Taslak siz düzenlerken değişti (güncel sürüm {e.AktifSurum}). Sayfayı yenileyin.", "ESZAMANLI");

        var onceki = Icerik(e.Surumler.Single(x => x.SurumNo == surumNo));
        // Yazarı istemciye bırakma: önceki sürümde birebir bulunan cümle yazarını ve kaynaklarını korur, diğerleri hekim cümlesidir.
        var eski = onceki.TumCumleler.GroupBy(c => c.Metin).ToDictionary(g => g.Key, g => g.First());
        var yeni = Bolumler.Normallestir(bolumler.Select(b => b with
        {
            Cumleler = (b.Cumleler ?? []).Select(c => eski.TryGetValue((c.Metin ?? "").Trim(), out var o)
                ? o : new Cumle(c.Metin ?? "", (c.Kaynaklar ?? []).Distinct().ToList(), Uretici.Hekim)).ToList(),
        }));
        if (JsonSerializer.Serialize(yeni, Json) == JsonSerializer.Serialize(onceki, Json))
            throw new IslemHatasi(400, "Değişiklik yok.", "DEGISIKLIK_YOK");

        var olgular = OlguKatalogu.Kur(y);
        SurumOlustur(e, y, yeni, Uretici.Hekim, u.Ad(), Dogrulayici.Denetle(y, yeni, olgular, await KatalogAsync()), null);
        await KaydetAsync();
    }

    public async Task OnaylaAsync(int epikrizId, int surumNo, ClaimsPrincipal u)
    {
        var e = await db.Epikrizler.Include(x => x.Surumler.Where(s => s.SurumNo == surumNo)).FirstOrDefaultAsync(x => x.Id == epikrizId)
                ?? throw new IslemHatasi(404, "Epikriz bulunamadı.");
        var y = await YatisYukleAsync(e.YatisId, u);
        if (e.Durum == EpikrizDurumu.Onaylandi) throw new IslemHatasi(409, "Epikriz zaten onaylı.", "ONAYLI");
        if (e.AktifSurum != surumNo) throw new IslemHatasi(409, $"Onaylamak istediğiniz sürüm güncel değil (güncel sürüm {e.AktifSurum}).", "ESZAMANLI");

        // Dosya taslaktan sonra değişmiş olabilir (yeni lab, taburcu): bulguları onay anında yeniden hesapla.
        var hatalar = Dogrulayici.Denetle(y, Icerik(e.Surumler.Single(x => x.SurumNo == surumNo)), OlguKatalogu.Kur(y), await KatalogAsync()).Where(b => b.Seviye == Seviye.Hata).ToList();
        if (hatalar.Count > 0) throw new IslemHatasi(422, $"{hatalar.Count} hata giderilmeden epikriz onaylanamaz.", "ONAY_ENGELI", hatalar);

        e.Durum = EpikrizDurumu.Onaylandi;
        e.Onaylayan = u.Ad();
        e.OnayZamani = zaman.GetUtcNow().UtcDateTime;
        await KaydetAsync();
    }

    public async Task OnayGeriAlAsync(int epikrizId, string gerekce, ClaimsPrincipal u)
    {
        if (string.IsNullOrWhiteSpace(gerekce) || gerekce.Trim().Length < 10) throw new IslemHatasi(400, "Gerekçe en az 10 karakter olmalı.", "GEREKCE");
        var e = await db.Epikrizler.FirstOrDefaultAsync(x => x.Id == epikrizId) ?? throw new IslemHatasi(404, "Epikriz bulunamadı.");
        await db.Entry(e).Collection(x => x.Surumler).Query().Where(s => s.SurumNo == e.AktifSurum).LoadAsync();
        var y = await YatisYukleAsync(e.YatisId, u);
        if (e.Durum != EpikrizDurumu.Onaylandi) throw new IslemHatasi(409, "Epikriz onaylı değil.", "ONAYSIZ");

        // Onaylı sürüm değişmeden kalır; aynı içerikle yeni taslak sürüm açılır ve gerekçe kaydedilir.
        var icerik = Icerik(e.Surumler.Single(x => x.SurumNo == e.AktifSurum));
        e.Durum = EpikrizDurumu.Taslak;
        e.Onaylayan = null;
        e.OnayZamani = null;
        SurumOlustur(e, y, icerik, Uretici.Hekim, u.Ad(), Dogrulayici.Denetle(y, icerik, OlguKatalogu.Kur(y), await KatalogAsync()),
            $"Onay geri alındı: {gerekce.Trim()}");
        await KaydetAsync();
    }

    public async Task<EpikrizGorunumu?> GorunumAsync(int yatisId, ClaimsPrincipal u, int? surumNo = null)
    {
        var y = await YatisYukleAsync(yatisId, u);
        var e = await db.Epikrizler.AsNoTracking().Include(x => x.Surumler).FirstOrDefaultAsync(x => x.YatisId == yatisId);
        if (e is null) return null;
        var s = e.Surumler.FirstOrDefault(x => x.SurumNo == (surumNo ?? e.AktifSurum)) ?? throw new IslemHatasi(404, "Sürüm bulunamadı.");
        var icerik = Icerik(s);
        var olgular = OlguKatalogu.Kur(y);
        var bulgular = Dogrulayici.Denetle(y, icerik, olgular, await KatalogAsync());
        static SurumOzeti Oz(EpikrizSurum x) => new(x.SurumNo, x.Uretici, x.Olusturan, x.Zaman, x.HataSayisi, x.UyariSayisi, x.DegisimOrani, x.Not, x.Ozet);
        return new EpikrizGorunumu(e.Id, e.YatisId, e.Durum, e.AktifSurum, e.Onaylayan, e.OnayZamani, Oz(s), icerik, bulgular,
            olgular.ToDictionary(k => k.Key, k => new OlguGorunumu(k.Value.Tur, k.Value.Zaman, k.Value.Etiket)),
            e.Surumler.OrderByDescending(x => x.SurumNo).Select(Oz).ToList(),
            e.Durum == EpikrizDurumu.Taslak && s.SurumNo == e.AktifSurum && bulgular.All(b => b.Seviye != Seviye.Hata) && u.IsInRole(Roller.Hekim));
    }

    private async Task KaydetAsync()
    {
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { throw new IslemHatasi(409, "Epikriz başka bir kullanıcı tarafından değiştirildi. Sayfayı yenileyin.", "ESZAMANLI"); }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_EpikrizSurum_EpikrizId_SurumNo") == true
                                           || ex.InnerException?.Message.Contains("IX_Epikriz_YatisId") == true)
        { throw new IslemHatasi(409, "Aynı anda başka bir kayıt yapıldı. Sayfayı yenileyin.", "ESZAMANLI"); }
    }
}
