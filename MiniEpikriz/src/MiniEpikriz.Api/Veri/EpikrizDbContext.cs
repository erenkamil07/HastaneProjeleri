using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiniEpikriz.Api.Veri;

public class EpikrizDbContext(DbContextOptions<EpikrizDbContext> o) : DbContext(o)
{
    public DbSet<Servis> Servisler => Set<Servis>();
    public DbSet<Hasta> Hastalar => Set<Hasta>();
    public DbSet<Yatis> Yatislar => Set<Yatis>();
    public DbSet<IcdKod> IcdKodlari => Set<IcdKod>();
    public DbSet<Tani> Tanilar => Set<Tani>();
    public DbSet<Vital> Vitaller => Set<Vital>();
    public DbSet<LabTest> LabTestleri => Set<LabTest>();
    public DbSet<LabSonuc> LabSonuclari => Set<LabSonuc>();
    public DbSet<Order> Orderlar => Set<Order>();
    public DbSet<KlinikNot> Notlar => Set<KlinikNot>();
    public DbSet<Islem> Islemler => Set<Islem>();
    public DbSet<Epikriz> Epikrizler => Set<Epikriz>();
    public DbSet<EpikrizSurum> Surumler => Set<EpikrizSurum>();
    public DbSet<SurumBulgu> SurumBulgulari => Set<SurumBulgu>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<Enum>().HaveConversion<string>().HaveMaxLength(24);
        b.Properties<decimal>().HavePrecision(8, 2);
        b.Properties<string>().HaveMaxLength(200);
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.HasDefaultSchema("klinik");

        m.Entity<Servis>(e => { e.HasIndex(x => x.Kod).IsUnique(); e.Property(x => x.Kod).HasMaxLength(8); });
        m.Entity<Hasta>(e => { e.HasIndex(x => x.ProtokolNo).IsUnique(); e.Property(x => x.ProtokolNo).HasMaxLength(16); });
        m.Entity<Yatis>(e =>
        {
            e.Property(x => x.Sikayet).HasMaxLength(500);
            e.HasIndex(x => new { x.ServisId, x.Durum });
            e.HasMany(x => x.Tanilar).WithOne().HasForeignKey(x => x.YatisId);
            e.HasMany(x => x.Vitaller).WithOne().HasForeignKey(x => x.YatisId);
            e.HasMany(x => x.Labler).WithOne().HasForeignKey(x => x.YatisId);
            e.HasMany(x => x.Orderlar).WithOne().HasForeignKey(x => x.YatisId);
            e.HasMany(x => x.Notlar).WithOne().HasForeignKey(x => x.YatisId);
            e.HasMany(x => x.Islemler).WithOne().HasForeignKey(x => x.YatisId);
            e.ToTable(t => t.HasCheckConstraint("CK_Yatis_Taburcu",
                "([Durum] = 'Yatan' AND [TaburcuZamani] IS NULL) OR ([Durum] = 'Taburcu' AND [TaburcuZamani] > [YatisZamani])"));
        });
        m.Entity<IcdKod>(e => { e.HasKey(x => x.Kod); e.Property(x => x.Kod).HasMaxLength(8); e.Property(x => x.Anahtarlar).HasMaxLength(400); });
        m.Entity<Tani>(e =>
        {
            e.Property(x => x.IcdKod).HasMaxLength(8);
            e.HasOne(x => x.Icd).WithMany().HasForeignKey(x => x.IcdKod);
            e.HasIndex(x => new { x.YatisId, x.IcdKod }).IsUnique();
        });
        m.Entity<Vital>(e =>
        {
            e.Property(x => x.Ates).HasPrecision(4, 1);
            e.HasIndex(x => new { x.YatisId, x.Zaman });
            e.ToTable(t => t.HasCheckConstraint("CK_Vital_Aralik", "[Ates] BETWEEN 30 AND 45 AND [SpO2] BETWEEN 40 AND 100 AND [Nabiz] BETWEEN 20 AND 250"));
        });
        m.Entity<LabTest>(e => { e.HasKey(x => x.Kod); e.Property(x => x.Kod).HasMaxLength(12); e.Property(x => x.Birim).HasMaxLength(16); });
        m.Entity<LabSonuc>(e =>
        {
            e.Property(x => x.TestKod).HasMaxLength(12);
            e.HasOne(x => x.Test).WithMany().HasForeignKey(x => x.TestKod);
            e.HasIndex(x => new { x.YatisId, x.TestKod, x.Zaman });
        });
        m.Entity<Order>(e =>
        {
            e.HasIndex(x => x.YatisId);
            e.ToTable(t => t.HasCheckConstraint("CK_Order_Tarih", "[Bitis] IS NULL OR [Bitis] >= [Baslangic]"));
        });
        m.Entity<KlinikNot>(e => { e.Property(x => x.Metin).HasMaxLength(2000); e.HasIndex(x => new { x.YatisId, x.Zaman }); });
        m.Entity<Islem>(e => e.Property(x => x.Sonuc).HasMaxLength(500));

        m.Entity<Epikriz>(e =>
        {
            e.ToTable("Epikriz", "epikriz");
            e.HasIndex(x => x.YatisId).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.Surumler).WithOne().HasForeignKey(x => x.EpikrizId);
        });
        m.Entity<EpikrizSurum>(e =>
        {
            e.ToTable("EpikrizSurum", "epikriz", t => t.HasCheckConstraint("CK_Surum_Oran", "[DegisimOrani] BETWEEN 0 AND 1"));
            e.HasIndex(x => new { x.EpikrizId, x.SurumNo }).IsUnique();
            e.Property(x => x.IcerikJson).HasMaxLength(-1);
            e.Property(x => x.Ozet).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.DegisimOrani).HasPrecision(5, 4);
            e.Property(x => x.Not).HasMaxLength(500);
            e.HasMany(x => x.Bulgular).WithOne().HasForeignKey(x => x.SurumId);
        });
        m.Entity<SurumBulgu>(e =>
        {
            e.ToTable("SurumBulgu", "epikriz");
            e.Property(x => x.Kod).HasMaxLength(32);
            e.Property(x => x.Seviye).HasMaxLength(8);
            e.Property(x => x.Bolum).HasMaxLength(8);
            e.HasIndex(x => x.Kod);
        });
        m.Entity<Kullanici>(e => { e.ToTable("Kullanici", "guvenlik"); e.HasIndex(x => x.KullaniciAdi).IsUnique(); });
    }
}

public class TasarimFabrikasi : IDesignTimeDbContextFactory<EpikrizDbContext>
{
    public EpikrizDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<EpikrizDbContext>()
        .UseSqlServer(@"Server=.\SQLEXPRESS01;Database=MiniEpikriz;Integrated Security=True;TrustServerCertificate=True", s => s.UseCompatibilityLevel(160)).Options);
}
