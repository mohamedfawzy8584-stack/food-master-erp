using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace FoodMasterERP.Core;

public sealed class MasterData
{
    private readonly Db db;
    public MasterData(Db db) { this.db = db; }

    public static string Table(string kind) => kind switch
    {
        "Customer" => "Customers",
        "Supplier" => "Suppliers",
        _ => throw new AppException("نوع الطرف غير معروف.")
    };

    // ----------------------------- الوحدات -----------------------------
    public List<Unit> Units()
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT Id,Name,Symbol,IsBaseUnit FROM Units ORDER BY IsBaseUnit DESC, Name");
        using var r = cmd.ExecuteReader();
        var list = new List<Unit>();
        while (r.Read()) list.Add(new Unit { Id = r.L(0), Name = r.S(1), Symbol = r.S(2), IsBaseUnit = r.B(3) });
        return list;
    }

    public long SaveUnit(Unit u)
    {
        if (string.IsNullOrWhiteSpace(u.Name)) throw new AppException("اسم الوحدة مطلوب.");
        using var c = db.Open();
        using var chk = c.Cmd("SELECT COUNT(*) FROM Units WHERE Name=$n AND Id<>$i").P("$n", u.Name.Trim()).P("$i", u.Id);
        if (chk.ScalarLong() > 0) throw new AppException("يوجد وحدة بنفس الاسم.");
        if (u.Id == 0)
        {
            using var ins = c.Cmd("INSERT INTO Units(Name,Symbol,IsBaseUnit) VALUES($n,$s,$b)").P("$n", u.Name.Trim()).P("$s", u.Symbol.Trim()).P("$b", u.IsBaseUnit ? 1 : 0);
            ins.X();
            return c.Cmd("SELECT last_insert_rowid()").ScalarLong();
        }
        using var upd = c.Cmd("UPDATE Units SET Name=$n,Symbol=$s,IsBaseUnit=$b WHERE Id=$i").P("$n", u.Name.Trim()).P("$s", u.Symbol.Trim()).P("$b", u.IsBaseUnit ? 1 : 0).P("$i", u.Id);
        upd.X();
        return u.Id;
    }

    public void DeleteUnit(long id)
    {
        using var c = db.Open();
        if (c.Cmd("SELECT COUNT(*) FROM Products WHERE BaseUnitId=$i").P("$i", id).ScalarLong() > 0)
            throw new AppException("لا يمكن حذف وحدة مستخدمة كوحدة أساسية لأصناف. أوقف استخدامها بدلاً من الحذف.");
        if (c.Cmd("SELECT COUNT(*) FROM ProductUnits WHERE UnitId=$i").P("$i", id).ScalarLong() > 0)
            throw new AppException("لا يمكن حذف وحدة مرتبطة بأصناف.");
        c.Cmd("DELETE FROM Units WHERE Id=$i").P("$i", id).X();
    }

    // ----------------------------- التصنيفات -----------------------------
    public List<Category> Categories()
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT Id,Name,ParentId FROM Categories ORDER BY Name");
        using var r = cmd.ExecuteReader();
        var list = new List<Category>();
        while (r.Read()) list.Add(new Category { Id = r.L(0), Name = r.S(1), ParentId = r.NL(2) });
        return list;
    }

    public long SaveCategory(Category cat)
    {
        if (string.IsNullOrWhiteSpace(cat.Name)) throw new AppException("اسم التصنيف مطلوب.");
        using var c = db.Open();
        if (c.Cmd("SELECT COUNT(*) FROM Categories WHERE Name=$n AND Id<>$i").P("$n", cat.Name.Trim()).P("$i", cat.Id).ScalarLong() > 0)
            throw new AppException("يوجد تصنيف بنفس الاسم.");
        if (cat.Id == 0)
        {
            c.Cmd("INSERT INTO Categories(Name,ParentId) VALUES($n,$p)").P("$n", cat.Name.Trim()).P("$p", cat.ParentId).X();
            return c.Cmd("SELECT last_insert_rowid()").ScalarLong();
        }
        c.Cmd("UPDATE Categories SET Name=$n,ParentId=$p WHERE Id=$i").P("$n", cat.Name.Trim()).P("$p", cat.ParentId).P("$i", cat.Id).X();
        return cat.Id;
    }

    public void DeleteCategory(long id)
    {
        using var c = db.Open();
        if (c.Cmd("SELECT COUNT(*) FROM Products WHERE CategoryId=$i").P("$i", id).ScalarLong() > 0)
            throw new AppException("لا يمكن حذف تصنيف مرتبط بأصناف.");
        c.Cmd("UPDATE Categories SET ParentId=NULL WHERE ParentId=$i").P("$i", id).X();
        c.Cmd("DELETE FROM Categories WHERE Id=$i").P("$i", id).X();
    }

    // ----------------------------- المخازن -----------------------------
    public List<Warehouse> Warehouses(bool activeOnly = false)
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT Id,Code,Name,Address,ManagerName,IsActive FROM Warehouses" + (activeOnly ? " WHERE IsActive=1" : "") + " ORDER BY Name");
        using var r = cmd.ExecuteReader();
        var list = new List<Warehouse>();
        while (r.Read()) list.Add(new Warehouse { Id = r.L(0), Code = r.S(1), Name = r.S(2), Address = r.S(3), ManagerName = r.S(4), IsActive = r.B(5) });
        return list;
    }

    public long SaveWarehouse(Warehouse w)
    {
        if (string.IsNullOrWhiteSpace(w.Name)) throw new AppException("اسم المخزن مطلوب.");
        if (string.IsNullOrWhiteSpace(w.Code)) throw new AppException("كود المخزن مطلوب.");
        using var c = db.Open();
        if (c.Cmd("SELECT COUNT(*) FROM Warehouses WHERE Code=$c AND Id<>$i").P("$c", w.Code.Trim()).P("$i", w.Id).ScalarLong() > 0)
            throw new AppException("كود المخزن مستخدم بالفعل.");
        if (w.Id == 0)
        {
            c.Cmd("INSERT INTO Warehouses(Code,Name,Address,ManagerName,IsActive,CreatedAt) VALUES($c,$n,$a,$m,$s,$t)")
                .P("$c", w.Code.Trim()).P("$n", w.Name.Trim()).P("$a", w.Address).P("$m", w.ManagerName).P("$s", w.IsActive ? 1 : 0).P("$t", Db.Now()).X();
            var id = c.Cmd("SELECT last_insert_rowid()").ScalarLong();
            Audit("Warehouse", id, "Insert", JsonSerializer.Serialize(w));
            return id;
        }
        c.Cmd("UPDATE Warehouses SET Code=$c,Name=$n,Address=$a,ManagerName=$m,IsActive=$s WHERE Id=$i")
            .P("$c", w.Code.Trim()).P("$n", w.Name.Trim()).P("$a", w.Address).P("$m", w.ManagerName).P("$s", w.IsActive ? 1 : 0).P("$i", w.Id).X();
        Audit("Warehouse", w.Id, "Update", JsonSerializer.Serialize(w));
        return w.Id;
    }

    // ----------------------------- الأصناف -----------------------------
    private const string ProductSelect = @"
SELECT p.Id,p.Code,COALESCE(p.Barcode,''),p.Name,p.AlternateName,p.CategoryId,COALESCE(c.Name,''),p.Brand,p.BaseUnitId,COALESCE(u.Name,''),
       p.PurchasePrice,p.RetailPrice,p.WholesalePrice,p.MinQty,p.ReorderQty,p.DefaultTaxRate,p.TrackExpiry,p.IsActive,
       COALESCE((SELECT SUM(s.QtyBase) FROM StockBalances s WHERE s.ProductId=p.Id),0) AS Qty,
       COALESCE(p.LoadCartons,0) AS LoadCartons
FROM Products p
LEFT JOIN Categories c ON c.Id=p.CategoryId
LEFT JOIN Units u ON u.Id=p.BaseUnitId";

    private static Product ReadProduct(SqliteDataReader r) => new()
    {
        Id = r.L(0), Code = r.S(1), Barcode = r.S(2), Name = r.S(3), AlternateName = r.S(4),
        CategoryId = r.NL(5), CategoryName = r.S(6), Brand = r.S(7), BaseUnitId = r.L(8), BaseUnitName = r.S(9),
        PurchasePriceMinor = r.L(10), RetailPriceMinor = r.L(11), WholesalePriceMinor = r.L(12),
        PurchasePrice = Money.FromMinor(r.L(10)), RetailPrice = Money.FromMinor(r.L(11)), WholesalePrice = Money.FromMinor(r.L(12)),
        MinQty = r.D(13), ReorderQty = r.D(14), DefaultTaxRate = r.D(15), TrackExpiry = r.B(16), IsActive = r.B(17), StockQty = r.D(18),
        LoadCartons = (int)r.L(19)
    };

    public List<Product> Products(string? search = null, bool activeOnly = true)
    {
        using var c = db.Open();
        var sql = ProductSelect + " WHERE 1=1";
        if (activeOnly) sql += " AND p.IsActive=1";
        if (!string.IsNullOrWhiteSpace(search)) sql += " AND (p.Code LIKE $q OR p.Name LIKE $q OR COALESCE(p.Barcode,'') LIKE $q OR COALESCE(p.AlternateName,'') LIKE $q)";
        sql += " ORDER BY p.Name";
        using var cmd = c.Cmd(sql);
        if (!string.IsNullOrWhiteSpace(search)) cmd.P("$q", "%" + search.Trim() + "%");
        using var r = cmd.ExecuteReader();
        var list = new List<Product>();
        while (r.Read()) list.Add(ReadProduct(r));
        return list;
    }

    public Product? GetProduct(long id)
    {
        using var c = db.Open();
        using var cmd = c.Cmd(ProductSelect + " WHERE p.Id=$i").P("$i", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadProduct(r) : null;
    }

    public Product? FindByCodeOrBarcode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        using var c = db.Open();
        var sql = ProductSelect + @" WHERE p.IsActive=1 AND (p.Barcode=$q OR p.Code=$q OR EXISTS(SELECT 1 FROM ProductUnits pu WHERE pu.ProductId=p.Id AND pu.Barcode=$q))";
        using var cmd = c.Cmd(sql).P("$q", code.Trim());
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadProduct(r) : null;
    }

    public List<ProductUnit> ProductUnits(long productId)
    {
        using var c = db.Open();
        using var cmd = c.Cmd(@"SELECT pu.Id,pu.ProductId,pu.UnitId,COALESCE(u.Name,''),pu.FactorToBase,COALESCE(pu.Barcode,''),pu.SalePrice,pu.PurchasePrice
                                FROM ProductUnits pu JOIN Units u ON u.Id=pu.UnitId WHERE pu.ProductId=$p ORDER BY pu.FactorToBase").P("$p", productId);
        using var r = cmd.ExecuteReader();
        var list = new List<ProductUnit>();
        while (r.Read()) list.Add(new ProductUnit { Id = r.L(0), ProductId = r.L(1), UnitId = r.L(2), UnitName = r.S(3), FactorToBase = r.D(4), Barcode = r.S(5), SalePriceMinor = r.L(6), PurchasePriceMinor = r.L(7) });
        return list;
    }

    public long SaveProduct(Product p, IEnumerable<ProductUnit> units)
    {
        if (string.IsNullOrWhiteSpace(p.Code)) throw new AppException("كود الصنف مطلوب.");
        if (string.IsNullOrWhiteSpace(p.Name)) throw new AppException("اسم الصنف مطلوب.");
        if (p.BaseUnitId == 0) throw new AppException("الوحدة الأساسية مطلوبة.");
        if (p.RetailPriceMinor < 0 || p.PurchasePriceMinor < 0 || p.WholesalePriceMinor < 0) throw new AppException("لا يسمح بسعر سالب.");
        if (p.MinQty < 0 || p.ReorderQty < 0) throw new AppException("لا يسمح بحد أدنى أو كمية إعادة طلب سالبة.");
        if (p.DefaultTaxRate < 0 || p.DefaultTaxRate > 100) throw new AppException("نسبة الضريبة يجب أن تكون بين 0 و100.");
        if (p.LoadCartons < 0) throw new AppException("عدد الكراتين في الحمولة لا يكون سالباً.");

        using var c = db.Open();
        using var tx = c.BeginTransaction();
        if (c.Cmd("SELECT COUNT(*) FROM Products WHERE Code=$c AND Id<>$i", tx).P("$c", p.Code.Trim()).P("$i", p.Id).ScalarLong() > 0)
            throw new AppException("كود الصنف مستخدم بالفعل.");
        if (!string.IsNullOrWhiteSpace(p.Barcode) &&
            c.Cmd("SELECT COUNT(*) FROM Products WHERE Barcode=$b AND Id<>$i", tx).P("$b", p.Barcode.Trim()).P("$i", p.Id).ScalarLong() > 0)
            throw new AppException("الباركود مستخدم في صنف آخر.");

        long id;
        if (p.Id == 0)
        {
            using var ins = c.Cmd(@"INSERT INTO Products(Code,Barcode,Name,AlternateName,CategoryId,Brand,BaseUnitId,PurchasePrice,RetailPrice,WholesalePrice,MinQty,ReorderQty,DefaultTaxRate,TrackExpiry,IsActive,LoadCartons,CreatedAt,UpdatedAt)
                                    VALUES($code,$bar,$name,$alt,$cat,$brand,$unit,$pp,$rp,$wp,$min,$reorder,$tax,$exp,$active,$load,$now,$now)", tx);
            ins.P("$code", p.Code.Trim()).P("$bar", string.IsNullOrWhiteSpace(p.Barcode) ? null : p.Barcode.Trim()).P("$name", p.Name.Trim())
               .P("$alt", p.AlternateName.Trim()).P("$cat", p.CategoryId).P("$brand", p.Brand.Trim()).P("$unit", p.BaseUnitId)
               .P("$pp", p.PurchasePriceMinor).P("$rp", p.RetailPriceMinor).P("$wp", p.WholesalePriceMinor)
               .P("$min", p.MinQty).P("$reorder", p.ReorderQty).P("$tax", p.DefaultTaxRate).P("$exp", p.TrackExpiry ? 1 : 0)
               .P("$active", p.IsActive ? 1 : 0).P("$load", Math.Max(0, p.LoadCartons)).P("$now", Db.Now());
            ins.X();
            id = c.Cmd("SELECT last_insert_rowid()", tx).ScalarLong();
        }
        else
        {
            c.Cmd(@"UPDATE Products SET Code=$code,Barcode=$bar,Name=$name,AlternateName=$alt,CategoryId=$cat,Brand=$brand,BaseUnitId=$unit,
                    PurchasePrice=$pp,RetailPrice=$rp,WholesalePrice=$wp,MinQty=$min,ReorderQty=$reorder,DefaultTaxRate=$tax,TrackExpiry=$exp,
                    IsActive=$active,LoadCartons=$load,UpdatedAt=$now WHERE Id=$id", tx)
               .P("$code", p.Code.Trim()).P("$bar", string.IsNullOrWhiteSpace(p.Barcode) ? null : p.Barcode.Trim()).P("$name", p.Name.Trim())
               .P("$alt", p.AlternateName.Trim()).P("$cat", p.CategoryId).P("$brand", p.Brand.Trim()).P("$unit", p.BaseUnitId)
               .P("$pp", p.PurchasePriceMinor).P("$rp", p.RetailPriceMinor).P("$wp", p.WholesalePriceMinor)
               .P("$min", p.MinQty).P("$reorder", p.ReorderQty).P("$tax", p.DefaultTaxRate).P("$exp", p.TrackExpiry ? 1 : 0)
               .P("$active", p.IsActive ? 1 : 0).P("$load", Math.Max(0, p.LoadCartons)).P("$now", Db.Now()).P("$id", p.Id).X();
            id = p.Id;
        }

        c.Cmd("DELETE FROM ProductUnits WHERE ProductId=$p", tx).P("$p", id).X();
        foreach (var u in units)
        {
            if (u.UnitId == 0) continue;
            if (u.FactorToBase <= 0) throw new AppException($"معامل التحويل للوحدة {u.UnitName} يجب أن يكون أكبر من صفر.");
            c.Cmd("INSERT INTO ProductUnits(ProductId,UnitId,FactorToBase,Barcode,SalePrice,PurchasePrice) VALUES($p,$u,$f,$b,$s,$pp)", tx)
                .P("$p", id).P("$u", u.UnitId).P("$f", u.FactorToBase).P("$b", string.IsNullOrWhiteSpace(u.Barcode) ? null : u.Barcode.Trim())
                .P("$s", u.SalePriceMinor).P("$pp", u.PurchasePriceMinor).X();
        }
        tx.Commit();
        Audit("Product", id, p.Id == 0 ? "Insert" : "Update", JsonSerializer.Serialize(p));
        return id;
    }

    public void SetProductActive(long id, bool active)
    {
        using var c = db.Open();
        c.Cmd("UPDATE Products SET IsActive=$a, UpdatedAt=$t WHERE Id=$i").P("$a", active ? 1 : 0).P("$t", Db.Now()).P("$i", id).X();
        Audit("Product", id, active ? "Update" : "Deactivate", "{\"IsActive\":" + (active ? "true" : "false") + "}");
    }

    // ----------------------------- العملاء والموردون -----------------------------
    private const string PartyBalanceSql = @"
COALESCE((SELECT SUM(CASE d.DocumentType
        WHEN 'SalesInvoice' THEN d.GrandTotal
        WHEN 'PurchaseInvoice' THEN d.GrandTotal
        WHEN 'SalesReturn' THEN -d.GrandTotal
        WHEN 'PurchaseReturn' THEN -d.GrandTotal
        ELSE 0 END)
    FROM Documents d WHERE d.Status='Posted' AND d.PartyType=$kind AND d.PartyId={0}.Id),0)
+ {0}.OpeningBalance
- COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.Status='Posted' AND p.PartyType=$kind AND p.PartyId={0}.Id),0)";

public List<Party> Parties(string kind, string? search = null, bool activeOnly = true)
    {
        var t = Table(kind);
        using var c = db.Open();
        var sql = $@"SELECT t.Id,t.Code,t.Name,t.Phone,t.Email,t.Address,t.Area,t.TaxNumber,t.CreditLimit,t.PaymentTermsDays,t.OpeningBalance,t.Notes,t.IsActive,
                     {string.Format(PartyBalanceSql, "t")} AS Balance
                     FROM {t} t WHERE 1=1";
        if (activeOnly) sql += " AND t.IsActive=1";
        if (!string.IsNullOrWhiteSpace(search)) sql += " AND (t.Code LIKE $q OR t.Name LIKE $q OR t.Phone LIKE $q)";
        sql += " ORDER BY t.Name";
        using var cmd = c.Cmd(sql).P("$kind", kind);
        if (!string.IsNullOrWhiteSpace(search)) cmd.P("$q", "%" + search.Trim() + "%");
        using var r = cmd.ExecuteReader();
        var list = new List<Party>();
        while (r.Read())
            list.Add(new Party
            {
                Kind = kind, Id = r.L(0), Code = r.S(1), Name = r.S(2), Phone = r.S(3), Email = r.S(4), Address = r.S(5), Area = r.S(6),
                TaxNumber = r.S(7), CreditLimit = r.D(8), PaymentTermsDays = (int)r.L(9), OpeningBalance = Money.FromMinor(r.L(10)),
                Notes = r.S(11), IsActive = r.B(12), Balance = Money.FromMinor(r.L(13))
            });
        return list;
    }

    public Party? GetParty(string kind, long id)
    {
        var all = Parties(kind, null, false);
        return all.FirstOrDefault(x => x.Id == id);
    }

    public decimal PartyBalance(string kind, long id)
    {
        var p = GetParty(kind, id);
        return p?.Balance ?? 0m;
    }

    public long SaveParty(Party p)
    {
        var t = Table(p.Kind);
        if (string.IsNullOrWhiteSpace(p.Name)) throw new AppException("الاسم مطلوب.");
        if (string.IsNullOrWhiteSpace(p.Code)) throw new AppException("الكود مطلوب.");
        using var c = db.Open();
        if (c.Cmd($"SELECT COUNT(*) FROM {t} WHERE Code=$c AND Id<>$i").P("$c", p.Code.Trim()).P("$i", p.Id).ScalarLong() > 0)
            throw new AppException("الكود مستخدم بالفعل.");
        var opening = Money.ToMinor(p.OpeningBalance);
        if (p.Id == 0)
        {
            c.Cmd($@"INSERT INTO {t}(Code,Name,Phone,Email,Address,Area,TaxNumber,CreditLimit,PaymentTermsDays,OpeningBalance,Notes,IsActive,CreatedAt)
                     VALUES($c,$n,$ph,$em,$ad,$ar,$tx,$cl,$pt,$ob,$no,$ac,$cr)")
                .P("$c", p.Code.Trim()).P("$n", p.Name.Trim()).P("$ph", p.Phone).P("$em", p.Email).P("$ad", p.Address).P("$ar", p.Area)
                .P("$tx", p.TaxNumber).P("$cl", p.CreditLimit).P("$pt", p.PaymentTermsDays).P("$ob", opening).P("$no", p.Notes)
                .P("$ac", p.IsActive ? 1 : 0).P("$cr", Db.Now()).X();
            var id = c.Cmd("SELECT last_insert_rowid()").ScalarLong();
            Audit(t, id, "Insert", JsonSerializer.Serialize(p));
            return id;
        }
        c.Cmd($@"UPDATE {t} SET Code=$c,Name=$n,Phone=$ph,Email=$em,Address=$ad,Area=$ar,TaxNumber=$tx,CreditLimit=$cl,PaymentTermsDays=$pt,
                 OpeningBalance=$ob,Notes=$no,IsActive=$ac WHERE Id=$i")
            .P("$c", p.Code.Trim()).P("$n", p.Name.Trim()).P("$ph", p.Phone).P("$em", p.Email).P("$ad", p.Address).P("$ar", p.Area)
            .P("$tx", p.TaxNumber).P("$cl", p.CreditLimit).P("$pt", p.PaymentTermsDays).P("$ob", opening).P("$no", p.Notes)
            .P("$ac", p.IsActive ? 1 : 0).P("$i", p.Id).X();
        Audit(t, p.Id, "Update", JsonSerializer.Serialize(p));
        return p.Id;
    }

    public void SetPartyActive(string kind, long id, bool active)
    {
        var t = Table(kind);
        using var c = db.Open();
        c.Cmd($"UPDATE {t} SET IsActive=$a WHERE Id=$i").P("$a", active ? 1 : 0).P("$i", id).X();
        Audit(t, id, active ? "Update" : "Deactivate", "{\"IsActive\":" + (active ? "true" : "false") + "}");
    }

    public string NextPartyCode(string kind)
    {
        var t = Table(kind);
        using var c = db.Open();
        var n = c.Cmd($"SELECT COUNT(*) FROM {t}").ScalarLong() + 1;
        var prefix = kind == "Customer" ? "C" : "S";
        string code;
        do { code = prefix + n.ToString("D4"); n++; } while (c.Cmd($"SELECT COUNT(*) FROM {t} WHERE Code=$c").P("$c", code).ScalarLong() > 0);
        return code;
    }

    // ----------------------------- الإعدادات -----------------------------
    public CompanySettings Settings()
    {
        using var c = db.Open();
        using var cmd = c.Cmd(@"SELECT Id,CompanyName,LogoPath,Address,Phone,TaxNumber,CurrencyCode,TaxEnabled,DefaultTaxRate,AllowNegativeStock,
                                ExpiryAlertDays,CostingMethod,BackupPath,DateFormat,InvoiceFooterNote,SellLooseAllowed FROM CompanySettings WHERE Id=1");
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return new CompanySettings();
        return new CompanySettings
        {
            Id = r.L(0), CompanyName = r.S(1), LogoPath = r.S(2), Address = r.S(3), Phone = r.S(4), TaxNumber = r.S(5),
            CurrencyCode = r.S(6), TaxEnabled = r.B(7), DefaultTaxRate = r.D(8), AllowNegativeStock = r.B(9),
            ExpiryAlertDays = (int)r.L(10), CostingMethod = r.S(11), BackupPath = r.S(12), DateFormat = r.S(13), InvoiceFooterNote = r.S(14),
            SellLooseAllowed = r.B(15)
        };
    }

    public void SaveSettings(CompanySettings s)
    {
        if (s.DefaultTaxRate < 0 || s.DefaultTaxRate > 100) throw new AppException("نسبة الضريبة يجب أن تكون بين 0 و100.");
        if (s.ExpiryAlertDays < 0) throw new AppException("أيام تنبيه الصلاحية لا يمكن أن تكون سالبة.");
        using var c = db.Open();
        c.Cmd(@"UPDATE CompanySettings SET CompanyName=$n,LogoPath=$l,Address=$a,Phone=$p,TaxNumber=$t,CurrencyCode=$cu,TaxEnabled=$te,
               DefaultTaxRate=$tr,AllowNegativeStock=$an,SellLooseAllowed=$sl,ExpiryAlertDays=$ex,CostingMethod=$cm,BackupPath=$bp,DateFormat=$df,InvoiceFooterNote=$fn WHERE Id=1")
            .P("$n", s.CompanyName).P("$l", s.LogoPath).P("$a", s.Address).P("$p", s.Phone).P("$t", s.TaxNumber)
            .P("$cu", string.IsNullOrWhiteSpace(s.CurrencyCode) ? "EGP" : s.CurrencyCode).P("$te", s.TaxEnabled ? 1 : 0).P("$tr", s.DefaultTaxRate)
            .P("$an", s.AllowNegativeStock ? 1 : 0).P("$ex", s.ExpiryAlertDays).P("$cm", s.CostingMethod).P("$bp", s.BackupPath)
            .P("$df", s.DateFormat).P("$fn", s.InvoiceFooterNote).P("$sl", s.SellLooseAllowed ? 1 : 0).X();
        Audit("CompanySettings", 1, "Update", JsonSerializer.Serialize(s));
    }

    // ----------------------------- الترقيم والتسلسلات -----------------------------
    public string PeekNextNo(string docType)
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT Prefix,NextNumber,PaddingLength FROM NumberSequences WHERE DocumentType=$t").P("$t", docType);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return docType + "-00001";
        return r.S(0) + r.L(1).ToString("D" + (int)r.L(2));
    }

    public string NextNo(SqliteConnection c, SqliteTransaction tx, string docType)
    {
        string prefix = docType + "-"; long next = 1; int pad = 5;
        using (var q = c.Cmd("SELECT Prefix,NextNumber,PaddingLength FROM NumberSequences WHERE DocumentType=$t", tx).P("$t", docType))
        using (var r = q.ExecuteReader())
        {
            if (r.Read()) { prefix = r.S(0); next = r.L(1); pad = (int)r.L(2); }
        }
        c.Cmd("UPDATE NumberSequences SET NextNumber=NextNumber+1 WHERE DocumentType=$t", tx).P("$t", docType).X();
        return prefix + next.ToString("D" + pad);
    }

    public List<(string DocType, string Prefix, long Next, int Pad)> Sequences()
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT DocumentType,Prefix,NextNumber,PaddingLength FROM NumberSequences ORDER BY DocumentType");
        using var r = cmd.ExecuteReader();
        var list = new List<(string, string, long, int)>();
        while (r.Read()) list.Add((r.S(0), r.S(1), r.L(2), (int)r.L(3)));
        return list;
    }

    public void SaveSequence(string docType, string prefix, long next, int pad)
    {
        if (next < 1) throw new AppException("الرقم التالي يجب أن يكون 1 على الأقل.");
        using var c = db.Open();
        c.Cmd("UPDATE NumberSequences SET Prefix=$p,NextNumber=$n,PaddingLength=$l WHERE DocumentType=$t")
            .P("$p", prefix).P("$n", next).P("$l", pad).P("$t", docType).X();
    }

    // ----------------------------- سجل التدقيق -----------------------------
    public void Audit(string entity, long entityId, string action, string json, string reason = "",
        SqliteConnection? conn = null, SqliteTransaction? tx = null)
    {
        try
        {
            if (conn != null)
            {
                conn.Cmd("INSERT INTO AuditLog(ActionDate,EntityType,EntityId,Action,OldValuesJson,NewValuesJson,Reason) VALUES($d,$e,$i,$a,'',$j,$r)", tx)
                    .P("$d", Db.Now()).P("$e", entity).P("$i", entityId).P("$a", action).P("$j", json ?? "").P("$r", reason ?? "").X();
                return;
            }
            using var c = db.Open();
            c.Cmd("INSERT INTO AuditLog(ActionDate,EntityType,EntityId,Action,OldValuesJson,NewValuesJson,Reason) VALUES($d,$e,$i,$a,'',$j,$r)")
                .P("$d", Db.Now()).P("$e", entity).P("$i", entityId).P("$a", action).P("$j", json ?? "").P("$r", reason ?? "").X();
        }
        catch { /* لا يوقف العمل بسبب فشل السجل */ }
    }

    public List<AuditEntry> AuditLog(int limit = 300, string? search = null)
    {
        using var c = db.Open();
        var sql = "SELECT Id,ActionDate,EntityType,EntityId,Action,NewValuesJson,Reason FROM AuditLog";
        if (!string.IsNullOrWhiteSpace(search)) sql += " WHERE EntityType LIKE $q OR Action LIKE $q OR Reason LIKE $q OR NewValuesJson LIKE $q";
        sql += " ORDER BY Id DESC LIMIT $l";
        using var cmd = c.Cmd(sql).P("$l", limit);
        if (!string.IsNullOrWhiteSpace(search)) cmd.P("$q", "%" + search.Trim() + "%");
        using var r = cmd.ExecuteReader();
        var list = new List<AuditEntry>();
        while (r.Read()) list.Add(new AuditEntry { Id = r.L(0), ActionDate = r.S(1), EntityType = r.S(2), EntityId = r.L(3), Action = r.S(4), NewValuesJson = r.S(5), Reason = r.S(6) });
        return list;
    }

    public string EntityName(string entityType)
    {
        return entityType switch
        {
            "Product" => "صنف", "Customers" => "عميل", "Suppliers" => "مورد", "Warehouse" => "مخزن",
            "Document" => "مستند", "Payment" => "سند", "Expense" => "مصروف", "CompanySettings" => "إعدادات",
            "CashAccount" => "خزينة", _ => entityType
        };
    }
    /// <summary>قائمة الأصناف للعرض: بتيجي في استعلام واحد ومعاها الكرتونة وسعرها والتكلفة والرصيد الكلي.</summary>
    public List<ProductListRow> ProductList(string? search = null, bool activeOnly = true)
    {
        using var c = db.Open();
        var sql = @"SELECT p.Id,p.Code,COALESCE(p.Barcode,''),p.Name,COALESCE(u.Name,''),p.LoadCartons,p.MinQty,
                           COALESCE(NULLIF(pu.PurchasePrice,0),p.PurchasePrice),p.IsActive,
                           COALESCE(cu.Name,''),COALESCE(pu.FactorToBase,0),COALESCE(pu.SalePrice,0),
                           COALESCE((SELECT SUM(s.QtyBase) FROM StockBalances s WHERE s.ProductId=p.Id),0)
                    FROM Products p
                    LEFT JOIN Units u ON u.Id=p.BaseUnitId
                    LEFT JOIN ProductUnits pu ON pu.Id=(SELECT pu2.Id FROM ProductUnits pu2
                                                         WHERE pu2.ProductId=p.Id AND pu2.FactorToBase>1
                                                         ORDER BY pu2.FactorToBase DESC LIMIT 1)
                    LEFT JOIN Units cu ON cu.Id=pu.UnitId
                    WHERE ($q IS NULL OR p.Name LIKE $q OR p.Code LIKE $q OR COALESCE(p.Barcode,'') LIKE $q)";
        if (activeOnly) sql += " AND p.IsActive=1";
        sql += " ORDER BY p.Name";
        using var cmd = c.Cmd(sql).P("$q", string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim() + "%");
        using var r = cmd.ExecuteReader();
        var list = new List<ProductListRow>();
        while (r.Read())
            list.Add(new ProductListRow
            {
                Id = r.L(0), Code = r.S(1), Barcode = r.S(2), Name = r.S(3), BaseUnitName = r.S(4),
                LoadCartons = (int)r.L(5), MinQty = r.D(6), CostMinor = r.L(7), IsActive = r.B(8),
                CartonUnitName = r.S(9), CartonFactor = r.D(10), CartonPriceMinor = r.L(11), StockQty = r.D(12)
            });
        return list;
    }

}
