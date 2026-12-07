using System.Windows;
using System.Windows.Controls;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui;

public static class ProductPicker
{
    public static Product? Pick(AppServices s, string title = "اختيار صنف")
    {
        var win = new Window
        {
            Title = title, Width = 760, Height = 520, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            FlowDirection = FlowDirection.RightToLeft, Background = Theme.Bg, FontFamily = Theme.Font
        };
        Product? result = null;
        var search = Ui.Tb("", 260);
        var host = new ContentControl();
        DataGrid? grid = null;
        void Reload()
        {
            grid = Ui.Grid(s.Md.Products(search.Text, true), ("الكود", "Code", 90), ("الاسم", "Name", 0),
                ("الوحدة", "BaseUnitName", 80), ("قطاعي", "RetailPriceText", 90), ("المتاح", "StockText", 80));
            grid.MouseDoubleClick += (_, _) => { result = grid.SelectedItem as Product; if (result != null) win.Close(); };
            host.Content = grid;
        }
        search.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Reload(); };
        Reload();
        var ok = Ui.Btn("اختيار", () => { result = grid?.SelectedItem as Product; if (result != null) win.Close(); }, true);
        var cancel = Ui.Btn("إلغاء", () => win.Close());
        var root = new DockPanel();
        var top = new Border { Padding = new Thickness(10), Background = Theme.White, Child = Ui.Row(Ui.T("بحث", 12, false, Theme.Muted), search, Ui.Btn("عرض", Reload, false, false, 70)) };
        DockPanel.SetDock(top, Dock.Top);
        var bottom = new Border { Padding = new Thickness(10), Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = Ui.Row(ok, cancel) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(bottom);
        root.Children.Add(new Border { Padding = new Thickness(10), Child = host });
        win.Content = root;
        win.ShowDialog();
        return result;
    }
}
