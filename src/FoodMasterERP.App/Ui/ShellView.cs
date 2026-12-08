using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui;

/// <summary>الهيكل الرئيسي: شريط علوي + قائمة جانبية يمين + منطقة عمل + شريط حالة.</summary>
public sealed class ShellView : Grid
{
    public AppServices S { get; }
    private readonly ContentControl _host = new();
    private readonly TextBlock _title = new();
    private readonly StackPanel _nav = new() { Margin = new Thickness(0, 6, 0, 6) };
    private readonly TextBlock _statusDb = new();
    private readonly TextBlock _statusBackup = new();
    private string _current = "";
    private readonly Dictionary<string, Button> _navButtons = new();

    public ShellView(AppServices services)
    {
        S = services;
        FlowDirection = FlowDirection.RightToLeft;
        Background = Theme.Bg;
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });

        var top = BuildTopBar();
        var body = BuildBody();
        var status = BuildStatusBar();
        SetRow(top, 0); SetRow(body, 1); SetRow(status, 2);
        Children.Add(top);
        Children.Add(body);
        Children.Add(status);

        // الشريط العلوي بيعرض الساعة، زي النموذج: التاريخ والوقت بيتحدّثوا كل نص دقيقة.
        UpdateClock();
        _clock.Interval = TimeSpan.FromSeconds(30);
        _clock.Tick += (_, _) => UpdateClock();
        _clock.Start();

        // اختصارات F2..F5 اللي مكتوبة على مربعات الشاشة الأولى.
        Loaded += (_, _) =>
        {
            if (Window.GetWindow(this) is Window w) w.KeyDown += ShellKeyDown;
        };

        // بدون السطر ده كانت منطقة المحتوى تبدأ فاضية لأن مفيش حاجة بتنادي Navigate عند بدء التشغيل.
        Navigate("dashboard");
    }

    private UIElement BuildTopBar()
    {
        var bar = new Border { Background = Theme.Navy, Padding = new Thickness(14, 0, 14, 0) };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var logo = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(8), Background = Theme.Gold,
            Child = new TextBlock
            {
                Text = "FM", Foreground = Theme.Navy, FontWeight = FontWeights.Bold, FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            },
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0)
        };
        // الشعار بيرجّعك لشاشة النهارده (زي النموذج: مفيش بند "الرئيسية" في القائمة)
        logo.Cursor = System.Windows.Input.Cursors.Hand;
        logo.ToolTip = "شاشة النهارده";
        logo.MouseLeftButtonUp += (_, _) => Navigate("dashboard");
        var brand = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new TextBlock { Text = "FOOD MASTER ERP", Foreground = Theme.White, FontWeight = FontWeights.Bold, FontSize = 15, FontFamily = Theme.Font });
        brand.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(S.Settings.CompanyName) ? "لم يتم إدخال اسم الشركة بعد" : S.Settings.CompanyName,
            Foreground = Theme.B(0x9F, 0xB0, 0xC4), FontSize = 11.5, FontFamily = Theme.Font
        });
        var left = new StackPanel { Orientation = Orientation.Horizontal };
        left.Children.Add(logo);
        left.Children.Add(brand);
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        _title.Foreground = Theme.B(0xE8, 0xEE, 0xF6);
        _title.FontSize = 13;
        _title.FontFamily = Theme.Font;
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_title, 1);
        grid.Children.Add(_title);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var who = S.CurrentUser == null
            ? "مدير النظام"
            : (string.IsNullOrWhiteSpace(S.CurrentUser.DisplayName) ? S.CurrentUser.Username : S.CurrentUser.DisplayName)
              + " — " + Roles.Ar(S.CurrentUser.Role);
        right.Children.Add(new Border
        {
            Background = Theme.NavyLight, CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 5, 14, 5),
            Child = new TextBlock { Text = who, Foreground = Theme.B(0xE8, 0xEE, 0xF6), FontSize = 12.5, FontFamily = Theme.Font }
        });
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        bar.Child = grid;
        return bar;
    }

    private UIElement BuildBody()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var sideGrid = new Grid();
        sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        sideGrid.Children.Add(BuildSearch());
        var scroller = new ScrollViewer
        {
            Content = _nav,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 2, 0, 6)
        };
        SetRow(scroller, 1);
        sideGrid.Children.Add(scroller);
        var side = new Border { Background = Theme.Navy, Child = sideGrid };

        BuildNav();

        Grid.SetColumn(side, 0);
        grid.Children.Add(side);

        var contentBorder = new Border { Background = Theme.Bg, Padding = new Thickness(14), Child = _host };
        Grid.SetColumn(contentBorder, 1);
        grid.Children.Add(contentBorder);
        return grid;
    }

    private sealed class NavGroup
    {
        public string Title = "";
        public readonly List<(string Key, string Label)> Items = new();
        public StackPanel Panel = new();
        public StackPanel LegacyPanel = new();
        public TextBlock Chevron = new();
        public Button Header = new();
        public readonly List<(string Key, string Label)> Legacy = new();
    }

    private readonly List<NavGroup> _groups = new();

    /// <summary>قائمة الشاشات بسبع مجموعات زي النموذج المعتمد، وكل مجموعة بتفتح وتقفل.</summary>
    private void BuildNav()
    {
        AddGroup("البيع",
            new[] { ("sales-new", "فاتورة بيع جديدة"), ("sales-list", "فواتير البيع"), ("sales-returns", "مرتجع بيع") },
            new[] { ("quotes", "عروض الأسعار") });
        AddGroup("الشراء",
            new[] { ("purchase-new", "فاتورة شراء"), ("purchase-list", "فواتير الشراء"), ("suppliers", "الموردين") },
            new[] { ("purchase-returns", "مرتجع شراء"), ("purchase-orders", "أوامر الشراء") });
        AddGroup("المخزون",
            new[] { ("products", "الأصناف"), ("stock", "المخازن"), ("itemcard", "حركة المخزون") },
            new[] { ("transfer", "تحويل بين المخازن"), ("adjust", "الجرد والتسويات"), ("lookups", "التصنيفات والوحدات") });
        AddGroup("العملاء",
            new[] { ("customers", "العملاء"), ("statements", "كشف حساب عميل") },
            Array.Empty<(string, string)>());
        AddGroup("الحسابات",
            new[] { ("receipt", "سند قبض"), ("payment", "سند صرف"), ("accounts", "الخزنة") },
            new[] { ("treasury", "الخزائن والبنوك"), ("cash", "المقبوضات والمدفوعات") });
        AddGroup("التقارير",
            new[] { ("reports", "التقارير") },
            Array.Empty<(string, string)>());
        AddGroup("الإدارة",
            new[] { ("settings", "الإعدادات"), ("users", "المستخدمون") },
            new[] { ("audit", "سجل التدقيق") });
    }

    private void AddGroup(string title, (string Key, string Label)[] items, (string Key, string Label)[] legacy)
    {
        var g = new NavGroup { Title = title };
        var chevron = new TextBlock
        {
            Text = "▸", Foreground = Theme.Gold, FontSize = 10.5, FontFamily = Theme.Font,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
        };
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(chevron);
        head.Children.Add(new TextBlock
        {
            Text = title, Foreground = Theme.White, FontSize = 13.5, FontWeight = FontWeights.Bold,
            FontFamily = Theme.Font, VerticalAlignment = VerticalAlignment.Center
        });
        var header = new Button
        {
            Content = head, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Right, Padding = new Thickness(12, 7, 14, 7),
            Cursor = System.Windows.Input.Cursors.Hand, Template = NavButtonTemplate(), FontFamily = Theme.Font
        };
        header.Click += (_, _) => ToggleGroup(g);
        g.Header = header;
        g.Chevron = chevron;
        g.Panel = new StackPanel { Visibility = Visibility.Collapsed };
        foreach (var it in items)
        {
            g.Items.Add(it);
            AddItem(g.Panel, it.Key, it.Label);
        }

        if (legacy.Length > 0)
        {
            var legacyChevron = new TextBlock
            {
                Text = "▸", Foreground = Theme.B(0x8F, 0xA3, 0xBA), FontSize = 9.5, FontFamily = Theme.Font,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0)
            };
            var legacyHead = new StackPanel { Orientation = Orientation.Horizontal };
            legacyHead.Children.Add(legacyChevron);
            legacyHead.Children.Add(new TextBlock
            {
                Text = "أدوات إضافية", Foreground = Theme.B(0x9F, 0xB0, 0xC4), FontSize = 11.5,
                FontFamily = Theme.Font, VerticalAlignment = VerticalAlignment.Center
            });
            g.LegacyPanel = new StackPanel { Visibility = Visibility.Collapsed };
            var toggle = new Button
            {
                Content = legacyHead, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Right, Padding = new Thickness(12, 5, 14, 5),
                Cursor = System.Windows.Input.Cursors.Hand, Template = NavButtonTemplate(), FontFamily = Theme.Font,
                Margin = new Thickness(0, 2, 0, 0)
            };
            toggle.Click += (_, _) =>
            {
                var open = g.LegacyPanel.Visibility != Visibility.Visible;
                g.LegacyPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                legacyChevron.Text = open ? "▾" : "▸";
            };
            foreach (var it in legacy)
            {
                g.Legacy.Add(it);
                AddItem(g.LegacyPanel, it.Key, it.Label);
            }
            g.Panel.Children.Add(toggle);
            g.Panel.Children.Add(g.LegacyPanel);
        }

        _nav.Children.Add(header);
        _nav.Children.Add(g.Panel);
        _groups.Add(g);
    }

    private void ToggleGroup(NavGroup g)
    {
        var open = g.Panel.Visibility != Visibility.Visible;
        g.Panel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        g.Chevron.Text = open ? "▾" : "▸";
    }

    /// <summary>يفتح مجموعة الشاشة الحالية ويقفل الباقي، عشان القائمة تفضل قصيرة زي النموذج.</summary>
    private void ExpandGroupFor(string key)
    {
        var owner = _groups.FirstOrDefault(g => g.Items.Any(i => i.Key == key)) ?? _groups.FirstOrDefault();
        foreach (var g in _groups)
        {
            var open = ReferenceEquals(g, owner);
            g.Panel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            g.Chevron.Text = open ? "▾" : "▸";
        }
    }

    private void AddItem(StackPanel parent, string key, string label)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = label, FontFamily = Theme.Font, Margin = new Thickness(0, 0, 18, 0) },
            Background = Brushes.Transparent,
            Foreground = Theme.NavText,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(30, 6, 16, 6),
            FontFamily = Theme.Font,
            FontSize = 12.5,
            Template = NavButtonTemplate(),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        if (!IsAllowed(key))
        {
            b.IsEnabled = false;
            b.Opacity = 0.4;
            b.ToolTip = "الدور الحالي مش مسموح له بالشاشة دي";
        }
        b.Click += (_, _) => Navigate(key);
        _navButtons[key] = b;
        parent.Children.Add(b);
    }

    private readonly TextBox _search = new();
    private readonly TextBlock _searchHint = new();
    private readonly System.Windows.Threading.DispatcherTimer _clock = new();

    private void UpdateClock() => _title.Text = ArDate.Long(DateTime.Now) + " — " + ArDate.Time(DateTime.Now);

    private void ShellKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        string? target = key switch
        {
            System.Windows.Input.Key.F2 => "sales-new",
            System.Windows.Input.Key.F3 => "purchase-new",
            System.Windows.Input.Key.F4 => "products",
            System.Windows.Input.Key.F5 => "reports",
            _ => null
        };
        if (target == null) return;
        e.Handled = true;
        Navigate(target);
    }

    /// <summary>مربع "ابحث عن أي شاشة" فوق القائمة — بيفلتر بنود القائمة فعلياً وهو بيكتب.</summary>
    private UIElement BuildSearch()
    {
        _search.FontFamily = Theme.Font;
        _search.FontSize = 13;
        _search.Foreground = Theme.White;
        _search.CaretBrush = Theme.Gold;
        _search.Background = Brushes.Transparent;
        _search.BorderThickness = new Thickness(0);
        _search.Padding = new Thickness(12, 0, 12, 0);
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        _search.TextChanged += (_, _) => FilterNav(_search.Text);

        _searchHint.Text = "⌕ ابحث عن أي شاشة…";
        _searchHint.FontSize = 13;
        _searchHint.Foreground = Theme.B(0x8F, 0xA3, 0xBA);
        _searchHint.FontFamily = Theme.Font;
        _searchHint.VerticalAlignment = VerticalAlignment.Center;
        _searchHint.HorizontalAlignment = HorizontalAlignment.Right;
        _searchHint.Margin = new Thickness(0, 0, 14, 0);
        _searchHint.IsHitTestVisible = false;

        var inner = new Grid();
        inner.Children.Add(_search);
        inner.Children.Add(_searchHint);
        return new Border
        {
            Background = Theme.NavyLight, CornerRadius = new CornerRadius(10), Height = 42,
            Margin = new Thickness(12, 12, 12, 8), Child = inner
        };
    }

    private void FilterNav(string? text)
    {
        var q = (text ?? "").Trim();
        _searchHint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (q.Length == 0)
        {
            foreach (var g in _groups) g.Header.Visibility = Visibility.Visible;
            foreach (var b in _navButtons.Values) b.Visibility = Visibility.Visible;
            ExpandGroupFor(_current);
            return;
        }
        foreach (var g in _groups)
        {
            var hits = g.Items.Where(i => i.Label.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            var legacyHits = g.Legacy.Where(i => i.Label.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            var any = hits.Count > 0 || legacyHits.Count > 0;
            g.Header.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            g.Panel.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            g.Chevron.Text = any ? "▾" : "▸";
            if (g.Legacy.Count > 0) g.LegacyPanel.Visibility = legacyHits.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var (key, _) in g.Items.Concat(g.Legacy))
                if (_navButtons.TryGetValue(key, out var b))
                    b.Visibility = hits.Any(h => h.Key == key) || legacyHits.Any(h => h.Key == key)
                        ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private UIElement BuildStatusBar()
    {
        var bar = new Border { Background = Theme.Navy, Padding = new Thickness(14, 0, 14, 0) };
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _statusDb.Text = "قاعدة البيانات: " + System.IO.Path.GetFileName(S.Db.DbPath);
        _statusDb.Foreground = Theme.White;
        _statusDb.FontSize = 10.5;
        _statusDb.FontFamily = Theme.Font;
        _statusDb.Margin = new Thickness(0, 0, 20, 0);
        panel.Children.Add(_statusDb);
        var last = S.Backup.List().FirstOrDefault();
        _statusBackup.Text = "آخر نسخة احتياطية: " + (last.Date ?? "لا يوجد");
        _statusBackup.Foreground = Theme.Gold;
        _statusBackup.FontSize = 10.5;
        _statusBackup.FontFamily = Theme.Font;
        _statusBackup.Margin = new Thickness(0, 0, 20, 0);
        panel.Children.Add(_statusBackup);
        panel.Children.Add(new TextBlock
        {
            Text = "العملة: " + S.Settings.CurrencyCode + "   |   يعمل بدون إنترنت", Foreground = Theme.White,
            FontSize = 10.5, FontFamily = Theme.Font
        });
        var who = S.CurrentUser == null
            ? "المستخدم: مدير النظام (تسجيل الدخول غير مفعّل)"
            : "المستخدم: " + (string.IsNullOrWhiteSpace(S.CurrentUser.DisplayName) ? S.CurrentUser.Username : S.CurrentUser.DisplayName)
              + " - " + Roles.Ar(S.CurrentUser.Role);
        panel.Children.Add(new TextBlock
        {
            Text = "   |   " + who, Foreground = Theme.Gold, FontSize = 10.5, FontFamily = Theme.Font
        });
        var backupBtn = Ui.Btn("نسخة احتياطية", DoBackup, false, false, 104);
        backupBtn.Height = 20;
        backupBtn.FontSize = 10.5;
        backupBtn.Margin = new Thickness(16, 0, 0, 0);
        backupBtn.Background = Theme.Gold;
        backupBtn.Foreground = Theme.Navy;
        panel.Children.Add(backupBtn);
        bar.Child = panel;
        return bar;
    }

    /// <summary>قالب بند القائمة: بدون أي chrome افتراضي، وحالات مرور/ضغط بألوان عالية التباين.</summary>
    private static ControlTemplate NavButtonTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "bd");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetValue(Border.MarginProperty, new Thickness(8, 1, 8, 1));
        border.SetValue(Border.PaddingProperty, new Thickness(10, 2, 10, 2));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };

        var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        over.Setters.Add(new Setter(Border.BackgroundProperty, Theme.NavHover, "bd"));
        over.Setters.Add(new Setter(Control.ForegroundProperty, Theme.White));
        template.Triggers.Add(over);

        var down = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        down.Setters.Add(new Setter(Border.BackgroundProperty, Theme.Gold, "bd"));
        down.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Navy));
        template.Triggers.Add(down);

        return template;
    }

    private void ApplyNavStyles()
    {
        foreach (var kv in _navButtons)
        {
            kv.Value.Background = kv.Key == _current ? Theme.Gold : Brushes.Transparent;
            kv.Value.Foreground = kv.Key == _current ? Theme.Navy : Theme.NavText;
        }
    }

    /// <summary>يعرض بنداً بحالة "مرور الماوس" (لاختبار التباين في الصور).</summary>
    public void PreviewHover(string key)
    {
        if (!_navButtons.TryGetValue(key, out var b)) return;
        b.Background = Theme.NavHover;
        b.Foreground = Theme.White;
    }

    public void ResetNavStyles() => ApplyNavStyles();

    public Button? NavButton(string key) => _navButtons.TryGetValue(key, out var b) ? b : null;

    /// <summary>الشاشة المعروضة حالياً (تُستخدم في اختبارات الرسم).</summary>
    public PageBase? CurrentPage => _host.Content as PageBase;

    /// <summary>صلاحيات الشاشات حسب دور المستخدم المسجّل. بدون تسجيل دخول كل حاجة مسموحة (مدير النظام).</summary>
    private bool IsAllowed(string key)
    {
        if (S.CurrentUser == null) return true;
        var role = S.CurrentUser.Role;
        return key switch
        {
            "settings" or "users" or "audit" => Roles.CanManageUsers(role),
            "sales-new" or "purchase-new" or "sales-returns" or "purchase-returns" or "quotes"
                or "purchase-orders" or "transfer" or "adjust" or "treasury" or "cash" => Roles.CanOperate(role),
            _ => true
        };
    }

    public void Navigate(string key)
    {
        if (_current == key) return;
        if (!IsAllowed(key))
        {
            Ui.Warn("الدور الحالي (" + Roles.Ar(S.CurrentUser?.Role) + ") مش مسموح له بفتح الشاشة دي.");
            return;
        }
        try
        {
            var page = PageMap.Create(key, S, this);
            if (page == null) return;
            _current = key;
            _host.Content = page;
            ExpandGroupFor(key);
            ApplyNavStyles();
        }
        catch (Exception ex)
        {
            Ui.Warn("تعذر فتح الشاشة: " + ex.Message);
        }
    }

    public void Refresh()
    {
        var key = _current;
        _current = "";
        Navigate(key);
    }

    private void DoBackup()
    {
        try
        {
            var path = S.Backup.CreateBackup();
            Ui.Info("تم إنشاء نسخة احتياطية:\n" + path);
            _statusBackup.Text = "آخر نسخة احتياطية: " + Db.Now();
        }
        catch (Exception ex)
        {
            Ui.Warn("تعذر إنشاء النسخة الاحتياطية: " + ex.Message);
        }
    }
}

public abstract class PageBase : Grid
{
    protected readonly AppServices S;
    protected readonly ShellView Shell;
    public abstract string PageTitle { get; }

    protected PageBase(AppServices services, ShellView shell)
    {
        S = services;
        Shell = shell;
        Margin = new Thickness(0);
        Background = Theme.Bg;
    }
}
