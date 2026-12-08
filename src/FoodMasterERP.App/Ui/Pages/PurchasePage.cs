using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// فاتورة شراء: بتسجّل اللي جالك من المورد في المخزن بالكرتونة، وتحسب المتبقي عليه لوحدها.
/// </summary>
public sealed class PurchasePage : PageBase
{
    public override string PageTitle => "فاتورة شراء";

    private sealed class BuyLine
    {
        public Product Product = new();
        public long UnitId;
        public string UnitName = Carton.CartonName;
        public decimal Factor = 1;
        public int LoadCartons;
        public decimal Cartons;
        public long UnitPriceMinor;
        public decimal OnHandBase;
        public decimal QtyBase => Cartons * Factor;
        public long TotalMinor => Money.ToMinor(Cartons * Money.FromMinor(UnitPriceMinor));
        public TextBox? QtyBox;
        public TextBox? PriceBox;
        public ComboBox? UnitBox;
        public TextBlock? TotalText;
        public TextBlock? LoadHint;
    }

    private readonly List<BuyLine> _lines = new();
    private readonly ComboBox _supplier = Ui.CbRaw(Array.Empty<object>(), null, 0, "Name");
    private readonly ComboBox _wh = Ui.CbRaw(Array.Empty<object>(), null, 0, "Name");
    private readonly ComboBox _cash = Ui.CbRaw(Array.Empty<object>(), null, 0, "Name");
    private string _payMode = "آجل";
    private Button? _segCredit;
    private Button? _segCash;
    private readonly TextBox _supplierInv = Ui.Tb("", 200);
    private readonly TextBox _notes = Ui.Tb("", 300);
    private readonly TextBox _barcode = Ui.Tb("", 170);
    private readonly StackPanel _lineHost = new();
    private readonly TextBlock _supplierHint = Ui.Muted("", 11.5);
    private readonly TextBlock _lblRemaining = Ui.T("0.00", 30, true, Theme.Gold);
    private readonly TextBlock _lblTotal = Ui.T("0.00", 12.5, true, Theme.White);
    private readonly TextBlock _lblPaid = Ui.T("0.00", 12.5, true, Theme.White);
    private readonly TextBlock _lblBalance = Ui.T("0.00", 12.5, true, Theme.White);
    private readonly TextBlock _lblCount = Ui.T("0", 12.5, true, Theme.White);

    public PurchasePage(AppServices s, ShellView shell) : base(s, shell)
    {
        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel();
        head.Children.Add(Ui.T("فاتورة شراء", 26, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = "بتسجّل اللي جالك من المورد في المخزن، وتحسب المتبقي عليه لوحدها.",
            FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 5, 0, 12)
        });
        SetRow(head, 0);
        Children.Add(head);

        var formRow = BuildForm();
        SetRow(formRow, 1);
        Children.Add(formRow);

        var work = BuildWorkArea();
        work.Margin = new Thickness(0, 12, 0, 0);
        SetRow(work, 2);
        Children.Add(work);

        _supplier.SelectionChanged += (_, _) => OnSupplierChanged();
        _wh.SelectionChanged += (_, _) => RefreshOnHand();

        LoadLookups();
    }

    private Border BuildForm()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        foreach (var c in new FrameworkElement[] { _supplier, _wh, _supplierInv })
        {
            c.Width = double.NaN;
            c.HorizontalAlignment = HorizontalAlignment.Stretch;
            c.Height = 42;
        }
        _supplier.FontSize = 14;
        _wh.FontSize = 14;
        _supplierInv.FontSize = 14;
        _supplier.FontWeight = FontWeights.Bold;

        var f1 = FieldCell("المورد", _supplier, _supplierHint);
        var f2 = FieldCell("المخزن المستلم", _wh, Ui.Muted("المخزون هيزيد في المخزن ده", 11.5));
        var f3 = FieldCell("رقم فاتورة المورد", _supplierInv, Ui.Muted("اختياري — للرجوع للمورد", 11.5));
        f1.Margin = new Thickness(0, 0, 12, 0);
        f2.Margin = new Thickness(0, 0, 12, 0);
        SetColumn(f1, 0); SetColumn(f2, 1); SetColumn(f3, 2);
        grid.Children.Add(f1); grid.Children.Add(f2); grid.Children.Add(f3);

        _cash.Width = 200;
        _cash.Height = 40;
        _cash.FontSize = 13.5;
        _cash.Margin = new Thickness(10, 0, 0, 0);

        var payRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        payRow.Children.Add(new TextBlock
        {
            Text = "الدفع للمورد", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
            FontFamily = Theme.Font, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0)
        });
        payRow.Children.Add(BuildPayMode());
        payRow.Children.Add(_cash);

        var inner = new StackPanel();
        inner.Children.Add(grid);
        inner.Children.Add(payRow);

        return new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Child = inner
        };
    }

    private static FrameworkElement FieldCell(string label, UIElement input, TextBlock hint)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 0, 0, 5) });
        stack.Children.Add(input);
        hint.Margin = new Thickness(0, 4, 0, 0);
        stack.Children.Add(hint);
        return stack;
    }

    private Grid BuildWorkArea()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(326) });

        var linesCard = new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(8), Margin = new Thickness(0, 0, 14, 0)
        };
        var stack = new Grid();
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var h = RowGrid();
        Cell(h, Ui.Muted("الصنف", 12.5), 0, false);
        Cell(h, Ui.Muted("المتاح", 12.5), 1);
        Cell(h, Ui.Muted("الكمية", 12.5), 2);
        Cell(h, Ui.Muted("سعر شراء الكرتونة", 12.5), 3);
        Cell(h, Ui.Muted("الإجمالي", 12.5), 4);
        stack.Children.Add(new Border
        {
            Background = Theme.B(0xF7, 0xF9, 0xFB), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 2), Child = h
        });

        var scroller = new ScrollViewer
        {
            Content = _lineHost, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        SetRow(scroller, 1);
        stack.Children.Add(scroller);

        var addRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 6, 6, 2) };
        var addBtn = Ui.Btn("+ إضافة صنف", AddByPicker, false, false, 0);
        addBtn.Background = Brushes.Transparent;
        addBtn.Foreground = Theme.B(0x8A, 0x6A, 0x2F);
        addBtn.FontWeight = FontWeights.Bold;
        addBtn.BorderThickness = new Thickness(0);
        _barcode.Margin = new Thickness(10, 0, 8, 0);
        _barcode.KeyDown += (_, e) => { if (e.Key == Key.Enter) AddByBarcode(); };
        addRow.Children.Add(addBtn);
        addRow.Children.Add(_barcode);
        addRow.Children.Add(Ui.Muted("أو امسح الباركود و اضغط Enter", 11.5));
        SetRow(addRow, 2);
        stack.Children.Add(addRow);

        linesCard.Child = stack;
        grid.Children.Add(linesCard);

        var summary = BuildSummary();
        SetColumn(summary, 1);
        grid.Children.Add(summary);
        return grid;
    }

    private static Grid RowGrid()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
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

    private Border BuildSummary()
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "المتبقي للمورد", FontSize = 15, Foreground = Theme.B(0xAF, 0xC0, 0xD2), FontFamily = Theme.Font });
        stack.Children.Add(_lblRemaining);
        stack.Children.Add(new TextBlock
        {
            Text = "ج.م — يتحمّل على حساب المورد", FontSize = 12.5, Foreground = Theme.B(0x8F, 0xA3, 0xBA),
            FontFamily = Theme.Font, Margin = new Thickness(0, 2, 0, 12)
        });
        stack.Children.Add(SumRow("إجمالي الفاتورة", _lblTotal));
        stack.Children.Add(SumRow("المدفوع الآن", _lblPaid));
        stack.Children.Add(SumRow("الرصيد بعد الفاتورة", _lblBalance));
        stack.Children.Add(new Border { Height = 1, Background = Theme.B(0x2C, 0x41, 0x59), Margin = new Thickness(0, 4, 0, 10) });
        stack.Children.Add(SumRow("الأصناف المستلمة", _lblCount));

        var save = Ui.Btn("حفظ وطباعة", () => Save(true), false, false, 0);
        save.Background = Theme.Gold;
        save.Foreground = Theme.Navy;
        save.FontWeight = FontWeights.Bold;
        save.FontSize = 15;
        save.Height = 44;
        save.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(save);

        var saveOnly = Ui.Btn("حفظ فقط", () => Save(false), false, false, 0);
        saveOnly.Background = Brushes.Transparent;
        saveOnly.Foreground = Theme.White;
        saveOnly.BorderBrush = Theme.B(0x3C, 0x55, 0x70);
        saveOnly.Height = 40;
        saveOnly.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(saveOnly);

        var cancel = Ui.Link("إلغاء الفاتورة", () =>
        {
            if (_lines.Count > 0 && !Ui.Confirm("تلغي الفاتورة اللي بتكتبها؟")) return;
            _lines.Clear();
            RefreshLines();
        });
        cancel.Foreground = Theme.B(0x8F, 0xA3, 0xBA);
        cancel.FontSize = 12.5;
        cancel.HorizontalAlignment = HorizontalAlignment.Center;
        cancel.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(cancel);

        stack.Children.Add(new TextBlock
        {
            Text = "المخزون هيزيد فور الحفظ", FontSize = 11.5, Foreground = Theme.B(0x7F, 0x93, 0xA9),
            FontFamily = Theme.Font, Margin = new Thickness(0, 10, 0, 0)
        });

        return new Border
        {
            Background = Theme.Navy, CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 16, 20, 14), Child = stack
        };
    }

    private static Grid SumRow(string label, TextBlock value)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var l = new TextBlock { Text = label, FontSize = 12.5, Foreground = Theme.B(0xAF, 0xC0, 0xD2), FontFamily = Theme.Font };
        SetColumn(l, 0);
        SetColumn(value, 1);
        g.Children.Add(l);
        g.Children.Add(value);
        return g;
    }

    private void LoadLookups()
    {
        _wh.Items.Clear();
        foreach (var w in S.Md.Warehouses(true)) _wh.Items.Add(w);
        if (_wh.Items.Count > 0) _wh.SelectedIndex = 0;

        S.Treasury.EnsureDefaultCashAccount();
        _cash.Items.Clear();
        foreach (var a in S.Treasury.CashAccounts(true)) _cash.Items.Add(a);
        if (_cash.Items.Count > 0) _cash.SelectedIndex = 0;

        _supplier.Items.Clear();
        foreach (var p in S.Md.Parties("Supplier", null, true)) _supplier.Items.Add(p);
        if (_supplier.Items.Count > 0) _supplier.SelectedIndex = 0;

        SetPayMode("آجل", false);
        UpdateCashVisibility();
        OnSupplierChanged();
        RefreshLines();
    }

    private void UpdateCashVisibility()
        => _cash.Visibility = IsCash ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>نفس شكل اختيار طريقة الدفع في سند القبض: زرّين جانب بعض بدل قائمة منسدلة.</summary>
    private UIElement BuildPayMode()
    {
        _segCredit = Seg("آجل — يتضاف على حساب المورد", () => SetPayMode("آجل"));
        _segCash = Seg("نقدي من الخزنة", () => SetPayMode("نقدي"));
        var row = new UniformGrid { Rows = 1 };
        row.Children.Add(_segCredit);
        row.Children.Add(_segCash);
        UpdateSegments();
        return new Border
        {
            Background = Theme.B(0xF2, 0xF4, 0xF7), BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(4), MinWidth = 420, Child = row
        };
    }

    private static Button Seg(string text, Action click)
    {
        var b = new Button
        {
            Content = text, FontFamily = Theme.Font, FontSize = 13, BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand, Background = Brushes.Transparent, Foreground = Theme.Muted,
            Height = 32, Padding = new Thickness(12, 0, 12, 0)
        };
        b.Click += (_, _) => click();
        return b;
    }

    private void SetPayMode(string mode, bool recalc = true)
    {
        _payMode = mode;
        UpdateSegments();
        UpdateCashVisibility();
        if (recalc) Recalc();
    }

    private void UpdateSegments()
    {
        foreach (var (btn, name) in new[] { (_segCredit, "آجل"), (_segCash, "نقدي") })
        {
            if (btn == null) continue;
            var on = name == _payMode;
            btn.Background = on ? Theme.Navy : Brushes.Transparent;
            btn.Foreground = on ? Theme.White : Theme.Muted;
            btn.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
        }
    }

    private void OnSupplierChanged()
    {
        var party = _supplier.SelectedItem as Party;
        if (party == null) { _supplierHint.Text = "مفيش موردين لسه — ضيفهم من شاشة الموردين"; Recalc(); return; }
        var open = S.Treasury.OpenDocuments("Supplier", party.Id);
        var due = open.Sum(x => x.GrandTotalMinor - x.PaidTotalMinor);
        var balance = party.Balance;
        if (balance < 0) balance = -balance;
        _supplierHint.Text = balance > 0 || due > 0
            ? "إجمالي المستحق له " + Money.Text(balance) + " ج.م — منها " + Money.Text(due) + " ج.م في "
              + Ui.Count(open.Count, "فاتورة واحدة مفتوحة", "فاتورتين مفتوحتين", "فواتير مفتوحة")
            : "حسابه مظبوط — مفيش مستحقات قديمة";
        Recalc();
    }

    private void AddByBarcode()
    {
        var code = _barcode.Text.Trim();
        if (code.Length == 0) return;
        var p = S.Md.FindByCodeOrBarcode(code);
        if (p == null) { Ui.Warn("مفيش صنف بالكود أو الباركود: " + code); return; }
        AddProduct(p);
        _barcode.Text = "";
    }

    private void AddByPicker()
    {
        var p = ProductPicker.Pick(S);
        if (p != null) AddProduct(p);
    }

    private void AddProduct(Product p)
    {
        var units = S.Md.ProductUnits(p.Id).Where(u => u.FactorToBase > 1).OrderByDescending(u => u.FactorToBase).ToList();
        if (units.Count == 0)
        {
            Ui.Warn("الصنف \"" + p.Name + "\" لسه مفيش له عدد وحدات في الكرتونة.\nحدّده من شاشة الأصناف الأول.");
            return;
        }
        var carton = units[0];
        var price = carton.PurchasePriceMinor > 0
            ? carton.PurchasePriceMinor
            : Money.ToMinor(p.PurchasePrice * carton.FactorToBase);
        var existing = _lines.FirstOrDefault(l => l.Product.Id == p.Id);
        if (existing != null)
        {
            existing.Cartons += 1;
            if (existing.QtyBox != null) existing.QtyBox.Text = existing.Cartons.ToString("0.###");
            RefreshLines();
            return;
        }
        var wh = _wh.SelectedItem as Warehouse;
        _lines.Add(new BuyLine
        {
            Product = p,
            UnitId = carton.UnitId,
            UnitName = string.IsNullOrWhiteSpace(carton.UnitName) ? Carton.CartonName : carton.UnitName,
            Factor = carton.FactorToBase,
            LoadCartons = p.LoadCartons,
            Cartons = 1,
            UnitPriceMinor = price,
            OnHandBase = wh == null ? 0 : S.Inv.QtyOnHand(p.Id, wh.Id)
        });
        RefreshLines();
    }

    private void RefreshOnHand()
    {
        var wh = _wh.SelectedItem as Warehouse;
        foreach (var l in _lines) l.OnHandBase = wh == null ? 0 : S.Inv.QtyOnHand(l.Product.Id, wh.Id);
        RefreshLines();
    }

    private void RefreshLines()
    {
        _lineHost.Children.Clear();
        if (_lines.Count == 0)
            _lineHost.Children.Add(new TextBlock
            {
                Text = "لسه مفيش أصناف. اضغط \"+ إضافة صنف\" أو امسح باركود.",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(12, 18, 12, 18)
            });
        foreach (var line in _lines) _lineHost.Children.Add(BuildRow(line));
        Recalc();
    }

    private UIElement BuildRow(BuyLine line)
    {
        var g = RowGrid();

        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        name.Children.Add(new TextBlock
        {
            Text = line.Product.Name, FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
            FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis
        });
        var sub = "كود " + line.Product.Code + " · الكرتونة " + Carton.Num(line.Factor) + " " + (string.IsNullOrWhiteSpace(line.Product.BaseUnitName) ? "وحدة" : line.Product.BaseUnitName);
        if (line.LoadCartons > 0) sub += " · حمولة " + line.LoadCartons + " كرتونة";
        name.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = Theme.Muted, FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis });
        Cell(g, name, 0, false);

        Cell(g, new TextBlock
        {
            Text = Carton.Text(line.OnHandBase, line.Factor, line.Product.BaseUnitName), FontSize = 13,
            Foreground = Theme.Muted, FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis
        }, 1);

        var qtyBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var qtyRow = new StackPanel { Orientation = Orientation.Horizontal };
        line.QtyBox = new TextBox
        {
            Text = line.Cartons.ToString("0.###"), Width = 56, FontSize = 14, FontWeight = FontWeights.Bold,
            FontFamily = Theme.Font, BorderBrush = Theme.Gold, BorderThickness = new Thickness(1.2),
            Padding = new Thickness(4, 3, 4, 3), TextAlignment = TextAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var unitItems = new List<object> { Carton.CartonName };
        if (line.LoadCartons > 0) unitItems.Add(Carton.LoadName);
        line.UnitBox = new ComboBox
        {
            Width = 64, FontFamily = Theme.Font, FontSize = 11.5, BorderBrush = Theme.Line,
            ItemsSource = unitItems, SelectedIndex = 0, Margin = new Thickness(4, 0, 0, 0)
        };
        qtyRow.Children.Add(line.QtyBox);
        qtyRow.Children.Add(line.UnitBox);
        line.LoadHint = new TextBlock
        {
            FontSize = 10.5, Foreground = Theme.B(0x8A, 0x6A, 0x2F), FontWeight = FontWeights.Bold,
            FontFamily = Theme.Font, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 0)
        };
        qtyBox.Children.Add(qtyRow);
        qtyBox.Children.Add(line.LoadHint);
        Cell(g, qtyBox, 2);

        var priceBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        line.PriceBox = new TextBox
        {
            Text = Money.FromMinor(line.UnitPriceMinor).ToString("0.00"), Width = 116, FontSize = 13.5,
            FontWeight = FontWeights.Bold, FontFamily = Theme.Font, BorderBrush = Theme.Line,
            Padding = new Thickness(4, 3, 4, 3), TextAlignment = TextAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        priceBox.Children.Add(line.PriceBox);
        priceBox.Children.Add(new TextBlock { Text = "للكرتونة", FontSize = 10.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 2, 0, 0) });
        Cell(g, priceBox, 3);

        line.TotalText = new TextBlock { Text = Money.Text(line.TotalMinor), FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Theme.Text, FontFamily = Theme.Font };
        Cell(g, line.TotalText, 4);

        var remove = Ui.Link("✕", () => { _lines.Remove(line); RefreshLines(); });
        remove.Foreground = Theme.B(0xB3, 0xBE, 0xCB);
        remove.HorizontalAlignment = HorizontalAlignment.Center;
        Cell(g, remove, 5);

        line.QtyBox.TextChanged += (_, _) => ApplyQty(line);
        line.UnitBox.SelectionChanged += (_, _) => ApplyQty(line);
        line.PriceBox.TextChanged += (_, _) =>
        {
            line.UnitPriceMinor = Ui.ParseMoney(line.PriceBox.Text);
            if (line.TotalText != null) line.TotalText.Text = Money.Text(line.TotalMinor);
            Recalc();
        };
        return new Border
        {
            BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 8, 10, 8), Child = g
        };
    }

    private void ApplyQty(BuyLine line)
    {
        var n = Ui.ParseDec(line.QtyBox?.Text);
        var isLoad = line.UnitBox?.SelectedItem as string == Carton.LoadName;
        line.Cartons = isLoad ? Carton.LoadsToCartons(n, line.LoadCartons) : n;
        if (line.LoadHint != null)
        {
            if (isLoad && line.LoadCartons > 0)
            {
                line.LoadHint.Text = "= " + Carton.Num(line.Cartons) + " كرتونة";
                line.LoadHint.Visibility = Visibility.Visible;
            }
            else line.LoadHint.Visibility = Visibility.Collapsed;
        }
        if (line.TotalText != null) line.TotalText.Text = Money.Text(line.TotalMinor);
        Recalc();
    }

    private bool IsCash => _payMode == "نقدي";

    private void Recalc()
    {
        var doc = new Document();
        var lines = _lines.Select(l => new DocumentLine { Qty = l.Cartons, FactorToBase = l.Factor, UnitPriceMinor = l.UnitPriceMinor }).ToList();
        Documents.ComputeTotals(doc, lines);
        _lblTotal.Text = Money.Text(doc.GrandTotalMinor);
        var paid = IsCash ? doc.GrandTotalMinor : 0;
        _lblPaid.Text = Money.Text(paid);
        _lblRemaining.Text = Money.Text(doc.GrandTotalMinor - paid);
        var party = _supplier.SelectedItem as Party;
        var baseBalance = party == null ? 0 : Money.ToMinor(party.Balance);
        _lblBalance.Text = Money.Text(baseBalance + doc.GrandTotalMinor - paid);
        var cartons = _lines.Sum(l => l.Cartons);
        _lblCount.Text = _lines.Count + " صنف · " + Carton.Num(cartons) + " كرتونة · " + Carton.Num(_lines.Sum(l => l.QtyBase)) + " وحدة";
    }

    private void Save(bool print)
    {
        try
        {
            if (_lines.Count == 0) { Ui.Warn("ضيف صنف واحد على الأقل."); return; }
            if (_supplier.SelectedItem is not Party supplier) { Ui.Warn("اختر المورد."); return; }
            if (_wh.SelectedItem is not Warehouse wh) { Ui.Warn("اختر المخزن."); return; }
            if (IsCash && _cash.SelectedItem is not CashAccount) { Ui.Warn("اختر الخزنة اللي هيدفع منها."); return; }

            var doc = new Document
            {
                Type = "PurchaseInvoice",
                DocumentDate = Ui.Today,
                PartyType = "Supplier",
                PartyId = supplier.Id,
                WarehouseId = wh.Id,
                SupplierInvoiceNo = _supplierInv.Text.Trim(),
                Notes = _notes.Text.Trim()
            };
            var lines = _lines.Select(l => new DocumentLine
            {
                ProductId = l.Product.Id,
                ProductCode = l.Product.Code,
                ProductName = l.Product.Name,
                UnitId = l.UnitId,
                UnitName = l.UnitName,
                FactorToBase = l.Factor,
                Qty = l.Cartons,
                UnitPriceMinor = l.UnitPriceMinor,
                TaxRate = S.Settings.TaxEnabled ? l.Product.DefaultTaxRate : 0m
            }).ToList();
            Documents.ComputeTotals(doc, lines);
            doc.PaidTotalMinor = IsCash ? doc.GrandTotalMinor : 0;

            if (!Ui.Confirm("حفظ وترحيل فاتورة الشراء؟ المخزون هيزيد فوراً.")) return;
            var id = S.Docs.Save(doc, lines, true);
            var saved = S.Docs.Get(id);
            if (saved == null) { Ui.Warn("اتحفظت الفاتورة بس مش قادر أقراها."); return; }

            // الدفع النقدي بيتسجل كسند صرف على نفس الفاتورة، عشان الخزنة وحساب المورد يفضلوا مظبوطين.
            if (IsCash && _cash.SelectedItem is CashAccount cash)
            {
                S.Treasury.SavePayment(new Payment
                {
                    PaymentDate = Ui.Today,
                    Direction = "Payment",
                    PartyType = "Supplier",
                    PartyId = supplier.Id,
                    CashAccountId = cash.Id,
                    Method = "نقدي",
                    AmountMinor = saved.GrandTotalMinor,
                    Notes = "دفع فاتورة شراء " + saved.DocumentNo
                }, new List<(long, long)> { (id, saved.GrandTotalMinor) });
            }

            Ui.Info("تم ترحيل فاتورة الشراء " + saved.DocumentNo + ".");
            if (print) PrintService.Print(saved, S.Docs.Items(id), S.Settings, false);
            _lines.Clear();
            _supplierInv.Text = "";
            _notes.Text = "";
            RefreshLines();
            Shell.Refresh();
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }
}
