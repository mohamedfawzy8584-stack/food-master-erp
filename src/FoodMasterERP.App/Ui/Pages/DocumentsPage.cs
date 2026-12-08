using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class DocumentsPage : PageBase
{
    private readonly string? _type;
    public override string PageTitle => _type switch
    {
        "SalesInvoice" => "فواتير البيع",
        "PurchaseInvoice" => "فواتير الشراء",
        _ => "المستندات"
    };

    private readonly DatePicker _from = Ui.Dp(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("yyyy-MM-dd"));
    private readonly DatePicker _to = Ui.Dp(Ui.Today);
    private readonly ComboBox _status = Ui.CbRaw(new object[] { "الكل", "مسودة", "مرحّل", "ملغي" }, "الكل", 110);
    private readonly ComboBox _typeCombo = Ui.CbRaw(new object[] { "الكل", "فاتورة بيع", "فاتورة شراء", "مرتجع بيع", "مرتجع شراء", "عرض سعر", "أمر شراء", "تحويل", "تسوية" }, "الكل", 130);
    private readonly TextBox _search = Ui.Tb("", 200);
    private readonly ContentControl _host = new();
    private DataGrid? _grid;

    public DocumentsPage(AppServices s, ShellView shell, string? type) : base(s, shell)
    {
        _type = type;
        if (type != null) _typeCombo.Visibility = Visibility.Collapsed;
        var filters = Ui.Strip(
            Ui.Group(Ui.T("من", 12, false, Theme.Muted), _from, Ui.T("إلى", 12, false, Theme.Muted), _to),
            Ui.Group(_status),
            Ui.Group(_typeCombo),
            Ui.Group(Ui.T("بحث", 12, false, Theme.Muted), _search),
            Ui.Group(Ui.Btn("عرض", Reload, true, false, 70)));
        var actions = Ui.Row(
            Ui.Btn("فتح المستند", Open, false, false, 110),
            Ui.Btn("طباعة A4", () => PrintSelected(false), false, false, 95),
            Ui.Btn("حراري", () => PrintSelected(true), false, false, 80),
            Ui.Btn("PDF", PdfSelected, false, false, 70),
            Ui.Btn("إلغاء المستند", CancelDoc, false, true, 110),
            Ui.Btn("تصدير Excel", Export));
        Children.Add(Ui.Col(Ui.PageHeader(PageTitle, "المستندات المرحّلة لا تُعدّل ولا تُحذف — الإلغاء يعكس الحركة", filters),
            Ui.Card(_host, "المستندات", 0), actions));
        Reload();
    }

    private string? TypeFilter => _type ?? (_typeCombo.SelectedIndex switch
    {
        1 => "SalesInvoice", 2 => "PurchaseInvoice", 3 => "SalesReturn", 4 => "PurchaseReturn",
        5 => "Quotation", 6 => "PurchaseOrder", 7 => "Transfer", 8 => "Adjustment", _ => null
    });

    private string? StatusFilter => _status.SelectedIndex switch { 1 => "Draft", 2 => "Posted", 3 => "Cancelled", _ => null };

    private void Reload()
    {
        var from = _from.SelectedDate?.ToString("yyyy-MM-dd");
        var to = _to.SelectedDate?.ToString("yyyy-MM-dd");
        var list = S.Docs.List(TypeFilter, StatusFilter, from, to, null, null, null, _search.Text, 1000);
        _grid = Ui.Grid(list, ("المستند", "DocumentNo", 110), ("النوع", "TypeText", 95), ("التاريخ", "DocumentDate", 95),
            ("الطرف", "PartyName", 0), ("المخزن", "WarehouseName", 120), ("الصافي", "GrandTotalText", 100),
            ("المدفوع", "PaidText", 90), ("المتبقي", "RemainingText", 90), ("الحالة", "StatusText", 70));
        _host.Content = _grid;
    }

    private void Open()
    {
        var d = Ui.Selected<Document>(_grid);
        if (d == null) { Ui.Warn("اختر مستنداً."); return; }
        var full = S.Docs.Get(d.Id);
        if (full == null) return;
        new DocumentViewWindow(S, full).ShowDialog();
        Reload();
    }

    private void PrintSelected(bool thermal)
    {
        var d = Ui.Selected<Document>(_grid);
        if (d == null) { Ui.Warn("اختر مستنداً."); return; }
        var full = S.Docs.Get(d.Id);
        if (full == null) return;
        PrintService.Print(full, S.Docs.Items(d.Id), S.Settings, thermal);
    }

    private void PdfSelected()
    {
        var d = Ui.Selected<Document>(_grid);
        if (d == null) { Ui.Warn("اختر مستنداً."); return; }
        var full = S.Docs.Get(d.Id);
        if (full == null) return;
        var dlg = new SaveFileDialog { FileName = full.DocumentNo + ".pdf", Filter = "PDF|*.pdf" };
        if (dlg.ShowDialog() != true) return;
        PdfExporter.Invoice(full, S.Docs.Items(d.Id), S.Settings, dlg.FileName, false);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
    }

    private void CancelDoc()
    {
        var d = Ui.Selected<Document>(_grid);
        if (d == null) { Ui.Warn("اختر مستنداً."); return; }
        if (d.Status != "Posted") { Ui.Warn("يمكن إلغاء المستندات المرحّلة فقط."); return; }
        var reason = Ui.AskText("سبب الإلغاء (مطلوب ويُسجَّل في سجل التدقيق):", "إلغاء مستند " + d.DocumentNo);
        if (string.IsNullOrWhiteSpace(reason)) return;
        S.Docs.Cancel(d.Id, reason);
        Ui.Info("تم إلغاء المستند وعكس حركاته.");
        Reload();
    }

    private void Export()
    {
        var from = _from.SelectedDate?.ToString("yyyy-MM-dd");
        var to = _to.SelectedDate?.ToString("yyyy-MM-dd");
        var list = S.Docs.List(TypeFilter, StatusFilter, from, to, null, null, null, _search.Text, 5000);
        var t = new ReportTable
        {
            Title = PageTitle, Subtitle = "عدد السجلات: " + list.Count,
            Columns = new List<ReportColumn>
            {
                new("المستند"), new("النوع"), new("التاريخ"), new("الطرف"), new("المخزن"),
                new("قبل الخصم", true, "money"), new("الخصم", true, "money"), new("الضريبة", true, "money"),
                new("الصافي", true, "money"), new("المدفوع", true, "money"), new("الحالة")
            }
        };
        foreach (var d in list)
            t.Rows.Add(new object?[] { d.DocumentNo, d.TypeText, d.DocumentDate, d.PartyName, d.WarehouseName, d.SubtotalMinor, d.DiscountTotalMinor, d.TaxTotalMinor, d.GrandTotalMinor, d.PaidTotalMinor, d.StatusText });
        var dlg = new SaveFileDialog { FileName = PageTitle + "-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(t, dlg.FileName, S.Settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }
}

public sealed class DocumentViewWindow : Window
{
    public DocumentViewWindow(AppServices s, Document doc)
    {
        Title = doc.DocumentNo;
        Width = 900;
        Height = 620;
        FlowDirection = FlowDirection.RightToLeft;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Theme.Bg;
        FontFamily = Theme.Font;
        var items = s.Docs.Items(doc.Id);
        var info = new WrapPanel();
        void Chip(string label, string value) => info.Children.Add(Ui.Kpi(label, value));
        Chip("النوع", doc.TypeText);
        Chip("التاريخ", doc.DocumentDate);
        Chip("الطرف", string.IsNullOrWhiteSpace(doc.PartyName) ? "-" : doc.PartyName);
        Chip("المخزن", doc.WarehouseName);
        Chip("الصافي", doc.GrandTotalText);
        Chip("المدفوع", doc.PaidText);
        Chip("الحالة", doc.StatusText);
        var grid = Ui.Grid(items, ("الصنف", "ProductName", 0), ("الكمية", "QtyText", 80), ("الوحدة", "UnitName", 70),
            ("السعر", "UnitPriceText", 90), ("الخصم", "DiscountText", 80), ("الضريبة", "TaxText", 80), ("الإجمالي", "LineTotalText", 100));
        grid.Height = 300;
        var buttons = Ui.Row(
            Ui.Btn("طباعة", () => PrintService.Print(doc, items, s.Settings, false), true),
            Ui.Btn("PDF", () =>
            {
                var dlg = new SaveFileDialog { FileName = doc.DocumentNo + ".pdf", Filter = "PDF|*.pdf" };
                if (dlg.ShowDialog() != true) return;
                PdfExporter.Invoice(doc, items, s.Settings, dlg.FileName, false);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
            }),
            Ui.Btn("إغلاق", Close));
        var root = new StackPanel { Margin = new Thickness(12) };
        root.Children.Add(Ui.Card(info, doc.TypeText + " — " + doc.DocumentNo));
        root.Children.Add(Ui.Card(grid, "البنود", 0));
        root.Children.Add(buttons);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}
