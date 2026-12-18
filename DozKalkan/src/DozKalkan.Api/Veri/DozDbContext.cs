using Microsoft.EntityFrameworkCore;

namespace DozKalkan.Api.Veri;

public class DozDbContext(DbContextOptions<DozDbContext> o) : DbContext(o)
{
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<Hasta> Hastalar => Set<Hasta>();
    public DbSet<Ilac> Ilaclar => Set<Ilac>();
    public DbSet<GeriCagirma> GeriCagirmalar => Set<GeriCagirma>();
    public DbSet<Order> Orderlar => Set<Order>();
    public DbSet<OrderSurumu> OrderSurumleri => Set<OrderSurumu>();
    public DbSet<PlanliDoz> PlanliDozlar => Set<PlanliDoz>();
    public DbSet<Uygulama> Uygulamalar => Set<Uygulama>();
    public DbSet<Inceleme> Incelemeler => Set<Inceleme>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("doz");

        b.Entity<Kullanici>(e =>
        {
            e.Property(x => x.KullaniciAdi).HasMaxLength(40);
            e.HasIndex(x => x.KullaniciAdi).IsUnique();
            e.Property(x => x.AdSoyad).HasMaxLength(80);
            e.Property(x => x.Rol).HasMaxLength(20);
            e.Property(x => x.OnayAnahtari).HasMaxLength(32);
        });

        b.Entity<Hasta>(e =>
        {
            e.Property(x => x.ProtokolNo).HasMaxLength(20).IsUnicode(false);
            e.HasIndex(x => x.ProtokolNo).IsUnique();
            e.Property(x => x.AdSoyad).HasMaxLength(80);
            e.Property(x => x.Cinsiyet).HasMaxLength(1);
            e.Property(x => x.Yatak).HasMaxLength(20);
            e.Property(x => x.KiloKg).HasPrecision(5, 1);
            e.Property(x => x.Alerjiler).HasMaxLength(200);
            e.Property(x => x.Tani).HasMaxLength(120);
            e.Ignore(x => x.AlerjiListesi);
        });

        b.Entity<Ilac>(e =>
        {
            e.Property(x => x.Gtin).HasMaxLength(14).IsFixedLength().IsUnicode(false);
            e.HasIndex(x => x.Gtin).IsUnique();
            e.Property(x => x.Ad).HasMaxLength(120);
            e.Property(x => x.EtkenMadde).HasMaxLength(80);
            e.Property(x => x.Form).HasMaxLength(12);
            e.Property(x => x.Kuvvet).HasPrecision(10, 3);
            e.Property(x => x.KuvvetBirim).HasMaxLength(10);
            e.Property(x => x.UygunYollar).HasMaxLength(20);
            e.Property(x => x.YuksekRiskNedeni).HasMaxLength(120);
            e.Ignore(x => x.YolListesi);
        });

        b.Entity<GeriCagirma>(e =>
        {
            e.Property(x => x.Gtin).HasMaxLength(14).IsFixedLength().IsUnicode(false);
            e.Property(x => x.LotNo).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Neden).HasMaxLength(200);
            e.HasIndex(x => new { x.Gtin, x.LotNo }).IsUnique();
        });

        b.Entity<Order>(e =>
        {
            e.Property(x => x.Doz).HasPrecision(10, 3);
            e.Property(x => x.DozBirim).HasMaxLength(10);
            e.Property(x => x.Yol).HasMaxLength(4);
            e.Property(x => x.HekimAdi).HasMaxLength(80);
            e.Property(x => x.Not).HasMaxLength(200);
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.SatirSurumu).IsRowVersion();
            e.HasOne(x => x.Hasta).WithMany().HasForeignKey(x => x.HastaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Ilac).WithMany().HasForeignKey(x => x.IlacId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Order_DozPozitif", "[Doz] > 0");
                t.HasCheckConstraint("CK_Order_Siklik", "[SiklikSaat] BETWEEN 1 AND 48");
            });
        });

        b.Entity<OrderSurumu>(e =>
        {
            e.Property(x => x.Doz).HasPrecision(10, 3);
            e.Property(x => x.DozBirim).HasMaxLength(10);
            e.Property(x => x.Yol).HasMaxLength(4);
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.HekimAdi).HasMaxLength(80);
            e.Property(x => x.Neden).HasMaxLength(200);
            e.HasIndex(x => new { x.OrderId, x.Surum }).IsUnique();
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PlanliDoz>(e =>
        {
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(10);
            e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.PlanlananZaman);
        });

        b.Entity<Uygulama>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Gtin).HasMaxLength(14).IsFixedLength().IsUnicode(false);
            e.Property(x => x.SeriNo).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.LotNo).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Adet).HasPrecision(10, 3);
            e.Property(x => x.CihazId).HasMaxLength(40).IsUnicode(false);
            e.Property(x => x.Kanal).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Sonuc).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Neden).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.NedenAciklama).HasMaxLength(300);
            e.Property(x => x.Gerekce).HasMaxLength(300);
            e.Property(x => x.OncekiOzet).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.Ozet).HasMaxLength(64).IsUnicode(false);
            e.HasOne(x => x.PlanliDoz).WithMany().HasForeignKey(x => x.PlanliDozId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Hemsire).WithMany().HasForeignKey(x => x.HemsireId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.IkinciHemsire).WithMany().HasForeignKey(x => x.IkinciHemsireId).OnDelete(DeleteBehavior.Restrict);
            // Son savunma hattı: bir planlı doz için en fazla BİR kabul edilmiş uygulama olabilir. İki cihaz aynı
            // anda senkron olsa bile ikinci kayıt veritabanında reddedilir ve karantinaya düşer.
            e.HasIndex(x => x.PlanliDozId).IsUnique().HasFilter("[Sonuc] = 'Kabul'").HasDatabaseName("UX_Uygulama_TekKabul");
            // Aynı cihazdan aynı sıra numarası iki farklı olayla gelemez.
            e.HasIndex(x => new { x.CihazId, x.CihazSira }).IsUnique();
            e.HasIndex(x => x.SunucuZamani);
            e.ToTable(t => t.HasCheckConstraint("CK_Uygulama_IkinciHemsireFarkli", "[IkinciHemsireId] IS NULL OR [IkinciHemsireId] <> [HemsireId]"));
        });

        b.Entity<Inceleme>(e =>
        {
            e.Property(x => x.Tur).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Aciklama).HasMaxLength(400);
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Karar).HasMaxLength(300);
            e.Property(x => x.KapatanAdi).HasMaxLength(80);
            e.HasOne(x => x.Uygulama).WithMany().HasForeignKey(x => x.UygulamaId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.Durum);
        });
    }
}
