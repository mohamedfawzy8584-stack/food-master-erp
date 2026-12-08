using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui;

public static class Ui
{
    public static TextBlock T(string text, double size = 13, bool bold = false, Brush? fg = null)
        => new()
        {
            Text = text, FontSize = size, FontFamily = Theme.Font,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = fg ?? Theme.Text, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };

    public static TextBlock Muted(string text, double size = 11) => T(text, size, false, Theme.Muted);

    public static Border Card(UIElement content, string? title = null, double pad = 12)
    {
        var stack = new StackPanel();
        if (!string.IsNullOrEmpty(title))
        {
            stack.Children.Add(new Border
            {
                Background = Theme.Navy,
                CornerRadius = new CornerRadius(10, 10, 0, 0),
                Padding = new Thickness(12, 7, 12, 7),
                Child = T(title, 12.5, true, Theme.White)
            });
        }
        stack.Children.Add(new Border { Padding = new Thickness(pad), Child = content, Background = Theme.White });
        return new Border
        {
            Background = Theme.White,
            CornerRadius = new CornerRadius(10),
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            Child = stack,
            Margin = new Thickness(0, 0, 0, 10)
        };
    }

    public static StackPanel Col(params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Vertical };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static StackPanel Row(params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static Button Btn(string text, Action click, bool primary = false, bool danger = false, double width = 0)
    {
        var b = new Button
        {
            Content = text,
            Padding = new Thickness(14, 7, 14, 7),
            Margin = new Thickness(0, 0, 6, 0),
            Background = danger ? Theme.Red : primary ? Theme.Gold : Theme.Navy,
            Foreground = primary ? Theme.Navy : Theme.White,
            BorderThickness = new Thickness(0),
            FontFamily = Theme.Font,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Cursor = System.Windows.Input.Cursors.Hand,
            MinWidth = 90
        };
        if (width > 0) b.Width = width;
        b.Click += (_, _) =>
        {
            try { click(); }
            catch (AppException ex) { Warn(ex.Message); }
            catch (Exception ex) { Warn("حدث خطأ غير متوقع: " + ex.Message); }
        };
        return b;
    }

    public static Button Link(string text, Action click)
    {
        var b = new Button
        {
            Content = text, Background = Brushes.Transparent, Foreground = Theme.Navy,
            BorderThickness = new Thickness(0), FontFamily = Theme.Font, FontSize = 12,
            Padding = new Thickness(4, 2, 4, 2), Cursor = System.Windows.Input.Cursors.Hand
        };
        b.Click += (_, _) => { try { click(); } catch (AppException ex) { Warn(ex.Message); } catch (Exception ex) { Warn(ex.Message); } };
        return b;
    }

    /// <summary>مربع نص بتلميح ظاهر — عشان يبان مربع بحث مش مستطيل أبيض فاضي.</summary>
    public static Grid Hint(TextBox box, string text, double marginRight = 12)
    {
        var hint = new TextBlock
        {
            Text = text, FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), IsHitTestVisible = false
        };
        void Sync() => hint.Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Visible : Visibility.Collapsed;
        box.TextChanged += (_, _) => Sync();
        Sync();
        box.Margin = new Thickness(0, 0, marginRight, 0);
        var g = new Grid { Margin = new Thickness(0) };
        g.Children.Add(box);
        g.Children.Add(hint);
        return g;
    }

    public static TextBox Tb(string? text = null, double width = 180, bool readOnly = false)
        => new()
        {
            Text = text ?? "", Width = width, Padding = new Thickness(7, 5, 7, 5),
            FontFamily = Theme.Font, FontSize = 12.5, BorderBrush = Theme.Line,
            IsReadOnly = readOnly, Background = readOnly ? Theme.Bg : Theme.White,
            VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
        };

    public static ComboBox CbRaw(IEnumerable<object> items, object? selected = null, double width = 180, string displayPath = "")
    {
        var c = new ComboBox
        {
            Width = width, Padding = new Thickness(6, 4, 6, 4), FontFamily = Theme.Font, FontSize = 12.5,
            BorderBrush = Theme.Line, Margin = new Thickness(0, 0, 8, 0)
        };
        if (!string.IsNullOrEmpty(displayPath)) c.DisplayMemberPath = displayPath;
        foreach (var i in items) c.Items.Add(i);
        if (selected != null) c.SelectedItem = selected;
        else if (c.Items.Count > 0) c.SelectedIndex = 0;
        return c;
    }

    public static DatePicker Dp(string date, double width = 140)
    {
        var d = new DatePicker { Width = width, Margin = new Thickness(0, 0, 8, 0), FontFamily = Theme.Font };
        if (DateTime.TryParse(date, out var dt)) d.SelectedDate = dt;
        else d.SelectedDate = DateTime.Today;
        // قالب التاريخ الافتراضي بيرسم أيقونة تقويم بتطلع أرقام غريبة مع الخط العربي فوق التاريخ،
        // فبنستبدلها بسهم صغير ونظبط مساحة النص.
        d.Loaded += (_, _) => CleanDatePicker(d);
        return d;
    }

    /// <summary>
    /// قالب منتقي التاريخ الافتراضي بيرسم أيقونة تقويم فيها رقم "15" فوق التاريخ.
    /// بنستبدل زر التقويم بسهم صغير، وبنظبط مساحة النص. الدالة بتتنادى من النافذة ومن هارنس اللقطات
    /// عشان الشكل يبقى واحد في الاتنين.
    /// </summary>
    public static void CleanDatePicker(DatePicker d)
    {
        try
        {
            if (d.Template?.FindName("PART_Button", d) is Button b)
            {
                var content = new FrameworkElementFactory(typeof(ContentPresenter));
                content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                b.Content = new TextBlock
                {
                    Text = "▾", FontSize = 11, Foreground = Theme.Muted, FontFamily = Theme.Font,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
                b.Template = new ControlTemplate(typeof(Button)) { VisualTree = content };
                b.Width = 22;
            }
            if (d.Template?.FindName("PART_TextBox", d) is DatePickerTextBox tb)
            {
                tb.Padding = new Thickness(8, 0, 0, 0);
                tb.VerticalContentAlignment = VerticalAlignment.Center;
                tb.FontFamily = Theme.Font;
            }
        }
        catch { /* لو القالب اتغيّر في إصدار ويندوز تاني، منكسرش الشاشة */ }
    }

    public static FrameworkElement Field(string label, UIElement input, double labelWidth = 90)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var t = T(label, 12, false, Theme.Muted);
        t.Margin = new Thickness(0, 0, 6, 0);
        System.Windows.Controls.Grid.SetColumn(t, 0);
        System.Windows.Controls.Grid.SetColumn(input, 1);
        g.Children.Add(t);
        g.Children.Add(input);
        return g;
    }

    public static CheckBox Chk(string text, bool value = false)
        => new() { Content = text, IsChecked = value, FontFamily = Theme.Font, FontSize = 12.5, Margin = new Thickness(0, 0, 12, 8), Foreground = Theme.Text };

    /// <summary>توزيع أعمدة الجدول على العرض المتاح: الأعمدة الثابتة تتقلّص بالتناسب، والنجمة تاخد الباقي</summary>
    static void FitColumns(DataGrid g, List<(DataGridColumn Col, double Declared)> fixedCols, List<DataGridColumn> starCols, double avail)
    {
        if (avail <= 0 || fixedCols.Count == 0) return;
        // عمود النجمة بيمتص شريط التمرير الرأسي والحدود. لو مفيش عمود نجمة، لازم نسيب مساحة،
        // وإلا مجموع الأعمدة يساوي العرض بالظبط ويطلع شريط تمرير أفقي (حركة المخزون على 1024)
        if (starCols.Count == 0) avail -= 26;
        if (avail <= 0) return;
        var starFloor = starCols.Sum(c => c.MinWidth);
        var fixedFloor = fixedCols.Sum(f => f.Col.MinWidth);
        var declared = fixedCols.Sum(f => f.Declared);
        double ratio;
        if (declared + starFloor <= avail) ratio = 1;                       // كله داخل زي ما هو
        else if (fixedFloor + starFloor >= avail) ratio = 0;                // مفيش مساحة: الكل على حده الأدنى
        else ratio = (avail - starFloor - fixedFloor) / (declared - fixedFloor);
        foreach (var (col, w) in fixedCols)
            col.Width = new DataGridLength(col.MinWidth + (w - col.MinWidth) * Math.Max(0, Math.Min(1, ratio)));
        FitHeaderHeight(g, avail, fixedCols);
    }

    // ارتفاع صف العناوين على قد محتواه: 32 لما كل العناوين سطر واحد (زي 1366)،
    // وبيكبر بس لما عنوان فعلاً بيلتف على سطرين (زي 1024)
    static void FitHeaderHeight(DataGrid g, double avail, List<(DataGridColumn Col, double Declared)> fixedCols)
    {
        var fixedWidth = fixedCols.Sum(f => f.Col.Width.DisplayValue);
        double tallest = 0;
        foreach (var col in g.Columns)
        {
            var text = col.Header?.ToString();
            if (string.IsNullOrEmpty(text)) continue;
            var w = col.Width.IsStar ? Math.Max(col.MinWidth, avail - fixedWidth) : col.Width.DisplayValue;
            var tb = new TextBlock
            {
                Text = text, FontSize = 11.5, FontFamily = Theme.Font, FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap, MaxWidth = Math.Max(40, w - 14)
            };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            tallest = Math.Max(tallest, tb.DesiredSize.Height);
        }
        if (tallest <= 0) return;
        g.ColumnHeaderHeight = Math.Max(32, Math.Min(52, Math.Ceiling(tallest) + 12));
    }

    /// <summary>عرض عنوان العمود بالخط الفعلي، بنقيسه مش بنخمنه</summary>
    static double HeaderWidth(string text)
        => new FormattedText(text ?? "", CultureInfo.CurrentUICulture, FlowDirection.RightToLeft,
            new Typeface(Theme.Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
            12, Brushes.Black, 1.0).Width;

    public static DataGrid Grid<T>(IEnumerable<T> items, params (string Header, string Path, double Width)[] cols)
    {
        var g = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HorizontalGridLinesBrush = Theme.Line,
            RowBackground = Theme.White,
            AlternatingRowBackground = Theme.Bg,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            FontFamily = Theme.Font,
            FontSize = 12,
            RowHeight = 28,
            EnableRowVirtualization = false,
            SelectionMode = DataGridSelectionMode.Single,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            Background = Theme.White,
            ColumnHeaderHeight = 32
        };
        g.ColumnHeaderStyle = new Style(typeof(DataGridColumnHeader));
        g.ColumnHeaderStyle.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Navy));
        g.ColumnHeaderStyle.Setters.Add(new Setter(Control.ForegroundProperty, Theme.White));
        g.ColumnHeaderStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        g.ColumnHeaderStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6)));
        g.ColumnHeaderStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
        // العنوان بيلتف على سطرين بدل ما يتقص لما العمود يضيق على 1024
        var headerTemplate = new DataTemplate();
        var headerText = new FrameworkElementFactory(typeof(TextBlock));
        headerText.SetBinding(TextBlock.TextProperty, new Binding());
        headerText.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        headerText.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
        headerText.SetValue(TextBlock.FontSizeProperty, 11.5);
        headerText.SetValue(TextBlock.FontFamilyProperty, Theme.Font);
        headerText.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        headerText.SetValue(TextBlock.ForegroundProperty, Theme.White);
        headerTemplate.VisualTree = headerText;
        g.ColumnHeaderStyle.Setters.Add(new Setter(ContentControl.ContentTemplateProperty, headerTemplate));
        g.ColumnHeaderHeight = 32;
        g.ColumnHeaderStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));

        var cellStyle = new Style(typeof(DataGridCell));
        cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        cellStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4, 2, 4, 2)));

        // قاعدة: مفيش عمود ينضغط لصفر. العمود النصي (النجمة) له حد أدنى، والباقي بحدوده
        g.MinColumnWidth = 64;
        var fixedCols = new List<(DataGridColumn Col, double Declared)>();
        var starCols = new List<DataGridColumn>();
        foreach (var (header, path, width) in cols)
        {
            var col = new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(path),
                Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star),
                CellStyle = cellStyle
            };
            // الحد الأدنى للعمود النصي = عرض عنوانه نفسه، فمستحيل ينضغط لعنوان ناقص،
            // وفي نفس الوقت مجموع الأعمدة بيسع الشاشة 1024 من غير شريط تمرير أفقي
            // الحد الأدنى يسمح للعنوان يلتف على سطرين، فمستحيل يتقص، ومجموع الأعمدة بيسع 1024
            var floor = Math.Max(56, HeaderWidth(header) / 2 + 20);
            col.MinWidth = width > 0 ? Math.Min(Math.Max(64, floor), Math.Max(64, width)) : Math.Max(56, floor);
            g.Columns.Add(col);
            if (width > 0) fixedCols.Add((col, width)); else starCols.Add(col);
        }
        // على 1024 مجموع الأعمدة الثابتة كان بيعدّي عرض الشاشة فيطلع شريط تمرير أفقي.
        // بنقلّص الأعمدة الثابتة بالتناسب لحد ما تدخل، ومش بتنزل أبداً تحت حد عنوانها.
        var lastFitWidth = -1.0;
        g.SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Width - lastFitWidth) < 1) return;   // نفس العرض: مفيش داعي نعيد الحساب
            lastFitWidth = e.NewSize.Width;
            FitColumns(g, fixedCols, starCols, e.NewSize.Width);
        };
        g.ItemsSource = items;
        return g;
    }

    /// <summary>عمود نص طويل بيلتف على أكتر من سطر وارتفاع الصف على قد محتواه (تفاصيل سجل التدقيق).</summary>
    public static void WrapColumn(DataGrid g, string header, string path, double minWidth = 180)
    {
        var dt = new DataTemplate();
        var tb = new FrameworkElementFactory(typeof(TextBlock));
        tb.SetBinding(TextBlock.TextProperty, new Binding(path));
        tb.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        tb.SetValue(TextBlock.FontFamilyProperty, Theme.Font);
        tb.SetValue(TextBlock.FontSizeProperty, 12);
        tb.SetValue(TextBlock.ForegroundProperty, Theme.Text);
        tb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        // ارتفاع ثابت للنص كمان: أي قياس بيعتمد على المحتوى هنا بيعمل حلقة
        tb.SetValue(FrameworkElement.HeightProperty, 32.0);
        tb.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 2, 2, 2));
        dt.VisualTree = tb;
        g.Columns.Add(new DataGridTemplateColumn
        {
            Header = header, CellTemplate = dt, MinWidth = minWidth,
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        // ارتفاع ثابت لسطرين: الارتفاع التلقائي مع عمود بيلتف بيعمل حلقة قياس بتعلّق الشاشة
        g.RowHeight = 36;
    }

    public static T? Selected<T>(DataGrid? grid) where T : class => grid?.SelectedItem as T;

    public static Border Kpi(string title, string value, Brush? accent = null, string? hint = null)
    {
        var stack = new StackPanel();
        stack.Children.Add(T(title, 11.5, false, Theme.Muted));
        stack.Children.Add(T(value, 20, true, accent ?? Theme.Text));
        if (!string.IsNullOrEmpty(hint)) stack.Children.Add(T(hint, 10.5, false, Theme.Muted));
        return new Border
        {
            Background = Theme.White,
            CornerRadius = new CornerRadius(10),
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 10, 10),
            MinWidth = 160,
            Child = stack
        };
    }

    // مجموعة فلتر واحدة: العنوان والكنترول وأي زر تابع بيتحركوا كوحدة واحدة،
    // فالالتفاف بينقل المجموعة كلها لسطر جديد ومستحيل يفرّق عنوان عن كنتروله
    public static StackPanel Group(params UIElement[] parts)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 4) };
        foreach (var part in parts) if (part != null) sp.Children.Add(part);
        return sp;
    }

    // صف أدوات بيلتف: كل مجموعة بتتنقل كلها لسطر جديد والسطور بتفضل ملزوقة على اليمين
    public static WrapPanel Strip(params UIElement[] parts)
    {
        var w = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            FlowDirection = FlowDirection.RightToLeft,
            VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var part in parts) if (part != null) w.Children.Add(part);
        return w;
    }

    public static Border PageHeader(string title, string? subtitle = null, UIElement? actions = null)
    {
        var stack = new StackPanel();
        stack.Children.Add(T(title, 19, true, Theme.Navy));
        if (!string.IsNullOrEmpty(subtitle)) stack.Children.Add(T(subtitle, 11.5, false, Theme.Muted));
        var grid = new System.Windows.Controls.Grid();
        // عمود العنوان له حد أدنى: على شاشة 1024 كان بيتملّي صفر والعنوان يختفي والكارت ينزل بره الشاشة
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 260 });
        // عمود الفلاتر: عرضه على قد محتواه (عشان على 1366 يفضل سطر واحد)،
        // ومحدود بعرض الشاشة المتاح (عشان على 1024 يلتف بدل ما يتقص)
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        System.Windows.Controls.Grid.SetColumn(stack, 0);
        grid.Children.Add(stack);
        if (actions != null)
        {
            // الفلاتر تلتف على سطرين بدل ما تزق العنوان بره الشاشة
            var wrap = actions as System.Windows.Controls.WrapPanel ?? new System.Windows.Controls.WrapPanel
            {
                Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right, FlowDirection = FlowDirection.RightToLeft
            };
            // سقف عرض الفلاتر = عرض الهيدر ناقص الحد الأدنى للعنوان، بيتحدث مع تغيّر حجم الشاشة
            grid.SizeChanged += (_, e) => wrap.MaxWidth = Math.Max(240, e.NewSize.Width - 272);
            // صف الأدوات لازم يدخل كـUi.Strip عناصره مجموعات كاملة.
            // نقل أطفال StackPanel واحد واحد كان بيفصل العنوان عن كنتروله، فاتشال خالص.
            if (!ReferenceEquals(wrap, actions)) wrap.Children.Add(actions);
            // عمود الفلاتر لو أخد عرضه الكامل مش بيلتف، بيمتد بره الشاشة ويتقص (زر بحث كان بيتقص على 1024)
            grid.SizeChanged += (_, e) => wrap.MaxWidth = Math.Max(180, e.NewSize.Width - 268);
            System.Windows.Controls.Grid.SetColumn(wrap, 1);
            grid.Children.Add(wrap);
        }
        return new Border { Margin = new Thickness(0, 0, 0, 10), Child = grid };
    }

    public static FrameworkElement Spacer(double width = 8)
        => new Border { Width = width, Height = 1 };

    public static void Warn(string message)
        => MessageBox.Show(message, "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, MessageBoxOptions.RtlReading);

    public static void Info(string message)
        => MessageBox.Show(message, "معلومة", MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.OK, MessageBoxOptions.RtlReading);

    public static bool Confirm(string message, string title = "تأكيد")
        => MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, MessageBoxOptions.RtlReading) == MessageBoxResult.Yes;

    public static string? AskText(string message, string title = "سبب")
    {
        var win = new Window
        {
            Title = title, Width = 460, Height = 210, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            FlowDirection = FlowDirection.RightToLeft, Background = Theme.Bg, ResizeMode = ResizeMode.NoResize
        };
        var tb = new TextBox { Height = 60, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, FontFamily = Theme.Font, Padding = new Thickness(6) };
        string? result = null;
        var ok = Btn("تأكيد", () => { result = tb.Text; win.Close(); }, true);
        var cancel = Btn("إلغاء", () => win.Close());
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(T(message, 12.5));
        panel.Children.Add(tb);
        panel.Children.Add(Row(ok, cancel));
        win.Content = panel;
        win.ShowDialog();
        return result;
    }

    public static bool EditDialog(string title, UIElement body, Action onOk, double width = 560, double height = 560)
    {
        var win = new Window
        {
            Title = title, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            FlowDirection = FlowDirection.RightToLeft, Background = Theme.Bg
        };
        var ok = false;
        var save = Btn("حفظ", () =>
        {
            try { onOk(); ok = true; win.Close(); }
            catch (AppException ex) { Warn(ex.Message); }
            catch (Exception ex) { Warn("تعذر الحفظ: " + ex.Message); }
        }, true);
        var cancel = Btn("إلغاء", () => win.Close());
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(14) };
        var root = new DockPanel();
        var buttons = new Border
        {
            Background = Theme.White, Padding = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0),
            Child = Row(save, cancel)
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(scroll);
        win.Content = root;
        win.ShowDialog();
        return ok;
    }

    public static decimal ParseDec(string? text, decimal fallback = 0m)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var sb = new System.Text.StringBuilder();
        foreach (var ch in text.Trim())
        {
            if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
            else if (ch >= '۰' && ch <= '۹') sb.Append((char)('0' + (ch - '۰')));
            else if (ch == '٫' || ch == ',') sb.Append('.');
            else sb.Append(ch);
        }
        var cleaned = sb.ToString().Replace(" ", "");
        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : fallback;
    }

    public static long ParseMoney(string? text) => Money.ToMinor(ParseDec(text));

    public static string Today => DateTime.Today.ToString("yyyy-MM-dd");

    public static ScrollViewer Scroll(UIElement content)
        => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0) };
    /// <summary>صياغة العدد بالعربي: 1 → "صنف واحد"، 2 → "صنفين"، 3-10 → "5 أصناف"، 11+ → "15 صنف".</summary>
    public static string Count(int n, string one, string two, string many) => n switch
    {
        <= 0 => "مفيش",
        1 => one,
        2 => two,
        <= 10 => n + " " + many,
        _ => n + " " + one
    };

}
