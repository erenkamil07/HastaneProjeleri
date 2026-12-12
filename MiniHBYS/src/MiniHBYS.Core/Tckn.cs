namespace MiniHBYS.Core;

/// <summary>
/// T.C. Kimlik Numarası algoritmik doğrulaması.
/// Kurallar: 11 hane, ilk hane 0 olamaz,
/// 10. hane = ((1+3+5+7+9. haneler) * 7 - (2+4+6+8. haneler)) mod 10,
/// 11. hane = (ilk 10 hanenin toplamı) mod 10.
/// Not: Algoritmik olarak geçerli olması numaranın gerçek bir kişiye ait olduğu anlamına gelmez.
/// Bu projede yalnızca sentetik numaralar kullanılır.
/// </summary>
public static class Tckn
{
    public static bool GecerliMi(string? tckn)
    {
        if (tckn is null || tckn.Length != 11 || tckn[0] == '0') return false;
        Span<int> d = stackalloc int[11];
        for (var i = 0; i < 11; i++)
        {
            if (!char.IsAsciiDigit(tckn[i])) return false;
            d[i] = tckn[i] - '0';
        }

        var tek = d[0] + d[2] + d[4] + d[6] + d[8];
        var cift = d[1] + d[3] + d[5] + d[7];
        var hane10 = ((tek * 7 - cift) % 10 + 10) % 10;
        if (d[9] != hane10) return false;

        var toplam = 0;
        for (var i = 0; i < 10; i++) toplam += d[i];
        return d[10] == toplam % 10;
    }

    /// <summary>İlk 9 haneden kontrol hanelerini hesaplayıp geçerli bir sentetik TCKN üretir.</summary>
    public static string Uret(string ilk9)
    {
        if (ilk9.Length != 9 || ilk9[0] == '0' || !ilk9.All(char.IsAsciiDigit))
            throw new ArgumentException("İlk 9 hane, 0 ile başlamayan 9 rakam olmalı.", nameof(ilk9));

        var d = ilk9.Select(c => c - '0').ToArray();
        var tek = d[0] + d[2] + d[4] + d[6] + d[8];
        var cift = d[1] + d[3] + d[5] + d[7];
        var hane10 = ((tek * 7 - cift) % 10 + 10) % 10;
        var hane11 = (d.Sum() + hane10) % 10;
        return $"{ilk9}{hane10}{hane11}";
    }
}
