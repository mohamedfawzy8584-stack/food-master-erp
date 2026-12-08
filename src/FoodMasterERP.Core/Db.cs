using Microsoft.Data.Sqlite;

namespace FoodMasterERP.Core;

public class AppException : Exception
{
    public AppException(string message) : base(message) { }
}

public sealed class Db
{
    public string DbPath { get; }
    public string RootDir { get; }

    public Db(string? dbPath = null)
    {
        RootDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FoodMasterERP");
        DbPath = dbPath ?? Path.Combine(RootDir, "foodmaster.db");
        var dir = Path.GetDirectoryName(DbPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
    }

    /// <summary>يقفل كل الاتصالات المخزّنة في الـ pool، عشان ملف قاعدة البيانات يتحرر على ويندوز.</summary>
    public static void ReleasePools()
    {
        try { SqliteConnection.ClearAllPools(); } catch { }
    }

    public SqliteConnection Open()
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = DbPath, ForeignKeys = true, Pooling = true }.ToString();
        var c = new SqliteConnection(cs);
        c.Open();
        using var p = c.CreateCommand();
        p.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=8000; PRAGMA journal_mode=WAL;";
        p.ExecuteNonQuery();
        return c;
    }

    public static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

    public void Initialize()
    {
        using var c = Open();
        // ترقية الجداول القديمة أولاً حتى لا يفشل إنشاء البيانات الافتراضية بسبب أعمدة ناقصة.
        EnsureColumns(c);
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = Schema;
            cmd.ExecuteNonQuery();
        }
        EnsureColumns(c);
    }

    /// <summary>
    /// ترحيل تلقائي: أي عمود موجود في المخطط الحالي وناقص في قاعدة بيانات قديمة يُضاف تلقائياً
    /// (ALTER TABLE ADD COLUMN) مع قيمته الافتراضية، حتى لا يفشل التحديث على أجهزة فيها قاعدة قديمة.
    /// </summary>
    private static void EnsureColumns(SqliteConnection c)
    {
        foreach (var table in SchemaTables())
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var info = c.CreateCommand())
            {
                info.CommandText = "PRAGMA table_info(\"" + table.Name + "\")";
                using var r = info.ExecuteReader();
                while (r.Read()) existing.Add(r.GetString(1));
            }
            if (existing.Count == 0) continue; // الجدول لم يُنشأ بعد - المخطط نفسه ينشئه كاملاً

            foreach (var (column, definition) in table.Columns)
            {
                if (existing.Contains(column)) continue;
                var def = definition;
                if (def.Contains("PRIMARY KEY", StringComparison.OrdinalIgnoreCase)) continue;
                if (def.Contains("NOT NULL", StringComparison.OrdinalIgnoreCase) &&
                    !def.Contains("DEFAULT", StringComparison.OrdinalIgnoreCase))
                    def = def.Replace("NOT NULL", "").Replace("not null", "");
                using var alter = c.CreateCommand();
                alter.CommandText = "ALTER TABLE \"" + table.Name + "\" ADD COLUMN \"" + column + "\" " + def;
                alter.ExecuteNonQuery();
            }
        }
    }

    /// <summary>يستخرج أسماء الجداول وأعمدتها من نص المخطط (لأغراض الترقية).</summary>
    public static List<(string Name, List<(string Column, string Definition)> Columns)> SchemaTables()
    {
        var result = new List<(string, List<(string, string)>)>();
        string? current = null;
        List<(string, string)>? cols = null;
        foreach (var raw in Schema.Split('\n'))
        {
            var line = raw.Trim();
            if (current == null)
            {
                var marker = "CREATE TABLE IF NOT EXISTS ";
                if (line.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
                {
                    var rest = line.Substring(marker.Length);
                    var open = rest.IndexOf('(');
                    current = (open > 0 ? rest.Substring(0, open) : rest).Trim().Trim('"');
                    cols = new List<(string, string)>();
                }
                continue;
            }
            if (line.StartsWith(");"))
            {
                result.Add((current, cols!));
                current = null;
                cols = null;
                continue;
            }
            var text = line.TrimEnd(',');
            if (text.Length == 0) continue;
            if (text.StartsWith("PRIMARY KEY", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("FOREIGN KEY", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("UNIQUE", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("CHECK", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("CONSTRAINT", StringComparison.OrdinalIgnoreCase)) continue;
            var space = text.IndexOf(' ');
            if (space <= 0) continue;
            var name = text.Substring(0, space).Trim('"');
            var def = text.Substring(space + 1).Trim();
            cols!.Add((name, def));
        }
        return result;
    }

    /// <summary>ينشئ نسخة احتياطية من قاعدة البيانات إلى مسار محدد ويعيد حجم الملف.</summary>
    public long BackupTo(string targetPath)
    {
        using (var c = Open())
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            cmd.ExecuteNonQuery();
        }
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.Copy(DbPath, targetPath, true);
        return new FileInfo(targetPath).Length;
    }

    public const string Schema = @"
CREATE TABLE IF NOT EXISTS CompanySettings(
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
  SellLooseAllowed INTEGER NOT NULL DEFAULT 0,
  ExpiryAlertDays INTEGER NOT NULL DEFAULT 30,
  CostingMethod TEXT NOT NULL DEFAULT 'WeightedAverage',
  BackupPath TEXT NOT NULL DEFAULT '',
  DateFormat TEXT NOT NULL DEFAULT 'yyyy-MM-dd',
  InvoiceFooterNote TEXT NOT NULL DEFAULT ''
);
INSERT OR IGNORE INTO CompanySettings(Id) VALUES(1);

CREATE TABLE IF NOT EXISTS Users(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Username TEXT NOT NULL UNIQUE,
  PasswordHash TEXT NOT NULL DEFAULT '',
  DisplayName TEXT NOT NULL DEFAULT '',
  IsActive INTEGER NOT NULL DEFAULT 1,
  CreatedAt TEXT NOT NULL DEFAULT '',
  Role TEXT NOT NULL DEFAULT 'admin',
  LastLoginAt TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS Warehouses(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Code TEXT NOT NULL UNIQUE,
  Name TEXT NOT NULL,
  Address TEXT NOT NULL DEFAULT '',
  ManagerName TEXT NOT NULL DEFAULT '',
  IsActive INTEGER NOT NULL DEFAULT 1,
  CreatedAt TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS Categories(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Name TEXT NOT NULL UNIQUE,
  ParentId INTEGER NULL REFERENCES Categories(Id)
);

CREATE TABLE IF NOT EXISTS Units(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Name TEXT NOT NULL UNIQUE,
  Symbol TEXT NOT NULL DEFAULT '',
  IsBaseUnit INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS Products(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Code TEXT NOT NULL UNIQUE,
  Barcode TEXT NULL,
  Name TEXT NOT NULL,
  AlternateName TEXT NOT NULL DEFAULT '',
  CategoryId INTEGER NULL REFERENCES Categories(Id),
  Brand TEXT NOT NULL DEFAULT '',
  BaseUnitId INTEGER NOT NULL REFERENCES Units(Id),
  PurchasePrice INTEGER NOT NULL DEFAULT 0,
  RetailPrice INTEGER NOT NULL DEFAULT 0,
  WholesalePrice INTEGER NOT NULL DEFAULT 0,
  MinQty REAL NOT NULL DEFAULT 0,
  ReorderQty REAL NOT NULL DEFAULT 0,
  LoadCartons INTEGER NOT NULL DEFAULT 0,
  DefaultTaxRate REAL NOT NULL DEFAULT 0,
  TrackExpiry INTEGER NOT NULL DEFAULT 0,
  IsActive INTEGER NOT NULL DEFAULT 1,
  CreatedAt TEXT NOT NULL DEFAULT '',
  UpdatedAt TEXT NOT NULL DEFAULT ''
);
CREATE UNIQUE INDEX IF NOT EXISTS UX_Products_Barcode ON Products(Barcode) WHERE Barcode IS NOT NULL AND Barcode <> '';
CREATE INDEX IF NOT EXISTS IX_Products_Name ON Products(Name);
CREATE INDEX IF NOT EXISTS IX_Products_Category ON Products(CategoryId);

CREATE TABLE IF NOT EXISTS ProductUnits(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  ProductId INTEGER NOT NULL REFERENCES Products(Id) ON DELETE CASCADE,
  UnitId INTEGER NOT NULL REFERENCES Units(Id),
  FactorToBase REAL NOT NULL CHECK(FactorToBase > 0),
  Barcode TEXT NULL,
  SalePrice INTEGER NOT NULL DEFAULT 0,
  PurchasePrice INTEGER NOT NULL DEFAULT 0,
  UNIQUE(ProductId, UnitId)
);

CREATE TABLE IF NOT EXISTS Customers(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Code TEXT NOT NULL UNIQUE,
  Name TEXT NOT NULL,
  Phone TEXT NOT NULL DEFAULT '',
  Email TEXT NOT NULL DEFAULT '',
  Address TEXT NOT NULL DEFAULT '',
  Area TEXT NOT NULL DEFAULT '',
  TaxNumber TEXT NOT NULL DEFAULT '',
  CreditLimit REAL NOT NULL DEFAULT 0,
  PaymentTermsDays INTEGER NOT NULL DEFAULT 0,
  OpeningBalance INTEGER NOT NULL DEFAULT 0,
  Notes TEXT NOT NULL DEFAULT '',
  IsActive INTEGER NOT NULL DEFAULT 1,
  CreatedAt TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS Suppliers(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Code TEXT NOT NULL UNIQUE,
  Name TEXT NOT NULL,
  Phone TEXT NOT NULL DEFAULT '',
  Email TEXT NOT NULL DEFAULT '',
  Address TEXT NOT NULL DEFAULT '',
  Area TEXT NOT NULL DEFAULT '',
  TaxNumber TEXT NOT NULL DEFAULT '',
  CreditLimit REAL NOT NULL DEFAULT 0,
  PaymentTermsDays INTEGER NOT NULL DEFAULT 0,
  OpeningBalance INTEGER NOT NULL DEFAULT 0,
  Notes TEXT NOT NULL DEFAULT '',
  IsActive INTEGER NOT NULL DEFAULT 1,
  CreatedAt TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS Lots(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  ProductId INTEGER NOT NULL REFERENCES Products(Id),
  LotNumber TEXT NOT NULL,
  ProductionDate TEXT NULL,
  ExpiryDate TEXT NULL,
  SupplierId INTEGER NULL,
  CreatedAt TEXT NOT NULL DEFAULT '',
  UNIQUE(ProductId, LotNumber)
);
CREATE INDEX IF NOT EXISTS IX_Lots_Expiry ON Lots(ExpiryDate);

CREATE TABLE IF NOT EXISTS StockBalances(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id),
  ProductId INTEGER NOT NULL REFERENCES Products(Id),
  LotId INTEGER NOT NULL DEFAULT 0,
  QtyBase REAL NOT NULL DEFAULT 0,
  UnitCost REAL NOT NULL DEFAULT 0,
  UNIQUE(WarehouseId, ProductId, LotId)
);
CREATE INDEX IF NOT EXISTS IX_StockBalances_Product ON StockBalances(ProductId);

CREATE TABLE IF NOT EXISTS Documents(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  DocumentType TEXT NOT NULL,
  DocumentNo TEXT NOT NULL UNIQUE,
  DocumentDate TEXT NOT NULL,
  PartyType TEXT NOT NULL DEFAULT '',
  PartyId INTEGER NULL,
  WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id),
  ToWarehouseId INTEGER NULL REFERENCES Warehouses(Id),
  Status TEXT NOT NULL DEFAULT 'Draft',
  Subtotal INTEGER NOT NULL DEFAULT 0,
  DiscountTotal INTEGER NOT NULL DEFAULT 0,
  TaxTotal INTEGER NOT NULL DEFAULT 0,
  AdditionalCosts INTEGER NOT NULL DEFAULT 0,
  InvoiceDiscount INTEGER NOT NULL DEFAULT 0,
  GrandTotal INTEGER NOT NULL DEFAULT 0,
  PaidTotal INTEGER NOT NULL DEFAULT 0,
  Notes TEXT NOT NULL DEFAULT '',
  SupplierInvoiceNo TEXT NOT NULL DEFAULT '',
  DueDate TEXT NULL,
  CreatedAt TEXT NOT NULL DEFAULT '',
  PostedAt TEXT NULL,
  CancelledAt TEXT NULL,
  CancelReason TEXT NOT NULL DEFAULT '',
  OriginalDocumentId INTEGER NULL REFERENCES Documents(Id)
);
CREATE INDEX IF NOT EXISTS IX_Documents_Type_Date ON Documents(DocumentType, DocumentDate);
CREATE INDEX IF NOT EXISTS IX_Documents_Party ON Documents(PartyType, PartyId);
CREATE INDEX IF NOT EXISTS IX_Documents_Status ON Documents(Status);

CREATE TABLE IF NOT EXISTS DocumentItems(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  DocumentId INTEGER NOT NULL REFERENCES Documents(Id) ON DELETE CASCADE,
  ProductId INTEGER NOT NULL REFERENCES Products(Id),
  UnitId INTEGER NOT NULL REFERENCES Units(Id),
  LotId INTEGER NOT NULL DEFAULT 0,
  Qty REAL NOT NULL CHECK(Qty > 0),
  FactorToBase REAL NOT NULL CHECK(FactorToBase > 0),
  QtyBase REAL NOT NULL,
  UnitPrice INTEGER NOT NULL DEFAULT 0,
  DiscountAmount INTEGER NOT NULL DEFAULT 0,
  TaxRate REAL NOT NULL DEFAULT 0,
  TaxAmount INTEGER NOT NULL DEFAULT 0,
  LineTotal INTEGER NOT NULL DEFAULT 0,
  UnitCostAtPosting REAL NOT NULL DEFAULT 0,
  LotNumber TEXT NOT NULL DEFAULT '',
  ExpiryDate TEXT NULL,
  Sign INTEGER NOT NULL DEFAULT 1
);
CREATE INDEX IF NOT EXISTS IX_DocumentItems_Doc ON DocumentItems(DocumentId);
CREATE INDEX IF NOT EXISTS IX_DocumentItems_Product ON DocumentItems(ProductId);

CREATE TABLE IF NOT EXISTS CashAccounts(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Name TEXT NOT NULL UNIQUE,
  AccountType TEXT NOT NULL DEFAULT 'Cash',
  OpeningBalance INTEGER NOT NULL DEFAULT 0,
  IsActive INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS Payments(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  PaymentNo TEXT NOT NULL UNIQUE,
  PaymentDate TEXT NOT NULL,
  Direction TEXT NOT NULL,
  PartyType TEXT NOT NULL DEFAULT '',
  PartyId INTEGER NULL,
  CashAccountId INTEGER NOT NULL REFERENCES CashAccounts(Id),
  Method TEXT NOT NULL DEFAULT 'نقدي',
  Amount INTEGER NOT NULL DEFAULT 0,
  ReferenceNo TEXT NOT NULL DEFAULT '',
  Notes TEXT NOT NULL DEFAULT '',
  Status TEXT NOT NULL DEFAULT 'Posted',
  CreatedAt TEXT NOT NULL DEFAULT ''
);
CREATE INDEX IF NOT EXISTS IX_Payments_Party ON Payments(PartyType, PartyId, PaymentDate);

CREATE TABLE IF NOT EXISTS PaymentAllocations(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  PaymentId INTEGER NOT NULL REFERENCES Payments(Id) ON DELETE CASCADE,
  DocumentId INTEGER NOT NULL REFERENCES Documents(Id),
  AllocatedAmount INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS IX_Alloc_Doc ON PaymentAllocations(DocumentId);

CREATE TABLE IF NOT EXISTS ExpenseCategories(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Name TEXT NOT NULL UNIQUE
);

CREATE TABLE IF NOT EXISTS Expenses(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  ExpenseNo TEXT NOT NULL UNIQUE,
  ExpenseDate TEXT NOT NULL,
  CategoryId INTEGER NULL REFERENCES ExpenseCategories(Id),
  CashAccountId INTEGER NOT NULL REFERENCES CashAccounts(Id),
  Direction TEXT NOT NULL DEFAULT 'Expense',
  Description TEXT NOT NULL DEFAULT '',
  Amount INTEGER NOT NULL DEFAULT 0,
  Notes TEXT NOT NULL DEFAULT '',
  Status TEXT NOT NULL DEFAULT 'Posted',
  CreatedAt TEXT NOT NULL DEFAULT ''
);
CREATE INDEX IF NOT EXISTS IX_Expenses_Date ON Expenses(ExpenseDate);

CREATE TABLE IF NOT EXISTS StockMovements(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  MovementDate TEXT NOT NULL,
  MovementType TEXT NOT NULL,
  DocumentId INTEGER NULL REFERENCES Documents(Id),
  ProductId INTEGER NOT NULL REFERENCES Products(Id),
  WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id),
  LotId INTEGER NOT NULL DEFAULT 0,
  QtyIn REAL NOT NULL DEFAULT 0,
  QtyOut REAL NOT NULL DEFAULT 0,
  BalanceAfter REAL NOT NULL DEFAULT 0,
  UnitCost REAL NOT NULL DEFAULT 0,
  Notes TEXT NOT NULL DEFAULT ''
);
CREATE INDEX IF NOT EXISTS IX_Moves_Product_Warehouse ON StockMovements(ProductId, WarehouseId, MovementDate);
CREATE INDEX IF NOT EXISTS IX_Moves_Document ON StockMovements(DocumentId);

CREATE TABLE IF NOT EXISTS AuditLog(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  ActionDate TEXT NOT NULL,
  EntityType TEXT NOT NULL,
  EntityId INTEGER NOT NULL DEFAULT 0,
  Action TEXT NOT NULL,
  OldValuesJson TEXT NOT NULL DEFAULT '',
  NewValuesJson TEXT NOT NULL DEFAULT '',
  Reason TEXT NOT NULL DEFAULT ''
);
CREATE INDEX IF NOT EXISTS IX_Audit_Date ON AuditLog(ActionDate);

CREATE TABLE IF NOT EXISTS NumberSequences(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  DocumentType TEXT NOT NULL UNIQUE,
  Prefix TEXT NOT NULL DEFAULT '',
  NextNumber INTEGER NOT NULL DEFAULT 1,
  PaddingLength INTEGER NOT NULL DEFAULT 5
);

CREATE TABLE IF NOT EXISTS AppBackups(
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  BackupDate TEXT NOT NULL,
  FilePath TEXT NOT NULL,
  FileSize INTEGER NOT NULL DEFAULT 0,
  Status TEXT NOT NULL DEFAULT '',
  Notes TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS AppSettings(
  Key TEXT PRIMARY KEY,
  Value TEXT NOT NULL DEFAULT ''
);

INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('SalesInvoice','INV-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('PurchaseInvoice','PUR-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('SalesReturn','SRT-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('PurchaseReturn','PRT-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('Quotation','QTN-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('PurchaseOrder','PO-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('Transfer','TRN-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('Adjustment','ADJ-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('Receipt','RCV-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('Payment','PAY-',1,5);
INSERT OR IGNORE INTO NumberSequences(DocumentType,Prefix,NextNumber,PaddingLength) VALUES('Expense','EXP-',1,5);
PRAGMA user_version=1;
";
}

public static class SqlExt
{
    public static SqliteCommand Cmd(this SqliteConnection c, string sql, SqliteTransaction? tx = null)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        if (tx != null) cmd.Transaction = tx;
        return cmd;
    }

    public static SqliteCommand P(this SqliteCommand cmd, string name, object? value)
    {
        cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    public static long ScalarLong(this SqliteCommand cmd)
    {
        var v = cmd.ExecuteScalar();
        return v == null || v == DBNull.Value ? 0L : Convert.ToInt64(v);
    }

    public static decimal ScalarDecimal(this SqliteCommand cmd)
    {
        var v = cmd.ExecuteScalar();
        return v == null || v == DBNull.Value ? 0m : Convert.ToDecimal(v);
    }

    public static int X(this SqliteCommand cmd) => cmd.ExecuteNonQuery();

    public static string S(this SqliteDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i);
    public static long L(this SqliteDataReader r, int i) => r.IsDBNull(i) ? 0L : Convert.ToInt64(r.GetValue(i));
    public static decimal D(this SqliteDataReader r, int i) => r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i));
    public static bool B(this SqliteDataReader r, int i) => !r.IsDBNull(i) && Convert.ToInt64(r.GetValue(i)) != 0;
    public static long? NL(this SqliteDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt64(r.GetValue(i));
}
