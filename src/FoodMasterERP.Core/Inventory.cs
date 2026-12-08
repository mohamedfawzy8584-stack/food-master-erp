using Microsoft.Data.Sqlite;

namespace FoodMasterERP.Core;

public sealed class Inventory
{
    private readonly Db db;
    public Inventory(Db db) { this.db = db; }

    /// <summary>أرصدة المخزون مجمعة أو مفصلة بالتشغيلة.</summary>
    public List<StockRow> Balances(long? warehouseId = null, string? search = null, bool byLot = false, bool includeZero = false)
    {
        using var c = db.Open();
        var where = new List<string>();
        if (!includeZero) where.Add("s.QtyBase <> 0");
        if (warehouseId.HasValue && warehouseId.Value > 0) where.Add("s.WarehouseId = $w");
        if (!string.IsNullOrWhiteSpace(search)) where.Add("(p.Code LIKE $q OR p.Name LIKE $q OR COALESCE(p.Barcode,'') LIKE $q)");
        var w = where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "";
        string sql;
        if (byLot)
        {
            sql = @"SELECT s.WarehouseId,w.Name,s.ProductId,p.Code,p.Name,COALESCE(u.Name,''),s.LotId,COALESCE(l.LotNumber,''),COALESCE(l.ExpiryDate,''),
                           s.QtyBase,s.UnitCost,p.RetailPrice,
                           COALESCE((SELECT MAX(pu.FactorToBase) FROM ProductUnits pu WHERE pu.ProductId=p.Id AND pu.FactorToBase>1),1)
                    FROM StockBalances s
                    JOIN Warehouses w ON w.Id=s.WarehouseId
                    JOIN Products p ON p.Id=s.ProductId
                    LEFT JOIN Units u ON u.Id=p.BaseUnitId
                    LEFT JOIN Lots l ON l.Id=s.LotId" + w + @"
                    ORDER BY w.Name,p.Name,COALESCE(l.ExpiryDate,'9999-12-31')";
        }
        else
        {
            sql = @"SELECT s.WarehouseId,w.Name,s.ProductId,p.Code,p.Name,COALESCE(u.Name,''),0,'','',
                           SUM(s.QtyBase),CASE WHEN SUM(s.QtyBase)>0 THEN SUM(s.QtyBase*s.UnitCost)/SUM(s.QtyBase) ELSE 0 END,p.RetailPrice,
                           COALESCE((SELECT MAX(pu.FactorToBase) FROM ProductUnits pu WHERE pu.ProductId=p.Id AND pu.FactorToBase>1),1)
                    FROM StockBalances s
                    JOIN Warehouses w ON w.Id=s.WarehouseId
                    JOIN Products p ON p.Id=s.ProductId
                    LEFT JOIN Units u ON u.Id=p.BaseUnitId
                    LEFT JOIN Lots l ON l.Id=s.LotId" + w + @"
                    GROUP BY s.WarehouseId,s.ProductId
                    ORDER BY w.Name,p.Name";
        }
        using var cmd = c.Cmd(sql);
        if (warehouseId.HasValue && warehouseId.Value > 0) cmd.P("$w", warehouseId.Value);
        if (!string.IsNullOrWhiteSpace(search)) cmd.P("$q", "%" + search.Trim() + "%");
        using var r = cmd.ExecuteReader();
        var list = new List<StockRow>();
        while (r.Read())
            list.Add(new StockRow
            {
                WarehouseId = r.L(0), WarehouseName = r.S(1), ProductId = r.L(2), Code = r.S(3), ProductName = r.S(4),
                BaseUnitName = r.S(5), LotId = r.L(6), LotNumber = r.S(7), ExpiryDate = r.S(8),
                QtyBase = r.D(9), AvgCost = r.D(10), RetailPriceMinor = r.L(11), CartonFactor = r.D(12)
            });
        return list;
    }

    public decimal QtyOnHand(long productId, long? warehouseId = null)
    {
        using var c = db.Open();
        var sql = "SELECT COALESCE(SUM(QtyBase),0) FROM StockBalances WHERE ProductId=$p";
        if (warehouseId.HasValue && warehouseId > 0) sql += " AND WarehouseId=$w";
        using var cmd = c.Cmd(sql).P("$p", productId);
        if (warehouseId.HasValue && warehouseId > 0) cmd.P("$w", warehouseId.Value);
        return cmd.ScalarDecimal();
    }

    public decimal AvgCost(long productId, long? warehouseId = null)
    {
        using var c = db.Open();
        var sql = @"SELECT CASE WHEN SUM(QtyBase)>0 THEN SUM(QtyBase*UnitCost)/SUM(QtyBase) ELSE 0 END FROM StockBalances WHERE ProductId=$p";
        if (warehouseId.HasValue && warehouseId > 0) sql += " AND WarehouseId=$w";
        using var cmd = c.Cmd(sql).P("$p", productId);
        if (warehouseId.HasValue && warehouseId > 0) cmd.P("$w", warehouseId.Value);
        return cmd.ScalarDecimal();
    }

    /// <summary>حركة صنف مع رصيد جاري محسوب.</summary>
    public List<StockMovement> Movements(long productId, out decimal opening, string? from = null, string? to = null, long? warehouseId = null)
    {
        using var c = db.Open();
        var filters = new List<string> { "m.ProductId=$p" };
        if (warehouseId.HasValue && warehouseId > 0) filters.Add("m.WarehouseId=$w");
        var baseFilter = string.Join(" AND ", filters);

        opening = 0;
        if (!string.IsNullOrWhiteSpace(from))
        {
            using var op = c.Cmd($"SELECT COALESCE(SUM(m.QtyIn-m.QtyOut),0) FROM StockMovements m WHERE {baseFilter} AND m.MovementDate < $from")
                .P("$p", productId).P("$from", from);
            if (warehouseId.HasValue && warehouseId > 0) op.P("$w", warehouseId.Value);
            opening = op.ScalarDecimal();
        }

        var where = baseFilter;
        if (!string.IsNullOrWhiteSpace(from)) where += " AND m.MovementDate >= $from";
        if (!string.IsNullOrWhiteSpace(to)) where += " AND m.MovementDate <= $to";
        using var cmd = c.Cmd($@"SELECT m.Id,m.MovementDate,m.MovementType,m.DocumentId,COALESCE(d.DocumentNo,''),m.ProductId,p.Name,m.WarehouseId,w.Name,
                                        m.LotId,COALESCE(l.LotNumber,''),m.QtyIn,m.QtyOut,m.UnitCost,m.Notes
                                 FROM StockMovements m
                                 JOIN Products p ON p.Id=m.ProductId
                                 JOIN Warehouses w ON w.Id=m.WarehouseId
                                 LEFT JOIN Documents d ON d.Id=m.DocumentId
                                 LEFT JOIN Lots l ON l.Id=m.LotId
                                 WHERE {where} ORDER BY m.MovementDate,m.Id")
            .P("$p", productId);
        if (warehouseId.HasValue && warehouseId > 0) cmd.P("$w", warehouseId.Value);
        if (!string.IsNullOrWhiteSpace(from)) cmd.P("$from", from);
        if (!string.IsNullOrWhiteSpace(to)) cmd.P("$to", to + " 23:59:59");
        using var r = cmd.ExecuteReader();
        var list = new List<StockMovement>();
        var running = opening;
        while (r.Read())
        {
            var mv = new StockMovement
            {
                Id = r.L(0), MovementDate = r.S(1), MovementType = r.S(2), DocumentId = r.NL(3), DocumentNo = r.S(4),
                ProductId = r.L(5), ProductName = r.S(6), WarehouseId = r.L(7), WarehouseName = r.S(8),
                LotId = r.L(9), LotNumber = r.S(10), QtyIn = r.D(11), QtyOut = r.D(12), UnitCost = r.D(13), Notes = r.S(14)
            };
            running += mv.QtyIn - mv.QtyOut;
            mv.BalanceAfter = running;
            list.Add(mv);
        }
        return list;
    }

    public List<LowStockRow> LowStock()
    {
        using var c = db.Open();
        using var cmd = c.Cmd(@"SELECT p.Id,p.Code,p.Name,COALESCE((SELECT SUM(s.QtyBase) FROM StockBalances s WHERE s.ProductId=p.Id),0) AS Qty,p.MinQty,p.ReorderQty
                                FROM Products p WHERE p.IsActive=1
                                AND COALESCE((SELECT SUM(s.QtyBase) FROM StockBalances s WHERE s.ProductId=p.Id),0) <= p.MinQty
                                ORDER BY Qty, p.Name");
        using var r = cmd.ExecuteReader();
        var list = new List<LowStockRow>();
        while (r.Read()) list.Add(new LowStockRow { ProductId = r.L(0), Code = r.S(1), Name = r.S(2), StockQty = r.D(3), MinQty = r.D(4), ReorderQty = r.D(5) });
        return list;
    }

    public List<ExpiryRow> Expiring(int days, bool includeExpired = true)
    {
        using var c = db.Open();
        using var cmd = c.Cmd(@"SELECT s.LotId,p.Code,p.Name,COALESCE(l.LotNumber,''),COALESCE(l.ExpiryDate,''),SUM(s.QtyBase)
                                FROM StockBalances s JOIN Products p ON p.Id=s.ProductId JOIN Lots l ON l.Id=s.LotId
                                WHERE s.QtyBase>0 AND l.ExpiryDate IS NOT NULL AND l.ExpiryDate<>''
                                GROUP BY s.LotId ORDER BY l.ExpiryDate");
        using var r = cmd.ExecuteReader();
        var list = new List<ExpiryRow>();
        var today = DateTime.Today;
        while (r.Read())
        {
            var expText = r.S(4);
            if (!DateTime.TryParse(expText, out var exp)) continue;
            var left = (int)(exp.Date - today).TotalDays;
            if (left > days) continue;
            if (left < 0 && !includeExpired) continue;
            list.Add(new ExpiryRow { LotId = r.L(0), ProductCode = r.S(1), ProductName = r.S(2), LotNumber = r.S(3), ExpiryDate = expText, QtyBase = r.D(5), DaysLeft = left });
        }
        return list;
    }

    public List<Lot> Lots(long? productId = null)
    {
        using var c = db.Open();
        var sql = "SELECT Id,ProductId,LotNumber,COALESCE(ProductionDate,''),COALESCE(ExpiryDate,''),SupplierId FROM Lots";
        if (productId.HasValue && productId > 0) sql += " WHERE ProductId=$p";
        sql += " ORDER BY COALESCE(ExpiryDate,'9999-12-31')";
        using var cmd = c.Cmd(sql);
        if (productId.HasValue && productId > 0) cmd.P("$p", productId.Value);
        using var r = cmd.ExecuteReader();
        var list = new List<Lot>();
        while (r.Read()) list.Add(new Lot { Id = r.L(0), ProductId = r.L(1), LotNumber = r.S(2), ProductionDate = r.S(3), ExpiryDate = r.S(4), SupplierId = r.NL(5) });
        return list;
    }

    public (long Cost, long Retail) StockValue()
    {
        using var c = db.Open();
        using var cmd = c.Cmd(@"SELECT COALESCE(SUM(s.QtyBase*s.UnitCost),0), COALESCE(SUM(s.QtyBase*p.RetailPrice),0)
                                FROM StockBalances s JOIN Products p ON p.Id=s.ProductId");
        using var r = cmd.ExecuteReader();
        r.Read();
        return (Money.ToMinor(r.D(0)), (long)Math.Round(r.D(1)));
    }

    /// <summary>يعيد بناء أرصدة التخزين من سجل الحركات (أداة صيانة).</summary>
    public void RebuildBalancesFromMovements()
    {
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        c.Cmd("DELETE FROM StockBalances", tx).X();
        using (var cmd = c.Cmd(@"SELECT ProductId,WarehouseId,LotId,SUM(QtyIn),SUM(QtyIn*UnitCost) FROM StockMovements GROUP BY ProductId,WarehouseId,LotId", tx))
        using (var r = cmd.ExecuteReader())
        {
            var rows = new List<(long P, long W, long L, decimal Q, decimal C)>();
            while (r.Read()) rows.Add((r.L(0), r.L(1), r.L(2), r.D(3), r.D(4)));
            foreach (var row in rows)
            {
                var cost = row.Q != 0 ? row.C / row.Q : 0m;
                c.Cmd("INSERT INTO StockBalances(WarehouseId,ProductId,LotId,QtyBase,UnitCost) VALUES($w,$p,$l,$q,$c)", tx)
                    .P("$w", row.W).P("$p", row.P).P("$l", row.L).P("$q", row.Q).P("$c", cost).X();
            }
        }
        tx.Commit();
    }
}
