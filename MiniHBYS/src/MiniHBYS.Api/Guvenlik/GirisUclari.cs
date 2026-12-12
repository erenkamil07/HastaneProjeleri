using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiniHBYS.Api.Veri;

namespace MiniHBYS.Api.Guvenlik;

public static class GirisUclari
{
    public static void MapGirisUclari(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth").WithTags("Giriş");

        g.MapPost("/giris", async (GirisIstegi istek, GirisServisi giris, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(istek.KullaniciAdi) || string.IsNullOrEmpty(istek.Sifre))
                return Results.Problem("Kullanıcı adı ve şifre zorunlu.", statusCode: 400);

            var (durum, cevap) = await giris.GirisAsync(istek with { KullaniciAdi = istek.KullaniciAdi.Trim().ToLowerInvariant() }, ct);
            return durum switch
            {
                GirisServisi.Durum.Basarili => Results.Ok(cevap),
                GirisServisi.Durum.Kilitli => Results.Problem(
                    $"Çok sayıda hatalı deneme nedeniyle hesap {GirisServisi.KilitSuresi.TotalMinutes:0} dakika kilitlendi.",
                    statusCode: StatusCodes.Status423Locked, title: "Hesap kilitli"),
                GirisServisi.Durum.Pasif => Results.Problem("Hesap pasif. Sistem yöneticisine başvurun.",
                    statusCode: StatusCodes.Status403Forbidden, title: "Hesap pasif"),
                _ => Results.Problem("Kullanıcı adı veya şifre hatalı.",
                    statusCode: StatusCodes.Status401Unauthorized, title: "Giriş başarısız"),
            };
        }).AllowAnonymous();

        g.MapGet("/ben", (ClaimsPrincipal u) => new
        {
            KullaniciAdi = u.Identity!.Name,
            AdSoyad = u.FindFirstValue(Talepler.AdSoyad),
            Rol = u.FindFirstValue(ClaimTypes.Role),
            HekimId = u.HekimId(),
        });
    }
}

/// <summary>
/// Klinik uçlarda hekim sahipliği: hekim yalnızca kendisine atanmış başvurunun kaydını değiştirebilir.
/// Rota değerinden başvuruyu ("id") veya istemi ("istemId") bulur, başvurunun hekimiyle token'daki hekim_id'yi karşılaştırır.
/// Başka hekimin başvurusuna yazma denemesi 403 döner ve denetim loguna düşer.
/// </summary>
public sealed class HekimSahiplikFiltresi : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var http = ctx.HttpContext;
        var db = http.RequestServices.GetRequiredService<HbysDbContext>();
        var rota = http.Request.RouteValues;

        int? basvuruHekimi = null;
        if (rota.TryGetValue("istemId", out var ist) && int.TryParse(ist?.ToString(), out var istemId))
            basvuruHekimi = await (from i in db.HizmetIstemleri.IgnoreQueryFilters()
                                   join b in db.Basvurular on i.BasvuruId equals b.Id
                                   where i.Id == istemId
                                   select (int?)b.HekimId).FirstOrDefaultAsync();
        else if (rota.TryGetValue("id", out var bid) && int.TryParse(bid?.ToString(), out var basvuruId))
            basvuruHekimi = await db.Basvurular.Where(x => x.Id == basvuruId).Select(x => (int?)x.HekimId).FirstOrDefaultAsync();

        // Kayıt yoksa uç kendi 404'ünü döndürsün.
        if (basvuruHekimi is null) return await next(ctx);

        if (basvuruHekimi != http.User.HekimId())
        {
            var denetim = http.RequestServices.GetRequiredService<Servisler.DenetimServisi>();
            await denetim.YazAsync("YETKISIZ_ERISIM", "Endpoint", Kisalt(http.Request.Path.Value ?? "-"),
                new { http.Request.Method, BasvuruHekimi = basvuruHekimi });
            return Results.Problem("Bu başvuru size atanmamış; yalnızca kendi hastanızın kaydını değiştirebilirsiniz.",
                statusCode: StatusCodes.Status403Forbidden, title: "Yetkisiz");
        }
        return await next(ctx);
    }

    private static string Kisalt(string s) => s.Length <= 50 ? s : s[..50];
}
