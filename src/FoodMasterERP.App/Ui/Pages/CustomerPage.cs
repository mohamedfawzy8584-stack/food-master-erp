using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// العملاء: مين عليه فلوس وقديم من إمتى — والرصيد متوزّع على أعمار الفواتير عشان تعرف مين تكلّمه النهارده.
/// </summary>
public sealed class CustomerPage : PageBase
{
    public override string PageTitle => "العملاء";

    private readonly TextBox _search = Ui.Tb("", 340);
    private readonly ComboBox _filter = Ui.CbRaw(new object[] { "عليهم آجل", "كل العملاء" }, "عليهم آجل", 190);
    private readonly StackPanel _rows = new();
    private readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap };
    private readonly UniformGrid _kpis = new() { Columns = 4, Margin = new Thickness(-4, 0, -4, 0) };

    public CustomerPage(AppServices s, ShellView shell) : base(s, shell)
    {
        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var head = new StackPanel();
        head.Children.Add(Ui.T("العملاء", 26, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = "مين عليه فلوس، وقديم من إمتى — عشان تعرف مين تكلّمه النهارده.",
            FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 5, 0, 12)
        });
        SetRow(head, 0);
        Children.Add(head);

        SetRow(_kpis, 1);
        Children.Add(_kpis);
        var row2_1 = BuildToolbar();
        SetRow(row2_1, 2);
        Children.Add(row2_1);
        var row3_2 = BuildTable();
        SetRow(row3_2, 3);
        Children.Add(row3_2);

        _hint.FontSize = 13;
        _hint.Foreground = Theme.B(0x8A, 0x6A, 0x2F);
        _hint.FontFamily = Theme.Font;
        var hintBar = new Border
        {
            Background = Theme.B(0xFB, 0xF7, 0xEE), BorderBrush = Theme.B(0xE8, 0xD9, 0xB8),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 12, 0, 2), Child = _hint
        };
        SetRow(hintBar, 4);
        Children.Add(hintBar);

        _search.TextChanged += (_, _) => Reload();
        _filter.SelectionChanged += (_, _) => Reload();
        Reload();
    }

    private UIElement BuildToolbar()
    {
        var g = new Grid { Margin = new Thickness(0, 14, 0, 14) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _search.Height = 42;
        _search.FontSize = 13;
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        var searchBox = Ui.Hint(_search, "ابحث بالاسم أو رقم التليفون…");
        SetColumn(searchBox, 0);
        g.Children.Add(searchBox);

        _filter.Width = 180;
        _filter.Height = 42;
        _filter.FontSize = 13.5;
        _filter.Margin = new Thickness(0, 0, 12, 0);
        SetColumn(_filter, 1);
        g.Children.Add(_filter);

        var add = Ui.Btn("+ عميل جديد", AddNew, false, false, 150);
        add.Background = Theme.Gold;
        add.Foreground = Theme.Navy;
        add.FontWeight = FontWeights.Bold;
        add.FontSize = 14;
        add.Height = 42;
        SetColumn(add, 2);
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

    private static Grid RowGrid()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        return g;
    }

    private static void Cell(Grid g, UIElement el, int col, bool stretch = false)
    {
        if (el is FrameworkElement fe)
        {
            fe.HorizontalAlignment = stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        SetColumn(el, col);
        g.Children.Add(el);
    }

    private UIElement HeaderRow()
    {
        var g = RowGrid();
        Cell(g, Ui.Muted("العميل", 12.5), 0, true);
        Cell(g, Ui.Muted("آخر حركة", 12.5), 1);
        Cell(g, Ui.Muted("الرصيد المستحق", 12.5), 2);
        Cell(g, Ui.Muted("عمر أقدم فاتورة", 12.5), 3);
        Cell(g, Ui.Muted("الحالة", 12.5), 4);
        return new Border
        {
            Background = Theme.B(0xF7, 0xF9, 0xFB), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 2), Child = g
        };
    }

    private void Reload()
    {
        var all = S.Reports.PartyAging("Customer");
        var onlyDebtors = _filter.SelectedIndex == 0;
        var search = _search.Text.Trim();
        var list = all.Where(x => !onlyDebtors || x.BalanceMinor > 0).ToList();
        if (search.Length > 0)
            list = list.Where(x => x.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                                   || x.Phone.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();

        BuildKpis(all);

        _rows.Children.Clear();
        if (list.Count == 0)
        {
            _rows.Children.Add(new TextBlock
            {
                Text = search.Length > 0 ? "مفيش عميل بالاسم أو الرقم: " + search
                    : onlyDebtors ? "مفيش عميل عليه آجل دلوقتي — كله مظبوط." : "لسه مفيش عملاء. اضغط \"+ عميل جديد\".",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(14, 20, 14, 20)
            });
        }
        foreach (var row in list) _rows.Children.Add(BuildRow(row));

        var debtors = all.Where(x => x.BalanceMinor > 0).ToList();
        var total = debtors.Sum(x => x.BalanceMinor);
        var shownTotal = list.Sum(x => x.BalanceMinor);
        var late = debtors.Count(x => x.OldestDays > 30);
        var shownLabel = list.Count == 0 ? "مفيش عملاء معروضين"
            : list.Count == 1 ? "عميل واحد معروض"
            : list.Count == 2 ? "عميلين معروضين"
            : list.Count <= 10 ? list.Count + " عملاء معروضين"
            : list.Count + " عميل معروض";
        var totalPart = shownTotal == total
            ? "إجمالي " + Money.Text(total) + "."
            : "إجمالي " + Money.Text(shownTotal) + " من " + Money.Text(total) + ".";
        var parts = new List<string> { shownLabel + " — " + totalPart };
        parts.Add(late > 0
            ? Ui.Count(late, "عميل واحد متأخر", "عميلين متأخرين", "عملاء متأخرين") + " محتاجين متابعة."
            : "مفيش عميل متأخر دلوقتي.");
        parts.Add("اضغط على أي عميل: يفتح كشف حسابه، وتسجّل سند قبض على فواتيره المفتوحة.");
        _hint.Text = string.Join("  ", parts);
    }

    private void BuildKpis(List<PartyAgingRow> all)
    {
        _kpis.Children.Clear();
        var debtors = all.Where(x => x.BalanceMinor > 0).ToList();
        var total = debtors.Sum(x => x.BalanceMinor);
        var b0 = debtors.Sum(x => x.Bucket0Minor);
        var b1 = debtors.Sum(x => x.Bucket31To90Minor);
        var b2 = debtors.Sum(x => x.Bucket3Minor);
        var n0 = debtors.Count(x => x.Bucket0Minor > 0);
        var n1 = debtors.Count(x => x.Bucket31To90Minor > 0);
        var n2 = debtors.Count(x => x.Bucket3Minor > 0);

        // الرصيد الافتتاحي = رصيد الحساب ناقص اللي متوزّع على أعمار الفواتير، عشان الخمس كروت تجمع للرقم الكبير
        var opening = total - (b0 + b1 + b2);
        // ترتيب الجمع بنفس ترتيب الكروت اللي جنبه: متأخر 31–90، 0–30، +90، رصيد افتتاحي
        var sumParts = new List<string> { Money.Text(b1), Money.Text(b0), Money.Text(b2) };
        if (opening != 0) sumParts.Add(Money.Text(opening));
        _kpis.Children.Add(Kpi("إجمالي اللي ليّا", Money.Text(total), string.Join(" + ", sumParts), Theme.Navy));
        _kpis.Children.Add(Kpi("متأخر 31 – 90 يوم", Money.Text(b1),
            n1 == 0 ? "مفيش حد في المدى ده" : Ui.Count(n1, "عميل واحد محتاج متابعة", "عميلين محتاجين متابعة", "عملاء محتاجين متابعة"), Theme.Red));
        _kpis.Children.Add(Kpi("0 – 30 يوم", Money.Text(b0),
            n0 == 0 ? "مفيش آجل جديد" : Ui.Count(n0, "عميل واحد لسه في الميعاد", "عميلين لسه في الميعاد", "عميل لسه في الميعاد"), Theme.Green));
        _kpis.Children.Add(Kpi("+ 90 يوم", Money.Text(b2),
            n2 == 0 ? "مفيش حساب راكد" : Ui.Count(n2, "عميل واحد راكد", "عميلين راكدين", "عملاء راكدين"), Theme.B(0x8A, 0x6A, 0x2F)));
        if (opening != 0)
            _kpis.Children.Add(Kpi("رصيد افتتاحي", Money.Text(opening), "من غير تاريخ استحقاق", Theme.B(0x5A, 0x6B, 0x7F)));
        // الكروت تفضل في صف واحد مهما زاد عددها
        _kpis.Columns = Math.Max(4, _kpis.Children.Count);
    }

    private static Border Kpi(string label, string value, string sub, Brush color)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = label, FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font });
        stack.Children.Add(new TextBlock
        {
            Text = value, FontSize = 26, FontWeight = FontWeights.Bold, Foreground = color,
            FontFamily = Theme.Font, Margin = new Thickness(0, 4, 0, 4), TextTrimming = TextTrimming.CharacterEllipsis
        });
        stack.Children.Add(new TextBlock
        {
            Text = sub, FontSize = 12.5, Foreground = Theme.Muted, FontFamily = Theme.Font,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        return new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 12, 18, 12), Margin = new Thickness(4, 0, 4, 0),
            Child = stack
        };
    }

    private UIElement BuildRow(PartyAgingRow row)
    {
        var g = RowGrid();

        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock
        {
            Text = row.Name, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
            FontFamily = Theme.Font, TextTrimming = TextTrimming.CharacterEllipsis
        });
        if (!string.IsNullOrWhiteSpace(row.Phone))
            name.Children.Add(new TextBlock { Text = row.Phone, FontSize = 11.5, Foreground = Theme.Muted, FontFamily = Theme.Font });
        Cell(g, name, 0, true);

        Cell(g, new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(row.LastMovement) ? "—" : ArDate.Long(ParseDate(row.LastMovement)).Replace(ParseDate(row.LastMovement).ToString("yyyy"), "").Trim(),
            FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font
        }, 1);

        Cell(g, new TextBlock
        {
            Text = row.BalanceText, FontSize = 14, FontWeight = FontWeights.Bold,
            Foreground = row.BalanceMinor > 0 ? Theme.Text : Theme.Muted, FontFamily = Theme.Font
        }, 2);

        Cell(g, new TextBlock
        {
            Text = row.BalanceMinor > 0 ? DayText(row.OldestDays) : "—",
            FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font
        }, 3);

        var (bg, fg) = row.StatusKey switch
        {
            "bad" => (Theme.B(0xFB, 0xEA, 0xEA), Theme.Red),
            "late" => (Theme.B(0xFB, 0xF1, 0xE4), Theme.B(0x9A, 0x6B, 0x1E)),
            _ => (Theme.B(0xEA, 0xF4, 0xEE), Theme.Green)
        };
        var pill = new Border
        {
            Background = row.BalanceMinor > 0 ? bg : Theme.B(0xF0, 0xF2, 0xF5),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 2, 9, 2),
            Child = new TextBlock
            {
                Text = row.BalanceMinor > 0 ? row.StatusText : "مسدد",
                FontSize = 12, FontWeight = FontWeights.Bold,
                Foreground = row.BalanceMinor > 0 ? fg : Theme.Muted, FontFamily = Theme.Font
            }
        };
        Cell(g, pill, 4);

        var border = new Border
        {
            BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 7, 14, 7), Child = g, Background = Brushes.Transparent,
            Cursor = Cursors.Hand, ToolTip = "افتح كشف حساب " + row.Name
        };
        border.MouseEnter += (_, _) => border.Background = Theme.Hover;
        border.MouseLeave += (_, _) => border.Background = Brushes.Transparent;
        border.MouseLeftButtonUp += (_, _) =>
        {
            StatementsPage.PendingPartyId = row.PartyId;
            Shell.Navigate("statements");
        };
        return border;
    }

    private static DateTime ParseDate(string s) => DateTime.TryParse(s, out var d) ? d : DateTime.Today;

    private static string DayText(int days) => days switch
    {
        <= 0 => "اليوم",
        1 => "يوم",
        2 => "يومين",
        <= 10 => days + " أيام",
        _ => days + " يوم"
    };

    private void AddNew()
    {
        var code = Ui.Tb("", 160);
        var name = Ui.Tb("", 300);
        var phone = Ui.Tb("", 200);
        var area = Ui.Tb("", 260);
        var opening = Ui.Tb("0", 140);
        var limit = Ui.Tb("0", 140);
        var terms = Ui.Tb("30", 100);
        var notes = Ui.Tb("", 320);
        var body = Ui.Col(
            Ui.Field("الكود", code, 110),
            Ui.Field("الاسم *", name, 110),
            Ui.Field("الموبايل", phone, 110),
            Ui.Field("المنطقة / العنوان", area, 110),
            Ui.Row(Ui.Field("رصيد افتتاحي", opening, 110), Ui.Field("حد الائتمان", limit, 110)),
            Ui.Row(Ui.Field("مدة السداد (يوم)", terms, 130)),
            Ui.Field("ملاحظات", notes, 110));
        if (!Ui.EditDialog("عميل جديد", body, () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) throw new AppException("اسم العميل مطلوب.");
            var party = new Party
            {
                Kind = "Customer",
                Code = code.Text.Trim(),
                Name = name.Text.Trim(),
                Phone = phone.Text.Trim(),
                Area = area.Text.Trim(),
                OpeningBalance = Ui.ParseDec(opening.Text),
                CreditLimit = Ui.ParseDec(limit.Text),
                PaymentTermsDays = (int)Ui.ParseDec(terms.Text),
                Notes = notes.Text.Trim(),
                IsActive = true
            };
            S.Md.SaveParty(party);
        }, 520, 560)) return;
        Reload();
    }
}
