using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DozKalkan.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "doz");

            migrationBuilder.CreateTable(
                name: "GeriCagirmalar",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Gtin = table.Column<string>(type: "char(14)", unicode: false, fixedLength: true, maxLength: 14, nullable: false),
                    LotNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Neden = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Tarih = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GeriCagirmalar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Hastalar",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProtokolNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DogumTarihi = table.Column<DateOnly>(type: "date", nullable: false),
                    Cinsiyet = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    Yatak = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    KiloKg = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: false),
                    Alerjiler = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Tani = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hastalar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ilaclar",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Gtin = table.Column<string>(type: "char(14)", unicode: false, fixedLength: true, maxLength: 14, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    EtkenMadde = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Form = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Kuvvet = table.Column<decimal>(type: "decimal(10,3)", precision: 10, scale: 3, nullable: false),
                    KuvvetBirim = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    UygunYollar = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    YuksekRiskli = table.Column<bool>(type: "bit", nullable: false),
                    YuksekRiskNedeni = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ilaclar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kullanicilar",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SifreHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OnayAnahtari = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanicilar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Orderlar",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HastaId = table.Column<int>(type: "int", nullable: false),
                    IlacId = table.Column<int>(type: "int", nullable: false),
                    Doz = table.Column<decimal>(type: "decimal(10,3)", precision: 10, scale: 3, nullable: false),
                    DozBirim = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Yol = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    SiklikSaat = table.Column<int>(type: "int", nullable: false),
                    HekimAdi = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Not = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Durum = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Surum = table.Column<int>(type: "int", nullable: false),
                    GuncellemeZamani = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SatirSurumu = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Orderlar", x => x.Id);
                    table.CheckConstraint("CK_Order_DozPozitif", "[Doz] > 0");
                    table.CheckConstraint("CK_Order_Siklik", "[SiklikSaat] BETWEEN 1 AND 48");
                    table.ForeignKey(
                        name: "FK_Orderlar_Hastalar_HastaId",
                        column: x => x.HastaId,
                        principalSchema: "doz",
                        principalTable: "Hastalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Orderlar_Ilaclar_IlacId",
                        column: x => x.IlacId,
                        principalSchema: "doz",
                        principalTable: "Ilaclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderSurumleri",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    Surum = table.Column<int>(type: "int", nullable: false),
                    Doz = table.Column<decimal>(type: "decimal(10,3)", precision: 10, scale: 3, nullable: false),
                    DozBirim = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Yol = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    HekimAdi = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Neden = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Zaman = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderSurumleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderSurumleri_Orderlar_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "doz",
                        principalTable: "Orderlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanliDozlar",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    PlanlananZaman = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanliDozlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanliDozlar_Orderlar_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "doz",
                        principalTable: "Orderlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Uygulamalar",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanliDozId = table.Column<int>(type: "int", nullable: false),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    OrderSurum = table.Column<int>(type: "int", nullable: false),
                    HastaId = table.Column<int>(type: "int", nullable: false),
                    Gtin = table.Column<string>(type: "char(14)", unicode: false, fixedLength: true, maxLength: 14, nullable: false),
                    SeriNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    LotNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    Skt = table.Column<DateOnly>(type: "date", nullable: true),
                    Adet = table.Column<decimal>(type: "decimal(10,3)", precision: 10, scale: 3, nullable: true),
                    HemsireId = table.Column<int>(type: "int", nullable: false),
                    IkinciHemsireId = table.Column<int>(type: "int", nullable: true),
                    CihazId = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    CihazSira = table.Column<long>(type: "bigint", nullable: false),
                    CihazZamani = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SunucuZamani = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Kanal = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Sonuc = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Neden = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    NedenAciklama = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Gerekce = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    OncekiOzet = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Ozet = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Uygulamalar", x => x.Id);
                    table.CheckConstraint("CK_Uygulama_IkinciHemsireFarkli", "[IkinciHemsireId] IS NULL OR [IkinciHemsireId] <> [HemsireId]");
                    table.ForeignKey(
                        name: "FK_Uygulamalar_Kullanicilar_HemsireId",
                        column: x => x.HemsireId,
                        principalSchema: "doz",
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Uygulamalar_Kullanicilar_IkinciHemsireId",
                        column: x => x.IkinciHemsireId,
                        principalSchema: "doz",
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Uygulamalar_PlanliDozlar_PlanliDozId",
                        column: x => x.PlanliDozId,
                        principalSchema: "doz",
                        principalTable: "PlanliDozlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Incelemeler",
                schema: "doz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UygulamaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tur = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    AcilisZamani = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Karar = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    KapatanAdi = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    KapanisZamani = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Incelemeler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Incelemeler_Uygulamalar_UygulamaId",
                        column: x => x.UygulamaId,
                        principalSchema: "doz",
                        principalTable: "Uygulamalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GeriCagirmalar_Gtin_LotNo",
                schema: "doz",
                table: "GeriCagirmalar",
                columns: new[] { "Gtin", "LotNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Hastalar_ProtokolNo",
                schema: "doz",
                table: "Hastalar",
                column: "ProtokolNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ilaclar_Gtin",
                schema: "doz",
                table: "Ilaclar",
                column: "Gtin",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Incelemeler_Durum",
                schema: "doz",
                table: "Incelemeler",
                column: "Durum");

            migrationBuilder.CreateIndex(
                name: "IX_Incelemeler_UygulamaId",
                schema: "doz",
                table: "Incelemeler",
                column: "UygulamaId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanicilar_KullaniciAdi",
                schema: "doz",
                table: "Kullanicilar",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orderlar_HastaId",
                schema: "doz",
                table: "Orderlar",
                column: "HastaId");

            migrationBuilder.CreateIndex(
                name: "IX_Orderlar_IlacId",
                schema: "doz",
                table: "Orderlar",
                column: "IlacId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSurumleri_OrderId_Surum",
                schema: "doz",
                table: "OrderSurumleri",
                columns: new[] { "OrderId", "Surum" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanliDozlar_OrderId",
                schema: "doz",
                table: "PlanliDozlar",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanliDozlar_PlanlananZaman",
                schema: "doz",
                table: "PlanliDozlar",
                column: "PlanlananZaman");

            migrationBuilder.CreateIndex(
                name: "IX_Uygulamalar_CihazId_CihazSira",
                schema: "doz",
                table: "Uygulamalar",
                columns: new[] { "CihazId", "CihazSira" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Uygulamalar_HemsireId",
                schema: "doz",
                table: "Uygulamalar",
                column: "HemsireId");

            migrationBuilder.CreateIndex(
                name: "IX_Uygulamalar_IkinciHemsireId",
                schema: "doz",
                table: "Uygulamalar",
                column: "IkinciHemsireId");

            migrationBuilder.CreateIndex(
                name: "IX_Uygulamalar_SunucuZamani",
                schema: "doz",
                table: "Uygulamalar",
                column: "SunucuZamani");

            migrationBuilder.CreateIndex(
                name: "UX_Uygulama_TekKabul",
                schema: "doz",
                table: "Uygulamalar",
                column: "PlanliDozId",
                unique: true,
                filter: "[Sonuc] = 'Kabul'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GeriCagirmalar",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "Incelemeler",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "OrderSurumleri",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "Uygulamalar",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "Kullanicilar",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "PlanliDozlar",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "Orderlar",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "Hastalar",
                schema: "doz");

            migrationBuilder.DropTable(
                name: "Ilaclar",
                schema: "doz");
        }
    }
}
