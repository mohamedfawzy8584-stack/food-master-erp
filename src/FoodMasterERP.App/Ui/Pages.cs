using FoodMasterERP.App.Ui.Pages;

namespace FoodMasterERP.App.Ui;

public static class PageMap
{
    public static PageBase? Create(string key, AppServices s, ShellView shell) => key switch
    {
        "dashboard" => new DashboardPage(s, shell),
        "sales-new" => new SalePage(s, shell),
        "purchase-new" => new PurchasePage(s, shell),
        "sales-returns" => new InvoicePage(s, shell, "SalesReturn"),
        "purchase-returns" => new InvoicePage(s, shell, "PurchaseReturn"),
        "quotes" => new InvoicePage(s, shell, "Quotation"),
        "purchase-orders" => new InvoicePage(s, shell, "PurchaseOrder"),
        "transfer" => new InvoicePage(s, shell, "Transfer"),
        "adjust" => new InvoicePage(s, shell, "Adjustment"),
        "sales-list" => new DocumentsPage(s, shell, "SalesInvoice"),
        "purchase-list" => new DocumentsPage(s, shell, "PurchaseInvoice"),
        "stock" => new StockPage(s, shell),
        "itemcard" => new ItemCardPage(s, shell),
        "products" => new ProductsPage(s, shell),
        "lookups" => new LookupsPage(s, shell),
        "customers" => new CustomerPage(s, shell),
        "suppliers" => new PartiesPage(s, shell, "Supplier"),
        "treasury" => new TreasuryPage(s, shell),
        "cash" => new CashPage(s, shell),
        "statements" => new StatementsPage(s, shell),
        "accounts" => new AccountsPage(s, shell),
        "receipt" => new ReceiptPage(s, shell, "Receipt"),
        "payment" => new ReceiptPage(s, shell, "Payment"),
        "reports" => new ReportsPage(s, shell),
        "settings" => new SettingsPage(s, shell),
        "users" => new UsersPage(s, shell),
        "audit" => new AuditPage(s, shell),
        _ => null
    };
}
