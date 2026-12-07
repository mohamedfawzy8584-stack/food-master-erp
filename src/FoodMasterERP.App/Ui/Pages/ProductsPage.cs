using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class ProductsPage : PageBase
{
    public override string PageTitle => "الأصناف";
    private readonly TextBox _search = Ui.Tb("", 240);
    private readonly ContentControl _gridHost = new();

    public ProductsPage(AppServices s, ShellView shell) : base(s, shell)
    {
        _search.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Reload(); };
        var toolbar = Ui.Row(
            Ui.T("بحث", 12, false, Theme.Muted), _search,
            Ui.Btn("عرض", Reload, false, false, 70),
            Ui.Btn("صنف جديد", AddNew, true),
            Ui.Btn("تعديل", Edit),
            Ui.Btn("إيقاف / تشغيل", ToggleActive),
            Ui.Btn("تصدير Excel", ExportExcel));
        Children.Add(Ui.Col(Ui.PageHeader("الأصناف", "كل صنف له كود وباركود ووحدات تحويل وأسعار وحدود مخزون", toolbar), _gridHost));
        Reload();
    }

    private DataGrid? _grid;

    private void Reload()
    {
        var items = S.Md.Products(_search.Text, false);
        _grid = Ui.Grid(items, ("الكود", "Code", 90), ("الباركود", "Barcode", 110), ("الاسم", "Name", 0),
            ("التصنيف", "CategoryName", 100), ("الوحدة", "BaseUnitName", 80), ("شراء", "PurchasePriceText", 80),
            ("قطاعي", "RetailPriceText", 80), ("جملة", "WholesalePriceText", 80), ("المتاح", "StockText", 80), ("الحالة", "StatusText", 60));
        _gridHost.Content = _grid;
    }

    private void AddNew()
    {
        var units = S.Md.Units();
        if (units.Count == 0) { Ui.Warn("أضف وحدات القياس أولاً من شاشة التصنيفات والوحدات."); return; }
        var cats = S.Md.Categories();
        var model = new Product { IsActive = true, DefaultTaxRate = S.Settings.DefaultTaxRate };
        var pu = new List<ProductUnit>();
        var (body, apply) = BuildEditor(model, pu, units, cats);
        if (Ui.EditDialog("صنف جديد", body, () => { apply(); S.Md.SaveProduct(model, pu); }, 640, 640))
            Reload();
    }

    private void Edit()
    {
        var p = Ui.Selected<Product>(_grid);
        if (p == null) { Ui.Warn("اختر صنفاً أولاً."); return; }
        var full = S.Md.GetProduct(p.Id);
        if (full == null) return;
        var units = S.Md.Units();
        var cats = S.Md.Categories();
        var pu = S.Md.ProductUnits(p.Id);
        var (body, apply) = BuildEditor(full, pu, units, cats);
        if (Ui.EditDialog("تعديل صنف: " + full.Name, body, () => { apply(); S.Md.SaveProduct(full, pu); }, 640, 640))
            Reload();
    }

    private void ToggleActive()
    {
        var p = Ui.Selected<Product>(_grid);
        if (p == null) { Ui.Warn("اختر صنفاً أولاً."); return; }
        if (!Ui.Confirm((p.IsActive ? "إيقاف" : "تشغيل") + " الصنف " + p.Name + "؟ لا يحذف الإيقاف أي حركات سابقة.")) return;
        S.Md.SetProductActive(p.Id, !p.IsActive);
        Reload();
    }

    private void ExportExcel()
    {
        var items = S.Md.Products(_search.Text, false);
        var t = new ReportTable
        {
            Title = "قائمة الأصناف", Subtitle = "عدد الأصناف: " + items.Count,
            Columns = new List<ReportColumn>
            {
                new("الكود"), new("الباركود"), new("الاسم"), new("التصنيف"), new("الوحدة"),
                new("سعر الشراء", true, "money"), new("سعر القطاعي", true, "money"), new("سعر الجملة", true, "money"),
                new("المتاح", true, "qty"), new("الحالة")
            }
        };
        foreach (var p in items)
            t.Rows.Add(new object?[] { p.Code, p.Barcode, p.Name, p.CategoryName, p.BaseUnitName, p.PurchasePriceMinor, p.RetailPriceMinor, p.WholesalePriceMinor, p.StockQty, p.StatusText });
        Export(t, "الأصناف");
    }

    private void Export(ReportTable t, string name)
    {
        var dlg = new SaveFileDialog { FileName = name + "-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(t, dlg.FileName, S.Settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }

    private (UIElement Body, Action Apply) BuildEditor(Product model, List<ProductUnit> pu, List<Unit> units, List<Category> cats)
    {
        var stack = new StackPanel();
        var code = Ui.Tb(model.Code); var barcode = Ui.Tb(model.Barcode); var name = Ui.Tb(model.Name, 300);
        var alt = Ui.Tb(model.AlternateName, 300); var brand = Ui.Tb(model.Brand, 200);
        var catItems = new List<object> { new Category { Id = 0, Name = "بدون تصنيف" } };
        catItems.AddRange(cats);
        var cat = Ui.CbRaw(catItems, catItems.FirstOrDefault(c => (c as Category)?.Id == model.CategoryId) ?? catItems[0], 200, "Name");
        var unit = Ui.CbRaw(units.Cast<object>(), units.FirstOrDefault(u => u.Id == model.BaseUnitId) ?? units[0], 150, "Name");
        var pp = Ui.Tb(model.PurchasePrice.ToString("0.00"), 110);
        var rp = Ui.Tb(model.RetailPrice.ToString("0.00"), 110);
        var wp = Ui.Tb(model.WholesalePrice.ToString("0.00"), 110);
        var min = Ui.Tb(model.MinQty.ToString("0.###"), 110);
        var reorder = Ui.Tb(model.ReorderQty.ToString("0.###"), 110);
        var tax = Ui.Tb(model.DefaultTaxRate.ToString("0.##"), 110);
        var expiry = Ui.Chk("يتتبع تاريخ الصلاحية (تشغيلات)", model.TrackExpiry);
        var active = Ui.Chk("نشط", model.IsActive);

        stack.Children.Add(Ui.Field("الكود *", code));
        stack.Children.Add(Ui.Field("الباركود", barcode));
        stack.Children.Add(Ui.Field("الاسم *", name));
        stack.Children.Add(Ui.Field("اسم بديل", alt));
        stack.Children.Add(Ui.Field("التصنيف", cat));
        stack.Children.Add(Ui.Field("الماركة", brand));
        stack.Children.Add(Ui.Field("الوحدة الأساسية *", unit));
        stack.Children.Add(Ui.Field("سعر الشراء", pp));
        stack.Children.Add(Ui.Field("سعر القطاعي", rp));
        stack.Children.Add(Ui.Field("سعر الجملة", wp));
        stack.Children.Add(Ui.Field("حد أدنى", min));
        stack.Children.Add(Ui.Field("كمية إعادة الطلب", reorder));
        stack.Children.Add(Ui.Field("ضريبة %", tax));
        stack.Children.Add(Ui.Row(expiry, active));

        stack.Children.Add(Ui.T("وحدات التحويل والأسعار", 12.5, true, Theme.Navy));
        var unitsGrid = Ui.Grid(pu, ("الوحدة", "UnitName", 120), ("معامل التحويل", "FactorText", 110), ("سعر البيع", "SalePriceText", 100), ("سعر الشراء", "PurchasePriceText", 100));
        unitsGrid.Height = 110;
        stack.Children.Add(unitsGrid);

        var unitCombo = Ui.CbRaw(units.Cast<object>(), units.FirstOrDefault(u => u.Id != model.BaseUnitId) ?? units[0], 130, "Name");
        var factor = Ui.Tb("12", 80);
        var salePrice = Ui.Tb("0", 90);
        var addBtn = Ui.Btn("إضافة وحدة", () =>
        {
            var u = unitCombo.SelectedItem as Unit;
            if (u == null) return;
            if (pu.Any(x => x.UnitId == u.Id)) { Ui.Warn("الوحدة مضافة بالفعل لهذا الصنف."); return; }
            var f = Ui.ParseDec(factor.Text);
            if (f <= 0) { Ui.Warn("معامل التحويل يجب أن يكون أكبر من صفر."); return; }
            pu.Add(new ProductUnit { UnitId = u.Id, UnitName = u.Name, FactorToBase = f, SalePriceMinor = Ui.ParseMoney(salePrice.Text) });
            unitsGrid.ItemsSource = null;
            unitsGrid.ItemsSource = pu;
        }, false, false, 100);
        var delBtn = Ui.Btn("حذف المحدد", () =>
        {
            if (unitsGrid.SelectedItem is ProductUnit x) { pu.Remove(x); unitsGrid.ItemsSource = null; unitsGrid.ItemsSource = pu; }
        }, false, true, 100);
        stack.Children.Add(Ui.Row(Ui.T("وحدة", 12, false, Theme.Muted), unitCombo, Ui.T("المعامل", 12, false, Theme.Muted), factor,
            Ui.T("سعر البيع", 12, false, Theme.Muted), salePrice, addBtn, delBtn));

        void Apply()
        {
            model.Code = code.Text.Trim();
            model.Barcode = barcode.Text.Trim();
            model.Name = name.Text.Trim();
            model.AlternateName = alt.Text.Trim();
            var cid = (cat.SelectedItem as Category)?.Id ?? 0;
            model.CategoryId = cid > 0 ? cid : null;
            model.Brand = brand.Text.Trim();
            model.BaseUnitId = (unit.SelectedItem as Unit)?.Id ?? 0;
            model.PurchasePriceMinor = Ui.ParseMoney(pp.Text);
            model.RetailPriceMinor = Ui.ParseMoney(rp.Text);
            model.WholesalePriceMinor = Ui.ParseMoney(wp.Text);
            model.MinQty = Ui.ParseDec(min.Text);
            model.ReorderQty = Ui.ParseDec(reorder.Text);
            model.DefaultTaxRate = Ui.ParseDec(tax.Text);
            model.TrackExpiry = expiry.IsChecked == true;
            model.IsActive = active.IsChecked == true;
        }

        var body = new Border { Child = stack, Background = Theme.White, Padding = new Thickness(14) };
        return (body, Apply);
    }
}
