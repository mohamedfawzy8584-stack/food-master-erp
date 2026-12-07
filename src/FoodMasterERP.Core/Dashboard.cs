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
}
