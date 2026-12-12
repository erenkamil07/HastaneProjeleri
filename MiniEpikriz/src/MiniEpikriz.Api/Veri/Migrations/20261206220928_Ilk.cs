using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniEpikriz.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "epikriz");

            migrationBuilder.EnsureSchema(
                name: "klinik");

            migrationBuilder.EnsureSchema(
                name: "guvenlik");

            migrationBuilder.CreateTable(
                name: "Hastalar",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProtokolNo = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DogumTarihi = table.Column<DateOnly>(type: "date", nullable: false),
                    Cinsiyet = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hastalar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IcdKodlari",
                schema: "klinik",
                columns: table => new
                {
                    Kod = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Anahtarlar = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IcdKodlari", x => x.Kod);
                });

            migrationBuilder.CreateTable(
                name: "Kullanici",
                schema: "guvenlik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SifreHash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ServisId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanici", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LabTestleri",
                schema: "klinik",
                columns: table => new
                {
                    Kod = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Birim = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RefAlt = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    RefUst = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabTestleri", x => x.Kod);
                });

            migrationBuilder.CreateTable(
                name: "Servisler",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Servisler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Yatislar",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HastaId = table.Column<int>(type: "int", nullable: false),
                    ServisId = table.Column<int>(type: "int", nullable: false),
                    SorumluHekim = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    YatisZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TaburcuZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Sikayet = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Yatislar", x => x.Id);
                    table.CheckConstraint("CK_Yatis_Taburcu", "([Durum] = 'Yatan' AND [TaburcuZamani] IS NULL) OR ([Durum] = 'Taburcu' AND [TaburcuZamani] > [YatisZamani])");
                    table.ForeignKey(
                        name: "FK_Yatislar_Hastalar_HastaId",
                        column: x => x.HastaId,
                        principalSchema: "klinik",
                        principalTable: "Hastalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Yatislar_Servisler_ServisId",
                        column: x => x.ServisId,
                        principalSchema: "klinik",
                        principalTable: "Servisler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Epikriz",
                schema: "epikriz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YatisId = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AktifSurum = table.Column<int>(type: "int", nullable: false),
                    Onaylayan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OnayZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Epikriz", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Epikriz_Yatislar_YatisId",
                        column: x => x.YatisId,
                        principalSchema: "klinik",
                        principalTable: "Yatislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Islemler",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YatisId = table.Column<int>(type: "int", nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Sonuc = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Islemler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Islemler_Yatislar_YatisId",
                        column: x => x.YatisId,
                        principalSchema: "klinik",
                        principalTable: "Yatislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LabSonuclari",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YatisId = table.Column<int>(type: "int", nullable: false),
                    TestKod = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Deger = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabSonuclari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LabSonuclari_LabTestleri_TestKod",
                        column: x => x.TestKod,
                        principalSchema: "klinik",
                        principalTable: "LabTestleri",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LabSonuclari_Yatislar_YatisId",
                        column: x => x.YatisId,
                        principalSchema: "klinik",
                        principalTable: "Yatislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Notlar",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YatisId = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Yazar = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Metin = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Notlar_Yatislar_YatisId",
                        column: x => x.YatisId,
                        principalSchema: "klinik",
                        principalTable: "Yatislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Orderlar",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YatisId = table.Column<int>(type: "int", nullable: false),
                    Ilac = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Doz = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Yol = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Siklik = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Baslangic = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Bitis = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TaburcudaDevam = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Orderlar", x => x.Id);
                    table.CheckConstraint("CK_Order_Tarih", "[Bitis] IS NULL OR [Bitis] >= [Baslangic]");
                    table.ForeignKey(
                        name: "FK_Orderlar_Yatislar_YatisId",
                        column: x => x.YatisId,
                        principalSchema: "klinik",
                        principalTable: "Yatislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Tanilar",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YatisId = table.Column<int>(type: "int", nullable: false),
                    IcdKod = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tanilar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tanilar_IcdKodlari_IcdKod",
                        column: x => x.IcdKod,
                        principalSchema: "klinik",
                        principalTable: "IcdKodlari",
                        principalColumn: "Kod",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Tanilar_Yatislar_YatisId",
                        column: x => x.YatisId,
                        principalSchema: "klinik",
                        principalTable: "Yatislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Vitaller",
                schema: "klinik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YatisId = table.Column<int>(type: "int", nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Ates = table.Column<decimal>(type: "decimal(4,1)", precision: 4, scale: 1, nullable: false),
                    Nabiz = table.Column<int>(type: "int", nullable: false),
                    Sistolik = table.Column<int>(type: "int", nullable: false),
                    Diastolik = table.Column<int>(type: "int", nullable: false),
                    SpO2 = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vitaller", x => x.Id);
                    table.CheckConstraint("CK_Vital_Aralik", "[Ates] BETWEEN 30 AND 45 AND [SpO2] BETWEEN 40 AND 100 AND [Nabiz] BETWEEN 20 AND 250");
                    table.ForeignKey(
                        name: "FK_Vitaller_Yatislar_YatisId",
                        column: x => x.YatisId,
                        principalSchema: "klinik",
                        principalTable: "Yatislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EpikrizSurum",
                schema: "epikriz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EpikrizId = table.Column<int>(type: "int", nullable: false),
                    SurumNo = table.Column<int>(type: "int", nullable: false),
                    Uretici = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Olusturan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IcerikJson = table.Column<string>(type: "nvarchar(max)", maxLength: -1, nullable: false),
                    Ozet = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    HataSayisi = table.Column<int>(type: "int", nullable: false),
                    UyariSayisi = table.Column<int>(type: "int", nullable: false),
                    DegisimOrani = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    Not = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EpikrizSurum", x => x.Id);
                    table.CheckConstraint("CK_Surum_Oran", "[DegisimOrani] BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_EpikrizSurum_Epikriz_EpikrizId",
                        column: x => x.EpikrizId,
                        principalSchema: "epikriz",
                        principalTable: "Epikriz",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SurumBulgu",
                schema: "epikriz",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SurumId = table.Column<int>(type: "int", nullable: false),
                    Kod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Seviye = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Bolum = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SurumBulgu", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SurumBulgu_EpikrizSurum_SurumId",
                        column: x => x.SurumId,
                        principalSchema: "epikriz",
                        principalTable: "EpikrizSurum",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Epikriz_YatisId",
                schema: "epikriz",
                table: "Epikriz",
                column: "YatisId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EpikrizSurum_EpikrizId_SurumNo",
                schema: "epikriz",
                table: "EpikrizSurum",
                columns: new[] { "EpikrizId", "SurumNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Hastalar_ProtokolNo",
                schema: "klinik",
                table: "Hastalar",
                column: "ProtokolNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Islemler_YatisId",
                schema: "klinik",
                table: "Islemler",
                column: "YatisId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_KullaniciAdi",
                schema: "guvenlik",
                table: "Kullanici",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LabSonuclari_TestKod",
                schema: "klinik",
                table: "LabSonuclari",
                column: "TestKod");

            migrationBuilder.CreateIndex(
                name: "IX_LabSonuclari_YatisId_TestKod_Zaman",
                schema: "klinik",
                table: "LabSonuclari",
                columns: new[] { "YatisId", "TestKod", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Notlar_YatisId_Zaman",
                schema: "klinik",
                table: "Notlar",
                columns: new[] { "YatisId", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Orderlar_YatisId",
                schema: "klinik",
                table: "Orderlar",
                column: "YatisId");

            migrationBuilder.CreateIndex(
                name: "IX_Servisler_Kod",
                schema: "klinik",
                table: "Servisler",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SurumBulgu_Kod",
                schema: "epikriz",
                table: "SurumBulgu",
                column: "Kod");

            migrationBuilder.CreateIndex(
                name: "IX_SurumBulgu_SurumId",
                schema: "epikriz",
                table: "SurumBulgu",
                column: "SurumId");

            migrationBuilder.CreateIndex(
                name: "IX_Tanilar_IcdKod",
                schema: "klinik",
                table: "Tanilar",
                column: "IcdKod");

            migrationBuilder.CreateIndex(
                name: "IX_Tanilar_YatisId_IcdKod",
                schema: "klinik",
                table: "Tanilar",
                columns: new[] { "YatisId", "IcdKod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vitaller_YatisId_Zaman",
                schema: "klinik",
                table: "Vitaller",
                columns: new[] { "YatisId", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Yatislar_HastaId",
                schema: "klinik",
                table: "Yatislar",
                column: "HastaId");

            migrationBuilder.CreateIndex(
                name: "IX_Yatislar_ServisId_Durum",
                schema: "klinik",
                table: "Yatislar",
                columns: new[] { "ServisId", "Durum" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Islemler",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "Kullanici",
                schema: "guvenlik");

            migrationBuilder.DropTable(
                name: "LabSonuclari",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "Notlar",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "Orderlar",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "SurumBulgu",
                schema: "epikriz");

            migrationBuilder.DropTable(
                name: "Tanilar",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "Vitaller",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "LabTestleri",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "EpikrizSurum",
                schema: "epikriz");

            migrationBuilder.DropTable(
                name: "IcdKodlari",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "Epikriz",
                schema: "epikriz");

            migrationBuilder.DropTable(
                name: "Yatislar",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "Hastalar",
                schema: "klinik");

            migrationBuilder.DropTable(
                name: "Servisler",
                schema: "klinik");
        }
    }
}
