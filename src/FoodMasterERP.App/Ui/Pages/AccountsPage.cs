using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// الحسابات: مين عليه فلوس ليّا، أنا مدين لمين، وكام في الخزنة — والصافي في سطر واحد.
/// </summary>
public sealed class AccountsPage : PageBase
{
    public override string PageTitle => "الحسابات";

    private readonly UniformGrid _kpis = new() { Columns = 3, Margin = new Thickness(-4, 0, -4, 0) };
    private readonly StackPanel _customers = new();
    private readonly StackPanel _suppliers = new();
    private readonly TextBlock _custFoot = new() { FontSize = 12.5, Foreground = Theme.B(0x8A, 0x6A, 0x2F), FontFamily = Theme.Font, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _supFoot = new() { FontSize = 12.5, Foreground = Theme.B(0x8A, 0x6A, 0x2F), FontFamily = Theme.Font, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _net = new() { FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Theme.Navy, FontFamily = Theme.Font, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _netSub = new() { FontSize = 12, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 4, 0, 0) };

    public AccountsPage(AppServices s, ShellView shell) : base(s, shell)
    {
        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel();
        head.Children.Add(Ui.T("الحسابات", 26, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = "نظرة واحدة تعرف منها: مين عليه فلوس ليّا، أنا مدين لمين، وكام في الخزنة.",
            FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 5, 0, 12)
        });
        SetRow(head, 0);
        Children.Add(head);

        SetRow(_kpis, 1);
        Children.Add(_kpis);
        var row2_1 = BuildColumns();
        SetRow(row2_1, 2);
        Children.Add(row2_1);
        var links = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 2) };
        var treasury = Ui.Link("الخزائن والبنوك ←", () => Shell.Navigate("treasury"));
        treasury.FontSize = 12.5;
        treasury.Margin = new Thickness(0, 0, 18, 0);
        var payments = Ui.Link("كل المقبوضات والمدفوعات ←", () => Shell.Navigate("cash"));
        payments.FontSize = 12.5;
        links.Children.Add(treasury);
        links.Children.Add(payments);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        SetRow(links, 3);
        Children.Add(links);
        Reload();
    }

    private UIElement BuildColumns()
    {
        var grid = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var custCard = Card();
        var custInner = new StackPanel();
        custInner.Children.Add(ColumnTitle("اللي عليهم آجل — الأكبر أولاً"));
        custInner.Children.Add(_customers);
        custInner.Children.Add(_custFoot);
        custCard.Child = custInner;
        custCard.Margin = new Thickness(0, 0, 7, 0);
        grid.Children.Add(custCard);

        var supCard = Card();
        var supInner = new StackPanel();
        supInner.Children.Add(ColumnTitle("مستحقات الموردين — الأقرب استحقاقاً"));
        supInner.Children.Add(_suppliers);
        supInner.Children.Add(_supFoot);
        var netBox = new Border
        {
            Background = Theme.B(0xFB, 0xF7, 0xEE), BorderBrush = Theme.B(0xE8, 0xD9, 0xB8),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18, 12, 18, 12), Margin = new Thickness(0, 12, 0, 0)
        };
        var netStack = new StackPanel();
        netStack.Children.Add(new TextBlock { Text = "الصافي", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Theme.Muted, FontFamily = Theme.Font });
        netStack.Children.Add(_net);
        netStack.Children.Add(_netSub);
        netBox.Child = netStack;
        supInner.Children.Add(netBox);
        supCard.Child = supInner;
        supCard.Margin = new Thickness(7, 0, 0, 0);
        SetColumn(supCard, 1);
        grid.Children.Add(supCard);
        return grid;
    }

    private static Border Card() => new()
    {
        Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 12, 16, 12)
    };

    private static TextBlock ColumnTitle(string text) => new()
    {
        Text = text, FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
        FontFamily = Theme.Font, Margin = new Thickness(0, 0, 0, 8)
    };

    private void Reload()
    {
        var customers = S.Reports.PartyAging("Customer").Where(x => x.BalanceMinor > 0).ToList();
        var suppliers = S.Reports.PartyAging("Supplier").Where(x => x.BalanceMinor > 0).ToList();
        var accounts = S.Treasury.CashAccounts(true);
        var cashTotal = Money.ToMinor(accounts.Where(a => a.AccountType != "Bank").Sum(a => a.Balance));
        var bankTotal = Money.ToMinor(accounts.Where(a => a.AccountType == "Bank").Sum(a => a.Balance));

        var custTotal = customers.Sum(x => x.BalanceMinor);
        var supTotal = suppliers.Sum(x => x.BalanceMinor);
        var late = customers.Where(x => x.OldestDays > 30).Sum(x => x.BalanceMinor);
        var week = suppliers.Where(x => !string.IsNullOrWhiteSpace(x.NearestDue) && ParseDate(x.NearestDue) <= DateTime.Today.AddDays(7)).Sum(x => x.BalanceMinor);

        _kpis.Children.Clear();
        // نفس تقسيمة شاشة العملاء: الفواتير بأعمارها + الرصيد الافتتاحي = إجمالي اللي ليّا
        var custOpen = custTotal - customers.Sum(x => x.Bucket0Minor + x.Bucket31To90Minor + x.Bucket3Minor);
        var custSub = Ui.Count(customers.Count, "عميل واحد", "عميلين", "عميل") + " · " + Money.Text(late) + " متأخر"
                      + (custOpen == 0 ? "" : " · " + Money.Text(custOpen) + " رصيد افتتاحي");
        _kpis.Children.Add(Kpi("العملاء مديونين ليّا", Money.Text(custTotal), custSub, Theme.Navy));
        _kpis.Children.Add(Kpi("أنا مدين للموردين", Money.Text(supTotal),
            Ui.Count(suppliers.Count, "مورد واحد", "موردين", "مورد") + " · " + Money.Text(week) + " مستحق هذا الأسبوع", Theme.Red));
        _kpis.Children.Add(Kpi("الخزنة", Money.Text(cashTotal + bankTotal),
            "نقدي " + Money.Text(cashTotal) + " · بنك " + Money.Text(bankTotal), Theme.Green));

        _customers.Children.Clear();
        foreach (var c in customers.Take(5)) _customers.Children.Add(Row(c.Name, c.BalanceMinor, Theme.Text));
        if (customers.Count == 0) _customers.Children.Add(Empty("مفيش عملاء عليهم آجل دلوقتي."));
        var shownCust = customers.Take(5).Sum(x => x.BalanceMinor);
        _custFoot.Text = customers.Count <= 5
            ? "كل العملاء اللي عليهم آجل معروضين هنا."
            : Money.Text(shownCust) + " من " + Money.Text(custTotal) + " — افتح شاشة العملاء ←";
        _custFoot.Cursor = System.Windows.Input.Cursors.Hand;
        _custFoot.MouseLeftButtonUp += (_, _) => Shell.Navigate("customers");

        _suppliers.Children.Clear();
        foreach (var p in suppliers.OrderBy(x => string.IsNullOrWhiteSpace(x.NearestDue) ? "9999" : x.NearestDue).Take(4))
            _suppliers.Children.Add(Row(p.Name, p.BalanceMinor, Theme.Red, string.IsNullOrWhiteSpace(p.NearestDue) ? "" : "مستحق " + DisplayDate(p.NearestDue)));
        if (suppliers.Count == 0) _suppliers.Children.Add(Empty("مفيش مستحقات للموردين دلوقتي."));
        var shownSup = suppliers.OrderBy(x => string.IsNullOrWhiteSpace(x.NearestDue) ? "9999" : x.NearestDue).Take(4).Sum(x => x.BalanceMinor);
        _supFoot.Text = suppliers.Count <= 4
            ? "كل الموردين اللي عليهم مستحقات معروضين هنا."
            : Money.Text(shownSup) + " من " + Money.Text(supTotal) + " — " + Ui.Count(suppliers.Count, "مورد واحد", "موردين", "مورد") + " ←";
        _supFoot.Cursor = System.Windows.Input.Cursors.Hand;
        _supFoot.MouseLeftButtonUp += (_, _) => Shell.Navigate("suppliers");

        var net = custTotal - supTotal;
        _net.Text = Money.Text(net) + " ج.م";
        _net.Foreground = net >= 0 ? Theme.Navy : Theme.Red;
        _netSub.Text = "اللي ليّا ناقص اللي عليّا · " + Money.Text(custTotal) + " − " + Money.Text(supTotal);
    }

    private static TextBlock Empty(string text) => new()
    {
        Text = text, FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 8, 0, 8)
    };

    private static Border Kpi(string label, string value, string sub, Brush color)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = label, FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font });
        stack.Children.Add(new TextBlock
        {
            Text = value, FontSize = 26, FontWeight = FontWeights.Bold, Foreground = color,
            FontFamily = Theme.Font, Margin = new Thickness(0, 4, 0, 4), TextTrimming = TextTrimming.CharacterEllipsis
        });
        stack.Children.Add(new TextBlock { Text = sub, FontSize = 12.5, Foreground = Theme.Muted, FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis });
        return new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 12, 18, 12), Margin = new Thickness(4, 0, 4, 0),
            Child = stack
        };
    }

    private static UIElement Row(string name, long amountMinor, Brush color, string? sub = null)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = name, FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
            FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis
        });
        if (!string.IsNullOrWhiteSpace(sub))
            left.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = Theme.Muted, FontFamily = Theme.Font });
        g.Children.Add(left);

        var value = new TextBlock
        {
            Text = Money.Text(amountMinor), FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = color,
            FontFamily = Theme.Font, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
        };
        SetColumn(value, 1);
        g.Children.Add(value);

        return new Border
        {
            BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 7, 0, 7), Child = g
        };
    }

    private static DateTime ParseDate(string s) => DateTime.TryParse(s, out var d) ? d : DateTime.Today;

    private static string DisplayDate(string s)
    {
        var d = ParseDate(s);
        return d.Day + " " + ArDate.Long(d).Split(' ')[2];
    }
}
