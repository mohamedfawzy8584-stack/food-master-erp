namespace FoodMasterERP.Core;

public sealed class Dashboard
{
    private readonly Db db;
    private readonly Inventory inv;
    private readonly MasterData md;

    public Dashboard(Db db, Inventory inv, MasterData md) { this.db = db; this.inv = inv; this.md = md; }

    public DashboardStats Stats(string? from = null, string? to = null, long? warehouseId = null)
    {
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("yyyy-MM-dd");
        from ??= monthStart;
        to ??= today;
        var stats = new DashboardStats();
        using var c = db.Open();
        var wh = warehouseId.HasValue && warehouseId > 0 ? warehouseId.Value : (long?)null;

        long Sum(string docType, string? f, string? t)
        {
            using var q = c.Cmd(@"SELECT COALESCE(SUM(GrandTotal),0) FROM Documents WHERE DocumentType=$t AND Status='Posted'
                                  AND ($f IS NULL OR DocumentDate >= $f) AND ($t2 IS NULL OR DocumentDate <= $t2)
                                  AND ($wh IS NULL OR WarehouseId=$wh)")
                .P("$t", docType).P("$f", f).P("$t2", t).P("$wh", wh);
            return q.ScalarLong();
        }

        stats.SalesMonth = Sum("SalesInvoice", from, to);
        stats.PurchasesMonth = Sum("PurchaseInvoice", from, to);
        stats.SalesToday = Sum("SalesInvoice", today, today);
        stats.PurchasesToday = Sum("PurchaseInvoice", today, today);

        using (var q = c.Cmd(@"SELECT COALESCE(SUM(i.QtyBase*i.UnitCostAtPosting),0) FROM DocumentItems i JOIN Documents d ON d.Id=i.DocumentId
                               WHERE d.DocumentType='SalesInvoice' AND d.Status='Posted'
                               AND ($f IS NULL OR d.DocumentDate >= $f) AND ($t IS NULL OR d.DocumentDate <= $t)
                               AND ($wh IS NULL OR d.WarehouseId=$wh)")
                 .P("$f", from).P("$t", to).P("$wh", wh))
            stats.CogsMonth = Money.ToMinor(q.ScalarDecimal());

        using (var q = c.Cmd(@"SELECT COALESCE(SUM(CASE WHEN Direction='Expense' THEN Amount ELSE -Amount END),0) FROM Expenses
                               WHERE Status='Posted' AND ($f IS NULL OR ExpenseDate >= $f) AND ($t IS NULL OR ExpenseDate <= $t)")
                 .P("$f", from).P("$t", to))
            stats.ExpensesMonth = q.ScalarLong();

        var value = inv.StockValue();
        stats.StockValueCost = value.Cost;
        stats.StockValueRetail = value.Retail;
        stats.Receivables = SumBalances("Customer");
        stats.Payables = SumBalances("Supplier");

        using (var q = c.Cmd("SELECT COUNT(*) FROM Products WHERE IsActive=1"))
            stats.ProductCount = (int)q.ScalarLong();
        stats.LowStockCount = inv.LowStock().Count;
        var settings = md.Settings();
        var expiring = inv.Expiring(settings.ExpiryAlertDays);
        stats.ExpiringCount = expiring.Count(x => x.DaysLeft >= 0);
        stats.ExpiredCount = expiring.Count(x => x.DaysLeft < 0);

        var start = DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd");
        var byDay = new Dictionary<string, long>();
        using (var q = c.Cmd(@"SELECT DocumentDate,COALESCE(SUM(GrandTotal),0) FROM Documents
                               WHERE DocumentType='SalesInvoice' AND Status='Posted' AND DocumentDate >= $f AND DocumentDate <= $t
                               GROUP BY DocumentDate").P("$f", start).P("$t", today))
        using (var r = q.ExecuteReader())
            while (r.Read()) byDay[r.S(0)] = r.L(1);
        for (var i = 29; i >= 0; i--)
        {
            var d = DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd");
            stats.SalesTrend.Add((d, byDay.TryGetValue(d, out var v) ? v : 0));
        }

        using (var q = c.Cmd(@"SELECT p.Name,SUM(i.QtyBase),SUM(i.LineTotal-i.TaxAmount) FROM DocumentItems i
                               JOIN Documents d ON d.Id=i.DocumentId JOIN Products p ON p.Id=i.ProductId
                               WHERE d.DocumentType='SalesInvoice' AND d.Status='Posted'
                               AND ($f IS NULL OR d.DocumentDate >= $f) AND ($t IS NULL OR d.DocumentDate <= $t)
                               GROUP BY i.ProductId ORDER BY SUM(i.LineTotal-i.TaxAmount) DESC LIMIT 10")
                 .P("$f", from).P("$t", to))
        using (var r = q.ExecuteReader())
            while (r.Read()) stats.TopProducts.Add((r.S(0), r.D(1), r.L(2)));

        return stats;
    }

    private long SumBalances(string kind)
    {
        using var c = db.Open();
        var table = kind == "Customer" ? "Customers" : "Suppliers";
        using var q = c.Cmd($@"SELECT COALESCE(SUM(
                     t.OpeningBalance
                     + COALESCE((SELECT SUM(CASE WHEN d.DocumentType IN ('SalesInvoice','PurchaseInvoice') THEN d.GrandTotal ELSE -d.GrandTotal END)
                                 FROM Documents d WHERE d.Status='Posted' AND d.PartyType=$k AND d.PartyId=t.Id),0)
                     - COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.Status='Posted' AND p.PartyType=$k AND p.PartyId=t.Id),0)),0)
                     FROM {table} t").P("$k", kind);
        return q.ScalarLong();
    }
    /// <summary>أرقام شاشة النهارده: مبيعات ومشتريات اليوم (نقدي/آجل)، الخزنة، النقص، المتأخرات، آخر المستندات، آخر 7 أيام.</summary>
    public TodayBoard Today()
    {
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var board = new TodayBoard();
        using var c = db.Open();

        using (var q = c.Cmd(@"SELECT COALESCE(SUM(GrandTotal),0),
                                      COALESCE(SUM(CASE WHEN PaidTotal>=GrandTotal THEN GrandTotal ELSE 0 END),0)
                               FROM Documents WHERE DocumentType='SalesInvoice' AND Status='Posted' AND DocumentDate=$d").P("$d", today))
        using (var r = q.ExecuteReader())
            if (r.Read()) { board.SalesTodayMinor = r.L(0); board.SalesCashMinor = r.L(1); }
        board.SalesCreditMinor = board.SalesTodayMinor - board.SalesCashMinor;

        using (var q = c.Cmd(@"SELECT COALESCE(SUM(GrandTotal),0),
                                      COALESCE(SUM(CASE WHEN PaidTotal<GrandTotal THEN GrandTotal-PaidTotal ELSE 0 END),0)
                               FROM Documents WHERE DocumentType='PurchaseInvoice' AND Status='Posted' AND DocumentDate=$d").P("$d", today))
        using (var r = q.ExecuteReader())
            if (r.Read()) { board.PurchasesTodayMinor = r.L(0); board.PurchasesCreditMinor = r.L(1); }

        using (var q = c.Cmd(@"SELECT COALESCE(SUM(
                    a.OpeningBalance
                    + COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.CashAccountId=a.Id AND p.Status='Posted' AND p.Direction='Receipt'),0)
                    - COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.CashAccountId=a.Id AND p.Status='Posted' AND p.Direction='Payment'),0)
                    - COALESCE((SELECT SUM(e.Amount) FROM Expenses e WHERE e.CashAccountId=a.Id AND e.Status='Posted' AND e.Direction='Expense'),0)
                    + COALESCE((SELECT SUM(e.Amount) FROM Expenses e WHERE e.CashAccountId=a.Id AND e.Status='Posted' AND e.Direction='Income'),0)),0)
                    FROM CashAccounts a WHERE a.IsActive=1"))
            board.CashOnHandMinor = q.ScalarLong();

        using (var q = c.Cmd(@"SELECT COALESCE(SUM(CASE WHEN q>0 AND q<=MinQty THEN 1 ELSE 0 END),0),
                                      COALESCE(SUM(CASE WHEN q<=0 THEN 1 ELSE 0 END),0)
                               FROM (SELECT p.MinQty AS MinQty,
                                            COALESCE((SELECT SUM(s.QtyBase) FROM StockBalances s WHERE s.ProductId=p.Id),0) AS q
                                     FROM Products p WHERE p.IsActive=1)"))
        using (var r = q.ExecuteReader())
            if (r.Read()) { board.LowStockCount = (int)r.L(0); board.OutOfStockCount = (int)r.L(1); }

        using (var q = c.Cmd(@"SELECT COUNT(DISTINCT PartyId),COALESCE(SUM(GrandTotal-PaidTotal),0) FROM Documents
                               WHERE DocumentType='SalesInvoice' AND Status='Posted' AND GrandTotal>PaidTotal
                               AND PartyId IS NOT NULL AND DueDate IS NOT NULL AND DueDate<>'' AND DueDate < $d").P("$d", today))
        using (var r = q.ExecuteReader())
            if (r.Read()) { board.OverdueCustomers = (int)r.L(0); board.OverdueMinor = r.L(1); }

        using (var q = c.Cmd(@"SELECT d.DocumentNo,d.DocumentType,COALESCE(cu.Name,su.Name,''),d.GrandTotal,d.PaidTotal,d.CreatedAt,d.DocumentDate
                               FROM Documents d
                               LEFT JOIN Customers cu ON cu.Id=d.PartyId AND d.PartyType='Customer'
                               LEFT JOIN Suppliers su ON su.Id=d.PartyId AND d.PartyType='Supplier'
                               WHERE d.Status<>'Cancelled' ORDER BY d.Id DESC LIMIT 6"))
        using (var r = q.ExecuteReader())
            while (r.Read())
            {
                var docNo = r.S(0);
                var type = r.S(1);
                var total = r.L(3);
                var paid = r.L(4);
                var stamp = r.S(5);
                var docDate = r.S(6);
                var time = "";
                if (DateTime.TryParse(stamp, out var created))
                {
                    var h = created.Hour % 12; if (h == 0) h = 12;
                    time = h + ":" + created.Minute.ToString("00") + " " + (created.Hour < 12 ? "ص" : "م");
                }
                board.Docs.Add(new TodayDocRow
                {
                    DocumentNo = docNo,
                    TypeText = type switch
                    {
                        "SalesInvoice" => "فاتورة بيع",
                        "PurchaseInvoice" => "فاتورة شراء",
                        "SalesReturn" => "مرتجع بيع",
                        "PurchaseReturn" => "مرتجع شراء",
                        "Transfer" => "تحويل مخزني",
                        "Quotation" => "عرض سعر",
                        "PurchaseOrder" => "أمر شراء",
                        _ => type
                    },
                    PartyName = r.S(2),
                    GrandTotalMinor = total,
                    IsCash = paid >= total && total > 0,
                    TimeText = time,
                    DocumentDate = docDate,
                });
            }

        var byDay = new Dictionary<string, long>();
        using (var q = c.Cmd(@"SELECT DocumentDate,COALESCE(SUM(GrandTotal),0) FROM Documents
                               WHERE DocumentType='SalesInvoice' AND Status='Posted' AND DocumentDate >= $f AND DocumentDate <= $t
                               GROUP BY DocumentDate").P("$f", DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd")).P("$t", today))
        using (var r = q.ExecuteReader())
            while (r.Read()) byDay[r.S(0)] = r.L(1);
        // أسماء الأيام مختصرة بكلمة مفهومة بدل حرف واحد يبان كأنه مقطوع
        string[] letters = { "أحد", "اثن", "ثلا", "أرب", "خمي", "جمع", "سبت" };
        for (var i = 6; i >= 0; i--)
        {
            var d = DateTime.Today.AddDays(-i);
            var key = d.ToString("yyyy-MM-dd");
            board.Week.Add((letters[(int)d.DayOfWeek], byDay.TryGetValue(key, out var v) ? v : 0));
        }

        return board;
    }

}
