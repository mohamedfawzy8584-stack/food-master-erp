using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class StockPage : PageBase
{
    public override string PageTitle => "أرصدة المخازن";
    private readonly ComboBox _wh = Ui.CbRaw(Array.Empty<object>(), null, 170, "Name");
    private readonly TextBox _search = Ui.Tb("", 220);
    private readonly CheckBox _byLot = Ui.Chk("تفصيل بالتشغيلة");
    private readonly ContentControl _host = new();
    private readonly WrapPanel _kpis = new();
    private DataGrid? _grid;

    public StockPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var whItems = new List<object> { new Warehouse { Id = 0, Name = "كل المخازن" } };
        whItems.AddRange(S.Md.Warehouses(true));
        foreach (var w in whItems) _wh.Items.Add(w);
        _wh.SelectedIndex = 0;

        var filters = Ui.Strip(
            Ui.Group(Ui.T("المخزن", 12, false, Theme.Muted), _wh),
            Ui.Group(Ui.T("بحث", 12, false, Theme.Muted), _search),
            Ui.Group(_byLot),
            Ui.Group(Ui.Btn("عرض", Reload, true, false, 70)));
        var actions = Ui.Row(
            Ui.Btn("كارت الصنف", () => Shell.Navigate("itemcard"), false, false, 110),
            Ui.Btn("تصدير Excel", Export),
            Ui.Btn("تقرير قيمة المخزون", () => new ReportWindow(S.Reports.StockValue(null, _byLot.IsChecked == true), S.Settings).ShowDialog()),
            Ui.Btn("الجرد والتسويات", () => Shell.Navigate("adjust"), false, false, 120));
        _search.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Reload(); };
        Children.Add(Ui.Col(Ui.PageHeader(PageTitle, "الرصيد محسوب من حركات المخزون الفعلية لكل مخزن وتشغيلة", filters),
            _kpis, Ui.Card(_host, "الأرصدة", 0), actions));
        Reload();
    }

    private long? WhId => (_wh.SelectedItem as Warehouse) is { Id: > 0 } w ? w.Id : null;

    private void Reload()
    {
        var rows = S.Inv.Balances(WhId, _search.Text, _byLot.IsChecked == true);
        _grid = Ui.Grid(rows, ("المخزن", "WarehouseName", 130), ("الكود", "Code", 85), ("الصنف", "ProductName", 0), ("الوحدة", "BaseUnitName", 70),
            ("التشغيلة", "LotNumber", 90), ("الصلاحية", "ExpiryDate", 90), ("الكمية", "QtyText", 80),
            ("متوسط التكلفة", "AvgCostText", 95), ("قيمة التكلفة", "ValueCostText", 100), ("قيمة البيع", "ValueRetailText", 100));
        _host.Content = _grid;

        var settings = S.Settings;
        var expiring = S.Inv.Expiring(settings.ExpiryAlertDays);
        _kpis.Children.Clear();
        _kpis.Children.Add(Ui.Kpi("عدد الأصناف", S.Md.Products(null, true).Count.ToString()));
        _kpis.Children.Add(Ui.Kpi("تحت حد الطلب", S.Inv.LowStock().Count.ToString(), Theme.Orange));
        _kpis.Children.Add(Ui.Kpi("قريب الانتهاء", expiring.Count(x => x.DaysLeft >= 0).ToString(), Theme.Orange));
        _kpis.Children.Add(Ui.Kpi("منتهي الصلاحية", expiring.Count(x => x.DaysLeft < 0).ToString(), Theme.Red));
        var value = S.Inv.StockValue();
        _kpis.Children.Add(Ui.Kpi("قيمة المخزون بالتكلفة", Money.Text(value.Cost), Theme.Green));
        _kpis.Children.Add(Ui.Kpi("قيمة المخزون بسعر البيع", Money.Text(value.Retail), Theme.Navy));
    }

    private void Export()
    {
        var table = S.Reports.StockValue(WhId, _byLot.IsChecked == true);
        var dlg = new SaveFileDialog { FileName = "المخزون-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(table, dlg.FileName, S.Settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }
}

public sealed class ItemCardPage : PageBase
{
    public override string PageTitle => "كارت صنف";
    private readonly ComboBox _product = Ui.CbRaw(Array.Empty<object>(), null, 300, "Name");
    private readonly DatePicker _from = Ui.Dp(new DateTime(DateTime.Today.Year, 1, 1).ToString("yyyy-MM-dd"));
    private readonly DatePicker _to = Ui.Dp(Ui.Today);
    private readonly ComboBox _wh = Ui.CbRaw(Array.Empty<object>(), null, 160, "Name");
    private readonly ContentControl _host = new();
    private readonly WrapPanel _info = new();
    private ReportTable? _table;

    public ItemCardPage(AppServices s, ShellView shell) : base(s, shell)
    {
        foreach (var p in S.Md.Products(null, false)) _product.Items.Add(p);
        if (_product.Items.Count > 0) _product.SelectedIndex = 0;
        var whItems = new List<object> { new Warehouse { Id = 0, Name = "كل المخازن" } };
        whItems.AddRange(S.Md.Warehouses(true));
        foreach (var w in whItems) _wh.Items.Add(w);
        _wh.SelectedIndex = 0;

        var filters = Ui.Strip(
            Ui.Group(Ui.T("الصنف", 12, false, Theme.Muted), _product),
            Ui.Group(Ui.T("من", 12, false, Theme.Muted), _from, Ui.T("إلى", 12, false, Theme.Muted), _to),
            Ui.Group(_wh),
            Ui.Group(Ui.Btn("عرض", Reload, true, false, 70)));
        var actions = Ui.Row(
            Ui.Btn("تصدير Excel", Export),
            Ui.Btn("PDF", Pdf),
            Ui.Btn("طباعة", () => { if (_table != null) PrintService.PrintTable(_table, S.Settings); }));
        Children.Add(Ui.Col(Ui.PageHeader(PageTitle, "كل حركة مخزون مع رصيد جاري وتكلفة", filters), _info,
            Ui.Card(_host, "الحركة", 0), actions));
        Reload();
    }

    private void Reload()
    {
        _info.Children.Clear();
        if (_product.SelectedItem is not Product p) return;
        var full = S.Md.GetProduct(p.Id);
        if (full == null) return;
        var from = _from.SelectedDate?.ToString("yyyy-MM-dd");
        var to = _to.SelectedDate?.ToString("yyyy-MM-dd");
        var wh = (_wh.SelectedItem as Warehouse) is { Id: > 0 } w ? w.Id : (long?)null;
        var moves = S.Inv.Movements(p.Id, out var opening, from, to, wh);
        _info.Children.Add(Ui.Kpi("الصنف", full.Name));
        _info.Children.Add(Ui.Kpi("الوحدة", full.BaseUnitName));
        _info.Children.Add(Ui.Kpi("الرصيد الحالي", S.Inv.QtyOnHand(p.Id, wh).ToString("N3")));
        _info.Children.Add(Ui.Kpi("متوسط التكلفة", S.Inv.AvgCost(p.Id, wh).ToString("N4")));
        _info.Children.Add(Ui.Kpi("رصيد أول المدة", opening.ToString("N3")));
        _host.Content = Ui.Grid(moves, ("التاريخ", "MovementDate", 130), ("نوع الحركة", "TypeText", 100), ("المستند", "DocumentNo", 100),
            ("المخزن", "WarehouseName", 130), ("التشغيلة", "LotNumber", 90), ("وارد", "QtyInText", 70), ("منصرف", "QtyOutText", 70),
            ("الرصيد", "BalanceText", 80), ("التكلفة", "UnitCostText", 80));
        _table = S.Reports.ItemCard(p.Id, from, to);
    }

    private void Export()
    {
        if (_table == null) return;
        var dlg = new SaveFileDialog { FileName = _table.Title + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(_table, dlg.FileName, S.Settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }

    private void Pdf()
    {
        if (_table == null) return;
        var dlg = new SaveFileDialog { FileName = _table.Title + ".pdf", Filter = "PDF|*.pdf" };
        if (dlg.ShowDialog() != true) return;
        PdfExporter.Export(_table, dlg.FileName, S.Settings);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
    }
}
