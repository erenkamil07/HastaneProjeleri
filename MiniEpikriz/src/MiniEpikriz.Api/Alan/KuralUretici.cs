using MiniEpikriz.Api.Veri;
using static MiniEpikriz.Api.Alan.OlguKatalogu;

namespace MiniEpikriz.Api.Alan;

/// <summary>
/// Deterministik, açıklanabilir taslak üretici: yapılandırılmış yatış verisinden Türkçe şablonlarla cümle kurar.
/// Her cümle dayandığı kayıtların anahtarlarını taşır; aynı girdi her zaman aynı metni üretir.
/// </summary>
public static class KuralUretici
{
    public static EpikrizIcerik Uret(Yatis y)
    {
        var b = Bolumler.Liste.ToDictionary(x => x.Kod, _ => new List<Cumle>());
        void Yaz(string bolum, string metin, params string[] kaynaklar) => b[bolum].Add(new Cumle(metin, kaynaklar.Distinct().ToList()));

        var yk = Kisa("yatis", y.Id);
        var vitaller = y.Vitaller.OrderBy(v => v.Zaman).ToList();
        var notlar = y.Notlar.OrderBy(n => n.Zaman).ToList();

        // YATIŞ
        Yaz("YATIS", $"{Yas(y.Hasta, y.YatisZamani)} yaşındaki {(y.Hasta.Cinsiyet == Cinsiyet.Kadin ? "kadın" : "erkek")} hasta {Metin.Tarih(y.YatisZamani)} tarihinde " +
                     $"{y.Sikayet} şikayetiyle {y.Servis.Ad} servisine yatırıldı.", yk);
        if (y.TaburcuZamani is { } tz)
            Yaz("YATIS", $"Hasta {Metin.Tarih(tz)} tarihinde taburcu edildi; toplam yatış süresi {YatisSuresi(y)} gün.", yk);

        // ÖYKÜ
        if (notlar.FirstOrDefault(n => n.Tur == NotTuru.Muayene) is { } muayene)
            foreach (var c in Metin.Cumleler(Metin.OneriAyir(muayene.Metin).Govde).Take(3))
                Yaz("OYKU", c, Kisa("not", muayene.Id));
        if (vitaller.FirstOrDefault() is { } ilk)
            Yaz("OYKU", $"Başvuruda {VitalMetni(ilk)} idi.", Kisa("vital", ilk.Id));

        // TANI
        foreach (var t in y.Tanilar.OrderBy(t => t.Tur switch { TaniTuru.Kesin => 0, TaniTuru.Ek => 1, _ => 2 }).ThenBy(t => t.Zaman))
            Yaz("TANI", $"{t.Tur switch { TaniTuru.Kesin => "Kesin tanı", TaniTuru.Ek => "Ek tanı", _ => "Ön tanı" }}: {t.Icd.Ad} ({t.IcdKod}).", Kisa("tani", t.Id));

        // LABORATUVAR
        var normalTestler = new List<string>();
        foreach (var g in y.Labler.GroupBy(l => l.TestKod).OrderBy(g => g.Min(l => l.Zaman)).ThenBy(g => g.Key))
        {
            var s = g.OrderBy(l => l.Zaman).ToList();
            var (ilkL, sonL) = (s[0], s[^1]);
            if (!s.Any(Anormal)) { normalTestler.Add(ilkL.Test.Ad); continue; }
            var t = ilkL.Test;
            if (s.Count == 1)
            {
                Yaz("LAB", $"{t.Ad} {Metin.Olcum(ilkL.Deger, t.Birim)} ({LabYon(ilkL)}) olarak ölçüldü.", Kisa("lab", ilkL.Id));
                continue;
            }
            var yuksekYonlu = s.Any(l => LabYon(l) == "yüksek");
            var zirve = yuksekYonlu ? s.MaxBy(l => l.Deger)! : s.MinBy(l => l.Deger)!;
            var metin = $"{t.Ad} başvuruda {Metin.Olcum(ilkL.Deger, t.Birim)} ({LabYon(ilkL)})";
            var kaynak = new List<string> { Kisa("lab", ilkL.Id) };
            if (zirve != ilkL && zirve != sonL)
            {
                metin += $", {(yuksekYonlu ? "en yüksek" : "en düşük")} {Metin.Olcum(zirve.Deger, t.Birim)} ({Metin.Gun(zirve.Zaman)})";
                kaynak.Add(Kisa("lab", zirve.Id));
            }
            metin += $", son ölçümde {Metin.Olcum(sonL.Deger, t.Birim)} ({LabYon(sonL)}); {Egilim(ilkL, sonL)}.";
            kaynak.Add(Kisa("lab", sonL.Id));
            Yaz("LAB", metin, [.. kaynak]);
        }
        if (normalTestler.Count > 0)
            Yaz("LAB", $"Bakılan diğer testler ({string.Join(", ", normalTestler)}) referans aralığındaydı.",
                [.. y.Labler.Where(l => normalTestler.Contains(l.Test.Ad)).GroupBy(l => l.TestKod).Select(g => Kisa("lab", g.OrderBy(l => l.Zaman).Last().Id))]);

        // KLİNİK SEYİR
        foreach (var o in y.Orderlar.OrderBy(o => o.Baslangic).ThenBy(o => o.Id))
        {
            var m = $"{Metin.Gun(o.Baslangic)} tarihinde {OrderMetni(o)} başlandı";
            m += o.Bitis is { } bt && !o.TaburcudaDevam ? $"; {Metin.Gun(bt)} tarihinde kesildi." : ".";
            Yaz("SEYIR", m, Kisa("order", o.Id));
        }
        if (vitaller.FirstOrDefault(v => v.Ates >= 38m) is { } atesli &&
            vitaller.FirstOrDefault(v => v.Zaman > atesli.Zaman && v.Ates < 37.5m) is { } dustu)
            Yaz("SEYIR", $"Ateşi yatışın {YatisGunu(y, dustu.Zaman)}. gününde {Metin.Sayi(dustu.Ates)} °C ile normale döndü.",
                Kisa("vital", atesli.Id), Kisa("vital", dustu.Id));
        if (vitaller.Count > 1 && vitaller[0].SpO2 < 92 && vitaller[^1].SpO2 >= 94)
            Yaz("SEYIR", $"Oksijen satürasyonu başvuruda %{vitaller[0].SpO2} iken son ölçümde %{vitaller[^1].SpO2} oldu.",
                Kisa("vital", vitaller[0].Id), Kisa("vital", vitaller[^1].Id));
        foreach (var k in notlar.Where(n => n.Tur == NotTuru.Konsultasyon))
            Yaz("SEYIR", $"{Metin.Gun(k.Zaman)} tarihinde {k.Yazar} konsültasyonu: {Metin.Cumleler(Metin.OneriAyir(k.Metin).Govde).FirstOrDefault()}", Kisa("not", k.Id));
        foreach (var i in y.Islemler.OrderBy(i => i.Zaman))
            Yaz("SEYIR", $"{Metin.Gun(i.Zaman)} tarihinde {i.Ad} yapıldı: {i.Sonuc.TrimEnd('.')}.", Kisa("islem", i.Id));
        var sonVizit = notlar.LastOrDefault(n => n.Tur == NotTuru.Vizit);
        if (sonVizit is not null && Metin.Cumleler(Metin.OneriAyir(sonVizit.Metin).Govde).FirstOrDefault() is { } sv)
            Yaz("SEYIR", $"Son vizitte ({Metin.Gun(sonVizit.Zaman)}): {sv}", Kisa("not", sonVizit.Id));
        if (vitaller.Count > 1)
            Yaz("SEYIR", $"{(y.TaburcuZamani is null ? "Son ölçümde" : "Taburcu öncesi")} {VitalMetni(vitaller[^1])} idi.", Kisa("vital", vitaller[^1].Id));

        // TABURCU İLAÇLARI
        foreach (var o in y.Orderlar.Where(o => o.TaburcudaDevam).OrderBy(o => o.Ilac))
            Yaz("ILAC", $"{OrderMetni(o)}.", Kisa("order", o.Id));

        // ÖNERİLER: en son "Öneri:" içeren nottan
        if (notlar.LastOrDefault(n => Metin.OneriAyir(n.Metin).Oneri is not null) is { } on)
            foreach (var c in Metin.Cumleler(Metin.OneriAyir(on.Metin).Oneri!))
                Yaz("ONERI", c, Kisa("not", on.Id));

        return new EpikrizIcerik(Bolumler.Liste.Select(x => new Bolum(x.Kod, x.Baslik, b[x.Kod])).ToList());
    }

    private static string Egilim(LabSonuc ilk, LabSonuc son)
    {
        if (Anormal(ilk) && !Anormal(son)) return "normal aralığa döndü";
        // Ölçek: referans aralığı varsa onun genişliği (pH 7,35–7,45 gibi dar aralıklar için doğru), yoksa ilk değer.
        var olcek = ilk.Test.RefAlt is { } alt && ilk.Test.RefUst is { } ust && ust > alt ? ust - alt : Math.Abs(ilk.Deger);
        var fark = olcek == 0 ? 1 : Math.Abs(son.Deger - ilk.Deger) / olcek;
        if (fark < 0.1m) return "belirgin değişmedi";
        return son.Deger < ilk.Deger ? "geriledi" : "yükseldi";
    }
}
