namespace FoodMasterERP.Core;

/// <summary>كل التقارير ترجع جدولاً موحداً، فيمكن تصدير أي تقرير إلى Excel أو PDF أو طباعته.</summary>
public sealed class Reports
{
    private readonly Db db;
    private readonly Inventory inv;
    private readonly Treasury treasury;
    private readonly MasterData md;

    public Reports(Db db, Inventory inv, Treasury treasury, MasterData md)
    {
        this.db = db; this.inv = inv; this.treasury = treasury; this.md = md;
    }

    private static ReportTable Table(string title, string subtitle, params ReportColumn[] cols)
        => new() { Title = title, Subtitle = subtitle, Columns = cols.ToList() };

    private static string Period(string? from, string? to)
        => $"الفترة: {(string.IsNullOrWhiteSpace(from) ? "من البداية" : from)} إلى {(string.IsNullOrWhiteSpace(to) ? "اليوم" : to)}";

    // ----------------------------- المبيعات -----------------------------
    public ReportTable SalesSummary(string? from, string? to)
    {
        var t = Table("ملخص المبيعات اليومي", Period(from, to),
            new ReportColumn("التاريخ"), new ReportColumn("عدد الفواتير", true), new ReportColumn("الإجمالي قبل الخصم", true, "money"),
            new ReportColumn("الخصم", true, "money"), new ReportColumn("الضريبة", true, "money"), new ReportColumn("الصافي", true, "money"));
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT DocumentDate,COUNT(*),SUM(Subtotal),SUM(DiscountTotal),SUM(TaxTotal),SUM(GrandTotal)
                              FROM Documents WHERE DocumentType='SalesInvoice' AND Status='Posted'
                              AND ($from IS NULL OR DocumentDate >= $from) AND ($to IS NULL OR DocumentDate <= $to)
                              GROUP BY DocumentDate ORDER BY DocumentDate DESC")
            .P("$from", from).P("$to", to);
        using var r = q.ExecuteReader();
        long cnt = 0, sub = 0, disc = 0, tax = 0, grand = 0;
        while (r.Read())
        {
            t.Rows.Add(new object?[] { r.S(0), r.L(1), r.L(2), r.L(3), r.L(4), r.L(5) });
            cnt += r.L(1); sub += r.L(2); disc += r.L(3); tax += r.L(4); grand += r.L(5);
        }
        t.Totals = new object?[] { "الإجمالي", cnt, sub, disc, tax, grand };
        return t;
    }

    public ReportTable SalesDetails(string? from, string? to, long? warehouseId = null, long? partyId = null)
    {
        var t = Table("تفاصيل فواتير البيع", Period(from, to),
            new ReportColumn("رقم الفاتورة"), new ReportColumn("التاريخ"), new ReportColumn("العميل"), new ReportColumn("المخزن"),
            new ReportColumn("قبل الخصم", true, "money"), new ReportColumn("الخصم", true, "money"), new ReportColumn("الضريبة", true, "money"),
            new ReportColumn("الصافي", true, "money"), new ReportColumn("المدفوع", true, "money"), new ReportColumn("الحالة"));
        var docs = new Documents(db, md, inv).List("SalesInvoice", "Posted", from, to, partyId, null, warehouseId);
        foreach (var d in docs)
            t.Rows.Add(new object?[] { d.DocumentNo, d.DocumentDate, d.PartyName, d.WarehouseName, d.SubtotalMinor, d.DiscountTotalMinor, d.TaxTotalMinor, d.GrandTotalMinor, d.PaidTotalMinor, d.StatusText });
        t.Totals = new object?[] { "الإجمالي", "", "", "", docs.Sum(x => x.SubtotalMinor), docs.Sum(x => x.DiscountTotalMinor), docs.Sum(x => x.TaxTotalMinor), docs.Sum(x => x.GrandTotalMinor), docs.Sum(x => x.PaidTotalMinor), "" };
        return t;
    }

    public ReportTable SalesByProduct(string? from, string? to)
    {
        var t = Table("المبيعات حسب الصنف", Period(from, to),
            new ReportColumn("الكود"), new ReportColumn("الصنف"), new ReportColumn("الكمية", true, "qty"),
            new ReportColumn("صافي البيع", true, "money"), new ReportColumn("التكلفة", true, "money"), new ReportColumn("الربح التقديري", true, "money"));
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT p.Code,p.Name,SUM(i.QtyBase),SUM(i.LineTotal-i.TaxAmount),SUM(i.QtyBase*i.UnitCostAtPosting)
                              FROM DocumentItems i
                              JOIN Documents d ON d.Id=i.DocumentId
                              JOIN Products p ON p.Id=i.ProductId
                              WHERE d.DocumentType='SalesInvoice' AND d.Status='Posted'
                              AND ($from IS NULL OR d.DocumentDate >= $from) AND ($to IS NULL OR d.DocumentDate <= $to)
                              GROUP BY i.ProductId ORDER BY SUM(i.LineTotal-i.TaxAmount) DESC")
            .P("$from", from).P("$to", to);
        using var r = q.ExecuteReader();
        long net = 0, cost = 0; decimal qty = 0;
        while (r.Read())
        {
            var n = r.L(3); var cs = Money.ToMinor(r.D(4));
            t.Rows.Add(new object?[] { r.S(0), r.S(1), r.D(2), n, cs, n - cs });
            net += n; cost += cs; qty += r.D(2);
        }
        t.Totals = new object?[] { "الإجمالي", "", qty, net, cost, net - cost };
        return t;
    }

    public ReportTable SalesByCustomer(string? from, string? to)
    {
        var t = Table("المبيعات حسب العميل", Period(from, to),
            new ReportColumn("العميل"), new ReportColumn("عدد الفواتير", true), new ReportColumn("الصافي", true, "money"), new ReportColumn("المدفوع", true, "money"), new ReportColumn("المتبقي", true, "money"));
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT COALESCE(cu.Name,''),COUNT(*),SUM(d.GrandTotal),SUM(d.PaidTotal),SUM(d.GrandTotal-d.PaidTotal)
                              FROM Documents d LEFT JOIN Customers cu ON cu.Id=d.PartyId
                              WHERE d.DocumentType='SalesInvoice' AND d.Status='Posted'
                              AND ($from IS NULL OR d.DocumentDate >= $from) AND ($to IS NULL OR d.DocumentDate <= $to)
                              GROUP BY d.PartyId ORDER BY SUM(d.GrandTotal) DESC")
            .P("$from", from).P("$to", to);
        using var r = q.ExecuteReader();
        long cnt = 0, g = 0, p = 0, rem = 0;
        while (r.Read())
        {
            t.Rows.Add(new object?[] { r.S(0), r.L(1), r.L(2), r.L(3), r.L(4) });
            cnt += r.L(1); g += r.L(2); p += r.L(3); rem += r.L(4);
        }
        t.Totals = new object?[] { "الإجمالي", cnt, g, p, rem };
        return t;
    }

    // ----------------------------- المشتريات -----------------------------
    public ReportTable PurchasesDetails(string? from, string? to, long? partyId = null)
    {
        var t = Table("تفاصيل فواتير الشراء", Period(from, to),
            new ReportColumn("رقم الفاتورة"), new ReportColumn("التاريخ"), new ReportColumn("المورد"), new ReportColumn("المخزن"),
            new ReportColumn("قبل الخصم", true, "money"), new ReportColumn("الخصم", true, "money"), new ReportColumn("الضريبة", true, "money"),
            new ReportColumn("الصافي", true, "money"), new ReportColumn("المدفوع", true, "money"), new ReportColumn("الحالة"));
        var docs = new Documents(db, md, inv).List("PurchaseInvoice", "Posted", from, to, partyId);
        foreach (var d in docs)
            t.Rows.Add(new object?[] { d.DocumentNo, d.DocumentDate, d.PartyName, d.WarehouseName, d.SubtotalMinor, d.DiscountTotalMinor, d.TaxTotalMinor, d.GrandTotalMinor, d.PaidTotalMinor, d.StatusText });
        t.Totals = new object?[] { "الإجمالي", "", "", "", docs.Sum(x => x.SubtotalMinor), docs.Sum(x => x.DiscountTotalMinor), docs.Sum(x => x.TaxTotalMinor), docs.Sum(x => x.GrandTotalMinor), docs.Sum(x => x.PaidTotalMinor), "" };
        return t;
    }

    public ReportTable PurchasesBySupplier(string? from, string? to)
    {
        var t = Table("المشتريات حسب المورد", Period(from, to),
            new ReportColumn("المورد"), new ReportColumn("عدد الفواتير", true), new ReportColumn("الصافي", true, "money"), new ReportColumn("المدفوع", true, "money"), new ReportColumn("المتبقي", true, "money"));
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT COALESCE(s.Name,''),COUNT(*),SUM(d.GrandTotal),SUM(d.PaidTotal),SUM(d.GrandTotal-d.PaidTotal)
                              FROM Documents d LEFT JOIN Suppliers s ON s.Id=d.PartyId
                              WHERE d.DocumentType='PurchaseInvoice' AND d.Status='Posted'
                              AND ($from IS NULL OR d.DocumentDate >= $from) AND ($to IS NULL OR d.DocumentDate <= $to)
                              GROUP BY d.PartyId ORDER BY SUM(d.GrandTotal) DESC")
            .P("$from", from).P("$to", to);
        using var r = q.ExecuteReader();
        long cnt = 0, g = 0, p = 0, rem = 0;
        while (r.Read())
        {
            t.Rows.Add(new object?[] { r.S(0), r.L(1), r.L(2), r.L(3), r.L(4) });
            cnt += r.L(1); g += r.L(2); p += r.L(3); rem += r.L(4);
        }
        t.Totals = new object?[] { "الإجمالي", cnt, g, p, rem };
        return t;
    }

    // ----------------------------- المخزون -----------------------------
    public ReportTable StockValue(long? warehouseId = null, bool byLot = false)
    {
        var t = Table("قيمة المخزون بالتكلفة", "كل المخازن", new ReportColumn("المخزن"), new ReportColumn("الكود"), new ReportColumn("الصنف"),
            new ReportColumn("الوحدة"), new ReportColumn("التشغيلة"), new ReportColumn("الصلاحية"), new ReportColumn("الكمية", true, "qty"),
            new ReportColumn("متوسط التكلفة", true, "cost"), new ReportColumn("قيمة التكلفة", true, "money"), new ReportColumn("قيمة البيع", true, "money"));
        var rows = inv.Balances(warehouseId, null, byLot);
        foreach (var s in rows)
            t.Rows.Add(new object?[] { s.WarehouseName, s.Code, s.ProductName, s.BaseUnitName, s.LotNumber, s.ExpiryDate, s.QtyBase, s.AvgCost,
                Money.ToMinor(s.QtyBase * s.AvgCost), Money.ToMinor(s.QtyBase * Money.FromMinor(s.RetailPriceMinor)) });
        t.Totals = new object?[] { "الإجمالي", "", "", "", "", "", rows.Sum(x => x.QtyBase), 0m,
            Money.ToMinor(rows.Sum(x => x.QtyBase * x.AvgCost)), Money.ToMinor(rows.Sum(x => x.QtyBase * Money.FromMinor(x.RetailPriceMinor))) };
        t.Wide = true;
        return t;
    }

    public ReportTable LowStockReport()
    {
        var t = Table("أصناف تحت حد إعادة الطلب", "", new ReportColumn("الكود"), new ReportColumn("الصنف"),
            new ReportColumn("المتاح", true, "qty"), new ReportColumn("الحد الأدنى", true, "qty"), new ReportColumn("كمية إعادة الطلب", true, "qty"));
        foreach (var r0 in inv.LowStock())
            t.Rows.Add(new object?[] { r0.Code, r0.Name, r0.StockQty, r0.MinQty, r0.ReorderQty });
        return t;
    }

    public ReportTable ExpiryReport(int days)
    {
        var t = Table("تشغيلات قاربت على الانتهاء أو منتهية", $"أيام التنبيه: {days}", new ReportColumn("الكود"), new ReportColumn("الصنف"),
            new ReportColumn("التشغيلة"), new ReportColumn("الصلاحية"), new ReportColumn("الكمية", true, "qty"), new ReportColumn("المتبقي بالأيام", true));
        foreach (var e in inv.Expiring(days))
            t.Rows.Add(new object?[] { e.ProductCode, e.ProductName, e.LotNumber, e.ExpiryDate, e.QtyBase, e.DaysLeft });
        return t;
    }

    public ReportTable ItemCard(long productId, string? from, string? to)
    {
        var product = md.GetProduct(productId) ?? throw new AppException("الصنف غير موجود.");
        var t = Table("كارت صنف: " + product.Name, Period(from, to), new ReportColumn("التاريخ"), new ReportColumn("نوع الحركة"),
            new ReportColumn("المستند"), new ReportColumn("المخزن"), new ReportColumn("التشغيلة"), new ReportColumn("وارد", true, "qty"),
            new ReportColumn("منصرف", true, "qty"), new ReportColumn("الرصيد", true, "qty"), new ReportColumn("التكلفة", true, "cost"));
        var moves = inv.Movements(productId, out var opening, from, to);
        t.Rows.Add(new object?[] { "", "رصيد افتتاحي", "", "", "", null, null, opening, null });
        foreach (var m in moves)
            t.Rows.Add(new object?[] { m.MovementDate, m.TypeText, m.DocumentNo, m.WarehouseName, m.LotNumber,
                m.QtyIn == 0 ? null : m.QtyIn, m.QtyOut == 0 ? null : m.QtyOut, m.BalanceAfter, m.UnitCost });
        t.Totals = new object?[] { "الإجمالي", "", "", "", "", moves.Sum(x => x.QtyIn), moves.Sum(x => x.QtyOut), moves.Count > 0 ? moves[^1].BalanceAfter : opening, null };
        return t;
    }

    public ReportTable StockMovements(string? from, string? to, long? warehouseId = null)
    {
        var t = Table("حركة المخزون", Period(from, to), new ReportColumn("التاريخ"), new ReportColumn("نوع الحركة"), new ReportColumn("المستند"),
            new ReportColumn("الصنف"), new ReportColumn("المخزن"), new ReportColumn("وارد", true, "qty"), new ReportColumn("منصرف", true, "qty"));
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT m.MovementDate,m.MovementType,COALESCE(d.DocumentNo,''),p.Name,w.Name,m.QtyIn,m.QtyOut
                              FROM StockMovements m JOIN Products p ON p.Id=m.ProductId JOIN Warehouses w ON w.Id=m.WarehouseId
                              LEFT JOIN Documents d ON d.Id=m.DocumentId
                              WHERE ($from IS NULL OR m.MovementDate >= $from) AND ($to IS NULL OR m.MovementDate <= $to + ' 23:59:59')
                              AND ($wh IS NULL OR m.WarehouseId=$wh)
                              ORDER BY m.MovementDate DESC, m.Id DESC LIMIT 5000")
            .P("$from", from).P("$to", to).P("$wh", warehouseId.HasValue && warehouseId > 0 ? warehouseId.Value : null);
        using var r = q.ExecuteReader();
        decimal qin = 0, qout = 0;
        while (r.Read())
        {
            var m = new StockMovement { MovementType = r.S(1) };
            t.Rows.Add(new object?[] { r.S(0), m.TypeText, r.S(2), r.S(3), r.S(4), r.D(5), r.D(6) });
            qin += r.D(5); qout += r.D(6);
        }
        t.Totals = new object?[] { "الإجمالي", "", "", "", "", qin, qout };
        return t;
    }

    // ----------------------------- الحسابات -----------------------------
    public ReportTable PartyStatement(string kind, long partyId, string? from, string? to)
    {
        var party = md.GetParty(kind, partyId) ?? throw new AppException("الطرف غير موجود.");
        var t = Table((kind == "Customer" ? "كشف حساب عميل: " : "كشف حساب مورد: ") + party.Name, Period(from, to),
            new ReportColumn("التاريخ"), new ReportColumn("النوع"), new ReportColumn("المرجع"), new ReportColumn("الوصف"),
            new ReportColumn("مدين", true, "money"), new ReportColumn("دائن", true, "money"), new ReportColumn("الرصيد", true, "money"));
        var rows = treasury.PartyStatement(kind, partyId, from, to);
        foreach (var r0 in rows)
            t.Rows.Add(new object?[] { r0.Date, r0.Kind, r0.Ref, r0.Description, r0.DebitMinor == 0 ? null : r0.DebitMinor, r0.CreditMinor == 0 ? null : r0.CreditMinor, r0.BalanceMinor });
        t.Totals = new object?[] { "الرصيد النهائي", "", "", "", rows.Sum(x => x.DebitMinor), rows.Sum(x => x.CreditMinor), rows.Count > 0 ? rows[^1].BalanceMinor : 0 };
        return t;
    }

    public ReportTable Aging(string kind)
    {
        var t = Table(kind == "Customer" ? "أعمار ديون العملاء" : "أعمار مستحقات الموردين", DateTime.Today.ToString("yyyy-MM-dd"),
            new ReportColumn("الطرف"), new ReportColumn("0-30", true, "money"), new ReportColumn("31-60", true, "money"),
            new ReportColumn("61-90", true, "money"), new ReportColumn("أكثر من 90", true, "money"), new ReportColumn("الإجمالي", true, "money"));
        using var c = db.Open();
        var sql = $@"SELECT COALESCE(dc.Name,sc.Name,''),d.DocumentDate,d.GrandTotal
                     FROM Documents d
                     LEFT JOIN Customers dc ON d.PartyType='Customer' AND dc.Id=d.PartyId
                     LEFT JOIN Suppliers sc ON d.PartyType='Supplier' AND sc.Id=d.PartyId
                     WHERE d.PartyType=$k AND d.Status='Posted' AND d.DocumentType=$dt
                       AND d.GrandTotal > COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0)";
        using var q = c.Cmd(sql).P("$k", kind).P("$dt", kind == "Customer" ? "SalesInvoice" : "PurchaseInvoice");
        using var r = q.ExecuteReader();
        var buckets = new Dictionary<string, long[]>();
        while (r.Read())
        {
            var name = r.S(0);
            if (!buckets.ContainsKey(name)) buckets[name] = new long[5];
            if (!DateTime.TryParse(r.S(1), out var date)) date = DateTime.Today;
            var days = (DateTime.Today - date.Date).Days;
            var idx = days <= 30 ? 0 : days <= 60 ? 1 : days <= 90 ? 2 : 3;
            var amt = r.L(2);
            buckets[name][idx] += amt;
            buckets[name][4] += amt;
        }
        long b0 = 0, b1 = 0, b2 = 0, b3 = 0, bt = 0;
        foreach (var kv in buckets.OrderByDescending(x => x.Value[4]))
        {
            t.Rows.Add(new object?[] { kv.Key, kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3], kv.Value[4] });
            b0 += kv.Value[0]; b1 += kv.Value[1]; b2 += kv.Value[2]; b3 += kv.Value[3]; bt += kv.Value[4];
        }
        t.Totals = new object?[] { "الإجمالي", b0, b1, b2, b3, bt };
        return t;
    }

    public ReportTable UnpaidInvoices(string kind)
    {
        var t = Table(kind == "Customer" ? "فواتير غير مسددة - عملاء" : "فواتير غير مسددة - موردون", DateTime.Today.ToString("yyyy-MM-dd"),
            new ReportColumn("المستند"), new ReportColumn("التاريخ"), new ReportColumn("الطرف"), new ReportColumn("الصافي", true, "money"),
            new ReportColumn("المسدد", true, "money"), new ReportColumn("المتبقي", true, "money"));
        using var c = db.Open();
        var docType = kind == "Customer" ? "SalesInvoice" : "PurchaseInvoice";
        using var q = c.Cmd(@"SELECT d.DocumentNo,d.DocumentDate,COALESCE(dc.Name,sc.Name,''),d.GrandTotal,
                                     COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0)
                              FROM Documents d
                              LEFT JOIN Customers dc ON d.PartyType='Customer' AND dc.Id=d.PartyId
                              LEFT JOIN Suppliers sc ON d.PartyType='Supplier' AND sc.Id=d.PartyId
                              WHERE d.PartyType=$k AND d.DocumentType=$dt AND d.Status='Posted'
                                AND d.GrandTotal > COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0)
                              ORDER BY d.DocumentDate")
            .P("$k", kind).P("$dt", docType);
        using var r = q.ExecuteReader();
        long g = 0, p = 0, rem = 0;
        while (r.Read())
        {
            t.Rows.Add(new object?[] { r.S(0), r.S(1), r.S(2), r.L(3), r.L(4), r.L(3) - r.L(4) });
            g += r.L(3); p += r.L(4); rem += r.L(3) - r.L(4);
        }
        t.Totals = new object?[] { "الإجمالي", "", "", g, p, rem };
        return t;
    }

    public ReportTable PaymentsReport(string? direction, string? from, string? to)
    {
        var t = Table(direction == "Receipt" ? "سندات القبض" : direction == "Payment" ? "سندات الصرف" : "المقبوضات والمدفوعات", Period(from, to),
            new ReportColumn("الرقم"), new ReportColumn("التاريخ"), new ReportColumn("النوع"), new ReportColumn("الطرف"),
            new ReportColumn("الخزينة"), new ReportColumn("طريقة الدفع"), new ReportColumn("القيمة", true, "money"), new ReportColumn("الحالة"));
        var list = treasury.Payments(direction, from, to);
        foreach (var p in list)
            t.Rows.Add(new object?[] { p.PaymentNo, p.PaymentDate, p.DirectionText, p.PartyName, p.CashAccountName, p.Method, p.AmountMinor, p.StatusText });
        t.Totals = new object?[] { "الإجمالي", "", "", "", "", "", list.Where(x => x.Status == "Posted").Sum(x => x.AmountMinor), "" };
        return t;
    }

    public ReportTable ExpensesReport(string? from, string? to)
    {
        var t = Table("المصروفات والإيرادات", Period(from, to), new ReportColumn("الرقم"), new ReportColumn("التاريخ"), new ReportColumn("النوع"),
            new ReportColumn("التصنيف"), new ReportColumn("الوصف"), new ReportColumn("الخزينة"), new ReportColumn("القيمة", true, "money"));
        var list = treasury.Expenses(from, to);
        foreach (var e in list)
            t.Rows.Add(new object?[] { e.ExpenseNo, e.ExpenseDate, e.DirectionText, e.CategoryName, e.Description, e.CashAccountName, e.AmountMinor });
        t.Totals = new object?[] { "الإجمالي", "", "", "", "", "", list.Sum(x => x.Direction == "Expense" ? x.AmountMinor : -x.AmountMinor) };
        return t;
    }

    public ReportTable ProfitEstimate(string? from, string? to)
    {
        var stats = new Dashboard(db, inv, md).Stats(from, to, null);
        var t = Table("ملخص الأرباح والخسائر التقديري", Period(from, to),
            new ReportColumn("البند"), new ReportColumn("القيمة", true, "money"));
        var returns = PostedTotal("SalesReturn", from, to);
        t.Rows.Add(new object?[] { "صافي المبيعات", stats.SalesMonth });
        t.Rows.Add(new object?[] { "مرتجع المبيعات", -returns });
        t.Rows.Add(new object?[] { "تكلفة البضاعة المباعة", -stats.CogsMonth });
        t.Rows.Add(new object?[] { "المصروفات التشغيلية", -stats.ExpensesMonth });
        t.Totals = new object?[] { "الربح التقديري", stats.SalesMonth - returns - stats.CogsMonth - stats.ExpensesMonth };
        t.Subtitle += " — الأرقام تقديرية وليست قيوداً محاسبية مزدوجة";
        return t;
    }

    private long PostedTotal(string docType, string? from, string? to)
    {
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT COALESCE(SUM(GrandTotal),0) FROM Documents WHERE DocumentType=$t AND Status='Posted'
                              AND ($from IS NULL OR DocumentDate >= $from) AND ($to IS NULL OR DocumentDate <= $to)")
            .P("$t", docType).P("$from", from).P("$to", to);
        return q.ScalarLong();
    }

    public ReportTable AuditReport(int limit = 300, string? search = null)
    {
        var t = Table("سجل التدقيق", "آخر " + limit + " حركة", new ReportColumn("التاريخ"), new ReportColumn("النوع"),
            new ReportColumn("الكيان"), new ReportColumn("العملية"), new ReportColumn("السبب"), new ReportColumn("التفاصيل"));
        foreach (var a in md.AuditLog(limit, search))
        {
            var details = AuditText.Describe(a.EntityType, a.Action, a.NewValuesJson);
            t.Rows.Add(new object?[] { a.ActionDate, md.EntityName(a.EntityType), a.EntityId, a.ActionText,
                string.IsNullOrWhiteSpace(a.Reason) ? "—" : a.Reason, details.Length == 0 ? "—" : details });
        }
        t.Wide = true;
        return t;
    }
    /// <summary>أرصدة العملاء/الموردين مع أعمار الفواتير المفتوحة وآخر حركة — لشاشة العملاء.</summary>
    public List<PartyAgingRow> PartyAging(string kind = "Customer")
    {
        var docType = kind == "Customer" ? "SalesInvoice" : "PurchaseInvoice";
        var rows = new Dictionary<long, PartyAgingRow>();
        foreach (var p in md.Parties(kind, null, true))
            rows[p.Id] = new PartyAgingRow { PartyId = p.Id, Name = p.Name, Phone = p.Phone, BalanceMinor = Money.ToMinor(p.Balance) };

        using var c = db.Open();
        using (var q = c.Cmd(@"SELECT d.PartyId,d.DocumentDate,
                                      d.GrandTotal - COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0),
                                      COALESCE(d.DueDate,'')
                               FROM Documents d
                               WHERE d.PartyType=$k AND d.Status='Posted' AND d.DocumentType=$dt
                                 AND d.PartyId IS NOT NULL
                                 AND d.GrandTotal > COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0)")
                 .P("$k", kind).P("$dt", docType))
        using (var r = q.ExecuteReader())
        {
            while (r.Read())
            {
                if (!rows.TryGetValue(r.L(0), out var row)) continue;
                if (!DateTime.TryParse(r.S(1), out var date)) date = DateTime.Today;
                var days = Math.Max(0, (DateTime.Today - date.Date).Days);
                var amount = r.L(2);
                if (days <= 30) row.Bucket0Minor += amount;
                else if (days <= 60) row.Bucket1Minor += amount;
                else if (days <= 90) row.Bucket2Minor += amount;
                else row.Bucket3Minor += amount;
                if (days > row.OldestDays) row.OldestDays = days;
                var due = r.S(3);
                if (!string.IsNullOrWhiteSpace(due) && (row.NearestDue == "" || string.CompareOrdinal(due, row.NearestDue) < 0))
                    row.NearestDue = due;
            }
        }

        using (var q = c.Cmd(@"SELECT PartyId,MAX(d) FROM (
                                 SELECT PartyId,DocumentDate AS d FROM Documents WHERE PartyType=$k AND Status='Posted'
                                 UNION ALL
                                 SELECT PartyId,PaymentDate FROM Payments WHERE PartyType=$k AND Status='Posted')
                               GROUP BY PartyId").P("$k", kind))
        using (var r = q.ExecuteReader())
        {
            while (r.Read())
                if (rows.TryGetValue(r.L(0), out var row)) row.LastMovement = r.S(1);
        }

        return rows.Values.OrderByDescending(x => x.BalanceMinor).ToList();
    }

}
