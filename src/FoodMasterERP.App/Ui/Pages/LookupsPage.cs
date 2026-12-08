using System.Windows;
using System.Windows.Controls;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class LookupsPage : PageBase
{
    public override string PageTitle => "التصنيفات والوحدات والمخازن";

    public LookupsPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var tabs = new TabControl { Background = Theme.Bg, BorderThickness = new Thickness(0), FontFamily = Theme.Font };
        tabs.Items.Add(new TabItem { Header = "التصنيفات", Content = BuildCategories() });
        tabs.Items.Add(new TabItem { Header = "وحدات القياس", Content = BuildUnits() });
        tabs.Items.Add(new TabItem { Header = "المخازن", Content = BuildWarehouses() });
        Children.Add(Ui.Col(Ui.PageHeader("التصنيفات والوحدات والمخازن", "البيانات المرجعية التي تعتمد عليها الأصناف والفواتير"), tabs));
    }

    private DataGrid? _catGrid, _unitGrid, _whGrid;

    private UIElement BuildCategories()
    {
        var host = new ContentControl();
        void Reload()
        {
            _catGrid = Ui.Grid(S.Md.Categories(), ("التصنيف", "Name", 0));
            host.Content = _catGrid;
        }
        var add = Ui.Btn("تصنيف جديد", () =>
        {
            var name = Ui.AskText("اسم التصنيف الجديد", "تصنيف جديد");
            if (string.IsNullOrWhiteSpace(name)) return;
            S.Md.SaveCategory(new Category { Name = name });
            Reload();
        }, true);
        var edit = Ui.Btn("تعديل", () =>
        {
            var c = Ui.Selected<Category>(_catGrid);
            if (c == null) { Ui.Warn("اختر تصنيفاً."); return; }
            var name = Ui.AskText("الاسم الجديد", "تعديل تصنيف");
            if (string.IsNullOrWhiteSpace(name)) return;
            c.Name = name;
            S.Md.SaveCategory(c);
            Reload();
        });
        var del = Ui.Btn("حذف", () =>
        {
            var c = Ui.Selected<Category>(_catGrid);
            if (c == null) { Ui.Warn("اختر تصنيفاً."); return; }
            if (!Ui.Confirm("حذف التصنيف " + c.Name + "؟")) return;
            S.Md.DeleteCategory(c.Id);
            Reload();
        }, false, true);
        Reload();
        return Ui.Col(Ui.Strip(add, edit, del), Ui.Card(host, "التصنيفات", 0));
    }

    private UIElement BuildUnits()
    {
        var host = new ContentControl();
        void Reload()
        {
            _unitGrid = Ui.Grid(S.Md.Units(), ("الوحدة", "Name", 0), ("الرمز", "Symbol", 100), ("أساسية", "IsBaseUnit", 80));
            host.Content = _unitGrid;
        }
        var add = Ui.Btn("وحدة جديدة", () =>
        {
            var name = Ui.AskText("اسم الوحدة (مثال: كرتونة)", "وحدة جديدة");
            if (string.IsNullOrWhiteSpace(name)) return;
            S.Md.SaveUnit(new Unit { Name = name, Symbol = name.Length > 2 ? name[..2] : name });
            Reload();
        }, true);
        var del = Ui.Btn("حذف", () =>
        {
            var u = Ui.Selected<Unit>(_unitGrid);
            if (u == null) { Ui.Warn("اختر وحدة."); return; }
            if (!Ui.Confirm("حذف الوحدة " + u.Name + "؟")) return;
            S.Md.DeleteUnit(u.Id);
            Reload();
        }, false, true);
        Reload();
        return Ui.Col(Ui.Strip(add, del), Ui.Card(host, "وحدات القياس", 0));
    }

    private UIElement BuildWarehouses()
    {
        var host = new ContentControl();
        void Reload()
        {
            _whGrid = Ui.Grid(S.Md.Warehouses(false), ("الكود", "Code", 90), ("المخزن", "Name", 0), ("المسؤول", "ManagerName", 140),
                ("العنوان", "Address", 200), ("الحالة", "StatusText", 70));
            host.Content = _whGrid;
        }
        var add = Ui.Btn("مخزن جديد", () =>
        {
            var w = new Warehouse { IsActive = true };
            if (Edit(w)) Reload();
        }, true);
        var edit = Ui.Btn("تعديل", () =>
        {
            var w = Ui.Selected<Warehouse>(_whGrid);
            if (w == null) { Ui.Warn("اختر مخزناً."); return; }
            if (Edit(w)) Reload();
        });
        Reload();
        return Ui.Col(Ui.Strip(add, edit), Ui.Card(host, "المخازن", 0));
    }

    private bool Edit(Warehouse w)
    {
        var code = Ui.Tb(w.Code, 120);
        var name = Ui.Tb(w.Name, 260);
        var manager = Ui.Tb(w.ManagerName, 200);
        var address = Ui.Tb(w.Address, 300);
        var active = Ui.Chk("نشط", w.IsActive);
        var body = Ui.Col(Ui.Field("الكود *", code), Ui.Field("الاسم *", name), Ui.Field("المسؤول", manager), Ui.Field("العنوان", address), active);
        return Ui.EditDialog(w.Id == 0 ? "مخزن جديد" : "تعديل مخزن", body, () =>
        {
            w.Code = code.Text.Trim();
            w.Name = name.Text.Trim();
            w.ManagerName = manager.Text.Trim();
            w.Address = address.Text.Trim();
            w.IsActive = active.IsChecked == true;
            S.Md.SaveWarehouse(w);
        }, 480, 400);
    }
}
