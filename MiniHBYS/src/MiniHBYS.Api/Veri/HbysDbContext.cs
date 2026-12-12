using Microsoft.EntityFrameworkCore;

namespace MiniHBYS.Api.Veri;

public class HbysDbContext(DbContextOptions<HbysDbContext> options) : DbContext(options)
{
    public DbSet<Brans> Branslar => Set<Brans>();
    public DbSet<Hekim> Hekimler => Set<Hekim>();
    public DbSet<Icd10> Icd10Kodlari => Set<Icd10>();
    public DbSet<LoincTest> LoincTestleri => Set<LoincTest>();
    public DbSet<SutIslem> SutIslemleri => Set<SutIslem>();

    public DbSet<Hasta> Hastalar => Set<Hasta>();
    public DbSet<Basvuru> Basvurular => Set<Basvuru>();
    public DbSet<Muayene> Muayeneler => Set<Muayene>();
    public DbSet<Tani> Tanilar => Set<Tani>();
    public DbSet<HizmetIstemi> HizmetIstemleri => Set<HizmetIstemi>();
    public DbSet<LabSonuc> LabSonuclari => Set<LabSonuc>();

    public DbSet<ENabizPaket> ENabizPaketleri => Set<ENabizPaket>();
    public DbSet<DenetimKaydi> DenetimKayitlari => Set<DenetimKaydi>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("hbys");
        // Protokol numarası için SQL Server SEQUENCE — eşzamanlı kayıtlarda çakışmasız sıra.
        b.HasSequence<long>("ProtokolSirasi").StartsAt(1).IncrementsBy(1);

        // --- Referans ---
        b.Entity<Brans>(e =>
        {
            e.ToTable("Brans", "ref");
            e.HasKey(x => x.Kod);
            e.Property(x => x.Kod).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Ad).HasMaxLength(100);
        });
        b.Entity<Hekim>(e =>
        {
            e.ToTable("Hekim", "ref");
            e.Property(x => x.Ad).HasMaxLength(50);
            e.Property(x => x.Soyad).HasMaxLength(50);
            e.Property(x => x.TescilNo).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.BransKodu).HasMaxLength(10).IsUnicode(false);
            e.HasOne(x => x.Brans).WithMany().HasForeignKey(x => x.BransKodu).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Icd10>(e =>
        {
            e.ToTable("Icd10", "ref");
            e.HasKey(x => x.Kod);
            e.Property(x => x.Kod).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Ad).HasMaxLength(250);
        });
        b.Entity<LoincTest>(e =>
        {
            e.ToTable("LoincTest", "ref");
            e.HasKey(x => x.Kod);
            e.Property(x => x.Kod).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Ad).HasMaxLength(200);
            e.Property(x => x.Birim).HasMaxLength(30);
            foreach (var p in new[] { "RefAlt", "RefUst", "PanikAlt", "PanikUst" })
                e.Property(p).HasPrecision(12, 3);
        });
        b.Entity<SutIslem>(e =>
        {
            e.ToTable("SutIslem", "ref");
            e.HasKey(x => x.Kod);
            e.Property(x => x.Kod).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Ad).HasMaxLength(200);
            e.Property(x => x.Fiyat).HasPrecision(12, 2);
            // EF Core primitive collection: SQL Server'da JSON dizisi olarak saklanır.
            e.PrimitiveCollection(x => x.UyumluTaniOnekleri);
            e.PrimitiveCollection(x => x.LoincKodlari);
        });

        // --- Klinik ---
        b.Entity<Hasta>(e =>
        {
            e.Property(x => x.Tckn).HasMaxLength(11).IsFixedLength().IsUnicode(false);
            e.HasIndex(x => x.Tckn).IsUnique();
            e.HasIndex(x => new { x.Soyad, x.Ad });
            e.Property(x => x.Ad).HasMaxLength(50);
            e.Property(x => x.Soyad).HasMaxLength(50);
            e.Property(x => x.Telefon).HasMaxLength(15).IsUnicode(false);
        });
        b.Entity<Basvuru>(e =>
        {
            e.Property(x => x.ProtokolNo).HasMaxLength(20).IsUnicode(false);
            e.HasIndex(x => x.ProtokolNo).IsUnique();
            e.HasIndex(x => new { x.BasvuruZamani, x.Durum });
            e.Property(x => x.BransKodu).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.ProvizyonTakipNo).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.ProvizyonMesaji).HasMaxLength(500);
            e.Property(x => x.SatirVersiyonu).IsRowVersion();
            e.HasOne(x => x.Hasta).WithMany(h => h.Basvurular).HasForeignKey(x => x.HastaId);
            e.HasOne(x => x.Brans).WithMany().HasForeignKey(x => x.BransKodu).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Hekim).WithMany().HasForeignKey(x => x.HekimId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Muayene).WithOne().HasForeignKey<Muayene>(m => m.BasvuruId);
            e.HasMany(x => x.Tanilar).WithOne().HasForeignKey(t => t.BasvuruId);
            e.HasMany(x => x.Istemler).WithOne().HasForeignKey(i => i.BasvuruId);
        });
        b.Entity<Muayene>(e =>
        {
            e.Property(x => x.Sikayet).HasMaxLength(2000);
            e.Property(x => x.Hikaye).HasMaxLength(4000);
            e.Property(x => x.Bulgu).HasMaxLength(4000);
            e.Property(x => x.Plan).HasMaxLength(2000);
        });
        b.Entity<Tani>(e =>
        {
            e.Property(x => x.Icd10Kodu).HasMaxLength(10).IsUnicode(false);
            e.HasOne(x => x.Icd10).WithMany().HasForeignKey(x => x.Icd10Kodu).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.BasvuruId, x.Icd10Kodu }).IsUnique();
        });
        b.Entity<HizmetIstemi>(e =>
        {
            e.Property(x => x.SutKodu).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Endikasyon).HasMaxLength(1000);
            e.Property(x => x.SonucRaporu).HasMaxLength(4000);
            e.Ignore(x => x.SonucVar);
            e.HasOne(x => x.SutIslem).WithMany().HasForeignKey(x => x.SutKodu).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Sonuclar).WithOne().HasForeignKey(s => s.HizmetIstemiId);
            e.HasQueryFilter(x => !x.Iptal);
        });
        b.Entity<LabSonuc>(e =>
        {
            e.Property(x => x.LoincKodu).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Deger).HasPrecision(12, 3);
            e.HasOne(x => x.LoincTest).WithMany().HasForeignKey(x => x.LoincKodu).OnDelete(DeleteBehavior.Restrict);
        });

        // --- Entegrasyon ---
        b.Entity<ENabizPaket>(e =>
        {
            e.ToTable("ENabizPaket", "entegrasyon");
            e.Property(x => x.PaketKodu).HasMaxLength(5).IsUnicode(false);
            e.Property(x => x.SonHata).HasMaxLength(1000);
            e.Property(x => x.SysTakipNo).HasMaxLength(30).IsUnicode(false);
            // Kuyruk işçisinin sorgusu için: "durumu X olan ve zamanı gelmiş paketler"
            e.HasIndex(x => new { x.Durum, x.SonrakiDenemeZamani });
            e.HasIndex(x => x.BasvuruId);
        });

        // --- Güvenlik ---
        b.Entity<Kullanici>(e =>
        {
            e.ToTable("Kullanici", "guvenlik");
            e.Property(x => x.KullaniciAdi).HasMaxLength(50).IsUnicode(false);
            e.HasIndex(x => x.KullaniciAdi).IsUnique();
            e.Property(x => x.AdSoyad).HasMaxLength(100);
            e.Property(x => x.SifreHash).HasMaxLength(200).IsUnicode(false);
            e.Property(x => x.Rol).HasMaxLength(20).IsUnicode(false);
            e.HasOne(x => x.Hekim).WithMany().HasForeignKey(x => x.HekimId).OnDelete(DeleteBehavior.Restrict);
        });

        // --- Denetim ---
        b.Entity<DenetimKaydi>(e =>
        {
            e.ToTable("DenetimKaydi", "denetim");
            e.Property(x => x.Kullanici).HasMaxLength(50);
            e.Property(x => x.Islem).HasMaxLength(50).IsUnicode(false);
            e.Property(x => x.Varlik).HasMaxLength(50).IsUnicode(false);
            e.Property(x => x.VarlikId).HasMaxLength(50).IsUnicode(false);
            e.Property(x => x.OncekiHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
            e.Property(x => x.Hash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
            e.HasIndex(x => new { x.Varlik, x.VarlikId });
        });
    }
}
