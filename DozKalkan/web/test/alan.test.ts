// Mobil alan katmanı testleri: C# tarafıyla aynı vektörler. Çalıştır: npm test
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { coz, GS, kontrolBasamagi, KarekodHatasi } from '../src/hemsire/alan/karekod.ts';
import { imza, uret, coz as qrCoz, base64Coz, dilim } from '../src/hemsire/alan/onayQr.ts';
import { denetle, type DenetimGirdisi, type HastaBilgi, type IlacBilgi } from '../src/hemsire/alan/besDogru.ts';

test('HMAC bilinen vektör C# ile aynı (OnayQrTestleri.BilinenImza)', () => {
  const anahtar = Uint8Array.from({ length: 32 }, (_, i) => i + 1);
  assert.equal(imza(anahtar, 2, 59_000_000), 'c04aebf038c35152');
  assert.match(uret(anahtar, 7, Date.UTC(2026, 11, 18, 9)), /^DKO1\.7\.\d+\.[0-9a-f]{16}$/);
  assert.equal(dilim(Date.UTC(2026, 11, 18, 9, 0, 29)), dilim(Date.UTC(2026, 11, 18, 9)));
});

test('base64 çözücü', () => {
  assert.deepEqual(Array.from(base64Coz('AQIDBA==')), [1, 2, 3, 4]);
  assert.deepEqual(Array.from(base64Coz('/w==')), [255]);
});

test('QR biçim kontrolü', () => {
  assert.equal(qrCoz('DKO1.7.123.0123456789abcdeg'), null);
  assert.equal(qrCoz('DKO1.7.123'), null);
  assert.equal(qrCoz('DKO1.7.123.0123456789ABCDEF')?.imza, '0123456789abcdef');
});

const GTIN = '08699991000018';
test('GS1 kontrol basamağı ve çözme', () => {
  assert.equal(kontrolBasamagi('0869999100001'), 8);
  assert.equal(kontrolBasamagi('0950110153000'), 3);
  const k = coz(`01${GTIN}21ABC123${GS}17270630` + '10LOT-77');
  assert.deepEqual(k, { gtin: GTIN, seriNo: 'ABC123', skt: '2027-06-30', lotNo: 'LOT-77', uretim: null });
  assert.deepEqual(coz(`(01)${GTIN}(21)X1(17)270630(10)L9`), coz(`]d201${GTIN}21X1<GS>17270630` + '10L9'));
  assert.equal(coz(`01${GTIN}17280200`).skt, '2028-02-29');
  assert.throws(() => coz('0108699991000012'), KarekodHatasi);
  assert.throws(() => coz(`(01)${GTIN}(10)A(10)B`), /iki kez/);
});

const ayse: HastaBilgi = { id: 1, protokolNo: '2026120401', adSoyad: 'Ayşe Yılmaz', alerjiler: [] };
const fatma: HastaBilgi = { id: 3, protokolNo: '2026120403', adSoyad: 'Fatma Demir', alerjiler: [' metamizol '] };
const para: IlacBilgi = { id: 1, gtin: GTIN, ad: 'Parasetamol 500 mg tablet', etkenMadde: 'Parasetamol', form: 'Tablet', kuvvet: 500, kuvvetBirim: 'mg', uygunYollar: ['PO'], yuksekRiskli: false };
const simdi = Date.UTC(2026, 11, 18, 9);
const girdi = (o: Partial<DenetimGirdisi> = {}, dkGec = 0): DenetimGirdisi => ({
  bileklikHastasi: ayse, orderHastasi: ayse, order: { id: 1, hastaId: 1, surum: 1, doz: 1000, dozBirim: 'mg', yol: 'PO', iptal: false },
  orderIlaci: para, karekod: { gtin: GTIN, seriNo: 'S', skt: '2027-12-31', lotNo: 'L', uretim: null },
  planlanan: simdi - dkGec * 60_000, simdi, geriCagrili: false, dozZatenUygulandi: false, ...o,
});

test('beş doğru: hepsi geçer, 2 tablet, saat TR', () => {
  const s = denetle(girdi());
  assert.equal(s.engelli, false);
  assert.ok(s.kontroller.every((k) => k.durum === 'Gecti'));
  assert.equal(s.adet, 2);
  assert.match(s.kontroller[2].mesaj, /2 tablet/);
  assert.match(s.kontroller[4].mesaj, /12:00/);
});

test('beş doğru: engeller ve öncelik', () => {
  assert.equal(denetle(girdi({ bileklikHastasi: fatma })).ilkEngel?.kod, 'YANLIS_HASTA');
  assert.equal(denetle(girdi({ bileklikHastasi: fatma, orderHastasi: fatma, orderIlaci: { ...para, etkenMadde: 'Metamizol' } })).ilkEngel?.kod, 'ALERJI');
  assert.equal(denetle(girdi({ karekod: { ...girdi().karekod, skt: '2026-12-17' } })).ilkEngel?.kod, 'SKT_GECTI');
  assert.equal(denetle(girdi({ karekod: { ...girdi().karekod, skt: '2026-12-18' } })).engelli, false);
  assert.equal(denetle(girdi({ geriCagrili: true })).ilkEngel?.kod, 'GERI_CAGRILI');
  assert.equal(denetle(girdi({ order: { ...girdi().order, yol: 'IV' } })).ilkEngel?.kod, 'YANLIS_YOL');
});

test('beş doğru: zaman penceresi sınırları C# ile aynı', () => {
  const tablo: [number, string, boolean][] = [
    [0, 'ZAMANINDA', false], [30, 'ZAMANINDA', false], [-30, 'ZAMANINDA', false], [-31, 'ERKEN', true], [-60, 'ERKEN', true],
    [-61, 'COK_ERKEN', false], [31, 'GEC', true], [120, 'GEC', true], [121, 'KACIRILDI', true],
  ];
  for (const [dk, kod, gerekce] of tablo) {
    const s = denetle(girdi({}, dk));
    assert.equal(s.kontroller[4].kod, kod, `${dk} dk`);
    assert.equal(s.gerekceGerekli, gerekce, `${dk} dk gerekçe`);
  }
});

test('beş doğru: bölünmüş tablet ve yüksek risk', () => {
  assert.equal(denetle(girdi({ order: { ...girdi().order, doz: 250 } })).kontroller[2].kod, 'BOLUNMUS_DOZ');
  const s = denetle(girdi({ orderIlaci: { ...para, form: 'Kalem', yuksekRiskli: true } }));
  assert.equal(s.ciftOnayGerekli, true);
  assert.equal(s.kontroller[2].kod, 'YUKSEK_RISK');
});
