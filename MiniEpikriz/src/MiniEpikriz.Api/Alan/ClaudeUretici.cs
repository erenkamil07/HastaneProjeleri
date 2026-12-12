using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using MiniEpikriz.Api.Veri;

namespace MiniEpikriz.Api.Alan;

public sealed class ClaudeAyarlari
{
    /// <summary>null: ANTHROPIC_API_KEY / ANTHROPIC_AUTH_TOKEN varsa açık. true/false: zorla.</summary>
    public bool? Etkin { get; set; }
    public string Model { get; set; } = "claude-opus-5-5";
    public int MaxTokens { get; set; } = 16000;
}

/// <summary>
/// İsteğe bağlı LLM üretici. Claude'a yalnızca anahtarlı olgular gider (hasta adı, protokol no gönderilmez);
/// yanıt yapılandırılmış çıktı (JSON şeması) ile alınır ve kural üreticiyle aynı doğrulamadan geçer.
/// </summary>
public sealed class ClaudeUretici(IOptions<ClaudeAyarlari> ayar, ILogger<ClaudeUretici> log)
{
    public bool Hazir => ayar.Value.Etkin ?? (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"))
                                             || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_AUTH_TOKEN")));
    public string Model => ayar.Value.Model;

    private const string Sistem = """
        Bir Türk hastanesinde yatan hastalar için epikriz (taburcu özeti) taslağı hazırlıyorsun. Taslağı sorumlu hekim
        okuyup düzeltecek ve onaylayacak; bu yüzden her ifadenin dosyadaki hangi kayda dayandığı görünür olmalı.

        Sana yatış dosyasındaki kayıtlar "olgular" listesi olarak, her biri bir anahtarla (ör. "lab:12", "order:4") verilir.
        - Yalnızca bu olgularda yazan bilgiyi kullan. Olgularda olmayan bulgu, tanı, değer, tarih veya öneri ekleme.
        - Her cümlenin "kaynaklar" alanına dayandığı olguların anahtarlarını yaz. Bir cümleyi hiçbir olguya bağlayamıyorsan o cümleyi yazma.
        - Sayısal değerleri olgulardaki gibi aktar; ondalık ayırıcı olarak virgül kullan (38,6). Tarihleri gg.aa biçiminde yaz.
        - Tıbbi Türkçe kullan, kısa ve düz cümleler kur. Yorum veya tavsiye üretme; öneriler bölümüne yalnızca notlardaki "Öneri:" kısmını aktar.
        - Bilgi olmayan bölümü boş bırak.
        """;

    private static readonly Dictionary<string, JsonElement> Sema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>($$"""
        {
          "type": "object", "additionalProperties": false, "required": ["bolumler"],
          "properties": { "bolumler": { "type": "array", "items": {
            "type": "object", "additionalProperties": false, "required": ["kod", "cumleler"],
            "properties": {
              "kod": { "type": "string", "enum": [{{string.Join(", ", Bolumler.Liste.Select(b => $"\"{b.Kod}\""))}}] },
              "cumleler": { "type": "array", "items": {
                "type": "object", "additionalProperties": false, "required": ["metin", "kaynaklar"],
                "properties": { "metin": { "type": "string" }, "kaynaklar": { "type": "array", "items": { "type": "string" } } } } } } } } }
        }
        """)!;

    internal static string KullaniciMesaji(Yatis y, IReadOnlyDictionary<string, Olgu> olgular) => JsonSerializer.Serialize(new
    {
        hasta = new { yas = OlguKatalogu.Yas(y.Hasta, y.YatisZamani), cinsiyet = y.Hasta.Cinsiyet == Cinsiyet.Kadin ? "kadın" : "erkek" },
        servis = y.Servis.Ad,
        bolumler = Bolumler.Liste.Select(b => new { kod = b.Kod, baslik = b.Baslik }),
        olgular = olgular.Values.OrderBy(o => o.Zaman).Select(o => new { anahtar = o.Anahtar, tur = o.Tur, zaman = o.Zaman.ToString("dd.MM HH:mm"), etiket = o.Etiket }),
    }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    public async Task<EpikrizIcerik> UretAsync(Yatis y, IReadOnlyDictionary<string, Olgu> olgular, CancellationToken ct)
    {
        if (!Hazir) throw new IslemHatasi(409, "Claude üretici yapılandırılmamış (ANTHROPIC_API_KEY yok).", "CLAUDE_KAPALI");
        AnthropicClient client = new();
        BetaMessage cevap;
        try
        {
            cevap = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = ayar.Value.Model,
                MaxTokens = ayar.Value.MaxTokens,
                // Güvenlik sınıflandırıcısı reddederse istek sunucu tarafında uygun yedek modele yönlendirilir.
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                System = Sistem,
                Messages = [new BetaUserMessageParam { Content = KullaniciMesaji(y, olgular) }],
                OutputConfig = new BetaOutputConfig { Format = new BetaJsonOutputFormat { Schema = Sema } },
            }, ct);
        }
        catch (AnthropicApiException e)
        {
            log.LogWarning(e, "Claude çağrısı başarısız");
            throw new IslemHatasi(502, $"Claude çağrısı başarısız: {e.Message}", "CLAUDE_HATA");
        }

        var neden = cevap.StopReason?.ToString();
        if (neden is not null && neden.Contains("refusal", StringComparison.OrdinalIgnoreCase))
            throw new IslemHatasi(502, "Claude isteği reddetti; kural üreticiyi kullanın.", "CLAUDE_RED");
        if (neden is not null && neden.Contains("max_tokens", StringComparison.OrdinalIgnoreCase))
            throw new IslemHatasi(502, "Claude yanıtı yarıda kesildi (max_tokens).", "CLAUDE_KESIK");

        var json = string.Concat(cevap.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
        log.LogInformation("Claude taslağı: model {Model}, girdi {Girdi} / çıktı {Cikti} token", cevap.Model, cevap.Usage.InputTokens, cevap.Usage.OutputTokens);
        return Cozumle(json);
    }

    private sealed record HamCumle(string Metin, List<string> Kaynaklar);
    private sealed record HamBolum(string Kod, List<HamCumle> Cumleler);
    private sealed record HamCevap(List<HamBolum> Bolumler);

    /// <summary>Yapılandırılmış çıktıyı içeriğe çevirir; tüm cümleler "Claude" yazarlı olarak işaretlenir.</summary>
    internal static EpikrizIcerik Cozumle(string json)
    {
        HamCevap? ham;
        try { ham = JsonSerializer.Deserialize<HamCevap>(json, JsonSerializerOptions.Web); }
        catch (JsonException) { ham = null; }
        if (ham?.Bolumler is null) throw new IslemHatasi(502, "Claude yanıtı beklenen biçimde değil.", "CLAUDE_BICIM");
        return Bolumler.Normallestir(ham.Bolumler.Select(b => new Bolum(b.Kod, "",
            (b.Cumleler ?? []).Select(c => new Cumle(c.Metin ?? "", c.Kaynaklar ?? [], Uretici.Claude)).ToList())));
    }
}
