using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// الأصناف: كل صنف بوحدته الأساسية وكام وحدة في الكرتونة وسعر الكرتونة، والمتاح بالكرتونة والفكة في كل مخزن.
/// </summary>
public sealed class ProductsPage : PageBase
{
    public override string PageTitle => "الأصناف";

    private readonly TextBox _search = Ui.Tb("", 320);
    private readonly ComboBox _whFilter = Ui.CbRaw(Array.Empty<object>(), null, 170, "Name");
    private readonly StackPanel _rows = new();
    private readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap };
    private readonly List<Warehouse> _warehouses = new();

    public ProductsPage(AppServices s, ShellView shell) : base(s, shell)
    {
        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var head = new StackPanel();
        head.Children.Add(Ui.T("الأصناف", 26, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = "كل صنف بوحدته الأساسية وكام في الكرتونة وسعر الكرتونة — والمتاح بالكرتونة والفكة في كل مخزن.",
            FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 5, 0, 12)
        });
        SetRow(head, 0);
        Children.Add(head);

        var row1_1 = BuildToolbar();
        SetRow(row1_1, 1);
        Children.Add(row1_1);
        var row2_2 = BuildTable();
        SetRow(row2_2, 2);
        Children.Add(row2_2);

        _hint.FontSize = 13;
        _hint.Foreground = Theme.B(0x8A, 0x6A, 0x2F);
        _hint.FontFamily = Theme.Font;
        _hint.Margin = new Thickness(0, 12, 0, 0);
        var hintBar = new Border
        {
            Background = Theme.B(0xFB, 0xF7, 0xEE), BorderBrush = Theme.B(0xE8, 0xD9, 0xB8),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 12, 0, 2), Child = _hint
        };
        SetRow(hintBar, 3);
        Children.Add(hintBar);

        _search.KeyDown += (_, e) => { if (e.Key == Key.Enter) Reload(); };
        _search.TextChanged += (_, _) => Reload();
        Reload();
    }

    private UIElement BuildToolbar()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _search.Height = 42;
        _search.FontSize = 13;
        _search.BorderBrush = Theme.Line;
        _search.BorderThickness = new Thickness(1);
        _search.Background = Theme.White;
        _search.Foreground = Theme.Text;
        _search.FontFamily = Theme.Font;
        _search.Padding = new Thickness(12, 0, 12, 0);
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        var searchHint = new TextBlock
        {
            Text = "ابحث بالاسم أو الكود أو الباركود…", FontSize = 13, Foreground = Theme.Muted,
            FontFamily = Theme.Font, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(14, 0, 0, 0), IsHitTestVisible = false
        };
        void SyncHint() => searchHint.Visibility = string.IsNullOrEmpty(_search.Text) ? Visibility.Visible : Visibility.Collapsed;
        _search.TextChanged += (_, _) => SyncHint();
        SyncHint();
        var searchBox = new Grid { Margin = new Thickness(0, 0, 12, 0) };
        searchBox.Children.Add(_search);
        searchBox.Children.Add(searchHint);
        SetColumn(searchBox, 0);
        g.Children.Add(searchBox);

        _warehouses.Clear();
        _warehouses.AddRange(S.Md.Warehouses(true));
        _whFilter.Items.Clear();
        _whFilter.Items.Add(new Warehouse { Id = 0, Name = "كل المخازن" });
        foreach (var w in _warehouses) _whFilter.Items.Add(w);
        _whFilter.SelectedIndex = 0;
        _whFilter.Width = 170;
        _whFilter.Height = 42;
        _whFilter.FontSize = 13.5;
        _whFilter.Margin = new Thickness(0, 0, 12, 0);
        _whFilter.SelectionChanged += (_, _) => Reload();
        SetColumn(_whFilter, 1);
        g.Children.Add(_whFilter);

        var export = Ui.Btn("تصدير Excel", ExportExcel, false, false, 120);
        export.Height = 42;
        export.Margin = new Thickness(0, 0, 12, 0);
        SetColumn(export, 2);
        g.Children.Add(export);

        var add = Ui.Btn("+ صنف جديد", AddNew, false, false, 140);
        add.Background = Theme.Gold;
        add.Foreground = Theme.Navy;
        add.FontWeight = FontWeights.Bold;
        add.FontSize = 14;
        add.Height = 42;
        SetColumn(add, 3);
        g.Children.Add(add);
        return g;
    }

    private UIElement BuildTable()
    {
        var card = new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(8)
        };
        var stack = new Grid();
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        stack.Children.Add(HeaderRow());
        var scroller = new ScrollViewer
        {
            Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        SetRow(scroller, 1);
        stack.Children.Add(scroller);
        card.Child = stack;
        return card;
    }

    private Grid RowGrid()
    {
        var g = new Grid();
        // اسم الصنف هو اللي بياخد المساحة، والأرقام بتصغر الأول — عشان الاسم ما يتقطعش على شاشة 1024
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 200 });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        foreach (var _ in _warehouses) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        return g;
    }

    private static void Cell(Grid g, UIElement el, int col, bool left = true)
    {
        if (el is FrameworkElement fe)
        {
            fe.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        SetColumn(el, col);
        g.Children.Add(el);
    }

    private UIElement HeaderRow()
    {
        var g = RowGrid();
        // العنوان الطويل بيتقصّر والكلام الكامل في التلميح، ومش بنسيب عنوان يتقطع نص كلمة
        TextBlock Hdr(string text, string? tip = null)
        {
            var t = Ui.Muted(text, 12.5);
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.TextWrapping = TextWrapping.NoWrap;
            if (!string.IsNullOrWhiteSpace(tip)) t.ToolTip = tip;
            return t;
        }
        Cell(g, Hdr("الصنف"), 0, false);
        Cell(g, Hdr("الوحدة", "الوحدة الأساسية للصنف"), 1);
        Cell(g, Hdr("الكرتونة", "عدد الوحدات في الكرتونة"), 2);
        Cell(g, Hdr("سعر الكرتونة"), 3);
        Cell(g, Hdr("تكلفة الكرتونة"), 4);
        for (var i = 0; i < _warehouses.Count; i++)
            Cell(g, Hdr(_warehouses[i].Name, "الوحدة الأساسية للكرتونة في " + _warehouses[i].Name), 5 + i);
        Cell(g, Hdr("الحالة"), 5 + _warehouses.Count);
        return new Border
        {
            Background = Theme.B(0xF7, 0xF9, 0xFB), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 2), Child = g
        };
    }

    private void Reload()
    {
        _rows.Children.Clear();
        var search = _search.Text.Trim();
        var rows = S.Md.ProductList(search, false);
        var balances = S.Inv.Balances(null, null, false, false);
        var byWh = new Dictionary<(long Product, long Warehouse), decimal>();
        foreach (var b in balances) byWh[(b.ProductId, b.WarehouseId)] = b.QtyBase;

        var filter = (_whFilter.SelectedItem as Warehouse)?.Id ?? 0;
        var shown = new List<ProductListRow>();
        foreach (var row in rows)
        {
            if (filter > 0)
            {
                var qty = byWh.TryGetValue((row.Id, filter), out var q) ? q : 0;
                if (qty <= 0) continue;
            }
            shown.Add(row);
            _rows.Children.Add(BuildRow(row, byWh));
        }
        if (shown.Count == 0)
        {
            _rows.Children.Add(new TextBlock
            {
                Text = search.Length > 0 ? "مفيش صنف بالاسم أو الكود: " + search : "لسه مفيش أصناف. اضغط \"+ صنف جديد\".",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(14, 20, 14, 20)
            });
        }

        var all = S.Md.ProductList(null, true);
        var low = all.Count(x => x.StockQty > 0 && x.StockQty <= x.MinQty);
        var outOf = all.Count(x => x.StockQty <= 0);
        var noCarton = all.Count(x => !x.HasCarton);
        var parts = new List<string>
        {
            "المتاح مكتوب بالكرتونة + الفكة — مش هتحوّل في دماغك."
        };
        if (low + outOf > 0)
            parts.Add(Ui.Count(low, "صنف تحت الحد الأدنى", "صنفين تحت الحد الأدنى", "أصناف تحت الحد الأدنى")
                      + (outOf > 0 ? " و" + Ui.Count(outOf, "صنف خلص خالص", "صنفين خلصوا خالص", "أصناف خلصت خالص") : "")
                      + " — " + (low + outOf) + " محتاجين طلب شراء.");
        else parts.Add("مفيش صنف تحت الحد الأدنى دلوقتي.");
        if (noCarton > 0)
            parts.Add(Ui.Count(noCarton, "صنف لسه من غير عدد وحدات في الكرتونة", "صنفين لسه من غير عدد وحدات في الكرتونة", "أصناف لسه من غير عدد وحدات في الكرتونة") + " — لازم تحدده عشان تبيع بالكرتونة.");
        _hint.Text = string.Join("  ", parts);
    }

    private UIElement BuildRow(ProductListRow row, Dictionary<(long, long), decimal> byWh)
    {
        var g = RowGrid();

        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock
        {
            Text = row.Name, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
            FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis
        });
        var sub = "كود " + row.Code;
        if (row.LoadCartons > 0) sub += " · حمولة " + row.LoadCartons + " كرتونة";
        if (!row.IsActive) sub += " · موقوف";
        name.Children.Add(new TextBlock
        {
            Text = sub, FontSize = 11.5, Foreground = Theme.Muted, FontFamily = Theme.Font,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Cell(g, name, 0, false);

        Cell(g, new TextBlock { Text = row.BaseUnitName, FontSize = 12.5, Foreground = Theme.Muted, FontFamily = Theme.Font }, 1);
        Cell(g, new TextBlock
        {
            Text = row.HasCarton ? row.CartonText : "مش محدد",
            FontSize = 13, FontWeight = FontWeights.Bold,
            Foreground = row.HasCarton ? Theme.Text : Theme.Red, FontFamily = Theme.Font
        }, 2);
        Cell(g, new TextBlock { Text = row.CartonPriceText, FontSize = 13.5, Foreground = Theme.Text, FontFamily = Theme.Font }, 3);
        Cell(g, new TextBlock { Text = row.CartonCostText, FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font }, 4);

        for (var i = 0; i < _warehouses.Count; i++)
        {
            var qty = byWh.TryGetValue((row.Id, _warehouses[i].Id), out var q) ? q : 0;
            Cell(g, new TextBlock
            {
                Text = Carton.Text(qty, row.CartonFactor, row.BaseUnitName), FontSize = 13, FontWeight = FontWeights.Bold,
                Foreground = qty <= 0 ? Theme.Red : Theme.Text, FontFamily = Theme.Font
            }, 5 + i);
        }

        Cell(g, StatusPill(row), 5 + _warehouses.Count);

        var border = new Border
        {
            BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 7, 14, 7), Child = g,
            Background = Brushes.Transparent, Cursor = Cursors.Hand
        };
        border.MouseEnter += (_, _) => border.Background = Theme.Hover;
        border.MouseLeave += (_, _) => border.Background = Brushes.Transparent;
        border.MouseLeftButtonUp += (_, _) => EditProduct(row.Id);
        return border;
    }

    private static Border StatusPill(ProductListRow row)
    {
        var (bg, fg) = row.StatusKey switch
        {
            "bad" => (Theme.B(0xFB, 0xEA, 0xEA), Theme.Red),
            "late" => (Theme.B(0xFB, 0xF1, 0xE4), Theme.B(0x9A, 0x6B, 0x1E)),
            "off" => (Theme.B(0xF0, 0xF2, 0xF5), Theme.Muted),
            _ => (Theme.B(0xEA, 0xF4, 0xEE), Theme.Green)
        };
        return new Border
        {
            Background = bg, CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 2, 9, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock { Text = row.StatusText, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = fg, FontFamily = Theme.Font }
        };
    }

    // ---------------- إضافة وتعديل ----------------

    private void AddNew()
    {
        var units = S.Md.Units();
        if (units.Count == 0) { Ui.Warn("أضف وحدات القياس الأول من شاشة التصنيفات والوحدات."); return; }
        var cats = S.Md.Categories();
        var model = new Product { IsActive = true, DefaultTaxRate = S.Settings.DefaultTaxRate };
        var pu = new List<ProductUnit>();
        var (body, apply) = BuildEditor(model, pu, units, cats);
        if (Ui.EditDialog("صنف جديد", body, () =>
        {
            apply();
            S.Md.SaveProduct(model, pu);
        }, 660, 660))
            Reload();
    }

    private void EditProduct(long id)
    {
        var full = S.Md.GetProduct(id);
        if (full == null) return;
        var units = S.Md.Units();
        var cats = S.Md.Categories();
        var pu = S.Md.ProductUnits(id);
        var (body, apply) = BuildEditor(full, pu, units, cats);
        if (Ui.EditDialog("تعديل صنف: " + full.Name, body, () =>
        {
            apply();
            S.Md.SaveProduct(full, pu);
        }, 660, 660))
            Reload();
    }

    private void ExportExcel()
    {
        var items = S.Md.ProductList(null, false);
        var t = new ReportTable
        {
            Title = "قائمة الأصناف", Subtitle = "عدد الأصناف: " + items.Count,
            Columns = new List<ReportColumn>
            {
                new("الكود"), new("الاسم"), new("الوحدة الأساسية"), new("الكرتونة"), new("سعر الكرتونة", true, "money"),
                new("تكلفة الكرتونة", true, "money"), new("الحمولة (كرتونة)", true, "qty"), new("المتاح (وحدة)", true, "qty"), new("الحالة")
            }
        };
        foreach (var p in items)
            t.Rows.Add(new object?[] { p.Code, p.Name, p.BaseUnitName, p.HasCarton ? p.CartonFactor : 0, p.CartonPriceMinor,
                p.CartonCostMinor, p.LoadCartons, p.StockQty, p.StatusText });
        var dlg = new SaveFileDialog { FileName = "الأصناف-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(t, dlg.FileName, S.Settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }

    private (UIElement Body, Action Apply) BuildEditor(Product model, List<ProductUnit> pu, List<Unit> units, List<Category> cats)
    {
        var stack = new StackPanel();
        var code = Ui.Tb(model.Code);
        var barcode = Ui.Tb(model.Barcode);
        var name = Ui.Tb(model.Name, 300);
        var brand = Ui.Tb(model.Brand, 200);
        var catItems = new List<object> { new Category { Id = 0, Name = "بدون تصنيف" } };
        catItems.AddRange(cats);
        var cat = Ui.CbRaw(catItems, catItems.FirstOrDefault(c => (c as Category)?.Id == model.CategoryId) ?? catItems[0], 200, "Name");
        var unit = Ui.CbRaw(units.Cast<object>(), units.FirstOrDefault(u => u.Id == model.BaseUnitId) ?? units[0], 150, "Name");

        var existingCarton = pu.Where(x => x.FactorToBase > 1).OrderByDescending(x => x.FactorToBase).FirstOrDefault();
        var cartonFactor = Ui.Tb(existingCarton == null ? "" : existingCarton.FactorToBase.ToString("0.###"), 90);
        var cartonPrice = Ui.Tb(existingCarton == null ? "0" : Money.FromMinor(existingCarton.SalePriceMinor).ToString("0.00"), 110);
        var cartonCost = Ui.Tb(existingCarton == null ? "0" : Money.FromMinor(existingCarton.PurchasePriceMinor).ToString("0.00"), 110);
        var loads = Ui.Tb(model.LoadCartons > 0 ? model.LoadCartons.ToString() : "0", 90);
        var unitHint = Ui.Muted("مثال: الكرتونة = 6 " + (units.FirstOrDefault(u => u.Id == model.BaseUnitId)?.Name ?? "وحدة"), 11.5);

        stack.Children.Add(Ui.Row(Ui.Field("الكود *", code, 110), Ui.Field("الباركود", barcode, 90)));
        stack.Children.Add(Ui.Field("الاسم *", name, 110));
        stack.Children.Add(Ui.Row(Ui.Field("التصنيف", cat, 110), Ui.Field("الماركة", brand, 90)));
        stack.Children.Add(Ui.Field("الوحدة الأساسية *", unit, 110));

        stack.Children.Add(Ui.T("الكرتونة والحمولة", 13, true, Theme.Navy));
        stack.Children.Add(Ui.Muted("دي أهم خانة في شغل الجملة: كام وحدة في الكرتونة، وبكام تبيعها، والحمولة كام كرتونة.", 11.5));
        stack.Children.Add(Ui.Row(Ui.T("الكرتونة =", 12.5, false, Theme.Muted), cartonFactor,
            Ui.T("سعر بيع الكرتونة", 12.5, false, Theme.Muted), cartonPrice,
            Ui.T("تكلفة الكرتونة", 12.5, false, Theme.Muted), cartonCost));
        stack.Children.Add(unitHint);
        stack.Children.Add(Ui.Row(Ui.T("الحمولة =", 12.5, false, Theme.Muted), loads, Ui.T("كرتونة (0 = مفيش حمولة)", 12.5, false, Theme.Muted)));

        var pp = Ui.Tb(Money.FromMinor(model.PurchasePriceMinor).ToString("0.00"), 110);
        var rp = Ui.Tb(Money.FromMinor(model.RetailPriceMinor).ToString("0.00"), 110);
        var wp = Ui.Tb(Money.FromMinor(model.WholesalePriceMinor).ToString("0.00"), 110);
        var min = Ui.Tb(model.MinQty.ToString("0.###"), 110);
        var reorder = Ui.Tb(model.ReorderQty.ToString("0.###"), 110);
        var tax = Ui.Tb(model.DefaultTaxRate.ToString("0.##"), 110);
        stack.Children.Add(Ui.T("أسعار الوحدة الأساسية (للفكة بس، مش للبيع العادي)", 13, true, Theme.Navy));
        stack.Children.Add(Ui.Row(Ui.Field("تكلفة الوحدة", pp, 100), Ui.Field("سعر القطاعي", rp, 100), Ui.Field("سعر الجملة", wp, 100)));
        stack.Children.Add(Ui.Row(Ui.Field("حد أدنى", min, 100), Ui.Field("كمية إعادة الطلب", reorder, 120), Ui.Field("ضريبة %", tax, 90)));

        var expiry = Ui.Chk("يتتبع الصلاحية (تشغيلات)", model.TrackExpiry);
        var active = Ui.Chk("نشط", model.IsActive);
        stack.Children.Add(Ui.Row(expiry, active));

        void Apply()
        {
            model.Code = code.Text.Trim();
            model.Barcode = barcode.Text.Trim();
            model.Name = name.Text.Trim();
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
            model.LoadCartons = (int)Ui.ParseDec(loads.Text);
            // "الكرتونة = 6 أكياس" بتتحول لوحدة تحويل حقيقية على الصنف
            var f = Ui.ParseDec(cartonFactor.Text);
            if (f > 1m)
            {
                var carton = units.FirstOrDefault(u => u.Name == "كرتونة");
                if (carton == null)
                {
                    var newId = S.Md.SaveUnit(new Unit { Name = "كرتونة", Symbol = "ك" });
                    carton = new Unit { Id = newId, Name = "كرتونة", Symbol = "ك" };
                    units.Add(carton);
                }
                var row = pu.FirstOrDefault(x => x.UnitId == carton.Id);
                if (row == null)
                {
                    row = new ProductUnit { UnitId = carton.Id, UnitName = carton.Name };
                    pu.Add(row);
                }
                row.FactorToBase = f;
                row.SalePriceMinor = Ui.ParseMoney(cartonPrice.Text);
                row.PurchasePriceMinor = Ui.ParseMoney(cartonCost.Text);
            }
        }

        var body = new Border { Child = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Background = Theme.White, Padding = new Thickness(14) };
        return (body, Apply);
    }
}
