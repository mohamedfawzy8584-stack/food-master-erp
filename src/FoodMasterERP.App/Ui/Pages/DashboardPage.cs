using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// شاشة النهارده: كل أرقام اليوم في مكان واحد + اختصارات الشغل.
/// كل رقم هنا مقروء من قاعدة البيانات لحظة فتح الشاشة، مفيش أي أرقام ثابتة.
/// </summary>
public sealed class DashboardPage : PageBase
{
    public override string PageTitle => "شاشة النهارده";

    private readonly UniformGrid _kpis = new() { Columns = 4, Margin = new Thickness(-4, 0, -4, 0) };
    private readonly UniformGrid _tiles = new() { Columns = 4, Margin = new Thickness(-4, 14, -4, 0) };
    private readonly StackPanel _docs = new();
    private readonly Grid _chart = new();
    private readonly TextBlock _alertLine = new();
    private readonly TextBlock _error = new() { Visibility = Visibility.Collapsed };

    public DashboardPage(AppServices s, ShellView shell) : base(s, shell)
    {
        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel();
        head.Children.Add(Ui.T("شاشة النهارده", 27, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = "كل أرقام النهارده في مكان واحد: بيع، شراء، خزنة، ومخزون — ومن هنا تبدأ أي شغل.",
            FontSize = 14, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 6, 0, 12)
        });
        _error.FontSize = 13;
        _error.Foreground = Theme.Red;
        _error.FontFamily = Theme.Font;
        _error.Margin = new Thickness(0, 0, 0, 8);
        _error.TextWrapping = TextWrapping.Wrap;
        head.Children.Add(_error);
        SetRow(head, 0);
        Children.Add(head);

        SetRow(_kpis, 1);
        Children.Add(_kpis);
        SetRow(_tiles, 2);
        Children.Add(_tiles);

        var bottom = BuildBottom();
        bottom.Margin = new Thickness(0, 10, 0, 0);
        SetRow(bottom, 3);
        Children.Add(bottom);

        Load();
    }

    private void Load()
    {
        TodayBoard b;
        try
        {
            b = S.Dashboard.Today();
        }
        catch (Exception ex)
        {
            _error.Text = "تعذر قراءة أرقام النهارده: " + ex.Message;
            _error.Visibility = Visibility.Visible;
            return;
        }

        _kpis.Children.Clear();
        _kpis.Children.Add(KpiCard("مبيعات النهارده", Money.Text(b.SalesTodayMinor), SalesSub(b), Theme.Text));
        _kpis.Children.Add(KpiCard("مشتريات النهارده", Money.Text(b.PurchasesTodayMinor), PurchasesSub(b), Theme.Text));
        _kpis.Children.Add(KpiCard("الخزنة", Money.Text(b.CashOnHandMinor), "النقدية المتاحة الآن", Theme.Green));
        _kpis.Children.Add(KpiCard("أصناف محتاجة طلب شراء", b.NeedPurchaseCount.ToString(), NeedSub(b), Theme.Red));

        _tiles.Children.Clear();
        _tiles.Children.Add(Tile("+", "فاتورة بيع", "أسرع حاجة هتعملها", "F2", "sales-new"));
        _tiles.Children.Add(Tile("↓", "فاتورة شراء", "من مورد لمخزن", "F3", "purchase-new"));
        _tiles.Children.Add(Tile("▣", "صنف جديد", "أو استيراد من إكسل", "F4", "products"));
        _tiles.Children.Add(Tile("▤", "تقرير", "PDF أو إكسل", "F5", "reports"));

        BuildDocs(b);
        BuildChart(b);
        _alertLine.Text = AlertText(b);
    }

    private Grid BuildBottom()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var docsCard = Card(Theme.White, Theme.Line, 18, 8);
        var docsInner = new StackPanel();
        docsInner.Children.Add(Section("آخر المستندات"));
        docsInner.Children.Add(_docs);
        docsCard.Child = docsInner;
        docsCard.Margin = new Thickness(0, 0, 7, 0);
        SetColumn(docsCard, 0);
        grid.Children.Add(docsCard);

        var right = new Grid();
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var chartCard = Card(Theme.White, Theme.Line, 18, 10);
        var chartInner = new Grid();
        chartInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        chartInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        chartInner.Children.Add(Section("مبيعات آخر 7 أيام"));
        _chart.Margin = new Thickness(0, 10, 0, 0);
        SetRow(_chart, 1);
        chartInner.Children.Add(_chart);
        chartCard.Child = chartInner;
        chartCard.Margin = new Thickness(7, 0, 0, 0);
        SetRow(chartCard, 0);
        right.Children.Add(chartCard);

        var alert = new Border
        {
            Background = Theme.B(0xFB, 0xF7, 0xEE), BorderBrush = Theme.B(0xE8, 0xD9, 0xB8),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 8, 16, 10), Margin = new Thickness(7, 10, 0, 0)
        };
        var ap = new StackPanel();
        ap.Children.Add(new TextBlock
        {
            Text = "محتاج انتباهك", FontSize = 15, FontWeight = FontWeights.Bold,
            Foreground = Theme.B(0x8A, 0x6A, 0x2F), FontFamily = Theme.Font
        });
        _alertLine.FontSize = 13;
        _alertLine.Foreground = Theme.Muted;
        _alertLine.FontFamily = Theme.Font;
        _alertLine.Margin = new Thickness(0, 6, 0, 0);
        _alertLine.TextWrapping = TextWrapping.Wrap;
        ap.Children.Add(_alertLine);
        alert.Child = ap;
        SetRow(alert, 1);
        right.Children.Add(alert);

        SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }

    private void BuildDocs(TodayBoard b)
    {
        _docs.Children.Clear();
        if (b.Docs.Count == 0)
        {
            _docs.Children.Add(new TextBlock
            {
                Text = "لسه مفيش مستندات. ابدأ بفاتورة بيع من الاختصار اللي فوق.",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 10, 0, 0)
            });
            return;
        }
        foreach (var d in b.Docs) _docs.Children.Add(DocRow(d));
    }

    private void BuildChart(TodayBoard b)
    {
        _chart.Children.Clear();
        _chart.ColumnDefinitions.Clear();
        if (b.Week.Count == 0) return;

        var weekTotal = b.Week.Sum(x => x.AmountMinor);
        _chart.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (weekTotal <= 0)
        {
            _chart.Children.Add(new TextBlock
            {
                Text = "لسه مفيش مبيعات في آخر 7 أيام — أول فاتورة بيع هتظهر هنا.",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(10, 16, 10, 16)
            });
            return;
        }

        var max = Math.Max(1, b.Week.Max(x => x.AmountMinor));
        for (var i = 0; i < b.Week.Count; i++)
        {
            var (label, amount) = b.Week[i];
            var isToday = i == b.Week.Count - 1;
            if (i > 0) _chart.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var col = new Grid { Margin = new Thickness(2, 0, 2, 0) };
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Math.Max(0.001, max - amount), GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Math.Max(max * 0.03, amount), GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            if (amount > 0)
            {
                var val = new TextBlock
                {
                    Text = Money.Text(amount), FontSize = 10.5, Foreground = Theme.Muted, FontFamily = Theme.Font,
                    HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 0, 0, 3)
                };
                SetRow(val, 0);
                col.Children.Add(val);
            }

            var bar = new Border
            {
                Background = isToday ? Theme.Gold : Theme.B(0xD8, 0xE1, 0xEA),
                CornerRadius = new CornerRadius(5, 5, 0, 0),
                ToolTip = Money.Text(amount),
                MinHeight = amount > 0 ? 4 : 0
            };
            SetRow(bar, 2);
            col.Children.Add(bar);

            var day = new TextBlock
            {
                Text = label, FontSize = 10.5, Foreground = isToday ? Theme.Text : Theme.Muted,
                FontFamily = Theme.Font, HorizontalAlignment = HorizontalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
                FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(0, 6, 0, 0)
            };
            SetRow(day, 3);
            col.Children.Add(day);

            SetColumn(col, i);
            _chart.Children.Add(col);
        }

        // خط الأساس: بيمنع الشارت إنه يبان كأنه بايظ لما الأرقام صغيرة.
        var baseline = new Border { Height = 1, Background = Theme.Line, VerticalAlignment = VerticalAlignment.Bottom };
        SetRow(baseline, 2);
        Grid.SetColumnSpan(baseline, b.Week.Count);
        _chart.Children.Add(baseline);
    }

    /// <summary>تاريخ المستند بالعربي: "النهارده" لو النهارده، وإلا يوم وشهر.</summary>
    private static string DateLine(TodayDocRow d)
    {
        if (DateTime.TryParse(d.DocumentDate, out var date))
            return date.Date == DateTime.Today ? "النهارده " + d.TimeText : ArDate.DayMonth(date);
        return d.TimeText;
    }

    private static Border DocRow(TodayDocRow d)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });

        // الرقم بادئه علامة اتجاه لاتجاه واحد، عشان الأرقام ما تتقلبش في الواجهة العربية.
        var no = new TextBlock
        {
            Text = "\u200E" + d.DocumentNo, FontSize = 12.5, Foreground = Theme.Muted,
            FontFamily = Theme.Font, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = d.DocumentNo
        };
        row.Children.Add(no);

        var who = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        who.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(d.PartyName) ? "بدون طرف" : d.PartyName, FontSize = 14,
            FontWeight = FontWeights.Bold, Foreground = Theme.Text, FontFamily = Theme.Font,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 210
        });
        who.Children.Add(new TextBlock
        {
            Text = "· " + d.TypeText, FontSize = 12.5, Foreground = Theme.Muted,
            FontFamily = Theme.Font, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        });
        SetColumn(who, 1);
        row.Children.Add(who);

        var pill = new Border
        {
            Background = d.IsCash ? Theme.B(0xEA, 0xF4, 0xEE) : Theme.B(0xFB, 0xF7, 0xEE),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 2, 9, 2),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = d.IsCash ? "نقدي" : "آجل", FontSize = 12, FontWeight = FontWeights.Bold,
                Foreground = d.IsCash ? Theme.Green : Theme.B(0x8A, 0x6A, 0x2F), FontFamily = Theme.Font
            }
        };
        SetColumn(pill, 2);
        row.Children.Add(pill);

        var tot = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        tot.Children.Add(new TextBlock
        {
            Text = Money.Text(d.GrandTotalMinor), FontSize = 14, FontWeight = FontWeights.Bold,
            Foreground = Theme.Text, FontFamily = Theme.Font, HorizontalAlignment = HorizontalAlignment.Left
        });
        var when = DateLine(d);
        if (when.Length > 0)
            tot.Children.Add(new TextBlock
            {
                Text = when, FontSize = 11.5, Foreground = Theme.Muted,
                FontFamily = Theme.Font, HorizontalAlignment = HorizontalAlignment.Left
            });
        SetColumn(tot, 3);
        row.Children.Add(tot);

        return new Border
        {
            BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 7, 0, 7), Child = row
        };
    }

    private Border Tile(string glyph, string title, string hint, string key, string navKey)
    {
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = glyph, FontSize = 22, Foreground = Theme.Gold, FontFamily = Theme.Font });
        text.Children.Add(new TextBlock
        {
            Text = title, FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Theme.White,
            FontFamily = Theme.Font, Margin = new Thickness(0, 4, 0, 2)
        });
        text.Children.Add(new TextBlock
        {
            Text = hint, FontSize = 12.5, Foreground = Theme.B(0xB9, 0xC6, 0xD6), FontFamily = Theme.Font,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(text);
        var badge = new Border
        {
            Background = Theme.B(0x2C, 0x41, 0x59), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = key, FontSize = 11.5, Foreground = Theme.B(0xC9, 0xD6, 0xE4), FontFamily = Theme.Font
            }
        };
        SetColumn(badge, 1);
        grid.Children.Add(badge);

        var tile = new Border
        {
            Background = Theme.Navy, CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 10, 18, 10),
            Margin = new Thickness(4, 0, 4, 0), Cursor = System.Windows.Input.Cursors.Hand, Child = grid
        };
        tile.MouseLeftButtonUp += (_, _) => Shell.Navigate(navKey);
        tile.MouseEnter += (_, _) => tile.Background = Theme.NavyLight;
        tile.MouseLeave += (_, _) => tile.Background = Theme.Navy;
        return tile;
    }

    private static Border KpiCard(string label, string value, string sub, Brush color)
    {
        var p = new StackPanel();
        p.Children.Add(new TextBlock { Text = label, FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font });
        p.Children.Add(new TextBlock
        {
            Text = value, FontSize = 33, FontWeight = FontWeights.Bold, Foreground = color,
            FontFamily = Theme.Font, Margin = new Thickness(0, 2, 0, 2), TextTrimming = TextTrimming.CharacterEllipsis
        });
        p.Children.Add(new TextBlock
        {
            Text = sub, FontSize = 12.5, Foreground = Theme.Muted, FontFamily = Theme.Font,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        var card = Card(Theme.White, Theme.Line, 18, 10);
        card.Child = p;
        card.Margin = new Thickness(4, 0, 4, 0);
        return card;
    }

    private static Border Card(Brush bg, Brush border, double padX, double padY) => new()
    {
        Background = bg, BorderBrush = border, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(14), Padding = new Thickness(padX, padY, padX, padY)
    };

    private static TextBlock Section(string title) => new()
    {
        Text = title, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Theme.Text,
        FontFamily = Theme.Font, Margin = new Thickness(0, 4, 0, 2)
    };

    private static string SalesSub(TodayBoard b)
    {
        if (b.SalesTodayMinor == 0) return "لسه مفيش فواتير بيع النهارده";
        if (b.SalesCreditMinor == 0) return "كلها نقدي " + Money.Text(b.SalesCashMinor);
        if (b.SalesCashMinor == 0) return "كلها آجل " + Money.Text(b.SalesCreditMinor);
        return "نقدي " + Money.Text(b.SalesCashMinor) + " · آجل " + Money.Text(b.SalesCreditMinor);
    }

    private static string PurchasesSub(TodayBoard b)
    {
        if (b.PurchasesTodayMinor == 0) return "لسه مفيش فواتير شراء النهارده";
        if (b.PurchasesCreditMinor >= b.PurchasesTodayMinor) return "كلها آجل للمورد";
        if (b.PurchasesCreditMinor == 0) return "كلها نقدي";
        return "منها آجل " + Money.Text(b.PurchasesCreditMinor);
    }

    private static string NeedSub(TodayBoard b)
    {
        var parts = new List<string>();
        if (b.LowStockCount > 0) parts.Add(Ui.Count(b.LowStockCount, "صنف تحت الحد", "صنفين تحت الحد", "أصناف تحت الحد"));
        if (b.OutOfStockCount > 0) parts.Add(Ui.Count(b.OutOfStockCount, "صنف خلص", "صنفين خلصوا", "أصناف خلصت"));
        return parts.Count == 0 ? "كله تمام، مفيش نقص" : string.Join(" + ", parts);
    }

    private static string AlertText(TodayBoard b)
    {
        var parts = new List<string>();
        if (b.NeedPurchaseCount > 0)
            parts.Add(Ui.Count(b.NeedPurchaseCount, "صنف محتاج", "صنفين محتاجين", "أصناف محتاجة") + " طلب شراء");
        if (b.OverdueCustomers > 0)
            parts.Add(Ui.Count(b.OverdueCustomers, "عميل واحد", "عميلين", "عملاء") + " عليهم آجل متأخر");
        return parts.Count == 0
            ? "مفيش حاجة محتاجة انتباهك دلوقتي: المخزون فوق الحد وكل الآجل في ميعاده."
            : string.Join(" · ", parts);
    }
}
