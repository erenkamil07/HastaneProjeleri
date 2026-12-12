using System.Collections.Concurrent;

namespace MiniHBYS.MockServices;

public class MockAyarlari
{
    /// <summary>HTTP 503 dönen çağrı oranı (0-1).</summary>
    public double KesintiOrani { get; set; } = 0.05;
    /// <summary>30 sn bekleyip istemciyi zaman aşımına düşüren çağrı oranı (0-1).</summary>
    public double ZamanAsimiOrani { get; set; } = 0.02;
    /// <summary>İş kuralı hatası (ör. "sistem yoğun") dönen çağrı oranı (0-1).</summary>
    public double IsKuraliHataOrani { get; set; } = 0.05;
    public int MinGecikmeMs { get; set; } = 50;
    public int MaxGecikmeMs { get; set; } = 400;
}

public record MockKaydi(DateTime Zaman, string Servis, string Ozet);

/// <summary>Mock servislerin paylaşılan durumu: ayarlar, verilen takip numaraları ve çağrı geçmişi.</summary>
public class MockDurumu
{
    private readonly ConcurrentQueue<MockKaydi> _kayitlar = new();

    public MockAyarlari Ayarlar { get; } = new();
    public ConcurrentDictionary<string, string> AktifTakipler { get; } = new();

    public void Kaydet(string servis, string ozet)
    {
        _kayitlar.Enqueue(new MockKaydi(DateTime.Now, servis, ozet));
        while (_kayitlar.Count > 200) _kayitlar.TryDequeue(out _);
    }

    public IEnumerable<MockKaydi> SonKayitlar() => _kayitlar.Reverse();

    public bool IsKuraliHatasiUret() => Random.Shared.NextDouble() < Ayarlar.IsKuraliHataOrani;
}
