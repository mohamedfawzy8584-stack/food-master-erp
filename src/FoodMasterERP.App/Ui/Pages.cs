using FoodMasterERP.App.Ui.Pages;

namespace FoodMasterERP.App.Ui;

public static class PageMap
{
    public static PageBase? Create(string key, AppServices s, ShellView shell) => key switch
    {
        "dashboard" => new DashboardPage(s, shell),
        "sales-new" => new InvoicePage(s, shell, "SalesInvoice"),
        "purchase-new" => new InvoicePage(s, shell, "PurchaseInvoice"),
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
        "customers" => new PartiesPage(s, shell, "Customer"),
        "suppliers" => new PartiesPage(s, shell, "Supplier"),
        "treasury" => new TreasuryPage(s, shell),
        "cash" => new CashPage(s, shell),
        "statements" => new StatementsPage(s, shell),
        "reports" => new ReportsPage(s, shell),
        "settings" => new SettingsPage(s, shell),
        "users" => new UsersPage(s, shell),
        "audit" => new AuditPage(s, shell),
        _ => null
    };
}
