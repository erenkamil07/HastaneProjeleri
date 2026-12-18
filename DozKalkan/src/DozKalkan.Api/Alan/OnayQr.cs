using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DozKalkan.Api.Alan;

public sealed record OnayQrIcerigi(int KullaniciId, long Dilim, string Imza);

public enum OnayQrDurumu { Gecerli, Bicimsiz, ImzaHatali, SuresiGecmis, Gelecekten }

/// <summary>
/// Yüksek riskli ilaçta ikinci hemşire onayı. İkinci hemşirenin telefonu 30 saniyelik dilimlerle dönen bir QR
/// gösterir: <c>DKO1.{kullaniciId}.{dilim}.{imza}</c>. İmza, kullanıcıya girişte verilen gizli anahtarla
/// HMAC-SHA256'dır; telefon QR'ı internetsiz üretir, sunucu senkronda doğrular. Ekran görüntüsü ya da eski bir QR
/// bir dakikadan sonra işe yaramaz.
/// </summary>
public static class OnayQr
{
    public const string Onek = "DKO1";
    public const int DilimSaniye = 30;

    public static long Dilim(DateTimeOffset t) => t.ToUnixTimeSeconds() / DilimSaniye;

    public static string Imza(byte[] anahtar, int kullaniciId, long dilim)
    {
        var mesaj = Encoding.ASCII.GetBytes($"{Onek}.{kullaniciId}.{dilim}");
        return Convert.ToHexStringLower(HMACSHA256.HashData(anahtar, mesaj))[..16];
    }

    public static string Uret(byte[] anahtar, int kullaniciId, DateTimeOffset an)
    {
        var d = Dilim(an);
        return $"{Onek}.{kullaniciId}.{d}.{Imza(anahtar, kullaniciId, d)}";
    }

    public static OnayQrIcerigi? Coz(string? metin)
    {
        var p = (metin ?? "").Trim().Split('.');
        if (p.Length != 4 || p[0] != Onek) return null;
        if (!int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id)) return null;
        if (!long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out var dilim)) return null;
        if (p[3].Length != 16 || !p[3].All(Uri.IsHexDigit)) return null;
        return new OnayQrIcerigi(id, dilim, p[3].ToLowerInvariant());
    }

    /// <summary>
    /// QR, okunduğu andaki dilimin bir öncesi/sonrası içinde olmalı (saat kaymasına 30 sn tolerans). Okuma anı
    /// cihazın beyanıdır; bu yüzden QR'ın sunucu saatine göre gelecekten gelmesi ayrıca reddedilir.
    /// </summary>
    public static OnayQrDurumu Dogrula(OnayQrIcerigi qr, byte[] anahtar, DateTimeOffset okumaAni, DateTimeOffset sunucuAni)
    {
        var beklenen = Encoding.ASCII.GetBytes(Imza(anahtar, qr.KullaniciId, qr.Dilim));
        if (!CryptographicOperations.FixedTimeEquals(beklenen, Encoding.ASCII.GetBytes(qr.Imza))) return OnayQrDurumu.ImzaHatali;
        if (qr.Dilim > Dilim(sunucuAni) + 1) return OnayQrDurumu.Gelecekten;
        if (Math.Abs(qr.Dilim - Dilim(okumaAni)) > 1) return OnayQrDurumu.SuresiGecmis;
        return OnayQrDurumu.Gecerli;
    }
}
