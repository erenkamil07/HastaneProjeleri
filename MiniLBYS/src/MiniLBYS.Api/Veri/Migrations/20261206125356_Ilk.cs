using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniLBYS.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "lbys");

            migrationBuilder.EnsureSchema(
                name: "guvenlik");

            migrationBuilder.CreateSequence(
                name: "BarkodSirasi",
                schema: "lbys");

            migrationBuilder.CreateTable(
                name: "Cihazlar",
                schema: "lbys",
                columns: table => new
                {
                    Kod = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Protokol = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Port = table.Column<int>(type: "int", nullable: false),
                    NumuneTipi = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Aktif = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cihazlar", x => x.Kod);
                });

            migrationBuilder.CreateTable(
                name: "CihazMesajlari",
                schema: "lbys",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CihazKodu = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Yon = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Barkod = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    Ham = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Basarili = table.Column<bool>(type: "bit", nullable: false),
                    Hata = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CihazMesajlari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Hastalar",
                schema: "lbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tckn = table.Column<string>(type: "char(11)", unicode: false, fixedLength: true, maxLength: 11, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Soyad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DogumTarihi = table.Column<DateOnly>(type: "date", nullable: false),
                    Cinsiyet = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hastalar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kullanici",
                schema: "guvenlik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SifreHash = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    Rol = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanici", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Testler",
                schema: "lbys",
                columns: table => new
                {
                    LoincKodu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    KisaAd = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Bolum = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NumuneTipi = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Birim = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Ondalik = table.Column<int>(type: "int", nullable: false),
                    RefAlt = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: true),
                    RefUst = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: true),
                    PanikAlt = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: true),
                    PanikUst = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: true),
                    DeltaEsikYuzde = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: true),
                    OtomatikOnay = table.Column<bool>(type: "bit", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Testler", x => x.LoincKodu);
                });

            migrationBuilder.CreateTable(
                name: "Numuneler",
                schema: "lbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Barkod = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    HastaId = table.Column<int>(type: "int", nullable: false),
                    NumuneTipi = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Oncelik = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IsteyenBirim = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    IstemZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KabulZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KabulEden = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RedNedeni = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OnayZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SatirVersiyonu = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Numuneler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Numuneler_Hastalar_HastaId",
                        column: x => x.HastaId,
                        principalSchema: "lbys",
                        principalTable: "Hastalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Eslesmeler",
                schema: "lbys",
                columns: table => new
                {
                    CihazKodu = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    CihazTestKodu = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    LoincKodu = table.Column<string>(type: "varchar(10)", nullable: false),
                    Carpan = table.Column<decimal>(type: "decimal(12,6)", precision: 12, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Eslesmeler", x => new { x.CihazKodu, x.CihazTestKodu });
                    table.ForeignKey(
                        name: "FK_Eslesmeler_Cihazlar_CihazKodu",
                        column: x => x.CihazKodu,
                        principalSchema: "lbys",
                        principalTable: "Cihazlar",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Eslesmeler_Testler_LoincKodu",
                        column: x => x.LoincKodu,
                        principalSchema: "lbys",
                        principalTable: "Testler",
                        principalColumn: "LoincKodu",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Tetkikler",
                schema: "lbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NumuneId = table.Column<int>(type: "int", nullable: false),
                    LoincKodu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tetkikler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tetkikler_Numuneler_NumuneId",
                        column: x => x.NumuneId,
                        principalSchema: "lbys",
                        principalTable: "Numuneler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Tetkikler_Testler_LoincKodu",
                        column: x => x.LoincKodu,
                        principalSchema: "lbys",
                        principalTable: "Testler",
                        principalColumn: "LoincKodu",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Sonuclar",
                schema: "lbys",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TetkikId = table.Column<int>(type: "int", nullable: false),
                    CihazKodu = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    HamDeger = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Deger = table.Column<decimal>(type: "decimal(14,4)", precision: 14, scale: 4, nullable: true),
                    CihazBayragi = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    CihazNotu = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OlcumZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AlinmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Bayrak = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    Panik = table.Column<bool>(type: "bit", nullable: false),
                    OncekiDeger = table.Column<decimal>(type: "decimal(14,4)", precision: 14, scale: 4, nullable: true),
                    DeltaYuzde = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    DeltaAsildi = table.Column<bool>(type: "bit", nullable: false),
                    OtomatikOnaylandi = table.Column<bool>(type: "bit", nullable: false),
                    OnayEngelleri = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Aktif = table.Column<bool>(type: "bit", nullable: false),
                    TeknikOnaylayan = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TeknikOnayZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UzmanOnaylayan = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    UzmanOnayZamani = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sonuclar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sonuclar_Tetkikler_TetkikId",
                        column: x => x.TetkikId,
                        principalSchema: "lbys",
                        principalTable: "Tetkikler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PanikBildirimleri",
                schema: "lbys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SonucId = table.Column<long>(type: "bigint", nullable: false),
                    BildirilenKisi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BildirimYolu = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GeriOkumaYapildi = table.Column<bool>(type: "bit", nullable: false),
                    Not = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    BildirimZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Bildiren = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PanikBildirimleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PanikBildirimleri_Sonuclar_SonucId",
                        column: x => x.SonucId,
                        principalSchema: "lbys",
                        principalTable: "Sonuclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CihazMesajlari_CihazKodu_Id",
                schema: "lbys",
                table: "CihazMesajlari",
                columns: new[] { "CihazKodu", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Eslesmeler_CihazKodu_LoincKodu",
                schema: "lbys",
                table: "Eslesmeler",
                columns: new[] { "CihazKodu", "LoincKodu" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Eslesmeler_LoincKodu",
                schema: "lbys",
                table: "Eslesmeler",
                column: "LoincKodu");

            migrationBuilder.CreateIndex(
                name: "IX_Hastalar_Tckn",
                schema: "lbys",
                table: "Hastalar",
                column: "Tckn",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_KullaniciAdi",
                schema: "guvenlik",
                table: "Kullanici",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Numuneler_Barkod",
                schema: "lbys",
                table: "Numuneler",
                column: "Barkod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Numuneler_Durum_KabulZamani",
                schema: "lbys",
                table: "Numuneler",
                columns: new[] { "Durum", "KabulZamani" });

            migrationBuilder.CreateIndex(
                name: "IX_Numuneler_HastaId",
                schema: "lbys",
                table: "Numuneler",
                column: "HastaId");

            migrationBuilder.CreateIndex(
                name: "IX_PanikBildirimleri_SonucId",
                schema: "lbys",
                table: "PanikBildirimleri",
                column: "SonucId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sonuclar_Panik_Aktif",
                schema: "lbys",
                table: "Sonuclar",
                columns: new[] { "Panik", "Aktif" });

            migrationBuilder.CreateIndex(
                name: "UX_Sonuc_TetkikAktif",
                schema: "lbys",
                table: "Sonuclar",
                column: "TetkikId",
                unique: true,
                filter: "[Aktif] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Tetkikler_LoincKodu",
                schema: "lbys",
                table: "Tetkikler",
                column: "LoincKodu");

            migrationBuilder.CreateIndex(
                name: "IX_Tetkikler_NumuneId_LoincKodu",
                schema: "lbys",
                table: "Tetkikler",
                columns: new[] { "NumuneId", "LoincKodu" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CihazMesajlari",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Eslesmeler",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Kullanici",
                schema: "guvenlik");

            migrationBuilder.DropTable(
                name: "PanikBildirimleri",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Cihazlar",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Sonuclar",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Tetkikler",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Numuneler",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Testler",
                schema: "lbys");

            migrationBuilder.DropTable(
                name: "Hastalar",
                schema: "lbys");

            migrationBuilder.DropSequence(
                name: "BarkodSirasi",
                schema: "lbys");
        }
    }
}
