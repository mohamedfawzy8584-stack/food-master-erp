using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace FoodMasterERP.Core;

/// <summary>بند مستند قبل الحفظ (شاشة الإدخال).</summary>
public class DocumentLine
{
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public long UnitId { get; set; }
    public string UnitName { get; set; } = "";
    public decimal FactorToBase { get; set; } = 1;
    public decimal Qty { get; set; }
    public long UnitPriceMinor { get; set; }
    public long DiscountMinor { get; set; }
    public decimal TaxRate { get; set; }
    public long LotId { get; set; }
    public string LotNumber { get; set; } = "";
    public string ExpiryDate { get; set; } = "";
    public int Sign { get; set; } = 1;
    public decimal UnitCost { get; set; }
    public decimal StockAvailable { get; set; }

    public decimal QtyBase => Qty * (FactorToBase <= 0 ? 1 : FactorToBase);
    public long GrossMinor => Money.ToMinor(Qty * Money.FromMinor(UnitPriceMinor));
    public long NetMinor => Math.Max(0, GrossMinor - DiscountMinor);
    public long TaxMinor => Money.ToMinor(Money.FromMinor(NetMinor) * TaxRate / 100m);
    public long LineTotalMinor => NetMinor + TaxMinor;

    public string QtyText => Fmt.Qty(Qty);
    public string UnitPriceText => Money.Text(UnitPriceMinor);
    public string DiscountText => Money.Text(DiscountMinor);
    public string TaxText => Money.Text(TaxMinor);
    public string LineTotalText => Money.Text(LineTotalMinor);
    public string QtyBaseText => Fmt.Qty(QtyBase);
}

public sealed class Documents
{
    private readonly Db db;
    private readonly MasterData md;
    private readonly Inventory inv;

    public Documents(Db db, MasterData md, Inventory inv)
    {
        this.db = db; this.md = md; this.inv = inv;
    }

    public static bool AffectsStock(string type) => type is "SalesInvoice" or "PurchaseInvoice" or "SalesReturn" or "PurchaseReturn" or "Transfer" or "Adjustment";
    public static bool IsSale(string type) => type is "SalesInvoice" or "SalesReturn";
    public static bool IsPurchase(string type) => type is "PurchaseInvoice" or "PurchaseReturn";
    public static string PartyKindFor(string type) => IsSale(type) ? "Customer" : IsPurchase(type) ? "Supplier" : "";

    public static void ComputeTotals(Document doc, IList<DocumentLine> lines)
    {
        doc.SubtotalMinor = lines.Sum(l => l.GrossMinor);
        var lineDiscounts = lines.Sum(l => l.DiscountMinor);
        doc.TaxTotalMinor = lines.Sum(l => l.TaxMinor);
        doc.DiscountTotalMinor = lineDiscounts + doc.InvoiceDiscountMinor;
        var net = lines.Sum(l => l.NetMinor);
        doc.GrandTotalMinor = net + doc.TaxTotalMinor + doc.AdditionalCostsMinor - doc.InvoiceDiscountMinor;
        if (doc.GrandTotalMinor < 0) doc.GrandTotalMinor = 0;
    }

    private static void Validate(Document doc, List<DocumentLine> lines)
    {
        if (doc.WarehouseId == 0) throw new AppException("اختر المخزن.");
        if (lines.Count == 0) throw new AppException("لا يمكن حفظ مستند بلا بنود.");
        if (doc.Type == "Transfer" && (doc.ToWarehouseId ?? 0) == 0) throw new AppException("اختر مخزن الوجهة.");
        if (doc.Type == "Transfer" && doc.ToWarehouseId == doc.WarehouseId) throw new AppException("لا يمكن التحويل إلى نفس المخزن.");
        var kind = PartyKindFor(doc.Type);
        if (kind != "" && (doc.PartyId ?? 0) == 0) throw new AppException(kind == "Customer" ? "اختر العميل." : "اختر المورد.");
        foreach (var l in lines)
        {
            if (l.ProductId == 0) throw new AppException("يوجد بند بدون صنف.");
            if (l.Qty <= 0) throw new AppException($"كمية البند للصنف {l.ProductName} يجب أن تكون أكبر من صفر.");
            if (l.UnitPriceMinor < 0) throw new AppException("لا يسمح بسعر سالب.");
            if (l.DiscountMinor < 0) throw new AppException("لا يسمح بخصم سالب.");
            if (l.FactorToBase <= 0) throw new AppException($"معامل التحويل للصنف {l.ProductName} غير صحيح.");
            if (l.TaxRate < 0 || l.TaxRate > 100) throw new AppException("نسبة الضريبة يجب أن تكون بين 0 و100.");
            if (l.DiscountMinor > l.GrossMinor) throw new AppException($"خصم البند أكبر من قيمته في الصنف {l.ProductName}.");
        }
        if (doc.InvoiceDiscountMinor < 0) throw new AppException("لا يسمح بخصم فاتورة سالب.");
        if (doc.AdditionalCostsMinor < 0) throw new AppException("لا يسمح بمصاريف إضافية سالبة.");
        if (doc.PaidTotalMinor < 0) throw new AppException("لا يسمح بمبلغ مدفوع سالب.");
        if (doc.PaidTotalMinor > doc.GrandTotalMinor) throw new AppException("المبلغ المدفوع أكبر من صافي المستند.");
    }

    /// <summary>
    /// قاعدة البيع بالجملة: البيع بالكرتونة فقط، وأقل كمية كرتونة واحدة.
    /// البيع بالوحدة الأساسية (كيس/زجاجة) مسموح فقط لو الإعداد SellLooseAllowed مفعّل.
    /// </summary>
    private void ValidateCartonRule(Document doc, List<DocumentLine> lines)
    {
        if (doc.Type != "SalesInvoice" && doc.Type != "SalesReturn") return;
        if (md.Settings().SellLooseAllowed) return;
        foreach (var l in lines)
        {
            var name = string.IsNullOrWhiteSpace(l.ProductName) ? "الصنف" : l.ProductName;
            if (l.FactorToBase <= 1m)
                throw new AppException("البيع بالكرتونة فقط: " + name + " ليس له عدد وحدات في الكرتونة. حدده من شاشة الأصناف أولاً.");
            if (l.Qty < 1m)
                throw new AppException("أقل كمية للبيع كرتونة واحدة: " + name + ".");
            if (l.Qty != decimal.Truncate(l.Qty))
                throw new AppException("البيع بالكرتونة فقط: كمية " + name + " لازم تكون عدد صحيح من الكراتين.");
        }
    }

    public long Save(Document doc, List<DocumentLine> lines, bool post)
    {
        ComputeTotals(doc, lines);
        Validate(doc, lines);
        ValidateCartonRule(doc, lines);
        var settings = md.Settings();
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        long id = doc.Id;

        if (id == 0)
        {
            var no = string.IsNullOrWhiteSpace(doc.DocumentNo) ? md.NextNo(c, tx, doc.Type) : doc.DocumentNo;
            using var ins = c.Cmd(@"INSERT INTO Documents(DocumentType,DocumentNo,DocumentDate,PartyType,PartyId,WarehouseId,ToWarehouseId,Status,Subtotal,
                DiscountTotal,InvoiceDiscount,TaxTotal,AdditionalCosts,GrandTotal,PaidTotal,Notes,SupplierInvoiceNo,DueDate,CreatedAt,OriginalDocumentId)
                VALUES($type,$no,$date,$pt,$pid,$wh,$towh,'Draft',$sub,$disc,$idisc,$tax,$add,$grand,$paid,$notes,$sinv,$due,$now,$orig)", tx);
            ins.P("$type", doc.Type).P("$no", no).P("$date", doc.DocumentDate).P("$pt", PartyKindFor(doc.Type)).P("$pid", doc.PartyId)
               .P("$wh", doc.WarehouseId).P("$towh", doc.ToWarehouseId).P("$sub", doc.SubtotalMinor).P("$disc", doc.DiscountTotalMinor)
               .P("$idisc", doc.InvoiceDiscountMinor).P("$tax", doc.TaxTotalMinor).P("$add", doc.AdditionalCostsMinor).P("$grand", doc.GrandTotalMinor)
               .P("$paid", doc.PaidTotalMinor).P("$notes", doc.Notes).P("$sinv", doc.SupplierInvoiceNo).P("$due", doc.DueDate)
               .P("$now", Db.Now()).P("$orig", doc.OriginalDocumentId);
            ins.X();
            id = c.Cmd("SELECT last_insert_rowid()", tx).ScalarLong();
            doc.Id = id;
            doc.DocumentNo = no;
        }
        else
        {
            var status = c.Cmd("SELECT Status FROM Documents WHERE Id=$i", tx).P("$i", id).ExecuteScalar()?.ToString();
            if (status == null) throw new AppException("المستند غير موجود.");
            if (status != "Draft") throw new AppException("لا يمكن تعديل مستند مرحّل. استخدم الإلغاء أو مستند مرتجع.");
            c.Cmd(@"UPDATE Documents SET DocumentDate=$date,PartyType=$pt,PartyId=$pid,WarehouseId=$wh,ToWarehouseId=$towh,Subtotal=$sub,
                    DiscountTotal=$disc,InvoiceDiscount=$idisc,TaxTotal=$tax,AdditionalCosts=$add,GrandTotal=$grand,PaidTotal=$paid,
                    Notes=$notes,SupplierInvoiceNo=$sinv,DueDate=$due WHERE Id=$id", tx)
                .P("$date", doc.DocumentDate).P("$pt", PartyKindFor(doc.Type)).P("$pid", doc.PartyId).P("$wh", doc.WarehouseId)
                .P("$towh", doc.ToWarehouseId).P("$sub", doc.SubtotalMinor).P("$disc", doc.DiscountTotalMinor).P("$idisc", doc.InvoiceDiscountMinor)
                .P("$tax", doc.TaxTotalMinor).P("$add", doc.AdditionalCostsMinor).P("$grand", doc.GrandTotalMinor).P("$paid", doc.PaidTotalMinor)
                .P("$notes", doc.Notes).P("$sinv", doc.SupplierInvoiceNo).P("$due", doc.DueDate).P("$i", id).X();
            c.Cmd("DELETE FROM DocumentItems WHERE DocumentId=$i", tx).P("$i", id).X();
        }

        foreach (var l in lines)
        {
            c.Cmd(@"INSERT INTO DocumentItems(DocumentId,ProductId,UnitId,LotId,Qty,FactorToBase,QtyBase,UnitPrice,DiscountAmount,TaxRate,TaxAmount,
                    LineTotal,UnitCostAtPosting,LotNumber,ExpiryDate,Sign)
                    VALUES($d,$p,$u,$lot,$q,$f,$qb,$up,$disc,$tr,$tax,$lt,$cost,$lotno,$exp,$sign)", tx)
                .P("$d", id).P("$p", l.ProductId).P("$u", l.UnitId).P("$lot", l.LotId).P("$q", l.Qty).P("$f", l.FactorToBase).P("$qb", l.QtyBase)
                .P("$up", l.UnitPriceMinor).P("$disc", l.DiscountMinor).P("$tr", l.TaxRate).P("$tax", l.TaxMinor).P("$lt", l.LineTotalMinor)
                .P("$cost", l.UnitCost).P("$lotno", l.LotNumber).P("$exp", string.IsNullOrWhiteSpace(l.ExpiryDate) ? null : l.ExpiryDate)
                .P("$sign", l.Sign).X();
        }

        md.Audit("Document", id, "Insert", JsonSerializer.Serialize(new { doc.Type, doc.DocumentNo, doc.GrandTotalMinor, Lines = lines.Count }), "", c, tx);

        if (post)
        {
            var saved = LoadHeader(c, tx, id) ?? throw new AppException("تعذر تحميل المستند بعد الحفظ.");
            var savedLines = LoadLines(c, tx, id);
            PostInternal(c, tx, saved, savedLines, settings);
        }
        tx.Commit();
        return id;
    }

    public void Post(long docId)
    {
        var settings = md.Settings();
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        var doc = LoadHeader(c, tx, docId) ?? throw new AppException("المستند غير موجود.");
        if (doc.Status != "Draft") throw new AppException("المستند ليس مسودة، لا يمكن ترحيله مرة أخرى.");
        var lines = LoadLines(c, tx, docId);
        if (lines.Count == 0) throw new AppException("لا يمكن ترحيل مستند بلا بنود.");
        PostInternal(c, tx, doc, lines, settings);
        tx.Commit();
    }

    private void PostInternal(SqliteConnection c, SqliteTransaction tx, Document doc, List<DocumentLine> lines, CompanySettings settings)
    {
        if (AffectsStock(doc.Type))
        {
            var wh = doc.WarehouseId;
            var date = doc.DocumentDate + " " + DateTime.Now.ToString("HH:mm:ss");
            decimal AdditionalShare(long lineNet)
            {
                if (doc.AdditionalCostsMinor <= 0) return 0m;
                var totalNet = lines.Sum(x => (decimal)x.NetMinor);
                if (totalNet <= 0) return 0m;
                return doc.AdditionalCostsMinor * lineNet / totalNet;
            }

            switch (doc.Type)
            {
                case "SalesInvoice":
                case "PurchaseReturn":
                {
                    var movType = doc.Type == "SalesInvoice" ? "SalesOut" : "PurchaseReturn";
                    foreach (var l in lines)
                    {
                        var chunks = IssueStock(c, tx, doc, l, movType, wh, settings.AllowNegativeStock, date);
                        var totalQty = chunks.Sum(x => x.Qty);
                        var cost = totalQty > 0 ? chunks.Sum(x => x.Qty * x.UnitCost) / totalQty : 0m;
                        l.UnitCost = cost;
                        c.Cmd("UPDATE DocumentItems SET UnitCostAtPosting=$c WHERE DocumentId=$d AND ProductId=$p AND UnitCostAtPosting=0", tx)
                            .P("$c", cost).P("$d", doc.Id).P("$p", l.ProductId).X();
                    }
                    break;
                }
                case "PurchaseInvoice":
                case "SalesReturn":
                {
                    var movType = doc.Type == "PurchaseInvoice" ? "PurchaseIn" : "SalesReturn";
                    foreach (var l in lines)
                    {
                        var costPerBase = l.QtyBase > 0 ? (l.NetMinor + AdditionalShare(l.NetMinor)) / 100m / l.QtyBase : 0m;
                        var lotId = EnsureLot(c, tx, l, doc);
                        ReceiveStock(c, tx, doc, l, movType, wh, lotId, l.QtyBase, costPerBase, date);
                        l.UnitCost = costPerBase;
                        c.Cmd("UPDATE DocumentItems SET UnitCostAtPosting=$c, LotId=$lot WHERE DocumentId=$d AND ProductId=$p AND UnitCostAtPosting=0", tx)
                            .P("$c", costPerBase).P("$lot", lotId).P("$d", doc.Id).P("$p", l.ProductId).X();
                    }
                    break;
                }
                case "Transfer":
                {
                    foreach (var l in lines)
                    {
                        var chunks = IssueStock(c, tx, doc, l, "TransferOut", wh, false, date);
                        foreach (var ch in chunks)
                            ReceiveStock(c, tx, doc, l, "TransferIn", doc.ToWarehouseId ?? 0, ch.LotId, ch.Qty, ch.UnitCost, date);
                    }
                    break;
                }
                case "Adjustment":
                {
                    foreach (var l in lines)
                    {
                        if (l.Sign >= 0)
                        {
                            var lotId = EnsureLot(c, tx, l, doc);
                            var cost = l.UnitCost > 0 ? l.UnitCost : inv.AvgCost(l.ProductId, wh);
                            ReceiveStock(c, tx, doc, l, "AdjustmentIn", wh, lotId, l.QtyBase, cost, date);
                        }
                        else
                        {
                            IssueStock(c, tx, doc, l, "AdjustmentOut", wh, true, date);
                        }
                    }
                    break;
                }
            }
        }

        if ((doc.Type == "SalesInvoice" || doc.Type == "PurchaseInvoice") && doc.PaidTotalMinor > 0)
            CreatePaymentForDocument(c, tx, doc);

        c.Cmd("UPDATE Documents SET Status='Posted', PostedAt=$t WHERE Id=$i", tx).P("$t", Db.Now()).P("$i", doc.Id).X();
        md.Audit("Document", doc.Id, "Post", JsonSerializer.Serialize(new { doc.Type, doc.DocumentNo, doc.GrandTotalMinor }), "", c, tx);
    }

    private void CreatePaymentForDocument(SqliteConnection c, SqliteTransaction tx, Document doc)
    {
        var cashId = c.Cmd("SELECT Id FROM CashAccounts WHERE IsActive=1 ORDER BY Id LIMIT 1", tx).ScalarLong();
        if (cashId == 0) cashId = CreateDefaultCashAccount(c, tx);
        var dir = doc.Type == "SalesInvoice" ? "Receipt" : "Payment";
        var no = md.NextNo(c, tx, dir);
        c.Cmd(@"INSERT INTO Payments(PaymentNo,PaymentDate,Direction,PartyType,PartyId,CashAccountId,Method,Amount,ReferenceNo,Notes,Status,CreatedAt)
                VALUES($no,$date,$dir,$pt,$pid,$cash,'نقدي',$amt,$ref,$notes,'Posted',$now)", tx)
            .P("$no", no).P("$date", doc.DocumentDate).P("$dir", dir).P("$pt", PartyKindFor(doc.Type)).P("$pid", doc.PartyId)
            .P("$cash", cashId).P("$amt", doc.PaidTotalMinor).P("$ref", doc.DocumentNo).P("$notes", "دفعة على المستند " + doc.DocumentNo)
            .P("$now", Db.Now()).X();
        var payId = c.Cmd("SELECT last_insert_rowid()", tx).ScalarLong();
        c.Cmd("INSERT INTO PaymentAllocations(PaymentId,DocumentId,AllocatedAmount) VALUES($p,$d,$a)", tx)
            .P("$p", payId).P("$d", doc.Id).P("$a", doc.PaidTotalMinor).X();
    }

    public long CreateDefaultCashAccount(SqliteConnection c, SqliteTransaction? tx)
    {
        c.Cmd("INSERT INTO CashAccounts(Name,AccountType,OpeningBalance,IsActive) VALUES('الخزينة الرئيسية','Cash',0,1)", tx).X();
        return c.Cmd("SELECT last_insert_rowid()", tx).ScalarLong();
    }

    private static long EnsureLot(SqliteConnection c, SqliteTransaction tx, DocumentLine l, Document doc)
    {
        var track = c.Cmd("SELECT TrackExpiry FROM Products WHERE Id=$p", tx).P("$p", l.ProductId).ScalarLong() != 0;
        if (!track && string.IsNullOrWhiteSpace(l.LotNumber)) return 0;
        var lotNo = string.IsNullOrWhiteSpace(l.LotNumber) ? doc.DocumentNo : l.LotNumber.Trim();
        var existing = c.Cmd("SELECT Id FROM Lots WHERE ProductId=$p AND LotNumber=$l", tx).P("$p", l.ProductId).P("$l", lotNo).ScalarLong();
        if (existing > 0) return existing;
        c.Cmd("INSERT INTO Lots(ProductId,LotNumber,ProductionDate,ExpiryDate,SupplierId,CreatedAt) VALUES($p,$l,NULL,$e,$s,$now)", tx)
            .P("$p", l.ProductId).P("$l", lotNo).P("$e", string.IsNullOrWhiteSpace(l.ExpiryDate) ? null : l.ExpiryDate)
            .P("$s", doc.PartyId).P("$now", Db.Now()).X();
        return c.Cmd("SELECT last_insert_rowid()", tx).ScalarLong();
    }

    private List<(long LotId, decimal Qty, decimal UnitCost)> IssueStock(SqliteConnection c, SqliteTransaction tx, Document doc, DocumentLine line,
        string movType, long warehouseId, bool allowNegative, string date)
    {
        var chunks = new List<(long, decimal, decimal)>();
        var remaining = line.QtyBase;
        var rows = new List<(long BalanceId, long LotId, decimal Qty, decimal Cost)>();
        var sql = @"SELECT s.Id,s.LotId,s.QtyBase,s.UnitCost FROM StockBalances s LEFT JOIN Lots l ON l.Id=s.LotId
                    WHERE s.WarehouseId=$w AND s.ProductId=$p AND s.QtyBase>0";
        if (line.LotId > 0) sql += " AND s.LotId=$lot";
        sql += " ORDER BY CASE WHEN s.LotId=0 THEN 1 ELSE 0 END, COALESCE(l.ExpiryDate,'9999-12-31'), s.Id";
        using (var q = c.Cmd(sql, tx).P("$w", warehouseId).P("$p", line.ProductId))
        {
            if (line.LotId > 0) q.P("$lot", line.LotId);
            using var r = q.ExecuteReader();
            while (r.Read()) rows.Add((r.L(0), r.L(1), r.D(2), r.D(3)));
        }
        var available = rows.Sum(x => x.Qty);
        foreach (var row in rows)
        {
            if (remaining <= 0) break;
            var take = Math.Min(remaining, row.Qty);
            if (take <= 0) continue;
            var newQty = row.Qty - take;
            c.Cmd("UPDATE StockBalances SET QtyBase=$q WHERE Id=$i", tx).P("$q", newQty).P("$i", row.BalanceId).X();
            AddMovement(c, tx, doc, line, movType, warehouseId, row.LotId, 0m, take, newQty, row.Cost, date, "");
            chunks.Add((row.LotId, take, row.Cost));
            remaining -= take;
        }
        if (remaining > 0.0000001m)
        {
            if (!allowNegative)
                throw new AppException($"الرصيد غير كافٍ للصنف \"{line.ProductName}\" في المخزن. المتاح: {Fmt.Qty(available)}، المطلوب: {Fmt.Qty(line.QtyBase)}. " +
                                       "عدّل الكمية أو فعّل السماح بالمخزون السالب من الإعدادات.");
            var cost = line.UnitCost > 0 ? line.UnitCost : inv.AvgCost(line.ProductId, warehouseId);
            var lotId = line.LotId;
            long balId = 0; decimal curQty = 0;
            using (var q = c.Cmd("SELECT Id,QtyBase FROM StockBalances WHERE WarehouseId=$w AND ProductId=$p AND LotId=$l", tx)
                     .P("$w", warehouseId).P("$p", line.ProductId).P("$l", lotId))
            using (var r = q.ExecuteReader()) { if (r.Read()) { balId = r.L(0); curQty = r.D(1); } }
            var newQty = curQty - remaining;
            if (balId > 0) c.Cmd("UPDATE StockBalances SET QtyBase=$q, UnitCost=$c WHERE Id=$i", tx).P("$q", newQty).P("$c", cost).P("$i", balId).X();
            else c.Cmd("INSERT INTO StockBalances(WarehouseId,ProductId,LotId,QtyBase,UnitCost) VALUES($w,$p,$l,$q,$c)", tx)
                    .P("$w", warehouseId).P("$p", line.ProductId).P("$l", lotId).P("$q", newQty).P("$c", cost).X();
            AddMovement(c, tx, doc, line, movType, warehouseId, lotId, 0m, remaining, newQty, cost, date, "مخزون سالب");
            chunks.Add((lotId, remaining, cost));
        }
        return chunks;
    }

    private void ReceiveStock(SqliteConnection c, SqliteTransaction tx, Document doc, DocumentLine line, string movType,
        long warehouseId, long lotId, decimal qtyBase, decimal unitCost, string date)
    {
        if (qtyBase <= 0) return;
        long balId = 0; decimal oldQty = 0, oldCost = 0;
        using (var q = c.Cmd("SELECT Id,QtyBase,UnitCost FROM StockBalances WHERE WarehouseId=$w AND ProductId=$p AND LotId=$l", tx)
                 .P("$w", warehouseId).P("$p", line.ProductId).P("$l", lotId))
        using (var r = q.ExecuteReader())
        {
            if (r.Read()) { balId = r.L(0); oldQty = r.D(1); oldCost = r.D(2); }
        }
        var newQty = oldQty + qtyBase;
        var newCost = newQty > 0 ? ((oldQty > 0 ? oldQty * oldCost : 0m) + qtyBase * unitCost) / newQty : unitCost;
        if (balId > 0)
            c.Cmd("UPDATE StockBalances SET QtyBase=$q, UnitCost=$c WHERE Id=$i", tx).P("$q", newQty).P("$c", newCost).P("$i", balId).X();
        else
            c.Cmd("INSERT INTO StockBalances(WarehouseId,ProductId,LotId,QtyBase,UnitCost) VALUES($w,$p,$l,$q,$c)", tx)
                .P("$w", warehouseId).P("$p", line.ProductId).P("$l", lotId).P("$q", newQty).P("$c", newCost).X();
        AddMovement(c, tx, doc, line, movType, warehouseId, lotId, qtyBase, 0m, newQty, unitCost, date, "");
    }

    private static void AddMovement(SqliteConnection c, SqliteTransaction tx, Document doc, DocumentLine line, string movType,
        long warehouseId, long lotId, decimal qtyIn, decimal qtyOut, decimal balanceAfter, decimal unitCost, string date, string notes)
    {
        c.Cmd(@"INSERT INTO StockMovements(MovementDate,MovementType,DocumentId,ProductId,WarehouseId,LotId,QtyIn,QtyOut,BalanceAfter,UnitCost,Notes)
                VALUES($d,$t,$doc,$p,$w,$l,$in,$out,$bal,$c,$n)", tx)
            .P("$d", date).P("$t", movType).P("$doc", doc.Id).P("$p", line.ProductId).P("$w", warehouseId).P("$l", lotId)
            .P("$in", qtyIn).P("$out", qtyOut).P("$bal", balanceAfter).P("$c", unitCost).P("$n", notes).X();
    }

    public void Cancel(long docId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new AppException("سبب الإلغاء مطلوب.");
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        var doc = LoadHeader(c, tx, docId) ?? throw new AppException("المستند غير موجود.");
        if (doc.Status == "Cancelled") throw new AppException("المستند ملغي بالفعل.");
        if (doc.Status != "Posted") throw new AppException("لا يمكن إلغاء مستند غير مرحّل. يمكن حذف المسودة.");

        var moves = new List<(long ProductId, long WarehouseId, long LotId, decimal QtyIn, decimal QtyOut, decimal UnitCost)>();
        using (var q = c.Cmd(@"SELECT ProductId,WarehouseId,LotId,QtyIn,QtyOut,UnitCost FROM StockMovements WHERE DocumentId=$d AND MovementType NOT LIKE 'Reversal%'", tx).P("$d", docId))
        using (var r = q.ExecuteReader())
            while (r.Read()) moves.Add((r.L(0), r.L(1), r.L(2), r.D(3), r.D(4), r.D(5)));

        var date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var dummy = new DocumentLine { ProductId = 0, ProductName = "" };
        foreach (var m in moves)
        {
            dummy.ProductId = m.ProductId;
            long balId = 0; decimal curQty = 0, curCost = m.UnitCost;
            using (var q = c.Cmd("SELECT Id,QtyBase,UnitCost FROM StockBalances WHERE WarehouseId=$w AND ProductId=$p AND LotId=$l", tx)
                     .P("$w", m.WarehouseId).P("$p", m.ProductId).P("$l", m.LotId))
            using (var r = q.ExecuteReader()) { if (r.Read()) { balId = r.L(0); curQty = r.D(1); curCost = r.D(2); } }
            var newQty = m.QtyIn > 0 ? curQty - m.QtyIn : curQty + m.QtyOut;
            if (balId > 0)
                c.Cmd("UPDATE StockBalances SET QtyBase=$q WHERE Id=$i", tx).P("$q", newQty).P("$i", balId).X();
            else
                c.Cmd("INSERT INTO StockBalances(WarehouseId,ProductId,LotId,QtyBase,UnitCost) VALUES($w,$p,$l,$q,$c)", tx)
                    .P("$w", m.WarehouseId).P("$p", m.ProductId).P("$l", m.LotId).P("$q", newQty).P("$c", curCost).X();
            AddMovement(c, tx, doc, dummy, "Reversal" + (m.QtyIn > 0 ? "In" : "Out"), m.WarehouseId, m.LotId,
                m.QtyOut, m.QtyIn, newQty, m.UnitCost, date, "عكس حركة إلغاء");
        }

        var payIds = new List<long>();
        using (var q = c.Cmd("SELECT DISTINCT PaymentId FROM PaymentAllocations WHERE DocumentId=$d", tx).P("$d", docId))
        using (var r = q.ExecuteReader())
            while (r.Read()) payIds.Add(r.L(0));
        foreach (var pid in payIds)
            c.Cmd("UPDATE Payments SET Status='Cancelled' WHERE Id=$i", tx).P("$i", pid).X();

        c.Cmd("UPDATE Documents SET Status='Cancelled',CancelledAt=$t,CancelReason=$r WHERE Id=$i", tx)
            .P("$t", Db.Now()).P("$r", reason).P("$i", docId).X();
        md.Audit("Document", docId, "Cancel", "{}", reason, c, tx);
        tx.Commit();
    }

    public void DeleteDraft(long docId)
    {
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        var status = c.Cmd("SELECT Status FROM Documents WHERE Id=$i", tx).P("$i", docId).ExecuteScalar()?.ToString();
        if (status == null) throw new AppException("المستند غير موجود.");
        if (status != "Draft") throw new AppException("لا يمكن حذف مستند مرحّل أو ملغي.");
        c.Cmd("DELETE FROM DocumentItems WHERE DocumentId=$i", tx).P("$i", docId).X();
        c.Cmd("DELETE FROM Documents WHERE Id=$i", tx).P("$i", docId).X();
        md.Audit("Document", docId, "Delete", "{}", "حذف مسودة", c, tx);
        tx.Commit();
    }

    private static Document? LoadHeader(SqliteConnection c, SqliteTransaction tx, long id)
    {
        using var q = c.Cmd(@"SELECT d.Id,d.DocumentType,d.DocumentNo,d.DocumentDate,d.PartyType,d.PartyId,COALESCE(dc.Name,sc.Name,''),d.WarehouseId,w.Name,
                                     d.Status,d.Subtotal,d.DiscountTotal,d.InvoiceDiscount,d.TaxTotal,d.AdditionalCosts,d.GrandTotal,d.PaidTotal,d.Notes,
                                     d.CreatedAt,COALESCE(d.PostedAt,''),COALESCE(d.CancelledAt,''),d.OriginalDocumentId,d.SupplierInvoiceNo,COALESCE(d.DueDate,''),
                                     COALESCE(d.ToWarehouseId,0)
                              FROM Documents d
                              JOIN Warehouses w ON w.Id=d.WarehouseId
                              LEFT JOIN Customers dc ON d.PartyType='Customer' AND dc.Id=d.PartyId
                              LEFT JOIN Suppliers sc ON d.PartyType='Supplier' AND sc.Id=d.PartyId
                              WHERE d.Id=$i", tx).P("$i", id);
        using var r = q.ExecuteReader();
        if (!r.Read()) return null;
        return new Document
        {
            Id = r.L(0), Type = r.S(1), DocumentNo = r.S(2), DocumentDate = r.S(3), PartyType = r.S(4), PartyId = r.NL(5), PartyName = r.S(6),
            WarehouseId = r.L(7), WarehouseName = r.S(8), Status = r.S(9), SubtotalMinor = r.L(10), DiscountTotalMinor = r.L(11),
            InvoiceDiscountMinor = r.L(12), TaxTotalMinor = r.L(13), AdditionalCostsMinor = r.L(14), GrandTotalMinor = r.L(15),
            PaidTotalMinor = r.L(16), Notes = r.S(17), CreatedAt = r.S(18), PostedAt = r.S(19), CancelledAt = r.S(20),
            OriginalDocumentId = r.NL(21), SupplierInvoiceNo = r.S(22), DueDate = r.S(23), ToWarehouseId = r.L(24) == 0 ? null : r.L(24)
        };
    }

    private static List<DocumentLine> LoadLines(SqliteConnection c, SqliteTransaction tx, long docId)
    {
        using var q = c.Cmd(@"SELECT i.ProductId,p.Code,p.Name,i.UnitId,COALESCE(u.Name,''),i.FactorToBase,i.Qty,i.UnitPrice,i.DiscountAmount,
                                     i.TaxRate,i.LotId,i.LotNumber,COALESCE(i.ExpiryDate,''),i.Sign,i.UnitCostAtPosting
                              FROM DocumentItems i
                              JOIN Products p ON p.Id=i.ProductId
                              LEFT JOIN Units u ON u.Id=i.UnitId
                              WHERE i.DocumentId=$d ORDER BY i.Id", tx).P("$d", docId);
        using var r = q.ExecuteReader();
        var list = new List<DocumentLine>();
        while (r.Read())
            list.Add(new DocumentLine
            {
                ProductId = r.L(0), ProductCode = r.S(1), ProductName = r.S(2), UnitId = r.L(3), UnitName = r.S(4),
                FactorToBase = r.D(5), Qty = r.D(6), UnitPriceMinor = r.L(7), DiscountMinor = r.L(8), TaxRate = r.D(9),
                LotId = r.L(10), LotNumber = r.S(11), ExpiryDate = r.S(12), Sign = (int)r.L(13), UnitCost = r.D(14)
            });
        return list;
    }

    public Document? Get(long id)
    {
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        var d = LoadHeader(c, tx, id);
        tx.Commit();
        return d;
    }

    public List<DocumentItem> Items(long docId)
    {
        using var c = db.Open();
        using var q = c.Cmd(@"SELECT i.Id,i.DocumentId,i.ProductId,p.Code,p.Name,i.UnitId,COALESCE(u.Name,''),i.LotId,COALESCE(l.LotNumber,''),
                                     i.Qty,i.FactorToBase,i.QtyBase,i.UnitPrice,i.DiscountAmount,i.TaxRate,i.TaxAmount,i.LineTotal,i.UnitCostAtPosting
                              FROM DocumentItems i
                              JOIN Products p ON p.Id=i.ProductId
                              LEFT JOIN Units u ON u.Id=i.UnitId
                              LEFT JOIN Lots l ON l.Id=i.LotId
                              WHERE i.DocumentId=$d ORDER BY i.Id").P("$d", docId);
        using var r = q.ExecuteReader();
        var list = new List<DocumentItem>();
        while (r.Read())
            list.Add(new DocumentItem
            {
                Id = r.L(0), DocumentId = r.L(1), ProductId = r.L(2), ProductCode = r.S(3), ProductName = r.S(4), UnitId = r.L(5),
                UnitName = r.S(6), LotId = r.L(7), LotNumber = r.S(8), Qty = r.D(9), FactorToBase = r.D(10), QtyBase = r.D(11),
                UnitPriceMinor = r.L(12), DiscountMinor = r.L(13), TaxRate = r.D(14), TaxAmountMinor = r.L(15), LineTotalMinor = r.L(16),
                UnitCostAtPosting = r.D(17)
            });
        return list;
    }

    public List<DocumentLine> Lines(long docId)
    {
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        var lines = LoadLines(c, tx, docId);
        tx.Commit();
        return lines;
    }

    public List<Document> List(string? type = null, string? status = null, string? from = null, string? to = null,
        long? partyId = null, string? partyType = null, long? warehouseId = null, string? search = null, int limit = 2000)
    {
        using var c = db.Open();
        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(type)) where.Add("d.DocumentType=$type");
        if (!string.IsNullOrWhiteSpace(status)) where.Add("d.Status=$status");
        if (!string.IsNullOrWhiteSpace(from)) where.Add("d.DocumentDate >= $from");
        if (!string.IsNullOrWhiteSpace(to)) where.Add("d.DocumentDate <= $to");
        if (partyId.HasValue && partyId > 0) where.Add("d.PartyId=$pid");
        if (!string.IsNullOrWhiteSpace(partyType)) where.Add("d.PartyType=$ptype");
        if (warehouseId.HasValue && warehouseId > 0) where.Add("d.WarehouseId=$wh");
        if (!string.IsNullOrWhiteSpace(search)) where.Add("(d.DocumentNo LIKE $q OR COALESCE(dc.Name,'') LIKE $q OR COALESCE(sc.Name,'') LIKE $q OR d.Notes LIKE $q)");
        var sql = $@"SELECT d.Id,d.DocumentType,d.DocumentNo,d.DocumentDate,d.PartyType,d.PartyId,COALESCE(dc.Name,sc.Name,''),d.WarehouseId,w.Name,
                            d.Status,d.Subtotal,d.DiscountTotal,d.InvoiceDiscount,d.TaxTotal,d.AdditionalCosts,d.GrandTotal,d.PaidTotal,d.Notes,
                            d.CreatedAt,COALESCE(d.PostedAt,''),COALESCE(d.CancelledAt,''),d.OriginalDocumentId,d.SupplierInvoiceNo,COALESCE(d.DueDate,''),
                            COALESCE(d.ToWarehouseId,0)
                     FROM Documents d
                     JOIN Warehouses w ON w.Id=d.WarehouseId
                     LEFT JOIN Customers dc ON d.PartyType='Customer' AND dc.Id=d.PartyId
                     LEFT JOIN Suppliers sc ON d.PartyType='Supplier' AND sc.Id=d.PartyId
                     WHERE {string.Join(" AND ", where)}
                     ORDER BY d.DocumentDate DESC, d.Id DESC LIMIT $lim";
        using var cmd = c.Cmd(sql).P("$lim", limit);
        if (!string.IsNullOrWhiteSpace(type)) cmd.P("$type", type);
        if (!string.IsNullOrWhiteSpace(status)) cmd.P("$status", status);
        if (!string.IsNullOrWhiteSpace(from)) cmd.P("$from", from);
        if (!string.IsNullOrWhiteSpace(to)) cmd.P("$to", to);
        if (partyId.HasValue && partyId > 0) cmd.P("$pid", partyId.Value);
        if (!string.IsNullOrWhiteSpace(partyType)) cmd.P("$ptype", partyType);
        if (warehouseId.HasValue && warehouseId > 0) cmd.P("$wh", warehouseId.Value);
        if (!string.IsNullOrWhiteSpace(search)) cmd.P("$q", "%" + search.Trim() + "%");
        using var r = cmd.ExecuteReader();
        var list = new List<Document>();
        while (r.Read())
            list.Add(new Document
            {
                Id = r.L(0), Type = r.S(1), DocumentNo = r.S(2), DocumentDate = r.S(3), PartyType = r.S(4), PartyId = r.NL(5), PartyName = r.S(6),
                WarehouseId = r.L(7), WarehouseName = r.S(8), Status = r.S(9), SubtotalMinor = r.L(10), DiscountTotalMinor = r.L(11),
                InvoiceDiscountMinor = r.L(12), TaxTotalMinor = r.L(13), AdditionalCostsMinor = r.L(14), GrandTotalMinor = r.L(15),
                PaidTotalMinor = r.L(16), Notes = r.S(17), CreatedAt = r.S(18), PostedAt = r.S(19), CancelledAt = r.S(20),
                OriginalDocumentId = r.NL(21), SupplierInvoiceNo = r.S(22), DueDate = r.S(23), ToWarehouseId = r.L(24) == 0 ? null : r.L(24)
            });
        return list;
    }

    /// <summary>ينشئ مسودة جديدة من مستند قائم (عرض سعر إلى فاتورة مثلاً).</summary>
    public long CreateFromSource(long sourceId, string newType, string date)
    {
        var src = Get(sourceId) ?? throw new AppException("المستند المصدر غير موجود.");
        var items = Items(sourceId);
        var doc = new Document
        {
            Type = newType, DocumentDate = date, PartyId = src.PartyId, WarehouseId = src.WarehouseId,
            Notes = "من المستند " + src.DocumentNo, OriginalDocumentId = sourceId
        };
        var lines = items.Select(i => new DocumentLine
        {
            ProductId = i.ProductId, ProductName = i.ProductName, UnitId = i.UnitId, UnitName = i.UnitName,
            FactorToBase = i.FactorToBase, Qty = i.Qty, UnitPriceMinor = i.UnitPriceMinor, DiscountMinor = i.DiscountMinor, TaxRate = i.TaxRate
        }).ToList();
        return Save(doc, lines, false);
    }

    public string? CreditLimitWarning(string kind, long partyId, long extraMinor)
    {
        if (kind != "Customer" || partyId == 0) return null;
        var p = md.GetParty("Customer", partyId);
        if (p == null || p.CreditLimit <= 0) return null;
        var newBalance = p.Balance + Money.FromMinor(extraMinor);
        if (newBalance > p.CreditLimit)
            return $"تجاوز حد الائتمان للعميل {p.Name}. الحد: {Fmt.Plain2(p.CreditLimit)}، الرصيد بعد العملية: {Fmt.Plain2(newBalance)}. هل تريد المتابعة؟";
        return null;
    }
}
