using Microsoft.Data.Sqlite;

namespace FoodMasterERP.Core;

public sealed class Treasury
{
    private readonly Db db;
    private readonly MasterData md;

    public Treasury(Db db, MasterData md) { this.db = db; this.md = md; }

    // ----------------------------- الخزائن والبنوك -----------------------------
    public List<CashAccount> CashAccounts(bool activeOnly = true)
    {
        using var c = db.Open();
        var sql = @"SELECT a.Id,a.Name,a.AccountType,a.OpeningBalance,a.IsActive,
                    a.OpeningBalance
                    + COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.CashAccountId=a.Id AND p.Status='Posted' AND p.Direction='Receipt'),0)
                    - COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.CashAccountId=a.Id AND p.Status='Posted' AND p.Direction='Payment'),0)
                    - COALESCE((SELECT SUM(e.Amount) FROM Expenses e WHERE e.CashAccountId=a.Id AND e.Status='Posted' AND e.Direction='Expense'),0)
                    + COALESCE((SELECT SUM(e.Amount) FROM Expenses e WHERE e.CashAccountId=a.Id AND e.Status='Posted' AND e.Direction='Income'),0)
                    FROM CashAccounts a";
        if (activeOnly) sql += " WHERE a.IsActive=1";
        sql += " ORDER BY a.Name";
        using var cmd = c.Cmd(sql);
        using var r = cmd.ExecuteReader();
        var list = new List<CashAccount>();
        while (r.Read())
            list.Add(new CashAccount
            {
                Id = r.L(0), Name = r.S(1), AccountType = r.S(2), OpeningBalance = Money.FromMinor(r.L(3)), IsActive = r.B(4),
                Balance = Money.FromMinor(r.L(5))
            });
        return list;
    }

    public long SaveCashAccount(CashAccount a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new AppException("اسم الخزينة مطلوب.");
        using var c = db.Open();
        if (c.Cmd("SELECT COUNT(*) FROM CashAccounts WHERE Name=$n AND Id<>$i").P("$n", a.Name.Trim()).P("$i", a.Id).ScalarLong() > 0)
            throw new AppException("يوجد خزينة بنفس الاسم.");
        var opening = Money.ToMinor(a.OpeningBalance);
        if (a.Id == 0)
        {
            c.Cmd("INSERT INTO CashAccounts(Name,AccountType,OpeningBalance,IsActive) VALUES($n,$t,$o,$a)")
                .P("$n", a.Name.Trim()).P("$t", a.AccountType).P("$o", opening).P("$a", a.IsActive ? 1 : 0).X();
            var id = c.Cmd("SELECT last_insert_rowid()").ScalarLong();
            md.Audit("CashAccount", id, "Insert", $"{{\"Name\":\"{a.Name}\"}}");
            return id;
        }
        c.Cmd("UPDATE CashAccounts SET Name=$n,AccountType=$t,OpeningBalance=$o,IsActive=$a WHERE Id=$i")
            .P("$n", a.Name.Trim()).P("$t", a.AccountType).P("$o", opening).P("$a", a.IsActive ? 1 : 0).P("$i", a.Id).X();
        md.Audit("CashAccount", a.Id, "Update", $"{{\"Name\":\"{a.Name}\"}}");
        return a.Id;
    }

    public long EnsureDefaultCashAccount()
    {
        using var c = db.Open();
        var id = c.Cmd("SELECT Id FROM CashAccounts ORDER BY Id LIMIT 1").ScalarLong();
        if (id > 0) return id;
        c.Cmd("INSERT INTO CashAccounts(Name,AccountType,OpeningBalance,IsActive) VALUES('الخزينة الرئيسية','Cash',0,1)").X();
        return c.Cmd("SELECT last_insert_rowid()").ScalarLong();
    }

    // ----------------------------- السندات -----------------------------
    public List<Payment> Payments(string? direction = null, string? from = null, string? to = null, long? partyId = null,
        string? partyType = null, string? search = null, int limit = 1000)
    {
        using var c = db.Open();
        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(direction)) where.Add("p.Direction=$dir");
        if (!string.IsNullOrWhiteSpace(from)) where.Add("p.PaymentDate >= $from");
        if (!string.IsNullOrWhiteSpace(to)) where.Add("p.PaymentDate <= $to");
        if (partyId.HasValue && partyId > 0) where.Add("p.PartyId=$pid");
        if (!string.IsNullOrWhiteSpace(partyType)) where.Add("p.PartyType=$ptype");
        if (!string.IsNullOrWhiteSpace(search)) where.Add("(p.PaymentNo LIKE $q OR COALESCE(dc.Name,sc.Name,'') LIKE $q OR p.ReferenceNo LIKE $q OR p.Notes LIKE $q)");
        var sql = $@"SELECT p.Id,p.PaymentNo,p.PaymentDate,p.Direction,p.PartyType,p.PartyId,COALESCE(dc.Name,sc.Name,''),p.CashAccountId,ca.Name,
                            p.Method,p.Amount,p.ReferenceNo,p.Notes,p.Status,p.CreatedAt,
                            COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.PaymentId=p.Id),0)
                     FROM Payments p
                     JOIN CashAccounts ca ON ca.Id=p.CashAccountId
                     LEFT JOIN Customers dc ON p.PartyType='Customer' AND dc.Id=p.PartyId
                     LEFT JOIN Suppliers sc ON p.PartyType='Supplier' AND sc.Id=p.PartyId
                     WHERE {string.Join(" AND ", where)}
                     ORDER BY p.PaymentDate DESC, p.Id DESC LIMIT $lim";
        using var cmd = c.Cmd(sql).P("$lim", limit);
        if (!string.IsNullOrWhiteSpace(direction)) cmd.P("$dir", direction);
        if (!string.IsNullOrWhiteSpace(from)) cmd.P("$from", from);
        if (!string.IsNullOrWhiteSpace(to)) cmd.P("$to", to);
        if (partyId.HasValue && partyId > 0) cmd.P("$pid", partyId.Value);
        if (!string.IsNullOrWhiteSpace(partyType)) cmd.P("$ptype", partyType);
        if (!string.IsNullOrWhiteSpace(search)) cmd.P("$q", "%" + search.Trim() + "%");
        using var r = cmd.ExecuteReader();
        var list = new List<Payment>();
        while (r.Read())
            list.Add(new Payment
            {
                Id = r.L(0), PaymentNo = r.S(1), PaymentDate = r.S(2), Direction = r.S(3), PartyType = r.S(4), PartyId = r.NL(5),
                PartyName = r.S(6), CashAccountId = r.L(7), CashAccountName = r.S(8), Method = r.S(9), AmountMinor = r.L(10),
                ReferenceNo = r.S(11), Notes = r.S(12), Status = r.S(13), CreatedAt = r.S(14), AllocatedMinor = r.L(15)
            });
        return list;
    }

    public Payment? GetPayment(long id) => Payments(null, null, null, null, null, null, 100000).FirstOrDefault(x => x.Id == id);

    public List<PaymentAllocation> Allocations(long paymentId)
    {
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT a.Id,a.PaymentId,a.DocumentId,d.DocumentNo,a.AllocatedAmount
                              FROM PaymentAllocations a JOIN Documents d ON d.Id=a.DocumentId WHERE a.PaymentId=$p").P("$p", paymentId);
        using var r = q.ExecuteReader();
        var list = new List<PaymentAllocation>();
        while (r.Read()) list.Add(new PaymentAllocation { Id = r.L(0), PaymentId = r.L(1), DocumentId = r.L(2), DocumentNo = r.S(3), AllocatedMinor = r.L(4) });
        return list;
    }

    /// <summary>فواتير الطرف غير المسددة بالكامل (المسودة والملغاة مستبعدة).</summary>
    public List<Document> OpenDocuments(string kind, long partyId)
    {
        var docs = new List<Document>();
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT d.Id,d.DocumentType,d.DocumentNo,d.DocumentDate,d.GrandTotal,
                                     COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0) AS Alloc
                              FROM Documents d
                              WHERE d.PartyType=$k AND d.PartyId=$p AND d.Status='Posted'
                                AND d.DocumentType IN ('SalesInvoice','PurchaseInvoice')
                                AND d.GrandTotal > COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0)
                              ORDER BY d.DocumentDate, d.Id").P("$k", kind).P("$p", partyId);
        using var r = q.ExecuteReader();
        while (r.Read())
            docs.Add(new Document
            {
                Id = r.L(0), Type = r.S(1), DocumentNo = r.S(2), DocumentDate = r.S(3),
                GrandTotalMinor = r.L(4), PaidTotalMinor = r.L(5), PartyType = kind, PartyId = partyId
            });
        return docs;
    }

    public long SavePayment(Payment p, List<(long DocumentId, long AmountMinor)> allocations)
    {
        if (p.AmountMinor <= 0) throw new AppException("قيمة السند يجب أن تكون أكبر من صفر.");
        if (p.CashAccountId == 0) throw new AppException("اختر الخزينة أو البنك.");
        if ((p.PartyId ?? 0) == 0) throw new AppException("اختر الطرف.");
        var allocSum = allocations.Sum(a => a.AmountMinor);
        if (allocSum > p.AmountMinor) throw new AppException("مجموع التخصيصات أكبر من قيمة السند.");
        foreach (var a in allocations)
        {
            if (a.AmountMinor <= 0) throw new AppException("مبلغ التخصيص يجب أن يكون أكبر من صفر.");
            using var c0 = db.Open();
            var remaining = RemainingOnDocument(a.DocumentId);
            if (a.AmountMinor > remaining)
                throw new AppException($"مبلغ التخصيص أكبر من المتبقي على المستند ({Money.Text(remaining)}).");
        }

        using var c = db.Open();
        using var tx = c.BeginTransaction();
        var no = md.NextNo(c, tx, p.Direction == "Receipt" ? "Receipt" : "Payment");
        c.Cmd(@"INSERT INTO Payments(PaymentNo,PaymentDate,Direction,PartyType,PartyId,CashAccountId,Method,Amount,ReferenceNo,Notes,Status,CreatedAt)
                VALUES($no,$date,$dir,$pt,$pid,$cash,$m,$amt,$ref,$notes,'Posted',$now)", tx)
            .P("$no", no).P("$date", p.PaymentDate).P("$dir", p.Direction).P("$pt", p.PartyType).P("$pid", p.PartyId)
            .P("$cash", p.CashAccountId).P("$m", p.Method).P("$amt", p.AmountMinor).P("$ref", p.ReferenceNo)
            .P("$notes", p.Notes).P("$now", Db.Now()).X();
        var id = c.Cmd("SELECT last_insert_rowid()", tx).ScalarLong();
        foreach (var a in allocations)
            c.Cmd("INSERT INTO PaymentAllocations(PaymentId,DocumentId,AllocatedAmount) VALUES($p,$d,$a)", tx)
                .P("$p", id).P("$d", a.DocumentId).P("$a", a.AmountMinor).X();
        md.Audit("Payment", id, "Insert", $"{{\"No\":\"{no}\",\"Amount\":{p.AmountMinor},\"Direction\":\"{p.Direction}\"}}", "", c, tx);
        tx.Commit();
        return id;
    }

    public long RemainingOnDocument(long docId)
    {
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT d.GrandTotal - COALESCE((SELECT SUM(a.AllocatedAmount) FROM PaymentAllocations a WHERE a.DocumentId=d.Id),0)
                              FROM Documents d WHERE d.Id=$i").P("$i", docId);
        var v = q.ExecuteScalar();
        return v == null || v == DBNull.Value ? 0L : Convert.ToInt64(v);
    }

    public void CancelPayment(long id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new AppException("سبب الإلغاء مطلوب.");
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        var status = c.Cmd("SELECT Status FROM Payments WHERE Id=$i", tx).P("$i", id).ExecuteScalar()?.ToString();
        if (status == null) throw new AppException("السند غير موجود.");
        if (status == "Cancelled") throw new AppException("السند ملغي بالفعل.");
        c.Cmd("UPDATE Payments SET Status='Cancelled' WHERE Id=$i", tx).P("$i", id).X();
        md.Audit("Payment", id, "Cancel", "{}", reason, c, tx);
        tx.Commit();
    }

    // ----------------------------- المصروفات -----------------------------
    public List<ExpenseCategory> ExpenseCategories()
    {
        using var c = db.Open();
        using var q = c.Cmd("SELECT Id,Name FROM ExpenseCategories ORDER BY Name");
        using var r = q.ExecuteReader();
        var list = new List<ExpenseCategory>();
        while (r.Read()) list.Add(new ExpenseCategory { Id = r.L(0), Name = r.S(1) });
        return list;
    }

    public long SaveExpenseCategory(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new AppException("اسم التصنيف مطلوب.");
        using var c = db.Open();
        if (c.Cmd("SELECT COUNT(*) FROM ExpenseCategories WHERE Name=$n").P("$n", name.Trim()).ScalarLong() > 0)
            throw new AppException("يوجد تصنيف بنفس الاسم.");
        c.Cmd("INSERT INTO ExpenseCategories(Name) VALUES($n)").P("$n", name.Trim()).X();
        return c.Cmd("SELECT last_insert_rowid()").ScalarLong();
    }

    public List<Expense> Expenses(string? from = null, string? to = null, string? direction = null)
    {
        using var c = db.Open();
        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(from)) where.Add("e.ExpenseDate >= $from");
        if (!string.IsNullOrWhiteSpace(to)) where.Add("e.ExpenseDate <= $to");
        if (!string.IsNullOrWhiteSpace(direction)) where.Add("e.Direction=$dir");
        using var q = c.Cmd($@"SELECT e.Id,e.ExpenseNo,e.ExpenseDate,e.CategoryId,COALESCE(ec.Name,''),e.CashAccountId,ca.Name,e.Direction,e.Description,e.Amount,e.Notes,e.Status
                               FROM Expenses e LEFT JOIN ExpenseCategories ec ON ec.Id=e.CategoryId JOIN CashAccounts ca ON ca.Id=e.CashAccountId
                               WHERE {string.Join(" AND ", where)} ORDER BY e.ExpenseDate DESC, e.Id DESC")
            .P("$from", from).P("$to", to).P("$dir", direction);
        using var r = q.ExecuteReader();
        var list = new List<Expense>();
        while (r.Read())
            list.Add(new Expense
            {
                Id = r.L(0), ExpenseNo = r.S(1), ExpenseDate = r.S(2), CategoryId = r.NL(3), CategoryName = r.S(4),
                CashAccountId = r.L(5), CashAccountName = r.S(6), Direction = r.S(7), Description = r.S(8),
                AmountMinor = r.L(9), Notes = r.S(10), Status = r.S(11)
            });
        return list;
    }

    public long SaveExpense(Expense e)
    {
        if (e.AmountMinor <= 0) throw new AppException("قيمة المصروف يجب أن تكون أكبر من صفر.");
        if (e.CashAccountId == 0) throw new AppException("اختر الخزينة أو البنك.");
        if (string.IsNullOrWhiteSpace(e.Description)) throw new AppException("وصف المصروف مطلوب.");
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        if (e.Id == 0)
        {
            var no = md.NextNo(c, tx, "Expense");
            c.Cmd(@"INSERT INTO Expenses(ExpenseNo,ExpenseDate,CategoryId,CashAccountId,Direction,Description,Amount,Notes,Status,CreatedAt)
                    VALUES($no,$date,$cat,$cash,$dir,$desc,$amt,$notes,'Posted',$now)", tx)
                .P("$no", no).P("$date", e.ExpenseDate).P("$cat", e.CategoryId).P("$cash", e.CashAccountId).P("$dir", e.Direction)
                .P("$desc", e.Description).P("$amt", e.AmountMinor).P("$notes", e.Notes).P("$now", Db.Now()).X();
            var id = c.Cmd("SELECT last_insert_rowid()", tx).ScalarLong();
            md.Audit("Expense", id, "Insert", $"{{\"No\":\"{no}\",\"Amount\":{e.AmountMinor}}}", "", c, tx);
            tx.Commit();
            return id;
        }
        c.Cmd("UPDATE Expenses SET ExpenseDate=$date,CategoryId=$cat,CashAccountId=$cash,Direction=$dir,Description=$desc,Amount=$amt,Notes=$notes WHERE Id=$i", tx)
            .P("$date", e.ExpenseDate).P("$cat", e.CategoryId).P("$cash", e.CashAccountId).P("$dir", e.Direction)
            .P("$desc", e.Description).P("$amt", e.AmountMinor).P("$notes", e.Notes).P("$i", e.Id).X();
        md.Audit("Expense", e.Id, "Update", $"{{\"Amount\":{e.AmountMinor}}}", "", c, tx);
        tx.Commit();
        return e.Id;
    }

    public void DeleteExpense(long id)
    {
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        c.Cmd("DELETE FROM Expenses WHERE Id=$i", tx).P("$i", id).X();
        md.Audit("Expense", id, "Delete", "{}", "حذف مصروف", c, tx);
        tx.Commit();
    }

    // ----------------------------- كشف الحساب -----------------------------
    public List<LedgerRow> PartyStatement(string kind, long partyId, string? from, string? to)
    {
        var party = md.GetParty(kind, partyId) ?? throw new AppException("الطرف غير موجود.");
        var rows = new List<LedgerRow>();
        var opening = Money.ToMinor(party.OpeningBalance);
        rows.Add(new LedgerRow { Date = "", Kind = "رصيد افتتاحي", Ref = "", Description = "رصيد افتتاحي", BalanceMinor = opening });

        using var c = db.Open();
        var events = new List<(string Date, string Kind, string Ref, string Desc, long Increase, long Decrease)>();
        using (var q = c.Cmd(@"SELECT d.DocumentDate,d.DocumentType,d.DocumentNo,COALESCE(d.Notes,''),d.GrandTotal
                               FROM Documents d WHERE d.PartyType=$k AND d.PartyId=$p AND d.Status='Posted'
                               AND ($from IS NULL OR d.DocumentDate >= $from) AND ($to IS NULL OR d.DocumentDate <= $to)")
                 .P("$k", kind).P("$p", partyId).P("$from", from).P("$to", to))
        using (var r = q.ExecuteReader())
        {
            while (r.Read())
            {
                var type = r.S(1);
                var amount = r.L(4);
                var isIncrease = kind == "Customer" ? type == "SalesInvoice" : type == "PurchaseInvoice";
                events.Add((r.S(0), type switch
                {
                    "SalesInvoice" => "فاتورة بيع", "PurchaseInvoice" => "فاتورة شراء",
                    "SalesReturn" => "مرتجع بيع", "PurchaseReturn" => "مرتجع شراء", _ => type
                }, r.S(2), r.S(3), isIncrease ? amount : 0, isIncrease ? 0 : amount));
            }
        }
        using (var q = c.Cmd(@"SELECT p.PaymentDate,p.Direction,p.PaymentNo,p.Notes,p.Amount FROM Payments p
                               WHERE p.PartyType=$k AND p.PartyId=$p AND p.Status='Posted'
                               AND ($from IS NULL OR p.PaymentDate >= $from) AND ($to IS NULL OR p.PaymentDate <= $to)")
                 .P("$k", kind).P("$p", partyId).P("$from", from).P("$to", to))
        using (var r = q.ExecuteReader())
        {
            while (r.Read())
            {
                var isReceipt = r.S(1) == "Receipt";
                events.Add((r.S(0), isReceipt ? "سند قبض" : "سند صرف", r.S(2), r.S(3), isReceipt ? 0 : r.L(4), isReceipt ? r.L(4) : 0));
            }
        }

        var balance = opening;
        foreach (var e in events.OrderBy(x => x.Date).ThenBy(x => x.Ref))
        {
            balance += e.Increase - e.Decrease;
            var debit = kind == "Customer" ? e.Increase : e.Decrease;
            var credit = kind == "Customer" ? e.Decrease : e.Increase;
            rows.Add(new LedgerRow { Date = e.Date, Kind = e.Kind, Ref = e.Ref, Description = e.Desc, DebitMinor = debit, CreditMinor = credit, BalanceMinor = balance });
        }
        return rows;
    }
}
