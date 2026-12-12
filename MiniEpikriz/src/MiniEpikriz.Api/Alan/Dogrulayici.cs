using MiniEpikriz.Api.Veri;
using static MiniEpikriz.Api.Alan.OlguKatalogu;

namespace MiniEpikriz.Api.Alan;

public static class Seviye
{
    public const string Hata = "Hata";     // onayı engeller
    public const string Uyari = "Uyari";   // hekimin bakması gerekir
    public const string Bilgi = "Bilgi";   // öneri
}

/// <summary>Doğrulama bulgusu. Cumle: bölüm içindeki sıra (0'dan), cümleye bağlı değilse null.</summary>
public sealed record Bulgu(string Kod, string Seviye, string Mesaj, string? Bolum = null, int? Cumle = null, string? Kaynak = null, string? Oneri = null);

/// <summary>
/// Taslağı, kimin yazdığından bağımsız olarak aynı kurallarla denetler. Makine (kural/Claude) cümlelerinde
/// kaynaksız iddia ve kaynakta olmayan sayı onayı engeller; hekimin kendi yazdığı cümlelerde uyarıdır.
/// </summary>
public static class Dogrulayici
{
    public static List<Bulgu> Denetle(Yatis y, EpikrizIcerik icerik, IReadOnlyDictionary<string, Olgu> olgular, IEnumerable<IcdKod> katalog)
    {
        var bulgular = new List<Bulgu>();

        // 1) Zorunlu bölümler
        foreach (var (kod, baslik, zorunlu) in Bolumler.Liste)
            if (zorunlu && (icerik[kod]?.Cumleler.Count ?? 0) == 0)
                bulgular.Add(new("EKSIK_BOLUM", kod is "YATIS" or "TANI" ? Seviye.Hata : Seviye.Uyari, $"\"{baslik}\" bölümü boş.", kod));

        // 2) Cümle düzeyi: kaynak ve sayı denetimi
        foreach (var bolum in icerik.Bolumler)
            for (var i = 0; i < bolum.Cumleler.Count; i++)
            {
                var c = bolum.Cumleler[i];
                var makine = c.Yazan != Uretici.Hekim;
                var gecersiz = c.Kaynaklar.Where(k => !olgular.ContainsKey(k)).ToList();
                if (gecersiz.Count > 0)
                    bulgular.Add(new("GECERSIZ_KAYNAK", Seviye.Hata, $"Dosyada olmayan kayda atıf: {string.Join(", ", gecersiz)}.", bolum.Kod, i));
                var gecerli = c.Kaynaklar.Where(olgular.ContainsKey).ToList();
                if (gecerli.Count == 0)
                {
                    bulgular.Add(new("KAYNAKSIZ_CUMLE", makine ? Seviye.Hata : Seviye.Uyari,
                        makine ? "Üretilen cümle hiçbir kayda dayanmıyor." : "Hekim eklemesi; dosyadaki bir kayıtla doğrulanamadı.", bolum.Kod, i));
                    continue;
                }
                var destek = gecerli.SelectMany(k => olgular[k].Sayilar).ToHashSet();
                var desteksiz = Metin.Sayilar(c.Metin).Where(s => !destek.Contains(s)).ToList();
                if (desteksiz.Count > 0)
                    bulgular.Add(new("SAYI_DESTEKSIZ", makine ? Seviye.Hata : Seviye.Uyari,
                        $"Cümledeki {string.Join(", ", desteksiz.Select(Metin.Sayi))} değeri atıf yapılan kayıtlarda yok.", bolum.Kod, i));
            }

        var metinler = icerik.Bolumler.ToDictionary(b => b.Kod, b => Metin.Kucuk(string.Join(" ", b.Cumleler.Select(c => c.Metin))));
        var atiflar = icerik.TumCumleler.SelectMany(c => c.Kaynaklar).ToHashSet();

        // 3) Kesin tanı
        if (!y.Tanilar.Any(t => t.Tur == TaniTuru.Kesin))
            bulgular.Add(new("KESIN_TANI_YOK", Seviye.Hata, "Yatışta kesin tanı girilmemiş; epikriz onaylanamaz.", "TANI", Oneri: "Tanı ekranından kesin tanıyı işaretleyin."));
        foreach (var t in y.Tanilar.Where(t => !atiflar.Contains(Kisa("tani", t.Id)) && !metinler["TANI"].Contains(Metin.Kucuk(t.IcdKod))))
            bulgular.Add(new("TANI_ATLANMIS", Seviye.Uyari, $"{t.IcdKod} {t.Icd.Ad} tanısı epikrizde geçmiyor.", "TANI", Kaynak: Kisa("tani", t.Id)));

        // 4) Son değeri anormal olan test laboratuvar bölümünde anılmalı
        foreach (var g in y.Labler.GroupBy(l => l.TestKod))
        {
            var son = g.MaxBy(l => l.Zaman)!;
            if (Anormal(son) && !metinler["LAB"].Contains(Metin.Kucuk(son.Test.Ad)))
                bulgular.Add(new("ANORMAL_LAB_ATLANMIS", Seviye.Uyari,
                    $"{son.Test.Ad} son ölçümde {LabYon(son)} ({Metin.Olcum(son.Deger, son.Test.Birim)}) ama laboratuvar bölümünde yok.", "LAB", Kaynak: Kisa("lab", son.Id)));
        }

        // 5) Taburcu ilaçları ↔ order uyumu
        var ilacAtiflari = icerik["ILAC"]?.Cumleler.SelectMany(c => c.Kaynaklar).ToHashSet() ?? [];
        foreach (var o in y.Orderlar.Where(o => o.TaburcudaDevam))
            if (!ilacAtiflari.Contains(Kisa("order", o.Id)) && !metinler["ILAC"].Contains(Metin.Kucuk(o.Ilac)))
                bulgular.Add(new("ILAC_EKSIK", Seviye.Hata, $"{o.Ilac} taburcuda devam olarak işaretli ama taburcu ilaçlarında yok.", "ILAC", Kaynak: Kisa("order", o.Id)));
        foreach (var o in y.Orderlar.Where(o => !o.TaburcudaDevam && ilacAtiflari.Contains(Kisa("order", o.Id))))
            bulgular.Add(new("ILAC_KESILMIS", Seviye.Hata, $"{o.Ilac} taburcuda devam etmiyor{(o.Bitis is { } b ? $" ({Metin.Gun(b)} kesildi)" : "")} ama taburcu ilaçlarında.", "ILAC", Kaynak: Kisa("order", o.Id)));

        // 6) Notlarda geçen ama kodlanmamış tanılar (ICD-10 önerisi)
        var kodlu = y.Tanilar.Select(t => t.IcdKod).ToHashSet();
        foreach (var icd in katalog.Where(k => !kodlu.Contains(k.Kod) && k.Anahtarlar.Length > 0))
        {
            var anahtarlar = icd.Anahtarlar.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(Metin.Kucuk).ToList();
            var not = y.Notlar.OrderBy(n => n.Zaman).FirstOrDefault(n => anahtarlar.Any(a => Metin.Kucuk(n.Metin).Contains(a)));
            if (not is not null)
                bulgular.Add(new("ICD_ONERI", Seviye.Bilgi,
                    $"{Metin.Gun(not.Zaman)} {not.Tur.ToString().ToLower(Metin.Tr)} notunda \"{anahtarlar.First(a => Metin.Kucuk(not.Metin).Contains(a))}\" geçiyor; {icd.Kod} {icd.Ad} tanısı kodlanmamış.",
                    "TANI", Kaynak: Kisa("not", not.Id), Oneri: icd.Kod));
        }

        if (y.Durum == YatisDurumu.Yatan)
            bulgular.Add(new("TABURCU_OLMADI", Seviye.Hata, "Hasta henüz taburcu edilmedi; taslak hazırlanabilir ama onaylanamaz."));

        return bulgular;
    }
}
