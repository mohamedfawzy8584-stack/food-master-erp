using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// فاتورة بيع جملة بالكرتونة: الكمية بالكرتونة أو بالحمولة، والسعر والمتاح قدام كل سطر.
/// أقل كمية للبيع كرتونة واحدة (إلا لو "البيع بالفكة" مفعّل من الإعدادات).
/// </summary>
public sealed class SalePage : PageBase
{
    public override string PageTitle => "فاتورة بيع جديدة";

    private sealed class SaleLine
    {
        public Product Product = new();
        public long UnitId;
        public string UnitName = Carton.CartonName;
        public decimal Factor = 1;
        public int LoadCartons;
        public decimal Cartons;
        public long UnitPriceMinor;
        public decimal AvailableBase;

        public decimal QtyBase => Cartons * Factor;
        public long TotalMinor => Money.ToMinor(Cartons * Money.FromMinor(UnitPriceMinor));

        // عناصر الشاشة المرتبطة بالسطر، عشان تتحدّث من غير إعادة بناء الجدول
        public TextBlock? AvailText;
        public TextBlock? TotalText;
        public TextBlock? LoadHint;
        public Border? WarnHost;
        public TextBox? QtyBox;
        public TextBox? PriceBox;
        public ComboBox? UnitBox;
    }

    private readonly List<SaleLine> _lines = new();
    private readonly ComboBox _party;
    private readonly ComboBox _wh;
    private readonly TextBox _barcode = Ui.Tb("", 170);
    private readonly TextBox _discount = Ui.Tb("0", 120);
    private readonly TextBox _notes = Ui.Tb("", 320);
    private readonly DatePicker _due = Ui.Dp(Ui.Today, 150);
    private readonly StackPanel _lineHost = new();
    private readonly TextBlock _partyHint = Ui.Muted("", 11.5);
    private readonly TextBlock _lblGrand = Ui.T("0.00", 30, true, Theme.Gold);
    private readonly TextBlock _lblSub = Ui.T("0.00", 12.5, true, Theme.White);
    private readonly TextBlock _lblDisc = Ui.T("0.00", 12.5, true, Theme.White);
    private readonly TextBlock _lblTax = Ui.T("0.00", 12.5, true, Theme.White);
    private readonly TextBlock _lblCount = Ui.T("0", 12.5, true, Theme.White);
    private readonly TextBlock _lblBalance = Ui.T("0.00", 12.5, true, Theme.White);
    private readonly Button _creditBtn;
    private readonly Button _cashBtn;
    private bool _cash;

    public SalePage(AppServices s, ShellView shell) : base(s, shell)
    {
        _party = Ui.CbRaw(Array.Empty<object>(), null, 220, "Name");
        _wh = Ui.CbRaw(Array.Empty<object>(), null, 170, "Name");
        _creditBtn = SegmentButton("آجل", true, () => SetCash(false));
        _cashBtn = SegmentButton("نقدي", false, () => SetCash(true));

        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel();
        head.Children.Add(Ui.T("فاتورة بيع", 26, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = "بيع جملة بالكرتونة: الكمية بالكرتونة أو بالحمولة للطلبات الكبيرة — والسعر والمتاح قدامك على كل سطر.",
            FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 5, 0, 12)
        });
        SetRow(head, 0);
        Children.Add(head);

        var form = BuildForm();
        SetRow(form, 1);
        Children.Add(form);

        var work = BuildWorkArea();
        work.Margin = new Thickness(0, 12, 0, 0);
        SetRow(work, 2);
        Children.Add(work);

        _party.SelectionChanged += (_, _) => OnPartyChanged();
        _wh.SelectionChanged += (_, _) => RefreshAvailability();

        LoadLookups();
        NewDoc();
    }

    // ---------------- الهيدر ----------------

    private Border BuildForm()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _party.Width = double.NaN;
        _party.HorizontalAlignment = HorizontalAlignment.Stretch;
        _party.FontSize = 14.5;
        _party.FontWeight = FontWeights.Bold;
        _party.Height = 42;

        var partyField = FieldCell("العميل", _party, _partyHint);

        _wh.Width = double.NaN;
        _wh.HorizontalAlignment = HorizontalAlignment.Stretch;
        _wh.FontSize = 14;
        _wh.Height = 42;
        var whField = FieldCell("المخزن الافتراضي للفاتورة", _wh, Ui.Muted("الفاتورة كلها بتتخصم من المخزن ده", 11.5));

        var seg = new Grid();
        seg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        seg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var segBorder = new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Height = 42, Padding = new Thickness(4)
        };
        var segGrid = new Grid();
        segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        SetColumn(_creditBtn, 0);
        SetColumn(_cashBtn, 1);
        segGrid.Children.Add(_creditBtn);
        segGrid.Children.Add(_cashBtn);
        segBorder.Child = segGrid;
        var payField = FieldCell("نوع البيع", segBorder, Ui.Muted("آجل = يتحمّل على حساب العميل", 11.5));

        Grid.SetColumn(partyField, 0);
        Grid.SetColumn(whField, 1);
        Grid.SetColumn(payField, 2);
        partyField.Margin = new Thickness(0, 0, 12, 0);
        whField.Margin = new Thickness(0, 0, 12, 0);
        grid.Children.Add(partyField);
        grid.Children.Add(whField);
        grid.Children.Add(payField);

        var details = new Expander
        {
            Margin = new Thickness(0, 12, 0, 0),
            FontFamily = Theme.Font,
            FontSize = 12.5,
            IsExpanded = false,
            Header = new TextBlock
            {
                Text = "تفاصيل أكتر  ·  خصم · ملاحظات · تاريخ استحقاق",
                FontFamily = Theme.Font, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Theme.B(0x8A, 0x6A, 0x2F)
            },
            Content = Ui.Col(
                Ui.Row(Ui.T("خصم على الفاتورة", 12, false, Theme.Muted), _discount,
                       Ui.T("تاريخ الاستحقاق", 12, false, Theme.Muted), _due),
                Ui.Row(Ui.T("ملاحظات", 12, false, Theme.Muted), _notes),
                Ui.Muted("الضريبة " + (S.Settings.TaxEnabled ? "مطبقة بنسبة " + S.Settings.DefaultTaxRate.ToString("0.##") + "%" : "غير مطبقة من الإعدادات"), 11.5))
        };
        var inner = new StackPanel();
        inner.Children.Add(grid);
        inner.Children.Add(details);

        var card = new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(16)
        };
        card.Child = inner;

        _discount.TextChanged += (_, _) => Recalc();
        return card;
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

    private Button SegmentButton(string text, bool on, Action click)
    {
        var b = new Button
        {
            Content = text, FontFamily = Theme.Font, FontSize = 14, BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand, Background = on ? Theme.Navy : Brushes.Transparent,
            Foreground = on ? Theme.White : Theme.Muted, FontWeight = on ? FontWeights.Bold : FontWeights.Normal
        };
        b.Click += (_, _) => click();
        return b;
    }

    private void SetCash(bool cash)
    {
        _cash = cash;
        Style(_creditBtn, !cash);
        Style(_cashBtn, cash);
        Recalc();
    }

    private static void Style(Button b, bool on)
    {
        b.Background = on ? Theme.Navy : Brushes.Transparent;
        b.Foreground = on ? Theme.White : Theme.Muted;
        b.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
    }

    // ---------------- منطقة البنود + الملخص ----------------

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
        var linesStack = new Grid();
        linesStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        linesStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        linesStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        linesStack.Children.Add(HeaderRow());

        var scroller = new ScrollViewer
        {
            Content = _lineHost, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        SetRow(scroller, 1);
        linesStack.Children.Add(scroller);

        var addRow = new Grid { Margin = new Thickness(4, 6, 4, 2) };
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var addBtn = Ui.Btn("+ إضافة صنف", AddByPicker, false, false, 0);
        addBtn.Background = Brushes.Transparent;
        addBtn.Foreground = Theme.B(0x8A, 0x6A, 0x2F);
        addBtn.FontWeight = FontWeights.Bold;
        addBtn.BorderThickness = new Thickness(0);
        var barcodeHint = Ui.Muted("أو امسح الباركود و اضغط Enter", 11.5);
        barcodeHint.VerticalAlignment = VerticalAlignment.Center;
        barcodeHint.HorizontalAlignment = HorizontalAlignment.Left;
        SetColumn(addBtn, 0);
        SetColumn(_barcode, 1);
        SetColumn(barcodeHint, 2);
        _barcode.Margin = new Thickness(8, 0, 8, 0);
        _barcode.KeyDown += (_, e) => { if (e.Key == Key.Enter) AddByBarcode(); };
        addRow.Children.Add(addBtn);
        addRow.Children.Add(_barcode);
        addRow.Children.Add(barcodeHint);
        SetRow(addRow, 2);
        linesStack.Children.Add(addRow);

        linesCard.Child = linesStack;
        SetColumn(linesCard, 0);
        grid.Children.Add(linesCard);

        var summary = BuildSummary();
        SetColumn(summary, 1);
        grid.Children.Add(summary);
        return grid;
    }

    private UIElement HeaderRow()
    {
        var g = RowGrid();
        AddCell(g, Ui.Muted("الصنف", 12.5), 0);
        AddCell(g, Ui.Muted("المتاح (كرتونة)", 12.5), 1);
        AddCell(g, Ui.Muted("الكمية", 12.5), 2);
        AddCell(g, Ui.Muted("سعر الكرتونة", 12.5), 3);
        AddCell(g, Ui.Muted("الإجمالي", 12.5), 4);
        return new Border
        {
            Background = Theme.B(0xF7, 0xF9, 0xFB), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 2), Child = g
        };
    }

    private static Grid RowGrid()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(152) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        return g;
    }

    private static void AddCell(Grid g, UIElement el, int col)
    {
        if (el is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Left;
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        SetColumn(el, col);
        g.Children.Add(el);
    }

    private Border BuildSummary()
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "ملخص الفاتورة", FontSize = 15, Foreground = Theme.B(0xAF, 0xC0, 0xD2), FontFamily = Theme.Font });
        stack.Children.Add(_lblGrand);
        stack.Children.Add(new TextBlock
        {
            Text = "ج.م — الصافي المستحق", FontSize = 12.5, Foreground = Theme.B(0x8F, 0xA3, 0xBA),
            FontFamily = Theme.Font, Margin = new Thickness(0, 2, 0, 12)
        });
        stack.Children.Add(SumRow("الإجمالي قبل الخصم", _lblSub));
        stack.Children.Add(SumRow("الخصم", _lblDisc));
        stack.Children.Add(SumRow("الضريبة", _lblTax));
        stack.Children.Add(new Border { Height = 1, Background = Theme.B(0x2C, 0x41, 0x59), Margin = new Thickness(0, 4, 0, 10) });
        stack.Children.Add(SumRow("عدد الأصناف", _lblCount));
        stack.Children.Add(SumRow("الرصيد بعد الفاتورة", _lblBalance));

        var save = Ui.Btn("حفظ وطباعة A5", () => Save(true), false, false, 0);
        save.Background = Theme.Gold;
        save.Foreground = Theme.Navy;
        save.FontWeight = FontWeights.Bold;
        save.FontSize = 15;
        save.Height = 42;
        save.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(save);

        var saveOnly = Ui.Btn("حفظ فقط", () => Save(false), false, false, 0);
        saveOnly.Background = Brushes.Transparent;
        saveOnly.Foreground = Theme.White;
        saveOnly.BorderBrush = Theme.B(0x3C, 0x55, 0x70);
        saveOnly.Height = 38;
        saveOnly.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(saveOnly);

        var draft = Ui.Link("حفظ كمسودة (من غير خصم مخزون)", () => SaveDraft());
        draft.Foreground = Theme.B(0x8F, 0xA3, 0xBA);
        draft.FontSize = 12;
        draft.HorizontalAlignment = HorizontalAlignment.Center;
        draft.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(draft);

        var cancel = Ui.Link("إلغاء الفاتورة", () =>
        {
            if (_lines.Count > 0 && !Ui.Confirm("تلغي الفاتورة اللي بتكتبها؟ اللي فيها هيتشال.")) return;
            NewDoc();
        });
        cancel.Foreground = Theme.B(0x8F, 0xA3, 0xBA);
        cancel.FontSize = 12.5;
        cancel.HorizontalAlignment = HorizontalAlignment.Center;
        cancel.Margin = new Thickness(0, 6, 0, 0);
        stack.Children.Add(cancel);

        stack.Children.Add(new TextBlock
        {
            Text = "المخزون هيتخصم فور الحفظ — بالكرتونة والفكة",
            FontSize = 11.5, Foreground = Theme.B(0x7F, 0x93, 0xA9), FontFamily = Theme.Font,
            Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap
        });

        return new Border
        {
            Background = Theme.Navy, CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 16, 20, 14),
            Child = stack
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

    // ---------------- البيانات ----------------

    private void LoadLookups()
    {
        var whs = S.Md.Warehouses(true);
        _wh.Items.Clear();
        foreach (var w in whs) _wh.Items.Add(w);
        if (_wh.Items.Count > 0) _wh.SelectedIndex = 0;

        _party.Items.Clear();
        foreach (var p in S.Md.Parties("Customer", null, true)) _party.Items.Add(p);
        if (_party.Items.Count > 0) _party.SelectedIndex = 0;
        OnPartyChanged();
    }

    private void OnPartyChanged()
    {
        var party = _party.SelectedItem as Party;
        if (party == null) { _partyHint.Text = "مفيش عملاء لسه — ضيفهم من شاشة العملاء"; return; }
        var open = S.Treasury.OpenDocuments("Customer", party.Id);
        var due = open.Sum(x => x.GrandTotalMinor - x.PaidTotalMinor);
        _partyHint.Text = due > 0
            ? "عليه آجل " + Money.Text(due) + " ج.م — " + open.Count + " فاتورة مفتوحة"
            : "حسابه مظبوط — مفيش آجل مفتوح";
        Recalc();
    }

    private void NewDoc()
    {
        _lines.Clear();
        _discount.Text = "0";
        _notes.Text = "";
        _due.SelectedDate = DateTime.Today;
        SetCash(false);
        RefreshLines();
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
            Ui.Warn("الصنف \"" + p.Name + "\" لسه مفيش له عدد وحدات في الكرتونة.\nحدّده من شاشة الأصناف الأول، وبعدها تبيع بالكرتونة.");
            return;
        }
        var carton = units[0];
        var price = carton.SalePriceMinor > 0
            ? carton.SalePriceMinor
            : Money.ToMinor(p.RetailPriceMinor / 100m * carton.FactorToBase);

        var existing = _lines.FirstOrDefault(l => l.Product.Id == p.Id && l.UnitId == carton.UnitId);
        if (existing != null)
        {
            existing.Cartons += 1;
            if (existing.QtyBox != null) existing.QtyBox.Text = existing.Cartons.ToString("0.###");
            RefreshLines();
            return;
        }

        var wh = _wh.SelectedItem as Warehouse;
        _lines.Add(new SaleLine
        {
            Product = p,
            UnitId = carton.UnitId,
            UnitName = string.IsNullOrWhiteSpace(carton.UnitName) ? Carton.CartonName : carton.UnitName,
            Factor = carton.FactorToBase,
            LoadCartons = p.LoadCartons,
            Cartons = 1,
            UnitPriceMinor = price,
            AvailableBase = wh == null ? 0 : S.Inv.QtyOnHand(p.Id, wh.Id)
        });
        RefreshLines();
    }

    private void RefreshAvailability()
    {
        var wh = _wh.SelectedItem as Warehouse;
        foreach (var l in _lines)
        {
            l.AvailableBase = wh == null ? 0 : S.Inv.QtyOnHand(l.Product.Id, wh.Id);
            UpdateRow(l);
        }
        Recalc();
    }

    private void RefreshLines()
    {
        _lineHost.Children.Clear();
        if (_lines.Count == 0)
        {
            _lineHost.Children.Add(new TextBlock
            {
                Text = "لسه مفيش أصناف. اضغط \"+ إضافة صنف\" أو امسح باركود.",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(12, 18, 12, 18)
            });
        }
        foreach (var line in _lines) _lineHost.Children.Add(BuildRow(line));
        Recalc();
    }

    private UIElement BuildRow(SaleLine line)
    {
        var g = RowGrid();

        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        name.Children.Add(new TextBlock
        {
            Text = line.Product.Name, FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
            FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis
        });
        var sub = "كود " + line.Product.Code;
        if (line.Factor > 1) sub += " · الكرتونة " + Carton.Num(line.Factor) + " " + BaseUnitName(line.Product);
        if (line.LoadCartons > 0) sub += " · الحمولة " + line.LoadCartons + " كرتونة";
        name.Children.Add(new TextBlock
        {
            Text = sub, FontSize = 11.5, Foreground = Theme.Muted, FontFamily = Theme.Font,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        AddCell(g, name, 0);

        line.AvailText = new TextBlock
        {
            FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = Theme.Text, FontFamily = Theme.Font,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        AddCell(g, line.AvailText, 1);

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
        AddCell(g, qtyBox, 2);

        var priceBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        line.PriceBox = new TextBox
        {
            Text = Money.FromMinor(line.UnitPriceMinor).ToString("0.00"), Width = 96, FontSize = 13.5,
            FontWeight = FontWeights.Bold, FontFamily = Theme.Font, BorderBrush = Theme.Line,
            Padding = new Thickness(4, 3, 4, 3), TextAlignment = TextAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        priceBox.Children.Add(line.PriceBox);
        priceBox.Children.Add(new TextBlock
        {
            Text = "للكرتونة", FontSize = 10.5, Foreground = Theme.Muted, FontFamily = Theme.Font,
            Margin = new Thickness(0, 2, 0, 0)
        });
        AddCell(g, priceBox, 3);

        line.TotalText = new TextBlock
        {
            FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Theme.Text, FontFamily = Theme.Font
        };
        AddCell(g, line.TotalText, 4);

        var remove = Ui.Link("✕", () =>
        {
            _lines.Remove(line);
            RefreshLines();
        });
        remove.Foreground = Theme.B(0xB3, 0xBE, 0xCB);
        remove.HorizontalAlignment = HorizontalAlignment.Center;
        AddCell(g, remove, 5);

        var rowBorder = new Border
        {
            BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 8, 10, 8), Child = g
        };

        line.WarnHost = new Border
        {
            Background = Theme.B(0xFB, 0xF7, 0xEE), BorderBrush = Theme.B(0xE8, 0xD9, 0xB8),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(6, 6, 6, 8),
            Visibility = Visibility.Collapsed
        };

        var host = new StackPanel();
        host.Children.Add(rowBorder);
        host.Children.Add(line.WarnHost);

        line.QtyBox.TextChanged += (_, _) => { ApplyQty(line); };
        line.UnitBox.SelectionChanged += (_, _) => { ApplyQty(line); };
        line.PriceBox.TextChanged += (_, _) =>
        {
            line.UnitPriceMinor = Ui.ParseMoney(line.PriceBox.Text);
            UpdateRow(line);
            Recalc();
        };
        UpdateRow(line);
        return host;
    }

    private void ApplyQty(SaleLine line)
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
        UpdateRow(line);
        Recalc();
    }

    private void UpdateRow(SaleLine line)
    {
        if (line.AvailText != null)
        {
            line.AvailText.Text = Carton.Text(line.AvailableBase, line.Factor, BaseUnitName(line.Product));
            line.AvailText.Foreground = line.QtyBase > line.AvailableBase ? Theme.Red : Theme.Text;
        }
        if (line.TotalText != null) line.TotalText.Text = Money.Text(line.TotalMinor);
        BuildWarning(line);
    }

    private void BuildWarning(SaleLine line)
    {
        if (line.WarnHost == null) return;
        if (line.QtyBase <= line.AvailableBase || line.Cartons <= 0)
        {
            line.WarnHost.Visibility = Visibility.Collapsed;
            line.WarnHost.Child = null;
            return;
        }
        var short_ = line.QtyBase - line.AvailableBase;
        var whole = Math.Floor(line.AvailableBase / line.Factor);
        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = line.Product.Name + ": المتاح " + Carton.Text(line.AvailableBase, line.Factor, BaseUnitName(line.Product))
                   + "، والمطلوب " + Carton.Num(line.Cartons) + " كرتونة — ناقص "
                   + Carton.Text(short_, line.Factor, BaseUnitName(line.Product)) + ".",
            FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Theme.B(0x8A, 0x6A, 0x2F),
            FontFamily = Theme.Font, TextWrapping = TextWrapping.Wrap
        });
        var where = WhereElse(line.Product.Id);
        text.Children.Add(new TextBlock
        {
            Text = where ?? "مفيش رصيد في مخزن تاني — اعمل فاتورة شراء الأول أو نزّل الكمية.",
            FontSize = 12, Foreground = Theme.B(0x9A, 0x83, 0x55), FontFamily = Theme.Font,
            Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap
        });

        var btn = Ui.Btn("خليها " + Carton.Num(whole) + " كرتونة", () =>
        {
            if (whole <= 0) { Ui.Warn("المتاح أقل من كرتونة كاملة في المخزن ده."); return; }
            line.Cartons = whole;
            if (line.QtyBox != null) line.QtyBox.Text = whole.ToString("0");
            if (line.UnitBox != null) line.UnitBox.SelectedIndex = 0;
            UpdateRow(line);
            Recalc();
        }, false, false, 150);
        btn.Background = Theme.Gold;
        btn.Foreground = Theme.Navy;
        btn.FontWeight = FontWeights.Bold;
        btn.IsEnabled = whole > 0;
        btn.Margin = new Thickness(0, 6, 0, 0);
        btn.HorizontalAlignment = HorizontalAlignment.Left;
        text.Children.Add(btn);

        line.WarnHost.Child = text;
        line.WarnHost.Visibility = Visibility.Visible;
    }

    /// <summary>لو الصنف ناقص، بندوّر عليه في المخازن التانية ونقول للمستخدم فين.</summary>
    private string? WhereElse(long productId)
    {
        var current = (_wh.SelectedItem as Warehouse)?.Id ?? 0;
        var best = S.Inv.Balances(null, null, false, false)
            .Where(r => r.ProductId == productId && r.WarehouseId != current && r.QtyBase > 0)
            .OrderByDescending(r => r.QtyBase)
            .FirstOrDefault();
        return best == null ? null : "الناقص موجود في: " + best.WarehouseName + " (" + best.CartonQtyText + ")";
    }

    private static string BaseUnitName(Product p)
        => string.IsNullOrWhiteSpace(p.BaseUnitName) ? "وحدة" : p.BaseUnitName;

    private void Recalc()
    {
        var doc = new Document { InvoiceDiscountMinor = Ui.ParseMoney(_discount.Text) };
        var lines = _lines.Select(l => new DocumentLine { Qty = l.Cartons, FactorToBase = l.Factor, UnitPriceMinor = l.UnitPriceMinor }).ToList();
        Documents.ComputeTotals(doc, lines);
        _lblSub.Text = Money.Text(doc.SubtotalMinor);
        _lblDisc.Text = Money.Text(doc.DiscountTotalMinor);
        _lblTax.Text = S.Settings.TaxEnabled ? Money.Text(doc.TaxTotalMinor) : "0.00";
        _lblGrand.Text = Money.Text(doc.GrandTotalMinor);

        var cartons = _lines.Sum(l => l.Cartons);
        var units = _lines.Sum(l => l.QtyBase);
        _lblCount.Text = _lines.Count + " · " + Carton.Num(cartons) + " كرتونة · " + Carton.Num(units) + " وحدة";

        var party = _party.SelectedItem as Party;
        var baseBalance = party == null ? 0 : Money.ToMinor(party.Balance);
        _lblBalance.Text = Money.Text(baseBalance + (_cash ? 0 : doc.GrandTotalMinor));
    }

    // ---------------- الحفظ ----------------

    private Document BuildDoc(out List<DocumentLine> lines)
    {
        var party = _party.SelectedItem as Party;
        var wh = _wh.SelectedItem as Warehouse;
        var doc = new Document
        {
            Type = "SalesInvoice",
            DocumentDate = Ui.Today,
            PartyType = "Customer",
            PartyId = party?.Id,
            WarehouseId = wh?.Id ?? 0,
            InvoiceDiscountMinor = Ui.ParseMoney(_discount.Text),
            Notes = _notes.Text,
            DueDate = _due.SelectedDate?.ToString("yyyy-MM-dd") ?? ""
        };
        lines = _lines.Select(l => new DocumentLine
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
        doc.PaidTotalMinor = _cash ? doc.GrandTotalMinor : 0;
        return doc;
    }

    private void SaveDraft()
    {
        try
        {
            if (_lines.Count == 0) { Ui.Warn("ضيف صنف واحد على الأقل."); return; }
            var doc = BuildDoc(out var lines);
            var id = S.Docs.Save(doc, lines, false);
            Ui.Info("اتحفظت مسودة " + (S.Docs.Get(id)?.DocumentNo ?? "") + ". مش هتخصم مخزون لحد ما ترحّلها.");
            NewDoc();
            Shell.Refresh();
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }

    private void Save(bool print)
    {
        try
        {
            if (_lines.Count == 0) { Ui.Warn("ضيف صنف واحد على الأقل."); return; }
            if (_wh.SelectedItem is not Warehouse) { Ui.Warn("اختر المخزن الأول."); return; }
            var doc = BuildDoc(out var lines);
            var party = _party.SelectedItem as Party;
            if (party != null)
            {
                var warn = S.Docs.CreditLimitWarning("Customer", party.Id, doc.GrandTotalMinor);
                if (warn != null && !Ui.Confirm(warn)) return;
            }
            if (!Ui.Confirm("حفظ وترحيل الفاتورة؟ المخزون هيتخصم فوراً.")) return;
            var id = S.Docs.Save(doc, lines, true);
            var saved = S.Docs.Get(id);
            if (saved == null) { Ui.Warn("اتحفظت الفاتورة بس مش قادر أقراها."); return; }

            // البيع النقدي بيتسجل كسند قبض على نفس الفاتورة، عشان الخزنة وحساب العميل يفضلوا مظبوطين.
            if (_cash)
            {
                var cashAccount = S.Treasury.CashAccounts(true).FirstOrDefault();
                if (cashAccount != null)
                    S.Treasury.SavePayment(new Payment
                    {
                        PaymentDate = Ui.Today, Direction = "Receipt", PartyType = "Customer",
                        PartyId = saved.PartyId, CashAccountId = cashAccount.Id, Method = "نقدي",
                        AmountMinor = saved.GrandTotalMinor, Notes = "تحصيل نقدي فاتورة " + saved.DocumentNo
                    }, new List<(long, long)> { (id, saved.GrandTotalMinor) });
            }

            Ui.Info("تم ترحيل الفاتورة " + saved.DocumentNo + ".");
            if (print) new A5PreviewWindow(S, saved, S.Docs.Items(id)).ShowDialog();
            NewDoc();
            Shell.Refresh();
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }
}
