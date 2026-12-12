using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniHBYS.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "hbys");

            migrationBuilder.EnsureSchema(
                name: "ref");

            migrationBuilder.EnsureSchema(
                name: "denetim");

            migrationBuilder.EnsureSchema(
                name: "entegrasyon");

            migrationBuilder.CreateSequence(
                name: "ProtokolSirasi",
                schema: "hbys");

            migrationBuilder.CreateTable(
                name: "Brans",
                schema: "ref",
                columns: table => new
                {
                    Kod = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Brans", x => x.Kod);
                });

            migrationBuilder.CreateTable(
                name: "DenetimKaydi",
                schema: "denetim",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Kullanici = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Islem = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Varlik = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    VarlikId = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Detay = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OncekiHash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    Hash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DenetimKaydi", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ENabizPaket",
                schema: "entegrasyon",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    PaketKodu = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    Icerik = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Durum = table.Column<int>(type: "int", nullable: false),
                    DenemeSayisi = table.Column<int>(type: "int", nullable: false),
                    OlusturmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SonrakiDenemeZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GonderimZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SonHata = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SysTakipNo = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ENabizPaket", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Hastalar",
                schema: "hbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tckn = table.Column<string>(type: "char(11)", unicode: false, fixedLength: true, maxLength: 11, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Soyad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DogumTarihi = table.Column<DateOnly>(type: "date", nullable: false),
                    Cinsiyet = table.Column<int>(type: "int", nullable: false),
                    Telefon = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: true),
                    Guvence = table.Column<int>(type: "int", nullable: false),
                    KayitZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hastalar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Icd10",
                schema: "ref",
                columns: table => new
                {
                    Kod = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Icd10", x => x.Kod);
                });

            migrationBuilder.CreateTable(
                name: "LoincTest",
                schema: "ref",
                columns: table => new
                {
                    Kod = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Birim = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RefAlt = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true),
                    RefUst = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true),
                    PanikAlt = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true),
                    PanikUst = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoincTest", x => x.Kod);
                });

            migrationBuilder.CreateTable(
                name: "SutIslem",
                schema: "ref",
                columns: table => new
                {
                    Kod = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Kategori = table.Column<int>(type: "int", nullable: false),
                    Fiyat = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    EndikasyonZorunlu = table.Column<bool>(type: "bit", nullable: false),
                    UyumluTaniOnekleri = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GunlukMaxAdet = table.Column<int>(type: "int", nullable: false),
                    CinsiyetKisiti = table.Column<int>(type: "int", nullable: true),
                    MinBasamak = table.Column<int>(type: "int", nullable: false),
                    LoincKodlari = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SutIslem", x => x.Kod);
                });

            migrationBuilder.CreateTable(
                name: "Hekim",
                schema: "ref",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Soyad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BransKodu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    TescilNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hekim", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Hekim_Brans_BransKodu",
                        column: x => x.BransKodu,
                        principalSchema: "ref",
                        principalTable: "Brans",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Basvurular",
                schema: "hbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProtokolNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    HastaId = table.Column<int>(type: "int", nullable: false),
                    BransKodu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    HekimId = table.Column<int>(type: "int", nullable: false),
                    BasvuruZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Durum = table.Column<int>(type: "int", nullable: false),
                    ProvizyonDurumu = table.Column<int>(type: "int", nullable: false),
                    ProvizyonTakipNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    ProvizyonMesaji = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FaturaZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SatirVersiyonu = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Basvurular", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Basvurular_Brans_BransKodu",
                        column: x => x.BransKodu,
                        principalSchema: "ref",
                        principalTable: "Brans",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Basvurular_Hastalar_HastaId",
                        column: x => x.HastaId,
                        principalSchema: "hbys",
                        principalTable: "Hastalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Basvurular_Hekim_HekimId",
                        column: x => x.HekimId,
                        principalSchema: "ref",
                        principalTable: "Hekim",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HizmetIstemleri",
                schema: "hbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    SutKodu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Adet = table.Column<int>(type: "int", nullable: false),
                    Endikasyon = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IstemZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Iptal = table.Column<bool>(type: "bit", nullable: false),
                    SonucRaporu = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HizmetIstemleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HizmetIstemleri_Basvurular_BasvuruId",
                        column: x => x.BasvuruId,
                        principalSchema: "hbys",
                        principalTable: "Basvurular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HizmetIstemleri_SutIslem_SutKodu",
                        column: x => x.SutKodu,
                        principalSchema: "ref",
                        principalTable: "SutIslem",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Muayeneler",
                schema: "hbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    Sikayet = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Hikaye = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Bulgu = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Plan = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    GuncellemeZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Muayeneler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Muayeneler_Basvurular_BasvuruId",
                        column: x => x.BasvuruId,
                        principalSchema: "hbys",
                        principalTable: "Basvurular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Tanilar",
                schema: "hbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    Icd10Kodu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Tip = table.Column<int>(type: "int", nullable: false),
                    EklenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tanilar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tanilar_Basvurular_BasvuruId",
                        column: x => x.BasvuruId,
                        principalSchema: "hbys",
                        principalTable: "Basvurular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Tanilar_Icd10_Icd10Kodu",
                        column: x => x.Icd10Kodu,
                        principalSchema: "ref",
                        principalTable: "Icd10",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LabSonuclari",
                schema: "hbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HizmetIstemiId = table.Column<int>(type: "int", nullable: false),
                    LoincKodu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Deger = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    SonucZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReferansDisi = table.Column<bool>(type: "bit", nullable: false),
                    Panik = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabSonuclari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LabSonuclari_HizmetIstemleri_HizmetIstemiId",
                        column: x => x.HizmetIstemiId,
                        principalSchema: "hbys",
                        principalTable: "HizmetIstemleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LabSonuclari_LoincTest_LoincKodu",
                        column: x => x.LoincKodu,
                        principalSchema: "ref",
                        principalTable: "LoincTest",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Basvurular_BasvuruZamani_Durum",
                schema: "hbys",
                table: "Basvurular",
                columns: new[] { "BasvuruZamani", "Durum" });

            migrationBuilder.CreateIndex(
                name: "IX_Basvurular_BransKodu",
                schema: "hbys",
                table: "Basvurular",
                column: "BransKodu");

            migrationBuilder.CreateIndex(
                name: "IX_Basvurular_HastaId",
                schema: "hbys",
                table: "Basvurular",
                column: "HastaId");

            migrationBuilder.CreateIndex(
                name: "IX_Basvurular_HekimId",
                schema: "hbys",
                table: "Basvurular",
                column: "HekimId");

            migrationBuilder.CreateIndex(
                name: "IX_Basvurular_ProtokolNo",
                schema: "hbys",
                table: "Basvurular",
                column: "ProtokolNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DenetimKaydi_Varlik_VarlikId",
                schema: "denetim",
                table: "DenetimKaydi",
                columns: new[] { "Varlik", "VarlikId" });

            migrationBuilder.CreateIndex(
                name: "IX_ENabizPaket_BasvuruId",
                schema: "entegrasyon",
                table: "ENabizPaket",
                column: "BasvuruId");

            migrationBuilder.CreateIndex(
                name: "IX_ENabizPaket_Durum_SonrakiDenemeZamani",
                schema: "entegrasyon",
                table: "ENabizPaket",
                columns: new[] { "Durum", "SonrakiDenemeZamani" });

            migrationBuilder.CreateIndex(
                name: "IX_Hastalar_Soyad_Ad",
                schema: "hbys",
                table: "Hastalar",
                columns: new[] { "Soyad", "Ad" });

            migrationBuilder.CreateIndex(
                name: "IX_Hastalar_Tckn",
                schema: "hbys",
                table: "Hastalar",
                column: "Tckn",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Hekim_BransKodu",
                schema: "ref",
                table: "Hekim",
                column: "BransKodu");

            migrationBuilder.CreateIndex(
                name: "IX_HizmetIstemleri_BasvuruId",
                schema: "hbys",
                table: "HizmetIstemleri",
                column: "BasvuruId");

            migrationBuilder.CreateIndex(
                name: "IX_HizmetIstemleri_SutKodu",
                schema: "hbys",
                table: "HizmetIstemleri",
                column: "SutKodu");

            migrationBuilder.CreateIndex(
                name: "IX_LabSonuclari_HizmetIstemiId",
                schema: "hbys",
                table: "LabSonuclari",
                column: "HizmetIstemiId");

            migrationBuilder.CreateIndex(
                name: "IX_LabSonuclari_LoincKodu",
                schema: "hbys",
                table: "LabSonuclari",
                column: "LoincKodu");

            migrationBuilder.CreateIndex(
                name: "IX_Muayeneler_BasvuruId",
                schema: "hbys",
                table: "Muayeneler",
                column: "BasvuruId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tanilar_BasvuruId_Icd10Kodu",
                schema: "hbys",
                table: "Tanilar",
                columns: new[] { "BasvuruId", "Icd10Kodu" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tanilar_Icd10Kodu",
                schema: "hbys",
                table: "Tanilar",
                column: "Icd10Kodu");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DenetimKaydi",
                schema: "denetim");

            migrationBuilder.DropTable(
                name: "ENabizPaket",
                schema: "entegrasyon");

            migrationBuilder.DropTable(
                name: "LabSonuclari",
                schema: "hbys");

            migrationBuilder.DropTable(
                name: "Muayeneler",
                schema: "hbys");

            migrationBuilder.DropTable(
                name: "Tanilar",
                schema: "hbys");

            migrationBuilder.DropTable(
                name: "HizmetIstemleri",
                schema: "hbys");

            migrationBuilder.DropTable(
                name: "LoincTest",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "Icd10",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "Basvurular",
                schema: "hbys");

            migrationBuilder.DropTable(
                name: "SutIslem",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "Hastalar",
                schema: "hbys");

            migrationBuilder.DropTable(
                name: "Hekim",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "Brans",
                schema: "ref");

            migrationBuilder.DropSequence(
                name: "ProtokolSirasi",
                schema: "hbys");
        }
    }
}
