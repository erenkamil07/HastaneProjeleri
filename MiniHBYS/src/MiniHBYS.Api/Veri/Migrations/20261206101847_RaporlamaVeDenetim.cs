using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniHBYS.Api.Veri.Migrations
{
    /// <summary>
    /// EF Core'un modelleyemediği SQL Server nesneleri:
    ///  - denetim: hash zincirli, değiştirilemez denetim logu (fonksiyon, stored procedure, trigger)
    ///  - rapor  : canlı tablolardan ayrı raporlama katmanı (view'lar ve stored procedure)
    /// </summary>
    public partial class RaporlamaVeDenetim : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema("rapor");

            // ---------- Denetim logu ----------
            migrationBuilder.Sql("""
                CREATE FUNCTION denetim.fn_KayitHash
                (
                    @OncekiHash char(64), @Zaman datetime2(7), @Kullanici nvarchar(50), @Islem varchar(50),
                    @Varlik varchar(50), @VarlikId varchar(50), @Detay nvarchar(max)
                )
                RETURNS char(64)
                WITH SCHEMABINDING
                AS
                BEGIN
                    -- Yazma ve doğrulama AYNI formülü kullansın diye hash tek yerde hesaplanır.
                    RETURN CONVERT(char(64), HASHBYTES('SHA2_256', CONCAT(
                        @OncekiHash, N'|', CONVERT(nvarchar(33), @Zaman, 126), N'|', @Kullanici, N'|',
                        @Islem, N'|', @Varlik, N'|', @VarlikId, N'|', ISNULL(@Detay, N''))), 2);
                END
                """);

            migrationBuilder.Sql("""
                CREATE PROCEDURE denetim.sp_KayitEkle
                    @Kullanici nvarchar(50), @Islem varchar(50), @Varlik varchar(50), @VarlikId varchar(50),
                    @Detay nvarchar(max) = NULL
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON;
                    BEGIN TRAN;
                        -- UPDLOCK + HOLDLOCK: aynı anda iki kayıt aynı "önceki hash"i okuyup zinciri çatallamasın.
                        DECLARE @Onceki char(64);
                        SELECT TOP (1) @Onceki = Hash FROM denetim.DenetimKaydi WITH (UPDLOCK, HOLDLOCK) ORDER BY Id DESC;
                        SET @Onceki = ISNULL(@Onceki, REPLICATE('0', 64));

                        DECLARE @Zaman datetime2(7) = SYSDATETIME();
                        INSERT denetim.DenetimKaydi (Zaman, Kullanici, Islem, Varlik, VarlikId, Detay, OncekiHash, Hash)
                        VALUES (@Zaman, @Kullanici, @Islem, @Varlik, @VarlikId, @Detay, @Onceki,
                                denetim.fn_KayitHash(@Onceki, @Zaman, @Kullanici, @Islem, @Varlik, @VarlikId, @Detay));
                    COMMIT;
                END
                """);

            migrationBuilder.Sql("""
                CREATE FUNCTION denetim.fn_IlkBozukKayit()
                RETURNS bigint
                AS
                BEGIN
                    -- Her kaydın (1) OncekiHash'i bir önceki kaydın Hash'ine eşit mi, (2) kendi Hash'i içeriğiyle tutarlı mı?
                    RETURN (
                        SELECT TOP (1) x.Id
                        FROM (
                            SELECT Id, Hash, OncekiHash,
                                   LAG(Hash, 1, REPLICATE('0', 64)) OVER (ORDER BY Id) AS BeklenenOnceki,
                                   denetim.fn_KayitHash(OncekiHash, Zaman, Kullanici, Islem, Varlik, VarlikId, Detay) AS Hesaplanan
                            FROM denetim.DenetimKaydi
                        ) AS x
                        WHERE x.OncekiHash <> x.BeklenenOnceki OR x.Hash <> x.Hesaplanan
                        ORDER BY x.Id);
                END
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER denetim.trg_DenetimKaydi_Degistirilemez
                ON denetim.DenetimKaydi
                INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 51000, N'Denetim kayıtları değiştirilemez veya silinemez.', 1;
                END
                """);

            // ---------- Raporlama ----------
            migrationBuilder.Sql("""
                CREATE VIEW rapor.vw_BasvuruTutar
                AS
                SELECT i.BasvuruId, SUM(s.Fiyat * i.Adet) AS Tutar
                FROM hbys.HizmetIstemleri AS i
                JOIN ref.SutIslem AS s ON s.Kod = i.SutKodu
                WHERE i.Iptal = 0
                GROUP BY i.BasvuruId
                """);

            migrationBuilder.Sql("""
                CREATE VIEW rapor.vw_GunlukBransOzeti
                AS
                SELECT CAST(b.BasvuruZamani AS date) AS Gun,
                       b.BransKodu,
                       br.Ad AS BransAdi,
                       COUNT(*) AS BasvuruSayisi,
                       COUNT(DISTINCT b.HastaId) AS TekilHasta,
                       SUM(CASE WHEN b.Durum = 3 THEN 1 ELSE 0 END) AS FaturalananSayisi,
                       SUM(CASE WHEN b.ProvizyonDurumu = 3 THEN 1 ELSE 0 END) AS ProvizyonHatasi,
                       SUM(ISNULL(t.Tutar, 0)) AS ToplamTutar
                FROM hbys.Basvurular AS b
                JOIN ref.Brans AS br ON br.Kod = b.BransKodu
                LEFT JOIN rapor.vw_BasvuruTutar AS t ON t.BasvuruId = b.Id
                WHERE b.Durum <> 9
                GROUP BY CAST(b.BasvuruZamani AS date), b.BransKodu, br.Ad
                """);

            migrationBuilder.Sql("""
                CREATE VIEW rapor.vw_ENabizKuyrukOzeti
                AS
                SELECT PaketKodu,
                       CASE Durum WHEN 1 THEN N'Bekliyor' WHEN 2 THEN N'Gönderildi'
                                  WHEN 3 THEN N'Tekrar denenecek' WHEN 4 THEN N'Başarısız' END AS Durum,
                       COUNT(*) AS PaketSayisi,
                       CAST(AVG(CAST(DenemeSayisi AS decimal(6, 2))) AS decimal(6, 2)) AS OrtalamaDeneme,
                       AVG(CASE WHEN GonderimZamani IS NOT NULL
                                THEN DATEDIFF(SECOND, OlusturmaZamani, GonderimZamani) END) AS OrtalamaGecikmeSn,
                       MIN(OlusturmaZamani) AS EnEskiPaket
                FROM entegrasyon.ENabizPaket
                GROUP BY PaketKodu, Durum
                """);

            migrationBuilder.Sql("""
                CREATE PROCEDURE rapor.sp_GunlukOzet
                    @Tarih date
                AS
                BEGIN
                    SET NOCOUNT ON;
                    -- Aralık filtresi (>= ve <) indeksi kullanabilir; CAST(BasvuruZamani AS date) = @Tarih kullanmıyoruz.
                    DECLARE @Bas datetime2 = @Tarih, @Bit datetime2 = DATEADD(DAY, 1, @Tarih);

                    -- 1) Genel özet
                    SELECT COUNT(*) AS BasvuruSayisi,
                           COUNT(DISTINCT b.HastaId) AS TekilHasta,
                           SUM(CASE WHEN b.Durum = 1 THEN 1 ELSE 0 END) AS BekleyenHasta,
                           SUM(CASE WHEN b.Durum = 2 THEN 1 ELSE 0 END) AS MuayenesiBiten,
                           SUM(CASE WHEN b.Durum = 3 THEN 1 ELSE 0 END) AS Faturalanan,
                           SUM(CASE WHEN b.ProvizyonDurumu = 3 THEN 1 ELSE 0 END) AS ProvizyonHatasi,
                           ISNULL(SUM(t.Tutar), 0) AS ToplamTutar,
                           (SELECT COUNT(*)
                              FROM hbys.LabSonuclari AS s
                              JOIN hbys.HizmetIstemleri AS i ON i.Id = s.HizmetIstemiId
                              JOIN hbys.Basvurular AS b2 ON b2.Id = i.BasvuruId
                             WHERE s.Panik = 1 AND b2.BasvuruZamani >= @Bas AND b2.BasvuruZamani < @Bit) AS PanikDegerSayisi
                    FROM hbys.Basvurular AS b
                    LEFT JOIN rapor.vw_BasvuruTutar AS t ON t.BasvuruId = b.Id
                    WHERE b.BasvuruZamani >= @Bas AND b.BasvuruZamani < @Bit AND b.Durum <> 9;

                    -- 2) Branş dağılımı
                    SELECT br.Ad AS BransAdi, COUNT(*) AS BasvuruSayisi, ISNULL(SUM(t.Tutar), 0) AS ToplamTutar
                    FROM hbys.Basvurular AS b
                    JOIN ref.Brans AS br ON br.Kod = b.BransKodu
                    LEFT JOIN rapor.vw_BasvuruTutar AS t ON t.BasvuruId = b.Id
                    WHERE b.BasvuruZamani >= @Bas AND b.BasvuruZamani < @Bit AND b.Durum <> 9
                    GROUP BY br.Ad
                    ORDER BY BasvuruSayisi DESC;

                    -- 3) Saatlik yoğunluk
                    SELECT DATEPART(HOUR, b.BasvuruZamani) AS Saat, COUNT(*) AS BasvuruSayisi
                    FROM hbys.Basvurular AS b
                    WHERE b.BasvuruZamani >= @Bas AND b.BasvuruZamani < @Bit AND b.Durum <> 9
                    GROUP BY DATEPART(HOUR, b.BasvuruZamani)
                    ORDER BY Saat;
                END
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS rapor.sp_GunlukOzet");
            migrationBuilder.Sql("DROP VIEW IF EXISTS rapor.vw_ENabizKuyrukOzeti");
            migrationBuilder.Sql("DROP VIEW IF EXISTS rapor.vw_GunlukBransOzeti");
            migrationBuilder.Sql("DROP VIEW IF EXISTS rapor.vw_BasvuruTutar");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS denetim.trg_DenetimKaydi_Degistirilemez");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS denetim.fn_IlkBozukKayit");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS denetim.sp_KayitEkle");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS denetim.fn_KayitHash");
        }
    }
}
