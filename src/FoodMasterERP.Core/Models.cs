using System.Globalization;

namespace FoodMasterERP.Core;

/// <summary>المبالغ المالية تُخزَّن كأعداد صحيحة بالقروش (×100) لتجنب أخطاء الكسور العشرية.</summary>
public static class Money
{
    public const decimal Factor = 100m;
    public static long ToMinor(decimal v) => (long)decimal.Round(v * Factor, 0, MidpointRounding.AwayFromZero);
    public static decimal FromMinor(long v) => v / Factor;
    /// <summary>قاعدة العرض: من غير كسور لما المبلغ صحيح، وبكسرين بس لما فيه قروش.</summary>
    public static string Text(long minor) => Format(FromMinor(minor));
    public static string Text(decimal amount) => Format(amount);
    private static string Format(decimal amount)
        => amount == decimal.Round(amount, 2) && amount == decimal.Round(amount, 0)
            ? Fmt.Int(amount)
            : amount.ToString("#,##0.00", CultureInfo.InvariantCulture);
}

/// <summary>
/// تنسيق واحد للأرقام في البرنامج كله: الفاصلة العشرية "." والفاصلة الألفية "," دايماً،
/// مهما كانت لغة الجهاز. الاعتماد على لغة الجهاز كان بيطبع 42.000 كـ"42,000" لأن الفاصلة
/// العشرية في ar-EG هي ٫ اللي بتتشبه بالفاصلة الألفية، فالكارت كان بيقرأ 42 ألف.
/// </summary>
public static class Fmt
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static string Qty(decimal v) => v.ToString("#,##0.000", Inv);
    public static string Cost(decimal v) => v.ToString("#,##0.0000", Inv);
    public static string Plain(decimal v) => v.ToString("0.###", Inv);
    public static string Plain2(decimal v) => v.ToString("0.00", Inv);
    public static string Trim2(decimal v) => v.ToString("0.##", Inv);
    public static string Int(decimal v) => v.ToString("#,##0", Inv);
    public static string Int(long v) => v.ToString("#,##0", Inv);
    public static string Plain2(double v) => v.ToString("0.00", Inv);
}

public class CompanySettings
{
    public long Id { get; set; } = 1;
    public string CompanyName { get; set; } = "";
    public string LogoPath { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string TaxNumber { get; set; } = "";
    public string CurrencyCode { get; set; } = "EGP";
    public bool TaxEnabled { get; set; }
    public decimal DefaultTaxRate { get; set; }
    public bool AllowNegativeStock { get; set; }
    /// <summary>السماح بالبيع بالوحدة الأساسية (كيس/زجاجة). الافتراضي: البيع بالكرتونة فقط.</summary>
    public bool SellLooseAllowed { get; set; }
    public int ExpiryAlertDays { get; set; } = 30;
    public string CostingMethod { get; set; } = "WeightedAverage";
    public string BackupPath { get; set; } = "";
    public string DateFormat { get; set; } = "yyyy-MM-dd";
    public string InvoiceFooterNote { get; set; } = "";
    public string CostingMethodText => CostingMethod == "FIFO" ? "الوارد أولاً صادر أولاً" : "المتوسط المرجح";
}

public class Warehouse
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string ManagerName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public string StatusText => IsActive ? "نشط" : "موقوف";
    public override string ToString() => Name;
}

public class Category
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public long? ParentId { get; set; }
    public override string ToString() => Name;
}

public class Unit
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Symbol { get; set; } = "";
    public bool IsBaseUnit { get; set; }
    public override string ToString() => Name;
}

public class Product
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string Name { get; set; } = "";
    public string AlternateName { get; set; } = "";
    public long? CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string Brand { get; set; } = "";
    public long BaseUnitId { get; set; }
    public string BaseUnitName { get; set; } = "";
    public decimal PurchasePrice { get; set; }
    public decimal RetailPrice { get; set; }
    public decimal WholesalePrice { get; set; }
    public decimal MinQty { get; set; }
    public decimal ReorderQty { get; set; }
    public decimal DefaultTaxRate { get; set; }
    /// <summary>عدد الكراتين في الحمولة الواحدة (0 = لا حمولة).</summary>
    public int LoadCartons { get; set; }
    public bool TrackExpiry { get; set; }
    public bool IsActive { get; set; } = true;

    // محسوبة للعرض فقط
    public long PurchasePriceMinor { get; set; }
    public long RetailPriceMinor { get; set; }
    public long WholesalePriceMinor { get; set; }
    public decimal StockQty { get; set; }

    public string PurchasePriceText => Money.Text(PurchasePriceMinor);
    public string RetailPriceText => Money.Text(RetailPriceMinor);
    public string WholesalePriceText => Money.Text(WholesalePriceMinor);
    public string StockText => Fmt.Plain(StockQty);
    public string StatusText => IsActive ? "نشط" : "موقوف";
    public override string ToString() => $"{Code} - {Name}";
}

public class ProductUnit
{
    public long Id { get; set; }
    public long ProductId { get; set; }
    public long UnitId { get; set; }
    public string UnitName { get; set; } = "";
    public decimal FactorToBase { get; set; } = 1;
    public string Barcode { get; set; } = "";
    public long SalePriceMinor { get; set; }
    public long PurchasePriceMinor { get; set; }
    public string FactorText => Fmt.Plain(FactorToBase);
    public string SalePriceText => Money.Text(SalePriceMinor);
    public string PurchasePriceText => Money.Text(PurchasePriceMinor);
}

/// <summary>عميل أو مورد. Kind = "Customer" أو "Supplier".</summary>
public class Party
{
    public string Kind { get; set; } = "Customer";
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string Area { get; set; } = "";
    public string TaxNumber { get; set; } = "";
    public decimal CreditLimit { get; set; }
    public int PaymentTermsDays { get; set; }
    public decimal OpeningBalance { get; set; }
    public string Notes { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public decimal Balance { get; set; }

    public string BalanceText => Money.Text(Balance);
    public string StatusText => IsActive ? "نشط" : "موقوف";
    public string KindText => Kind == "Customer" ? "عميل" : "مورد";
    public override string ToString() => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} - {Name}";
}

public class Lot
{
    public long Id { get; set; }
    public long ProductId { get; set; }
    public string LotNumber { get; set; } = "";
    public string ProductionDate { get; set; } = "";
    public string ExpiryDate { get; set; } = "";
    public long? SupplierId { get; set; }
}

public class Document
{
    public long Id { get; set; }
    public string Type { get; set; } = "SalesInvoice";
    public string DocumentNo { get; set; } = "";
    public string DocumentDate { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public string PartyType { get; set; } = "Customer";
    public long? PartyId { get; set; }
    public string PartyName { get; set; } = "";
    public long WarehouseId { get; set; }
    public long? ToWarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public string Status { get; set; } = "Draft";
    public long SubtotalMinor { get; set; }
    public long DiscountTotalMinor { get; set; }
    public long InvoiceDiscountMinor { get; set; }
    public long TaxTotalMinor { get; set; }
    public long AdditionalCostsMinor { get; set; }
    public long GrandTotalMinor { get; set; }
    public long PaidTotalMinor { get; set; }
    public string Notes { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string PostedAt { get; set; } = "";
    public string CancelledAt { get; set; } = "";
    public long? OriginalDocumentId { get; set; }
    public string SupplierInvoiceNo { get; set; } = "";
    public string DueDate { get; set; } = "";

    public string TypeText => Type switch
    {
        "SalesInvoice" => "فاتورة بيع",
        "PurchaseInvoice" => "فاتورة شراء",
        "SalesReturn" => "مرتجع بيع",
        "PurchaseReturn" => "مرتجع شراء",
        "Transfer" => "تحويل مخزني",
        _ => Type
    };
    public string StatusText => Status switch { "Posted" => "مرحّل", "Cancelled" => "ملغي", _ => "مسودة" };
    public string SubtotalText => Money.Text(SubtotalMinor);
    public string DiscountText => Money.Text(DiscountTotalMinor);
    public string TaxText => Money.Text(TaxTotalMinor);
    public string GrandTotalText => Money.Text(GrandTotalMinor);
    public string PaidText => Money.Text(PaidTotalMinor);
    public string RemainingText => Money.Text(GrandTotalMinor - PaidTotalMinor);
    public decimal GrandTotal => Money.FromMinor(GrandTotalMinor);
    public decimal PaidTotal => Money.FromMinor(PaidTotalMinor);
}

public class DocumentItem
{
    public long Id { get; set; }
    public long DocumentId { get; set; }
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public long UnitId { get; set; }
    public string UnitName { get; set; } = "";
    public long LotId { get; set; }
    public string LotNumber { get; set; } = "";
    public decimal Qty { get; set; }
    public decimal FactorToBase { get; set; } = 1;
    public decimal QtyBase { get; set; }
    public long UnitPriceMinor { get; set; }
    public long DiscountMinor { get; set; }
    public decimal TaxRate { get; set; }
    public long TaxAmountMinor { get; set; }
    public long LineTotalMinor { get; set; }
    public decimal UnitCostAtPosting { get; set; }

    public string QtyText => Fmt.Qty(Qty);
    public string QtyBaseText => Fmt.Qty(QtyBase);
    public string UnitPriceText => Money.Text(UnitPriceMinor);
    public string DiscountText => Money.Text(DiscountMinor);
    public string TaxText => Money.Text(TaxAmountMinor);
    public string LineTotalText => Money.Text(LineTotalMinor);
}

public class StockRow
{
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public long ProductId { get; set; }
    public string Code { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string BaseUnitName { get; set; } = "";
    public long LotId { get; set; }
    public string LotNumber { get; set; } = "";
    public string ExpiryDate { get; set; } = "";
    public decimal QtyBase { get; set; }
    public decimal AvgCost { get; set; }
    public long RetailPriceMinor { get; set; }
    /// <summary>عدد الوحدات الأساسية في الكرتونة (1 = لا كراتين).</summary>
    public decimal CartonFactor { get; set; } = 1;

    /// <summary>المتاح بالكرتونة والفكة: 12 كرتونة + 4 كيس.</summary>
    public string CartonQtyText => Carton.Text(QtyBase, CartonFactor, BaseUnitName);

    public string QtyText => Fmt.Qty(QtyBase);
    public string AvgCostText => Fmt.Cost(AvgCost);
    public string ValueCostText => Money.Text(Money.ToMinor(QtyBase * AvgCost));
    public string ValueRetailText => Money.Text(Money.ToMinor(QtyBase * Money.FromMinor(RetailPriceMinor)));
}

public class StockMovement
{
    public long Id { get; set; }
    public string MovementDate { get; set; } = "";
    public string MovementType { get; set; } = "";
    public long? DocumentId { get; set; }
    public string DocumentNo { get; set; } = "";
    public long ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public long LotId { get; set; }
    public string LotNumber { get; set; } = "";
    public decimal QtyIn { get; set; }
    public decimal QtyOut { get; set; }
    public decimal BalanceAfter { get; set; }
    public decimal UnitCost { get; set; }
    public string Notes { get; set; } = "";

    public string QtyInText => QtyIn == 0 ? "" : Fmt.Qty(QtyIn);
    public string QtyOutText => QtyOut == 0 ? "" : Fmt.Qty(QtyOut);
    public string BalanceText => Fmt.Qty(BalanceAfter);
    public string UnitCostText => Fmt.Cost(UnitCost);
    public string TypeText => MovementType switch
    {
        "PurchaseIn" => "وارد شراء",
        "SalesOut" => "منصرف بيع",
        "PurchaseReturn" => "مرتجع شراء",
        "SalesReturn" => "مرتجع بيع",
        "AdjustmentIn" => "تسوية زيادة",
        "AdjustmentOut" => "تسوية نقص",
        "TransferIn" => "تحويل وارد",
        "TransferOut" => "تحويل صادر",
        "Opening" => "رصيد افتتاحي",
        _ when MovementType.StartsWith("Reversal") => "عكس حركة",
        _ => MovementType
    };
}

public class LowStockRow
{
    public long ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal StockQty { get; set; }
    public decimal MinQty { get; set; }
    public decimal ReorderQty { get; set; }
    public string StockText => Fmt.Qty(StockQty);
    public string MinText => Fmt.Qty(MinQty);
    public string ReorderText => Fmt.Qty(ReorderQty);
}

public class ExpiryRow
{
    public long LotId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string LotNumber { get; set; } = "";
    public string ExpiryDate { get; set; } = "";
    public decimal QtyBase { get; set; }
    public int DaysLeft { get; set; }
    public string QtyText => Fmt.Qty(QtyBase);
    public string DaysText => DaysLeft < 0 ? $"منتهي منذ {-DaysLeft} يوم" : $"{DaysLeft} يوم";
}

public class DashboardStats
{
    public long SalesToday { get; set; }
    public long SalesMonth { get; set; }
    public long PurchasesToday { get; set; }
    public long PurchasesMonth { get; set; }
    public long StockValueCost { get; set; }
    public long StockValueRetail { get; set; }
    public long Receivables { get; set; }
    public long Payables { get; set; }
    public long CogsMonth { get; set; }
    public long ExpensesMonth { get; set; }
    public int ProductCount { get; set; }
    public int LowStockCount { get; set; }
    public int ExpiringCount { get; set; }
    public int ExpiredCount { get; set; }
    public long EstimatedProfitMonth => SalesMonth - CogsMonth - ExpensesMonth;
    public List<(string Day, long Amount)> SalesTrend { get; set; } = new();
    public List<(string Name, decimal Qty, long Amount)> TopProducts { get; set; } = new();
}

public class AuditEntry
{
    public long Id { get; set; }
    public string ActionDate { get; set; } = "";
    public string EntityType { get; set; } = "";
    public long EntityId { get; set; }
    public string Action { get; set; } = "";
    public string NewValuesJson { get; set; } = "";
    public string Reason { get; set; } = "";
    public string ActionText => Action switch
    {
        "Insert" => "إضافة",
        "Update" => "تعديل",
        "Post" => "ترحيل",
        "Cancel" => "إلغاء",
        "Deactivate" => "إيقاف",
        "Backup" => "نسخة احتياطية",
        "Restore" => "استعادة",
        _ => Action
    };
}

public class CashAccount
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string AccountType { get; set; } = "Cash";
    public decimal OpeningBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public decimal Balance { get; set; }
    public string TypeText => AccountType == "Bank" ? "بنك" : "خزينة";
    public string BalanceText => Money.Text(Balance);
    public string OpeningText => Money.Text(OpeningBalance);
    public override string ToString() => Name;
}

public class Payment
{
    public long Id { get; set; }
    public string PaymentNo { get; set; } = "";
    public string PaymentDate { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public string Direction { get; set; } = "Receipt";
    public string PartyType { get; set; } = "Customer";
    public long? PartyId { get; set; }
    public string PartyName { get; set; } = "";
    public long CashAccountId { get; set; }
    public string CashAccountName { get; set; } = "";
    public string Method { get; set; } = "نقدي";
    public long AmountMinor { get; set; }
    public string ReferenceNo { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Status { get; set; } = "Posted";
    public string CreatedAt { get; set; } = "";
    public long AllocatedMinor { get; set; }

    public string DirectionText => Direction == "Receipt" ? "سند قبض" : "سند صرف";
    public string AmountText => Money.Text(AmountMinor);
    public string AllocatedText => Money.Text(AllocatedMinor);
    public string StatusText => Status == "Cancelled" ? "ملغي" : "مرحّل";
}

public class PaymentAllocation
{
    public long Id { get; set; }
    public long PaymentId { get; set; }
    public long DocumentId { get; set; }
    public string DocumentNo { get; set; } = "";
    public long AllocatedMinor { get; set; }
    public string AllocatedText => Money.Text(AllocatedMinor);
}

public class ExpenseCategory
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public override string ToString() => Name;
}

public class Expense
{
    public long Id { get; set; }
    public string ExpenseNo { get; set; } = "";
    public string ExpenseDate { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public long? CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public long CashAccountId { get; set; }
    public string CashAccountName { get; set; } = "";
    public string Direction { get; set; } = "Expense";
    public string Description { get; set; } = "";
    public long AmountMinor { get; set; }
    public string Notes { get; set; } = "";
    public string Status { get; set; } = "Posted";

    public string DirectionText => Direction == "Income" ? "إيراد" : "مصروف";
    public string AmountText => Money.Text(AmountMinor);
}

public class LedgerRow
{
    public string Date { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Ref { get; set; } = "";
    public string Description { get; set; } = "";
    public long DebitMinor { get; set; }
    public long CreditMinor { get; set; }
    public long BalanceMinor { get; set; }
    public string DebitText => DebitMinor == 0 ? "" : Money.Text(DebitMinor);
    public string CreditText => CreditMinor == 0 ? "" : Money.Text(CreditMinor);
    public string BalanceText => Money.Text(BalanceMinor);
}

public class ReportColumn
{
    public string Header { get; set; } = "";
    public bool Numeric { get; set; }
    public string Format { get; set; } = "";
    public double Width { get; set; } = 1;
    public ReportColumn() { }
    public ReportColumn(string header, bool numeric = false, string format = "", double width = 1)
    {
        Header = header; Numeric = numeric; Format = format; Width = width;
    }
}

public class ReportTable
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public List<ReportColumn> Columns { get; set; } = new();
    public List<object?[]> Rows { get; set; } = new();
    public object?[]? Totals { get; set; }
    public bool Wide { get; set; }

    public static string Format(object? v, string format)
    {
        if (v == null) return "";
        if (v is string s) return s;
        if (v is DateTime dt) return dt.ToString("yyyy-MM-dd");
        if (v is long l) return format switch { "money" => Money.Text(l), "qty" => (l / 1000m).ToString("N3"), _ => Fmt.Int(l) };
        if (v is decimal d) return format switch { "money" => Money.Text(d), "qty" => Fmt.Qty(d), "cost" => Fmt.Cost(d), _ => Fmt.Plain2(d) };
        if (v is int i) return Fmt.Int(i);
        if (v is double db) return Fmt.Plain2(db);
        return v.ToString() ?? "";
    }
}

/// <summary>
/// حساب الكرتونة والفكة: البيع بالكرتونة، والمخزون يُعرض بالكرتونة + الفكة.
/// </summary>
public static class Carton
{
    public const string CartonName = "كرتونة";
    public const string LoadName = "حمولة";

    public static decimal Factor(decimal factor) => factor <= 1m ? 1m : factor;

    /// <summary>يقسم كمية بالوحدة الأساسية إلى كراتين كاملة + فكة.</summary>
    public static (long Cartons, decimal Loose) Split(decimal qtyBase, decimal factor)
    {
        var f = Factor(factor);
        if (f <= 1m) return (0, qtyBase);
        var cartons = (long)decimal.Floor(qtyBase / f);
        return (cartons, qtyBase - cartons * f);
    }

    /// <summary>يحوّل كراتين + فكة إلى كمية بالوحدة الأساسية.</summary>
    public static decimal ToBase(decimal cartons, decimal loose, decimal factor)
        => cartons * Factor(factor) + loose;

    /// <summary>عدد الكراتين في عدد من الحمولات.</summary>
    public static decimal LoadsToCartons(decimal loads, int loadCartons)
        => loadCartons <= 0 ? 0m : loads * loadCartons;

    /// <summary>كم حمولة تمثلها كمية من الكراتين.</summary>
    public static decimal CartonsToLoads(decimal cartons, int loadCartons)
        => loadCartons <= 0 ? 0m : cartons / loadCartons;

    public static string Num(decimal v) => v == decimal.Truncate(v) ? Fmt.Int(v) : Fmt.Plain(v);

    /// <summary>نص عربي للمتاح: "12 كرتونة + 4 كيس"، أو "4 كيس"، أو "0".</summary>
    public static string Text(decimal qtyBase, decimal factor, string baseUnitName)
    {
        var unit = string.IsNullOrWhiteSpace(baseUnitName) ? "وحدة" : baseUnitName.Trim();
        var f = Factor(factor);
        if (f <= 1m) return qtyBase == 0m ? "0" : Num(qtyBase) + " " + unit;
        var (cartons, loose) = Split(qtyBase, f);
        if (cartons == 0 && loose == 0m) return "0";
        var parts = new List<string>();
        if (cartons != 0) parts.Add(Fmt.Int(cartons) + " " + CartonName);
        if (loose != 0m) parts.Add(Num(loose) + " " + unit);
        return string.Join(" + ", parts);
    }
}

/// <summary>سطر مستند في شاشة النهارده.</summary>
public sealed class TodayDocRow
{
    public string DocumentNo { get; set; } = "";
    public string TypeText { get; set; } = "";
    public string PartyName { get; set; } = "";
    public long GrandTotalMinor { get; set; }
    public bool IsCash { get; set; }
    public string TimeText { get; set; } = "";
    /// <summary>تاريخ المستند (سنة-شهر-يوم) — السطر لازم يبان تاريخه، مش ساعة إنشائه بس.</summary>
    public string DocumentDate { get; set; } = "";
}

/// <summary>كل أرقام شاشة النهارده في قراءة واحدة.</summary>
public sealed class TodayBoard
{
    public long SalesTodayMinor { get; set; }
    public long SalesCashMinor { get; set; }
    public long SalesCreditMinor { get; set; }
    public long PurchasesTodayMinor { get; set; }
    public long PurchasesCreditMinor { get; set; }
    public long CashOnHandMinor { get; set; }
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public int OverdueCustomers { get; set; }
    public long OverdueMinor { get; set; }
    public int NeedPurchaseCount => LowStockCount + OutOfStockCount;
    public List<TodayDocRow> Docs { get; } = new();
    /// <summary>آخر 7 أيام مبيعات: (حرف اليوم، الإجمالي بالقرش).</summary>
    public List<(string Label, long AmountMinor)> Week { get; } = new();
}

/// <summary>سطر شاشة الأصناف: الصنف بوحدته الأساسية، الكرتونة وكام وحدة فيها، سعر الكرتونة، والتكلفة.</summary>
public sealed class ProductListRow
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string Name { get; set; } = "";
    public string BaseUnitName { get; set; } = "";
    public string CartonUnitName { get; set; } = "";
    public decimal CartonFactor { get; set; }
    public long CartonPriceMinor { get; set; }
    public long CostMinor { get; set; }
    public int LoadCartons { get; set; }
    public decimal MinQty { get; set; }
    public decimal StockQty { get; set; }
    public bool IsActive { get; set; } = true;

    public bool HasCarton => CartonFactor > 1m;
    public string CartonText => HasCarton ? Carton.Num(CartonFactor) + " " + BaseUnitName : "—";
    public string CartonPriceText => CartonPriceMinor > 0 ? Money.Text(CartonPriceMinor) : "—";
    public string CostText => Money.Text(CostMinor);
    /// <summary>تكلفة الكرتونة = سعر شراء وحدة الكرتونة زي ما هو (مش مضروب في عدد الوحدات تاني).</summary>
    public long CartonCostMinor => CostMinor;
    public string CartonCostText => Money.Text(CartonCostMinor);
    public string StatusText => !IsActive ? "موقوف" : StockQty <= 0 ? "خلص" : StockQty <= MinQty ? "تحت الحد" : "طبيعي";
    public string StatusKey => !IsActive ? "off" : StockQty <= 0 ? "bad" : StockQty <= MinQty ? "late" : "ok";
}

/// <summary>سطر شاشة العملاء/الموردين: الرصيد المستحق وتوزيعه على أعمار الفواتير وآخر حركة.</summary>
public sealed class PartyAgingRow
{
    public long PartyId { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public long BalanceMinor { get; set; }
    public long Bucket0Minor { get; set; }
    public long Bucket1Minor { get; set; }
    public long Bucket2Minor { get; set; }
    public long Bucket3Minor { get; set; }
    public string LastMovement { get; set; } = "";
    /// <summary>أقرب تاريخ استحقاق لفاتورة مفتوحة (فاضي لو مفيش).</summary>
    public string NearestDue { get; set; } = "";
    public int OldestDays { get; set; }

    public long Bucket31To90Minor => Bucket1Minor + Bucket2Minor;
    public string BalanceText => Money.Text(BalanceMinor);
    public string StatusText => OldestDays <= 30 ? "طبيعي" : OldestDays <= 90 ? "متأخر" : "متأخر جداً";
    public string StatusKey => OldestDays <= 30 ? "ok" : OldestDays <= 90 ? "late" : "bad";
}
