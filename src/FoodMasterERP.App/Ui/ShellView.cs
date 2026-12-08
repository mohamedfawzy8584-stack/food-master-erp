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
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });

        var top = BuildTopBar();
        var body = BuildBody();
        var status = BuildStatusBar();
        SetRow(top, 0); SetRow(body, 1); SetRow(status, 2);
        Children.Add(top);
        Children.Add(body);
        Children.Add(status);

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
        var brand = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new TextBlock { Text = "FOOD MASTER ERP", Foreground = Theme.White, FontWeight = FontWeights.Bold, FontSize = 15, FontFamily = Theme.Font });
        brand.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(S.Settings.CompanyName) ? "لم يتم إدخال اسم الشركة بعد" : S.Settings.CompanyName,
            Foreground = Theme.Gold, FontSize = 10.5, FontFamily = Theme.Font
        });
        var left = new StackPanel { Orientation = Orientation.Horizontal };
        left.Children.Add(logo);
        left.Children.Add(brand);
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        _title.Foreground = Theme.White;
        _title.FontSize = 12.5;
        _title.FontFamily = Theme.Font;
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_title, 1);
        grid.Children.Add(_title);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(new TextBlock
        {
            Text = "مدير النظام", Foreground = Theme.White, FontSize = 11.5, FontFamily = Theme.Font,
            Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
        });
        right.Children.Add(new TextBlock
        {
            Text = DateTime.Today.ToString("yyyy-MM-dd"), Foreground = Theme.Gold, FontSize = 11.5,
            FontFamily = Theme.Font, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
        });
        var backupBtn = Ui.Btn("نسخة احتياطية", DoBackup, false, false, 110);
        backupBtn.Margin = new Thickness(0);
        backupBtn.Background = Theme.Gold;
        backupBtn.Foreground = Theme.Navy;
        right.Children.Add(backupBtn);
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        bar.Child = grid;
        return bar;
    }

    private UIElement BuildBody()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var side = new Border
        {
            Background = Theme.NavyLight,
            Child = new ScrollViewer
            {
                Content = _nav,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 2, 0, 6)
            }
        };

        AddGroup("الرئيسية");
        AddItem("dashboard", "لوحة التحكم");
        AddGroup("الإدارة");
        AddItem("settings", "الإعدادات والنسخ الاحتياطي");
        AddItem("users", "المستخدمون والصلاحيات");
        AddItem("audit", "سجل التدقيق");
        AddGroup("المبيعات");
        AddItem("sales-new", "فاتورة بيع جديدة");
        AddItem("sales-list", "فواتير البيع");
        AddItem("sales-returns", "مرتجع بيع");
        AddItem("quotes", "عروض الأسعار");
        AddGroup("المشتريات");
        AddItem("purchase-new", "فاتورة شراء جديدة");
        AddItem("purchase-list", "فواتير الشراء");
        AddItem("purchase-returns", "مرتجع شراء");
        AddItem("purchase-orders", "أوامر الشراء");
        AddGroup("المخزون");
        AddItem("stock", "أرصدة المخازن");
        AddItem("itemcard", "كارت صنف");
        AddItem("transfer", "تحويل بين المخازن");
        AddItem("adjust", "الجرد والتسويات");
        AddGroup("البيانات الأساسية");
        AddItem("products", "الأصناف");
        AddItem("lookups", "التصنيفات والوحدات");
        AddItem("customers", "العملاء");
        AddItem("suppliers", "الموردون");
        AddGroup("الحسابات والخزينة");
        AddItem("treasury", "سندات القبض والصرف");
        AddItem("cash", "الخزائن والمصروفات");
        AddItem("statements", "كشوف الحسابات");
        AddGroup("التقارير");
        AddItem("reports", "التقارير");

        Grid.SetColumn(side, 0);
        grid.Children.Add(side);

        var contentBorder = new Border { Background = Theme.Bg, Padding = new Thickness(14), Child = _host };
        Grid.SetColumn(contentBorder, 1);
        grid.Children.Add(contentBorder);
        return grid;
    }

    private void AddGroup(string title)
    {
        _nav.Children.Add(new Border
        {
            Padding = new Thickness(16, 6, 16, 2),
            Child = new TextBlock { Text = title, Foreground = Theme.Gold, FontSize = 10.5, FontWeight = FontWeights.Bold, FontFamily = Theme.Font }
        });
    }

    private void AddItem(string key, string label)
    {
        var b = new Button
        {
            Content = label,
            Background = Brushes.Transparent,
            Foreground = Theme.NavText,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(0),
            FontFamily = Theme.Font,
            FontSize = 13,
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
        _nav.Children.Add(b);
    }

    private UIElement BuildStatusBar()
    {
        var bar = new Border { Background = Theme.Navy, Padding = new Thickness(14, 0, 14, 0) };
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _statusDb.Text = "قاعدة البيانات: " + S.Db.DbPath;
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
            _title.Text = page.PageTitle;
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
