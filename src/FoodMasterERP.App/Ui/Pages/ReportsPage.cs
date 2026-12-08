using System.Windows;
using System.Windows.Controls;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class ReportsPage : PageBase
{
    public override string PageTitle => "التقارير";
    private readonly DatePicker _from = Ui.Dp(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("yyyy-MM-dd"));
    private readonly DatePicker _to = Ui.Dp(Ui.Today);
    private readonly ComboBox _wh = Ui.CbRaw(Array.Empty<object>(), null, 160, "Name");
    private readonly ComboBox _party = Ui.CbRaw(Array.Empty<object>(), null, 220, "Name");
    private readonly ComboBox _kind = Ui.CbRaw(new object[] { "عملاء", "موردون" }, "عملاء", 110);

    public ReportsPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var whItems = new List<object> { new Warehouse { Id = 0, Name = "كل المخازن" } };
        whItems.AddRange(S.Md.Warehouses(true));
        foreach (var w in whItems) _wh.Items.Add(w);
        _wh.SelectedIndex = 0;
        _kind.SelectionChanged += (_, _) => LoadParties();
        LoadParties();

        var filters = Ui.Card(Ui.Col(
            Ui.Strip(
                Ui.Group(Ui.T("من", 12, false, Theme.Muted), _from, Ui.T("إلى", 12, false, Theme.Muted), _to),
                Ui.Group(Ui.T("المخزن", 12, false, Theme.Muted), _wh),
                Ui.Group(Ui.T("نوع الطرف", 12, false, Theme.Muted), _kind),
                Ui.Group(Ui.T("الطرف", 12, false, Theme.Muted), _party)),
            Ui.Muted("كل تقرير يُفتح في نافذة معاينة مع أزرار PDF وExcel والطباعة.")), "معايير التقرير");

        var sales = new WrapPanel();
        sales.Children.Add(RepBtn("ملخص المبيعات اليومي", () => S.Reports.SalesSummary(From, To)));
        sales.Children.Add(RepBtn("تفاصيل فواتير البيع", () => S.Reports.SalesDetails(From, To, WhId, PartyId)));
        sales.Children.Add(RepBtn("المبيعات حسب الصنف", () => S.Reports.SalesByProduct(From, To)));
        sales.Children.Add(RepBtn("المبيعات حسب العميل", () => S.Reports.SalesByCustomer(From, To)));
        var purch = new WrapPanel();
        purch.Children.Add(RepBtn("تفاصيل فواتير الشراء", () => S.Reports.PurchasesDetails(From, To, PartyId)));
        purch.Children.Add(RepBtn("المشتريات حسب المورد", () => S.Reports.PurchasesBySupplier(From, To)));
        var stock = new WrapPanel();
        stock.Children.Add(RepBtn("قيمة المخزون بالتكلفة", () => S.Reports.StockValue(WhId, true)));
        stock.Children.Add(RepBtn("حركة المخزون", () => S.Reports.StockMovements(From, To, WhId)));
        stock.Children.Add(RepBtn("أصناف تحت حد الطلب", () => S.Reports.LowStockReport()));
        stock.Children.Add(RepBtn("الصلاحية والتشغيلات", () => S.Reports.ExpiryReport(S.Settings.ExpiryAlertDays)));
        var acc = new WrapPanel();
        acc.Children.Add(RepBtn("كشف حساب طرف", () => S.Reports.PartyStatement(Kind, PartyId ?? 0, From, To)));
        acc.Children.Add(RepBtn("أعمار الديون", () => S.Reports.Aging(Kind)));
        acc.Children.Add(RepBtn("فواتير غير مسددة", () => S.Reports.UnpaidInvoices(Kind)));
        acc.Children.Add(RepBtn("المقبوضات والمدفوعات", () => S.Reports.PaymentsReport(null, From, To)));
        acc.Children.Add(RepBtn("المصروفات والإيرادات", () => S.Reports.ExpensesReport(From, To)));
        acc.Children.Add(RepBtn("ملخص الأرباح التقديري", () => S.Reports.ProfitEstimate(From, To)));
        acc.Children.Add(RepBtn("سجل التدقيق", () => S.Reports.AuditReport(300)));

        Children.Add(Ui.Scroll(Ui.Col(
            Ui.PageHeader("التقارير", "كل تقرير قابل للتصدير إلى Excel وPDF وطباعته، ويحمل بيانات الشركة والفلاتر"),
            filters,
            Ui.Card(sales, "تقارير المبيعات", 10),
            Ui.Card(purch, "تقارير المشتريات", 10),
            Ui.Card(stock, "تقارير المخزون", 10),
            Ui.Card(acc, "تقارير الحسابات والإدارة", 10))));
    }

    private string From => _from.SelectedDate?.ToString("yyyy-MM-dd") ?? Ui.Today;
    private string To => _to.SelectedDate?.ToString("yyyy-MM-dd") ?? Ui.Today;
    private long? WhId => (_wh.SelectedItem as Warehouse) is { Id: > 0 } w ? w.Id : null;
    private long? PartyId => (_party.SelectedItem as Party)?.Id;
    private string Kind => _kind.SelectedIndex == 1 ? "Supplier" : "Customer";

    private void LoadParties()
    {
        _party.Items.Clear();
        foreach (var p in S.Md.Parties(Kind, null, false)) _party.Items.Add(p);
        if (_party.Items.Count > 0) _party.SelectedIndex = 0;
    }

    private Button RepBtn(string label, Func<ReportTable> build)
        => Ui.Btn(label, () =>
        {
            var table = build();
            new ReportWindow(table, S.Settings).ShowDialog();
        }, false, false, 200);
}
