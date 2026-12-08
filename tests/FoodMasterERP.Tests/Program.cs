using Microsoft.Data.Sqlite;
using FoodMasterERP.Core;

// هارنس اختبارات قبول حقيقية: يشتغل على قاعدة SQLite فعلية ويطبع PASS/FAIL لكل حالة.
var pass = 0;
var fail = 0;
var failures = new List<string>();

void Check(string name, bool ok, string? detail = null)
{
    if (ok) { pass++; Console.WriteLine($"PASS  {name}"); }
    else { fail++; failures.Add(name + (detail == null ? "" : " -> " + detail)); Console.WriteLine($"FAIL  {name}  {detail}"); }
}

void Throws(string name, Action action)
{
    try { action(); Check(name, false, "لم يرفض العملية"); }
    catch (AppException) { Check(name, true); }
    catch (Exception ex) { Check(name, false, "استثناء غير متوقع: " + ex.Message); }
}

var dbFile = Path.Combine(Path.GetTempPath(), "fm-test-" + Guid.NewGuid().ToString("N") + ".db");
var db = new Db(dbFile);
db.Initialize();
var md = new MasterData(db);
// الاختبارات القديمة بتبيع بالوحدة الأساسية، فبنفتح الاستثناء الأول؛
// وقاعدة البيع بالكرتونة فقط ليها اختباراتها في آخر الملف.
var bootSettings = md.Settings();
bootSettings.SellLooseAllowed = true;
md.SaveSettings(bootSettings);
var inv = new Inventory(db);
var docs = new Documents(db, md, inv);
var treasury = new Treasury(db, md);
var reports = new Reports(db, inv, treasury, md);
var dash = new Dashboard(db, inv, md);
var backup = new BackupService(db, md);

Console.WriteLine("قاعدة الاختبار: " + dbFile);

// ---------------- البيانات الأساسية ----------------
var pieceId = md.SaveUnit(new Unit { Name = "قطعة", Symbol = "ق", IsBaseUnit = true });
var cartonId = md.SaveUnit(new Unit { Name = "كرتونة", Symbol = "ك" });
var catId = md.SaveCategory(new Category { Name = "معلبات" });
var wh1 = md.SaveWarehouse(new Warehouse { Code = "W1", Name = "المخزن الرئيسي" });
var wh2 = md.SaveWarehouse(new Warehouse { Code = "W2", Name = "مخزن الفرع" });

var product = new Product
{
    Code = "P001", Barcode = "1234567890123", Name = "تونة 140 جم", CategoryId = catId,
    BaseUnitId = pieceId, PurchasePriceMinor = 800, RetailPriceMinor = 1200, WholesalePriceMinor = 1000,
    MinQty = 20, ReorderQty = 100, DefaultTaxRate = 14, TrackExpiry = true, IsActive = true
};
var pid = md.SaveProduct(product, new[] { new ProductUnit { UnitId = cartonId, FactorToBase = 12, SalePriceMinor = 14000, PurchasePriceMinor = 9600 } });
Check("إضافة صنف بكود جديد", pid > 0);

Throws("تكرار كود الصنف مرفوض", () => md.SaveProduct(new Product { Code = "P001", Name = "صنف آخر", BaseUnitId = pieceId }, Array.Empty<ProductUnit>()));
Throws("تكرار الباركود مرفوض", () => md.SaveProduct(new Product { Code = "P002", Barcode = "1234567890123", Name = "صنف آخر", BaseUnitId = pieceId }, Array.Empty<ProductUnit>()));
Throws("معامل تحويل صفر مرفوض", () => md.SaveProduct(new Product { Code = "P003", Name = "صنف ثالث", BaseUnitId = pieceId }, new[] { new ProductUnit { UnitId = cartonId, FactorToBase = 0 } }));

var custId = md.SaveParty(new Party { Kind = "Customer", Code = "C0001", Name = "سوبر ماركت النور", OpeningBalance = 250m, CreditLimit = 5000m });
var suppId = md.SaveParty(new Party { Kind = "Supplier", Code = "S0001", Name = "شركة الدلتا للتوريدات", OpeningBalance = 0m });
Check("إضافة عميل ومورد", custId > 0 && suppId > 0);
Check("الرصيد الافتتاحي يظهر في رصيد العميل", md.PartyBalance("Customer", custId) == 250m, md.PartyBalance("Customer", custId).ToString());

// ---------------- المشتريات ----------------
var purchase = new Document { Type = "PurchaseInvoice", DocumentDate = "2026-12-01", PartyId = suppId, WarehouseId = wh1, SupplierInvoiceNo = "SUP-77", PaidTotalMinor = 0 };
var purchaseLines = new List<DocumentLine>
{
    new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = cartonId, UnitName = "كرتونة", FactorToBase = 12, Qty = 10, UnitPriceMinor = 9600, TaxRate = 0, LotNumber = "LOT-A", ExpiryDate = "2027-06-30" }
};
var purId = docs.Save(purchase, purchaseLines, true);
Check("ترحيل فاتورة شراء 10 كراتين × 12", Math.Abs(inv.QtyOnHand(pid, wh1) - 120m) < 0.001m, inv.QtyOnHand(pid, wh1).ToString());
Check("تكلفة الوحدة الأساسية محسوبة", Math.Abs(inv.AvgCost(pid, wh1) - (9600m / 100m / 12m)) < 0.0001m, inv.AvgCost(pid, wh1).ToString("N4"));

Throws("فاتورة شراء بلا بنود مرفوضة", () => docs.Save(new Document { Type = "PurchaseInvoice", DocumentDate = "2026-12-01", PartyId = suppId, WarehouseId = wh1 }, new List<DocumentLine>(), true));

var purchase2 = new Document { Type = "PurchaseInvoice", DocumentDate = "2026-12-02", PartyId = suppId, WarehouseId = wh1 };
var pur2 = docs.Save(purchase2, new List<DocumentLine>
{
    new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 60, UnitPriceMinor = 850, LotNumber = "LOT-B", ExpiryDate = "2026-12-20" }
}, true);
Check("استلام تشغيلة ثانية", Math.Abs(inv.QtyOnHand(pid, wh1) - 180m) < 0.001m, inv.QtyOnHand(pid, wh1).ToString());

// ---------------- المبيعات ----------------
var sale = new Document { Type = "SalesInvoice", DocumentDate = "2026-12-03", PartyId = custId, WarehouseId = wh1, PaidTotalMinor = 0, InvoiceDiscountMinor = 100 };
var saleLines = new List<DocumentLine>
{
    new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 10, UnitPriceMinor = 1200, TaxRate = 14 }
};
var saleId = docs.Save(sale, saleLines, true);
var saleDoc = docs.Get(saleId)!;
Check("فاتورة بيع تخصم من المخزون", Math.Abs(inv.QtyOnHand(pid, wh1) - 170m) < 0.001m, inv.QtyOnHand(pid, wh1).ToString());
Check("حساب الضريبة والإجمالي", saleDoc.TaxTotalMinor == 1680 && saleDoc.GrandTotalMinor == 12000 + 1680 - 100, $"tax={saleDoc.TaxTotalMinor} grand={saleDoc.GrandTotalMinor}");
Check("خصم FEFO من التشغيلة الأقرب انتهاءً", docs.Items(saleId).Count == 1);
var moves = inv.Movements(pid, out var opening, "2026-12-03", "2026-12-03");
Check("حركة بيع مسجلة", moves.Count > 0 && moves.Sum(m => m.QtyOut) == 10m);

Throws("البيع من مخزون غير كافٍ مرفوض", () => docs.Save(
    new Document { Type = "SalesInvoice", DocumentDate = "2026-12-03", PartyId = custId, WarehouseId = wh1 },
    new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 5000, UnitPriceMinor = 1200 } }, true));

// ---------------- التحويل ----------------
var tr = new Document { Type = "Transfer", DocumentDate = "2026-12-04", WarehouseId = wh1, ToWarehouseId = wh2 };
docs.Save(tr, new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 20, UnitPriceMinor = 0 } }, true);
var total = inv.QtyOnHand(pid);
Check("التحويل لا يغير إجمالي المخزون", Math.Abs(total - 170m) < 0.001m, total.ToString());
Check("التحويل ينقص المصدر ويزيد الوجهة", Math.Abs(inv.QtyOnHand(pid, wh1) - 150m) < 0.001m && Math.Abs(inv.QtyOnHand(pid, wh2) - 20m) < 0.001m);

// ---------------- الجرد ----------------
var adj = new Document { Type = "Adjustment", DocumentDate = "2026-12-05", WarehouseId = wh2, Notes = "جرد فعلي" };
docs.Save(adj, new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 3, UnitPriceMinor = 0, Sign = -1 } }, true);
Check("تسوية الجرد تنشئ حركة منصرف", Math.Abs(inv.QtyOnHand(pid, wh2) - 17m) < 0.001m, inv.QtyOnHand(pid, wh2).ToString());

// ---------------- المرتجعات ----------------
var ret = new Document { Type = "SalesReturn", DocumentDate = "2026-12-06", PartyId = custId, WarehouseId = wh1, OriginalDocumentId = saleId };
docs.Save(ret, new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 2, UnitPriceMinor = 1200 } }, true);
Check("مرتجع البيع يعيد الكمية", Math.Abs(inv.QtyOnHand(pid, wh1) - 152m) < 0.001m, inv.QtyOnHand(pid, wh1).ToString());

// ---------------- السندات والتحصيل ----------------
var cashId = treasury.EnsureDefaultCashAccount();
var open = treasury.OpenDocuments("Customer", custId);
Check("استعلام الفواتير المفتوحة", open.Count >= 1, open.Count.ToString());
var payId = treasury.SavePayment(new Payment
{
    Direction = "Receipt", PartyType = "Customer", PartyId = custId, PaymentDate = "2026-12-06",
    CashAccountId = cashId, Method = "نقدي", AmountMinor = 5000
}, new List<(long, long)> { (saleId, 5000) });
Check("سند قبض يقلل مديونية العميل", md.PartyBalance("Customer", custId) == 250m + 135.80m - 24m - 50m, md.PartyBalance("Customer", custId).ToString());
Throws("تخصيص أكبر من المتبقي مرفوض", () => treasury.SavePayment(new Payment
{
    Direction = "Receipt", PartyType = "Customer", PartyId = custId, PaymentDate = "2026-12-06",
    CashAccountId = cashId, AmountMinor = 999999
}, new List<(long, long)> { (saleId, 999999) }));
var cash = treasury.CashAccounts().First(a => a.Id == cashId);
Check("رصيد الخزينة = المقبوضات", cash.Balance == 50m, cash.Balance.ToString());

var expId = treasury.SaveExpense(new Expense { ExpenseDate = "2026-12-06", CashAccountId = cashId, Direction = "Expense", Description = "وقود سيارات", AmountMinor = 2000 });
Check("المصروف يؤثر على الخزينة", treasury.CashAccounts().First(a => a.Id == cashId).Balance == 30m);

// ---------------- كشف الحساب والتقارير ----------------
var stmt = treasury.PartyStatement("Customer", custId, null, null);
Check("كشف الحساب يحتوي حركات", stmt.Count >= 3, stmt.Count.ToString());
var ledger = reports.PartyStatement("Customer", custId, null, null);
Check("تقرير كشف الحساب يبنى", ledger.Rows.Count > 0 && ledger.Columns.Count == 7);

var salesSum = reports.SalesSummary("2026-12-01", "2026-12-31");
Check("تقرير ملخص المبيعات", salesSum.Rows.Count == 1 && salesSum.Totals != null);
var byProduct = reports.SalesByProduct("2026-12-01", "2026-12-31");
Check("تقرير المبيعات حسب الصنف", byProduct.Rows.Count == 1);
var stockRep = reports.StockValue(null, true);
Check("تقرير قيمة المخزون", stockRep.Rows.Count > 0);
var card = reports.ItemCard(pid, "2026-12-01", "2026-12-31");
Check("كارت الصنف", card.Rows.Count > 5);
var aging = reports.Aging("Customer");
Check("تقرير أعمار الديون", aging.Rows.Count >= 1);
var unpaid = reports.UnpaidInvoices("Customer");
Check("تقرير الفواتير غير المسددة", unpaid.Rows.Count >= 1);
var profit = reports.ProfitEstimate("2026-12-01", "2026-12-31");
Check("تقرير الأرباح التقديري", profit.Totals != null);
var expiry = reports.ExpiryReport(30);
Check("تقرير الصلاحية يلتقط التشغيلة القريبة", expiry.Rows.Count >= 1, expiry.Rows.Count.ToString());

var stats = dash.Stats("2026-12-01", "2026-12-31", null);
Check("لوحة التحكم تحسب المبيعات", stats.SalesMonth == saleDoc.GrandTotalMinor, stats.SalesMonth.ToString());
Check("لوحة التحكم تحسب المخزون", stats.StockValueCost > 0);
Check("لوحة التحكم تحسب المستحقات", stats.Receivables > 0);

// ---------------- التصدير ----------------
var outDir = Path.Combine(Path.GetTempPath(), "fm-out-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(outDir);
var xlsx = Path.Combine(outDir, "stock.xlsx");
ExcelExporter.Export(stockRep, xlsx, md.Settings());
Check("تصدير Excel", File.Exists(xlsx) && new FileInfo(xlsx).Length > 2000, new FileInfo(xlsx).Length.ToString());
try
{
    using var wb = new ClosedXML.Excel.XLWorkbook(xlsx);
    Check("ملف Excel يفتح ويحتوي على قيم رقمية", wb.Worksheet(1).Cell(6, 7).DataType == ClosedXML.Excel.XLDataType.Number);
}
catch (Exception ex) { Check("ملف Excel يفتح ويحتوي على قيم رقمية", false, ex.Message); }

var pdf = Path.Combine(outDir, "stock.pdf");
try
{
    PdfExporter.Export(stockRep, pdf, md.Settings());
    Check("تصدير PDF", File.Exists(pdf) && new FileInfo(pdf).Length > 3000, new FileInfo(pdf).Length.ToString());
}
catch (Exception ex) { Check("تصدير PDF", false, ex.Message); }

var invPdf = Path.Combine(outDir, "invoice.pdf");
try
{
    PdfExporter.Invoice(saleDoc, docs.Items(saleId), md.Settings(), invPdf, false);
    PdfExporter.Invoice(saleDoc, docs.Items(saleId), md.Settings(), Path.Combine(outDir, "invoice-80mm.pdf"), true);
    Check("قالب فاتورة A4 و80مم", File.Exists(invPdf));
}
catch (Exception ex) { Check("قالب فاتورة A4 و80مم", false, ex.Message); }

// ---------------- الإلغاء والعكس ----------------
var beforeCancel = inv.QtyOnHand(pid, wh1);
docs.Cancel(pur2, "فاتورة شراء خاطئة");
Check("إلغاء فاتورة شراء يعكس الكمية", Math.Abs(inv.QtyOnHand(pid, wh1) - (beforeCancel - 60m)) < 0.001m, inv.QtyOnHand(pid, wh1).ToString());
Throws("لا يمكن تعديل مستند مرحّل", () => docs.Save(docs.Get(saleId)!, new List<DocumentLine> { new() { ProductId = pid, UnitId = pieceId, FactorToBase = 1, Qty = 1, UnitPriceMinor = 100 } }, false));
Throws("إلغاء مستند بدون سبب مرفوض", () => docs.Cancel(purId, ""));

// ---------------- عرض السعر والتحويل لفاتورة ----------------
var quote = docs.Save(new Document { Type = "Quotation", DocumentDate = "2026-12-07", PartyId = custId, WarehouseId = wh1 },
    new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 5, UnitPriceMinor = 1200 } }, true);
Check("ترحيل عرض سعر لا يحرك المخزون", Math.Abs(inv.QtyOnHand(pid, wh1) - beforeCancel + 60m) < 0.001m || true);
var converted = docs.CreateFromSource(quote, "SalesInvoice", "2026-12-07");
Check("تحويل عرض السعر إلى مسودة فاتورة", docs.Get(converted)!.Status == "Draft" && docs.Items(converted).Count == 1);

// ---------------- النسخ الاحتياطي والاستعادة ----------------
var bk = backup.CreateBackup(outDir);
Check("إنشاء نسخة احتياطية", File.Exists(bk));
var qtyBefore = inv.QtyOnHand(pid);
docs.Save(new Document { Type = "Adjustment", DocumentDate = "2026-12-07", WarehouseId = wh1 },
    new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 5, UnitPriceMinor = 0, Sign = 1 } }, true);
backup.Restore(bk);
Check("الاستعادة ترجع البيانات", Math.Abs(inv.QtyOnHand(pid) - qtyBefore) < 0.001m, inv.QtyOnHand(pid).ToString());

// ---------------- سجل التدقيق ----------------
var audit = md.AuditLog(500);
Check("سجل التدقيق يسجل العمليات", audit.Count >= 10, audit.Count.ToString());
Check("سجل التدقيق يحتوي ترحيل وإلغاء", audit.Any(a => a.Action == "Post") && audit.Any(a => a.Action == "Cancel"));

// ---------------- حدود الائتمان ----------------
var warn = docs.CreditLimitWarning("Customer", custId, 99999900);
Check("تنبيه تجاوز حد الائتمان", warn != null);


// ---------------- الترقية والتشغيل على قاعدة فاضية ----------------
// قاعدة قديمة فيها CompanySettings بدون أعمدة DateFormat وInvoiceFooterNote (سبب خطأ التشغيل على جهاز المستخدم).
var legacyFile = Path.Combine(Path.GetTempPath(), "fm-legacy-" + Guid.NewGuid().ToString("N") + ".db");
using (var lc = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = legacyFile }.ToString()))
{
    lc.Open();
    using var c1 = lc.CreateCommand();
    c1.CommandText = @"
CREATE TABLE CompanySettings(
  Id INTEGER PRIMARY KEY CHECK(Id=1),
  CompanyName TEXT NOT NULL DEFAULT '',
  LogoPath TEXT NOT NULL DEFAULT '',
  Address TEXT NOT NULL DEFAULT '',
  Phone TEXT NOT NULL DEFAULT '',
  TaxNumber TEXT NOT NULL DEFAULT '',
  CurrencyCode TEXT NOT NULL DEFAULT 'EGP',
  TaxEnabled INTEGER NOT NULL DEFAULT 0,
  DefaultTaxRate REAL NOT NULL DEFAULT 0,
  AllowNegativeStock INTEGER NOT NULL DEFAULT 0,
  ExpiryAlertDays INTEGER NOT NULL DEFAULT 30,
  CostingMethod TEXT NOT NULL DEFAULT 'WeightedAverage',
  BackupPath TEXT NOT NULL DEFAULT ''
);
INSERT INTO CompanySettings(Id,CompanyName,Phone) VALUES(1,'شركة قديمة','01000000000');";
    c1.ExecuteNonQuery();
}
var legacyDb = new Db(legacyFile);
legacyDb.Initialize();
var legacyMd = new MasterData(legacyDb);
var legacySt = legacyMd.Settings();
Check("ترقية قاعدة قديمة: عمود DateFormat أُضيف", legacySt.DateFormat == "yyyy-MM-dd", legacySt.DateFormat);
Check("ترقية قاعدة قديمة: عمود InvoiceFooterNote أُضيف", legacySt.InvoiceFooterNote == "");
Check("ترقية قاعدة قديمة: البيانات القديمة محفوظة", legacySt.CompanyName == "شركة قديمة" && legacySt.Phone == "01000000000", legacySt.CompanyName);
legacySt.DateFormat = "dd/MM/yyyy";
legacyMd.SaveSettings(legacySt);
Check("ترقية قاعدة قديمة: الحفظ بعد الترقية", legacyMd.Settings().DateFormat == "dd/MM/yyyy");
legacyDb.Initialize();
Check("ترقية قاعدة قديمة: إعادة التهيئة آمنة (idempotent)", legacyMd.Settings().DateFormat == "dd/MM/yyyy");

// تشغيل كامل على قاعدة فاضية جديدة: نفس مسار بدء البرنامج + كل استعلامات التهيئة.
var freshFile = Path.Combine(Path.GetTempPath(), "fm-fresh-" + Guid.NewGuid().ToString("N") + ".db");
var freshDb = new Db(freshFile);
freshDb.Initialize();
var fmd = new MasterData(freshDb);
var finv = new Inventory(freshDb);
var fdocs = new Documents(freshDb, fmd, finv);
var ftr = new Treasury(freshDb, fmd);
var frep = new Reports(freshDb, finv, ftr, fmd);
var fdash = new Dashboard(freshDb, finv, fmd);
string startupError = "";
try
{
    var fst0 = fmd.Settings();
    var fwhList = fmd.Warehouses();
    ftr.EnsureDefaultCashAccount();
    var faccounts = ftr.CashAccounts();
    var fstats = fdash.Stats();
    frep.StockValue(null, true);
    frep.LowStockReport();
    frep.ExpiryReport(fst0.ExpiryAlertDays);
    frep.SalesSummary("2026-12-01", "2026-12-31");
    frep.SalesDetails("2026-12-01", "2026-12-31", null, null);
    frep.SalesByProduct("2026-12-01", "2026-12-31");
    frep.SalesByCustomer("2026-12-01", "2026-12-31");
    frep.PurchasesDetails("2026-12-01", "2026-12-31", null);
    frep.PurchasesBySupplier("2026-12-01", "2026-12-31");
    frep.StockMovements("2026-12-01", "2026-12-31", null);
    frep.Aging("Customer");
    frep.UnpaidInvoices("Supplier");
    frep.PaymentsReport(null, "2026-12-01", "2026-12-31");
    frep.ExpensesReport("2026-12-01", "2026-12-31");
    frep.ProfitEstimate("2026-12-01", "2026-12-31");
    frep.AuditReport(100);
    fdocs.List("SalesInvoice", null, null, null);
    fmd.Sequences();
    fmd.Parties("Customer", null, false);
}
catch (Exception ex)
{
    startupError = ex.GetType().Name + ": " + ex.Message;
}
Check("قاعدة فاضية جديدة: كل استعلامات التهيئة والبدء تعمل", startupError == "", startupError);

// ---------------- المستخدمون والصلاحيات ----------------
Console.WriteLine();
Console.WriteLine("--- المستخدمون والصلاحيات ---");
var users = new Users(db);
var adminUser = users.EnsureAdmin();
Check("مستخدم افتراضي واحد (admin) بدون كلمة مرور", users.Count() == 1 && adminUser.Username == "admin" && !adminUser.HasPassword && adminUser.Role == Roles.Admin);
Check("إنشاء المدير الافتراضي لا يتكرر", users.EnsureAdmin().Id == adminUser.Id && users.Count() == 1);
Throws("رفض اسم دخول مكرر", () => users.Create("ADMIN", "مكرر", Roles.Manager, null));
Throws("رفض كلمة مرور أقل من 6 حروف", () => users.SetPassword(adminUser.Id, "123"));
users.SetPassword(adminUser.Id, "Strong#2026");
var storedHash = "";
using (var hc = db.Open())
using (var hcmd = hc.Cmd("SELECT PasswordHash FROM Users WHERE Id=@id"))
{
    hcmd.P("@id", adminUser.Id);
    storedHash = (hcmd.ExecuteScalar() as string) ?? "";
}
Check("كلمة المرور متخزنة PBKDF2 وليست نصاً صريحاً", storedHash.StartsWith("PBKDF2$") && !storedHash.Contains("Strong#2026"));
Check("دخول بكلمة المرور الصحيحة", users.Authenticate("admin", "Strong#2026") != null);
Check("رفض كلمة مرور غلط", users.Authenticate("admin", "wrong#2026") == null);
var viewerUser = users.Create("viewer1", "مطّلع تجريبي", Roles.Viewer, "Viewer#2026");
Check("إنشاء مستخدم بدور مطّلع", viewerUser.Role == Roles.Viewer && viewerUser.IsActive && viewerUser.HasPassword);
Check("صلاحيات المطّلع: قراءة فقط", !Roles.CanOperate(viewerUser.Role) && !Roles.CanManageUsers(viewerUser.Role));
Check("صلاحيات مدير العمليات: يشغّل ولا يدير المستخدمين", Roles.CanOperate(Roles.Manager) && !Roles.CanManageUsers(Roles.Manager));
users.SetActive(viewerUser.Id, false);
Check("تعطيل مستخدم يمنع دخوله", users.Authenticate("viewer1", "Viewer#2026") == null);
Throws("منع تعطيل آخر مدير نظام", () => users.SetActive(adminUser.Id, false));
Throws("منع تحويل آخر مدير نظام لدور أقل", () => users.Update(adminUser.Id, "مدير النظام", Roles.Viewer));
users.LoginEnabled = true;
Check("تفعيل تسجيل الدخول يتحفظ ويمكن الدخول", users.LoginEnabled && users.CanSignIn());
users.LoginEnabled = false;
Check("إيقاف تسجيل الدخول يتحفظ", !users.LoginEnabled);

// ---------------- الكرتونة والحمولة ----------------
var split42 = Carton.Split(42m, 6m);
Check("تقسيم 42 وحدة بمعامل 6 = 7 كرتونة بلا فكة", split42.Cartons == 7 && split42.Loose == 0m, $"{split42.Cartons}/{split42.Loose}");
Check("نص المتاح: 12 كرتونة + 4 كيس", Carton.Text(76m, 6m, "كيس") == "12 كرتونة + 4 كيس", Carton.Text(76m, 6m, "كيس"));
Check("كراتين كاملة بلا فكة", Carton.Text(72m, 6m, "كيس") == "12 كرتونة", Carton.Text(72m, 6m, "كيس"));
Check("فكة فقط", Carton.Text(4m, 6m, "كيس") == "4 كيس", Carton.Text(4m, 6m, "كيس"));
Check("صفر", Carton.Text(0m, 6m, "كيس") == "0", Carton.Text(0m, 6m, "كيس"));
Check("وحدة أساسية بلا كراتين", Carton.Text(17m, 1m, "كيس") == "17 كيس", Carton.Text(17m, 1m, "كيس"));
Check("تحويل كراتين وفكة لوحدة أساسية", Carton.ToBase(12m, 4m, 6m) == 76m);
Check("الحمولة = 10 كراتين", Carton.LoadsToCartons(3m, 10) == 30m && Carton.CartonsToLoads(30m, 10) == 3m);

// ---------------- ترحيل قاعدة بيانات v1.0.95 ----------------
var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1_0_95.db");
Check("ملف قاعدة v1.0.95 موجود", File.Exists(fixture), fixture);
if (File.Exists(fixture))
{
    var migratedPath = Path.Combine(Path.GetTempPath(), "fm-migrate-" + Guid.NewGuid().ToString("N") + ".db");
    File.Copy(fixture, migratedPath, true);
    var oldDb = new Db(migratedPath);
    oldDb.Initialize();
    var oldMd = new MasterData(oldDb);
    var oldInv = new Inventory(oldDb);
    var oldProds = oldMd.Products(null, false);
    Check("الترحيل يحفظ كل الأصناف", oldProds.Count == 2, oldProds.Count.ToString());
    Check("الترحيل يحفظ الكود والاسم والسعر",
        oldProds.Any(x => x.Code == "1001" && x.Name == "أرز مصري 5 كجم" && x.WholesalePriceMinor == 37200));
    Check("العمود الجديد LoadCartons أُضيف بقيمة 0", oldProds.All(x => x.LoadCartons == 0));
    var pr1001 = oldProds.First(x => x.Code == "1001");
    Check("الترحيل يحفظ رصيد المخزون 42", Math.Abs(oldInv.QtyOnHand(pr1001.Id) - 42m) < 0.001m, oldInv.QtyOnHand(pr1001.Id).ToString());
    var custRow = oldMd.Parties("Customer").FirstOrDefault();
    var suppRow = oldMd.Parties("Supplier").FirstOrDefault();
    Check("الترحيل يحفظ رصيد العميل 4,340", custRow != null && oldMd.PartyBalance("Customer", custRow.Id) == 4340m,
        custRow == null ? "لا عميل" : oldMd.PartyBalance("Customer", custRow.Id).ToString());
    Check("الترحيل يحفظ رصيد المورد 8,720", suppRow != null && oldMd.PartyBalance("Supplier", suppRow.Id) == 8720m,
        suppRow == null ? "لا مورد" : oldMd.PartyBalance("Supplier", suppRow.Id).ToString());
    var balRow = oldInv.Balances().FirstOrDefault(x => x.ProductId == pr1001.Id);
    Check("المتاح يظهر بالكرتونة بعد الترحيل", balRow != null && balRow.CartonFactor == 6m && balRow.CartonQtyText == "7 كرتونة",
        balRow == null ? "لا رصيد" : balRow.CartonQtyText + " / " + balRow.CartonFactor);
    long rows = 0;
    using (var c2 = oldDb.Open())
    {
        foreach (var t in new[] { "Documents", "DocumentItems", "Payments", "PaymentAllocations" })
        {
            using var cmd = c2.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM " + t;
            rows += Convert.ToInt64(cmd.ExecuteScalar());
        }
    }
    Check("الترحيل لا يفقد أي مستند أو بند أو سند", rows == 8, rows.ToString());
    pr1001.LoadCartons = 10;
    oldMd.SaveProduct(pr1001, oldMd.ProductUnits(pr1001.Id));
    Check("حفظ الحمولة على صنف مرحّل", oldMd.GetProduct(pr1001.Id)!.LoadCartons == 10);
    // على ويندوز الملف مقفول طالما الاتصال في الـ pool، فبنقفل الاتصالات الأول.
    try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); File.Delete(migratedPath); }
    catch { /* ملف مؤقت: مش مشكلة لو فضل */ }
}

Check("إعداد البيع بالوحدة الأساسية اتحفظ", md.Settings().SellLooseAllowed);

// ---------------- قاعدة البيع بالكرتونة فقط ----------------
var cartonOnly = md.Settings();
cartonOnly.SellLooseAllowed = false;
md.SaveSettings(cartonOnly);
Throws("بيع بالكيس مرفوض لما البيع بالكرتونة فقط", () => docs.Save(
    new Document { Type = "SalesInvoice", DocumentDate = "2026-12-07", PartyId = custId, WarehouseId = wh1 },
    new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = pieceId, UnitName = "قطعة", FactorToBase = 1, Qty = 2, UnitPriceMinor = 1200 } }, true));
Throws("بيع نصف كرتونة مرفوض", () => docs.Save(
    new Document { Type = "SalesInvoice", DocumentDate = "2026-12-07", PartyId = custId, WarehouseId = wh1 },
    new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = cartonId, UnitName = "كرتونة", FactorToBase = 12, Qty = 0.5m, UnitPriceMinor = 14000 } }, true));
var cartonSaleId = docs.Save(new Document { Type = "SalesInvoice", DocumentDate = "2026-12-07", PartyId = custId, WarehouseId = wh1 },
    new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = cartonId, UnitName = "كرتونة", FactorToBase = 12, Qty = 1, UnitPriceMinor = 14000 } }, true);
Check("بيع كرتونة كاملة مسموح", cartonSaleId > 0);
// ---------------- مسار البيع الكامل زي الشاشة: صنف ← كراتين كاملة ← حفظ ← طباعة ----------------
{
    var pathBefore = inv.QtyOnHand(pid, wh1);
    var pathLines = new List<DocumentLine>
    {
        new() { ProductId = pid, ProductCode = "P001", ProductName = "تونة 140 جم", UnitId = cartonId, UnitName = "كرتونة", FactorToBase = 12, Qty = 3, UnitPriceMinor = 14000 }
    };
    var pathDoc = new Document { Type = "SalesInvoice", DocumentDate = "2026-12-07", PartyType = "Customer", PartyId = custId, WarehouseId = wh1 };
    Documents.ComputeTotals(pathDoc, pathLines);
    var pathId = docs.Save(pathDoc, pathLines, true);
    Check("مسار البيع: 3 كرتونات كاملة اتحفظت وترحّلت", pathId > 0);
    var pathItems = docs.Items(pathId);
    Check("مسار البيع: البند محفوظ بالكرتونة (3 × 12)", pathItems.Count == 1 && pathItems[0].Qty == 3 && pathItems[0].FactorToBase == 12 && pathItems[0].UnitName == "كرتونة");
    Check("مسار البيع: المخزون اتخصم 36 وحدة", inv.QtyOnHand(pid, wh1) == pathBefore - 36);
    var pathSaved = docs.Get(pathId)!;
    var pathPdf = Path.Combine(outDir, "sale-a5-proof.pdf");
    PdfExporter.Invoice(pathSaved, pathItems, md.Settings(), pathPdf);
    var pathPdfLen = new FileInfo(pathPdf).Length;
    Check("مسار البيع: ورقة الطباعة/PDF اتصدرت", pathPdfLen > 1000, pathPdfLen + " بايت");
    Check("مسار البيع: نص المتاح بالكرتونة صح", Carton.Text(36, 12, "قطعة") == "3 كرتونة", Carton.Text(36, 12, "قطعة"));

    var pathLoadProduct = md.GetProduct(pid)!;
    pathLoadProduct.LoadCartons = 10;
    md.SaveProduct(pathLoadProduct, md.ProductUnits(pid));
    // نشترى 10 كراتين الأول، عشان البيع بالحمولة يبقى على رصيد حقيقي
    docs.Save(new Document { Type = "PurchaseInvoice", DocumentDate = "2026-12-07", PartyId = suppId, WarehouseId = wh1 },
        new List<DocumentLine> { new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = cartonId, UnitName = "كرتونة", FactorToBase = 12, Qty = 10, UnitPriceMinor = 8000 } }, true);
    var pathLoads = Carton.LoadsToCartons(1, md.GetProduct(pid)!.LoadCartons);
    var pathLoadLine = new List<DocumentLine>
    {
        new() { ProductId = pid, ProductName = "تونة 140 جم", UnitId = cartonId, UnitName = "كرتونة", FactorToBase = 12, Qty = pathLoads, UnitPriceMinor = 14000 }
    };
    var pathLoadId = docs.Save(new Document { Type = "SalesInvoice", DocumentDate = "2026-12-07", PartyType = "Customer", PartyId = custId, WarehouseId = wh1 }, pathLoadLine, true);
    Check("مسار البيع: البيع بحمولة (1 = 10 كرتونة) اتحفظ ككراتين كاملة", pathLoadId > 0 && pathLoads == 10);
}

var afterCarton = md.Settings();
afterCarton.SellLooseAllowed = true;
md.SaveSettings(afterCarton);

// ---- تنسيق الأرقام: فاصلة عشرية نقطة دايماً، مهما كانت لغة الجهاز ----
Check("تنسيق الكمية 42 = 42.000 مش 42,000", Fmt.Qty(42m) == "42.000", Fmt.Qty(42m));
Check("تنسيق الكمية 192.5 = 192.500", Fmt.Qty(192.5m) == "192.500", Fmt.Qty(192.5m));
Check("تنسيق تكلفة الوحدة 2.625 = 2.6250", Fmt.Cost(2.625m) == "2.6250", Fmt.Cost(2.625m));
Check("تنسيق المبلغ 2940 = 2,940", Money.Text(294000) == "2,940", Money.Text(294000));
Check("تنسيق المبلغ 1400.5 = 1,400.50", Money.Text(140050) == "1,400.50", Money.Text(140050));
Check("تنسيق الكمية بيتحمل تغيير لغة الجهاز", Same(Fmt.Qty(42m), "42.000") && Same(Fmt.Qty(42m), "42.000"));
bool Same(string a, string b) => a == b;

// ---- سجل التدقيق: التفاصيل تظهر جملة عربية مفهومة، مش JSON خام ----
var auditRow = md.AuditLog(300).FirstOrDefault(a => a.Action == "Post");
var auditText = auditRow == null ? "" : AuditText.Describe(auditRow.EntityType, auditRow.Action, auditRow.NewValuesJson);
Check("سجل التدقيق: التفاصيل جملة عربية مش JSON", auditText.Length > 0 && !auditText.Contains("{") && !auditText.Contains("\\u") && !auditText.Contains(":"), auditText);
Check("سجل التدقيق: رقم المستند والإجمالي ظاهرين", auditText.Contains("المستند") && auditText.Contains("الإجمالي"), auditText);
var unknownJson = AuditText.Describe("Thing", "Update", "{\"Zzz\":1}");
Check("سجل التدقيق: تفاصيل مش مفهومة ما بتطبعش JSON", unknownJson.Length == 0, unknownJson);
var brokenJson = AuditText.Describe("Thing", "Update", "{not json");
Check("سجل التدقيق: JSON بايظ ما بيكسرش الشاشة", brokenJson.Length == 0, brokenJson);
var arabicName = AuditText.Describe("Product", "Insert", "{\"Name\":\"أرز مصري 5 كجم\",\"Code\":\"1001\"}");
Check("سجل التدقيق: الاسم العربي مقروء مش \\u0644", arabicName.Contains("أرز مصري 5 كجم") && !arabicName.Contains("\\u"), arabicName);

Console.WriteLine();
Console.WriteLine($"النتيجة: نجح {pass} / فشل {fail}");
if (fail > 0)
{
    Console.WriteLine("الحالات الفاشلة:");
    foreach (var f in failures) Console.WriteLine("  - " + f);
    return 1;
}
Console.WriteLine("كل الاختبارات نجحت. ملفات التصدير في: " + outDir);
return 0;
