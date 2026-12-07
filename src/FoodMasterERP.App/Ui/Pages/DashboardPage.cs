using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class DashboardPage : PageBase
{
    public override string PageTitle => "لوحة التحكم";
    private readonly DatePicker _from;
    private readonly DatePicker _to;
    private readonly ComboBox _wh;
    private readonly StackPanel _root = new();

    public DashboardPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _from = Ui.Dp(monthStart.ToString("yyyy-MM-dd"));
        _to = Ui.Dp(Ui.Today);
        var whItems = new List<object> { new Warehouse { Id = 0, Name = "كل المخازن" } };
        whItems.AddRange(S.Md.Warehouses(true));
        _wh = Ui.CbRaw(whItems, whItems[0], 150, "Name");

        var filters = Ui.Row(
            Ui.T("من", 12, false, Theme.Muted), _from,
            Ui.T("إلى", 12, false, Theme.Muted), _to,
            Ui.T("المخزن", 12, false, Theme.Muted), _wh,
            Ui.Btn("عرض", Build, true, false, 90));

        Children.Add(Ui.Scroll(Ui.Col(
            Ui.PageHeader("لوحة التحكم", "نظرة سريعة على حركة الشركة — الأرقام من قاعدة البيانات مباشرة", filters),
            _root)));
        Build();
    }

    private long? SelectedWarehouse => (_wh.SelectedItem as Warehouse) is { Id: > 0 } w ? w.Id : null;

    private void Build()
    {
        _root.Children.Clear();
        var from = _from.SelectedDate?.ToString("yyyy-MM-dd") ?? Ui.Today;
        var to = _to.SelectedDate?.ToString("yyyy-MM-dd") ?? Ui.Today;
        DashboardStats st;
        try { st = S.Dashboard.Stats(from, to, SelectedWarehouse); }
        catch (Exception ex) { _root.Children.Add(Ui.T("تعذر تحميل البيانات: " + ex.Message, 12, false, Theme.Red)); return; }

        var kpis = new WrapPanel();
        kpis.Children.Add(Ui.Kpi("مبيعات اليوم", Money.Text(st.SalesToday), Theme.Green));
        kpis.Children.Add(Ui.Kpi("مشتريات اليوم", Money.Text(st.PurchasesToday), Theme.Orange));
        kpis.Children.Add(Ui.Kpi("مبيعات الفترة", Money.Text(st.SalesMonth), Theme.Navy));
        kpis.Children.Add(Ui.Kpi("مشتريات الفترة", Money.Text(st.PurchasesMonth), Theme.Navy));
        kpis.Children.Add(Ui.Kpi("قيمة المخزون بالتكلفة", Money.Text(st.StockValueCost), Theme.Green, "بسعر البيع: " + Money.Text(st.StockValueRetail)));
        kpis.Children.Add(Ui.Kpi("مستحقات العملاء", Money.Text(st.Receivables), Theme.Red));
        kpis.Children.Add(Ui.Kpi("مستحقات الموردين", Money.Text(st.Payables), Theme.Orange));
        kpis.Children.Add(Ui.Kpi("الربح التقديري للفترة", Money.Text(st.EstimatedProfitMonth), Theme.Gold, "تقديري وليس محاسبياً معتمداً"));
        _root.Children.Add(kpis);

        var middle = new Grid();
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var chart = BuildChart(st);
        Grid.SetColumn(chart, 0);
        middle.Children.Add(chart);

        var alerts = BuildAlerts(st);
        Grid.SetColumn(alerts, 1);
        middle.Children.Add(alerts);

        var tops = Ui.Card(Ui.Grid(st.TopProducts.Select(p => new
        {
            Name = p.Name, Qty = p.Qty.ToString("N2"), Amount = Money.Text(p.Amount)
        }), ("الصنف", "Name", 0), ("الكمية", "Qty", 70), ("القيمة", "Amount", 90)), "أفضل 10 أصناف مبيعاً");
        Grid.SetColumn(tops, 2);
        middle.Children.Add(tops);
        _root.Children.Add(middle);

        var lastDocs = S.Docs.List(null, null, null, null, null, null, null, null, 10);
        _root.Children.Add(Ui.Card(Ui.Grid(lastDocs, ("المستند", "DocumentNo", 110), ("النوع", "TypeText", 90),
            ("التاريخ", "DocumentDate", 95), ("الطرف", "PartyName", 0), ("الصافي", "GrandTotalText", 100), ("الحالة", "StatusText", 70)), "آخر 10 مستندات"));
    }

    private UIElement BuildChart(DashboardStats st)
    {
        var max = st.SalesTrend.Count == 0 ? 1 : Math.Max(1, st.SalesTrend.Max(x => x.Amount));
        var bars = new StackPanel { Orientation = Orientation.Horizontal, Height = 150, VerticalAlignment = VerticalAlignment.Bottom };
        foreach (var (day, amount) in st.SalesTrend)
        {
            var h = Math.Max(2, 130.0 * amount / max);
            var bar = new Border
            {
                Width = 12, Height = h, Background = amount > 0 ? Theme.Gold : Theme.Line,
                Margin = new Thickness(1.5, 0, 1.5, 0), VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = day + " : " + Money.Text(amount)
            };
            bars.Children.Add(bar);
        }
        var caption = Ui.Row(
            Ui.Muted("آخر 30 يوم — أعلى قيمة: " + Money.Text(max)),
            Ui.Muted("   |   إجمالي الفترة: " + Money.Text(st.SalesMonth)));
        return Ui.Card(Ui.Col(bars, caption), "اتجاه المبيعات");
    }

    private UIElement BuildAlerts(DashboardStats st)
    {
        var low = S.Inv.LowStock().Take(6).ToList();
        var exp = S.Inv.Expiring(S.Settings.ExpiryAlertDays).Take(6).ToList();
        var stack = new StackPanel();
        stack.Children.Add(Ui.T($"أصناف تحت حد الطلب ({st.LowStockCount})", 12, true, Theme.Orange));
        foreach (var l in low)
            stack.Children.Add(Ui.Muted("• " + l.Name + " — المتاح " + l.StockText + " / الحد " + l.MinText, 11));
        if (low.Count == 0) stack.Children.Add(Ui.Muted("لا يوجد نقص حالياً", 11));
        stack.Children.Add(new Border { Height = 8 });
        stack.Children.Add(Ui.T($"تشغيلات قريبة الانتهاء ({st.ExpiringCount}) ومنتهية ({st.ExpiredCount})", 12, true, Theme.Red));
        foreach (var e in exp)
            stack.Children.Add(Ui.Muted("• " + e.ProductName + " — " + e.LotNumber + " — " + e.DaysText, 11));
        if (exp.Count == 0) stack.Children.Add(Ui.Muted("لا يوجد تنبيه صلاحية", 11));
        return Ui.Card(stack, "التنبيهات");
    }
}
