using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// كشف حساب عميل: كل حركة بالترتيب — فاتورة داخلة، دفعة خارجة، والرصيد بعد كل حركة.
/// </summary>
public sealed class StatementsPage : PageBase
{
    public override string PageTitle => "كشف حساب عميل";

    /// <summary>العميل اللي جاي من شاشة العملاء؛ بيتقرأ مرة واحدة وبعدين يتشال.</summary>
    public static long? PendingPartyId;

    private readonly ComboBox _party = Ui.CbRaw(Array.Empty<object>(), null, 260, "Name");
    private readonly DatePicker _from = Ui.Dp(new DateTime(DateTime.Today.Year, 1, 1).ToString("yyyy-MM-dd"), 140);
    private readonly DatePicker _to = Ui.Dp(Ui.Today, 140);
    private readonly StackPanel _rows = new();
    private readonly TextBlock _cname = new() { FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Theme.Text, FontFamily = Theme.Font };
    private readonly TextBlock _cmeta = new() { FontSize = 12.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 3, 0, 0) };
    private readonly TextBlock _cbig = new() { FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Theme.Navy, FontFamily = Theme.Font };
    private readonly TextBlock _cnb = new() { FontSize = 12.5, Foreground = Theme.B(0x9A, 0x6B, 0x1E), FontFamily = Theme.Font };
    private readonly UniformGrid _kpis = new() { Columns = 3, Margin = new Thickness(-4, 0, -4, 0) };
    private ReportTable? _table;

    public StatementsPage(AppServices s, ShellView shell) : base(s, shell)
    {
        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel();
        head.Children.Add(Ui.T("كشف حساب عميل", 26, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = "كل حركة على العميل بالترتيب: فاتورة داخلة، دفعة خارجة، والرصيد بعد كل حركة.",
            FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 5, 0, 10)
        });

        var picker = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        _party.Height = 36;
        _party.FontSize = 13.5;
        _party.Width = 260;
        _party.SelectionChanged += (_, _) => Reload();
        _from.Width = 130;
        _to.Width = 130;
        _from.SelectedDateChanged += (_, _) => Reload();
        _to.SelectedDateChanged += (_, _) => Reload();
        picker.Children.Add(Ui.T("العميل", 12.5, false, Theme.Muted));
        picker.Children.Add(_party);
        picker.Children.Add(Ui.T("من", 12.5, false, Theme.Muted));
        picker.Children.Add(_from);
        picker.Children.Add(Ui.T("إلى", 12.5, false, Theme.Muted));
        picker.Children.Add(_to);
        head.Children.Add(picker);
        SetRow(head, 0);
        Children.Add(head);

        var row1_1 = BuildHeaderCard();
        SetRow(row1_1, 1);
        Children.Add(row1_1);
        var kpiHost = _kpis;
        kpiHost.Margin = new Thickness(-4, 10, -4, 0);
        SetRow(kpiHost, 2);
        Children.Add(kpiHost);
        var row3_2 = BuildTable();
        SetRow(row3_2, 3);
        Children.Add(row3_2);

        LoadParties();
        Reload();
    }

    private UIElement BuildHeaderCard()
    {
        var left = new StackPanel();
        left.Children.Add(_cname);
        left.Children.Add(_cmeta);
        left.Children.Add(new TextBlock
        {
            Text = "الرصيد المستحق الآن", FontSize = 12.5, Foreground = Theme.Muted,
            FontFamily = Theme.Font, Margin = new Thickness(0, 8, 0, 0)
        });
        left.Children.Add(_cbig);
        left.Children.Add(_cnb);

        var actions = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var receipt = Ui.Btn("+ سند قبض", () =>
        {
            if (_party.SelectedItem is Party p) ReceiptPage.PendingPartyId = p.Id;
            Shell.Navigate("receipt");
        }, false, false, 0);
        receipt.Background = Theme.Gold;
        receipt.Foreground = Theme.Navy;
        receipt.FontWeight = FontWeights.Bold;
        receipt.Height = 42;
        actions.Children.Add(receipt);

        var print = Ui.Btn("طباعة الكشف", Print, false, false, 0);
        print.Height = 42;
        print.Margin = new Thickness(0, 8, 0, 0);
        actions.Children.Add(print);

        var export = Ui.Btn("تصدير PDF / إكسل", Export, false, false, 0);
        export.Height = 42;
        export.Margin = new Thickness(0, 8, 0, 0);
        actions.Children.Add(export);

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        g.Children.Add(left);
        SetColumn(actions, 1);
        g.Children.Add(actions);

        return new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 12, 20, 12), Child = g
        };
    }

    private UIElement BuildTable()
    {
        var card = new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(8), Margin = new Thickness(0, 10, 0, 0)
        };
        var stack = new Grid();
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var h = new Grid();
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 210 });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
        void H(string t, int c) { var el = Ui.Muted(t, 12.5); SetColumn(el, c); el.HorizontalAlignment = c >= 2 ? HorizontalAlignment.Center : HorizontalAlignment.Left; el.TextAlignment = c >= 2 ? TextAlignment.Center : TextAlignment.Left; h.Children.Add(el); }
        H("التاريخ", 0); H("المستند", 1); H("مدين (فاتورة)", 2); H("دائن (دفعة)", 3); H("الرصيد", 4);
        stack.Children.Add(new Border
        {
            Background = Theme.B(0xF7, 0xF9, 0xFB), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 2), Child = h
        });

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

    private void LoadParties()
    {
        _party.Items.Clear();
        foreach (var p in S.Md.Parties("Customer", null, false)) _party.Items.Add(p);
        if (PendingPartyId.HasValue)
        {
            var match = _party.Items.Cast<Party>().FirstOrDefault(x => x.Id == PendingPartyId.Value);
            if (match != null) _party.SelectedItem = match;
            PendingPartyId = null;
        }
        if (_party.SelectedItem == null && _party.Items.Count > 0) _party.SelectedIndex = 0;
    }

    private void Reload()
    {
        _rows.Children.Clear();
        _kpis.Children.Clear();
        if (_party.SelectedItem is not Party party)
        {
            _cname.Text = "مفيش عملاء لسه";
            _cmeta.Text = "ضيف عميل من شاشة العملاء الأول";
            _cbig.Text = "0.00";
            _cnb.Text = "";
            _kpis.Children.Clear();
            _table = null;
            return;
        }

        var from = _from.SelectedDate?.ToString("yyyy-MM-dd");
        var to = _to.SelectedDate?.ToString("yyyy-MM-dd");
        var rows = S.Treasury.PartyStatement("Customer", party.Id, from, to);
        _table = S.Reports.PartyStatement("Customer", party.Id, from, to);

        var meta = new List<string>();
        if (!string.IsNullOrWhiteSpace(party.Area)) meta.Add(party.Area);
        if (!string.IsNullOrWhiteSpace(party.Phone)) meta.Add(party.Phone);
        if (party.PaymentTermsDays > 0) meta.Add("آجل " + party.PaymentTermsDays + " يوم");
        _cname.Text = party.Name;
        _cmeta.Text = string.Join(" · ", meta);

        var balance = rows.Count > 0 ? rows[^1].BalanceMinor : 0;
        _cbig.Text = Money.Text(balance) + " ج.م";
        var open = S.Treasury.OpenDocuments("Customer", party.Id);
        var nowDue = open.Where(d => string.IsNullOrWhiteSpace(d.DueDate) || ParseDate(d.DueDate) <= DateTime.Today)
            .Sum(d => d.GrandTotalMinor - d.PaidTotalMinor);
        _cnb.Text = open.Count == 0
            ? "مفيش فواتير مفتوحة"
            : "منها " + Money.Text(nowDue) + " مستحقة الآن · " + Ui.Count(open.Count, "فاتورة واحدة", "فاتورتين", "فواتير") + " مفتوحة";

        var debit = rows.Sum(r => r.DebitMinor);
        var credit = rows.Sum(r => r.CreditMinor);
        _kpis.Children.Add(Kpi("إجمالي المبيعات", Money.Text(debit),
            Ui.Count(rows.Count(r => r.DebitMinor > 0), "فاتورة واحدة", "فاتورتين", "فواتير"), Theme.Text));
        _kpis.Children.Add(Kpi("إجمالي المدفوع", Money.Text(credit),
            Ui.Count(rows.Count(r => r.CreditMinor > 0), "سند واحد", "سندين", "سندات"), Theme.Green));
        _kpis.Children.Add(Kpi("الرصيد الحالي", Money.Text(balance),
            rows.Count > 0 ? "آخر حركة: " + DisplayDate(rows[^1].Date) : "مفيش حركة", Theme.Navy));

        foreach (var r in rows)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 210 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });

            void C(UIElement el, int col, bool bold = false, Brush? color = null)
            {
                if (el is FrameworkElement fe)
                {
                    fe.HorizontalAlignment = col >= 2 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                    fe.VerticalAlignment = VerticalAlignment.Center;
                    if (el is TextBlock tbA) tbA.TextAlignment = col >= 2 ? TextAlignment.Center : TextAlignment.Left;
                }
                SetColumn(el, col);
                g.Children.Add(el);
            }

            C(new TextBlock { Text = DisplayDate(r.Date), FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font }, 0);
            var doc = new StackPanel();
            var docLine = new TextBlock { Text = r.Kind + (string.IsNullOrWhiteSpace(r.Ref) ? "" : " رقم " + r.Ref), FontSize = 13.5, FontFamily = Theme.Font, Foreground = Theme.Text, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.None };
            docLine.ToolTip = docLine.Text;
            doc.Children.Add(docLine);
            // لو الوصف هو نفس اسم الحركة (زي "رصيد افتتاحي") مش بنكرره تحت نفسه
            if (!string.IsNullOrWhiteSpace(r.Description)
                && !string.Equals(r.Description.Trim(), r.Kind.Trim(), StringComparison.OrdinalIgnoreCase))
                doc.Children.Add(new TextBlock { Text = r.Description, FontSize = 11.5, FontFamily = Theme.Font, Foreground = Theme.Muted, TextTrimming = TextTrimming.CharacterEllipsis });
            C(doc, 1);
            C(new TextBlock { Text = r.DebitText, FontSize = 13.5, FontFamily = Theme.Font, Foreground = Theme.Text }, 2);
            C(new TextBlock { Text = r.CreditText, FontSize = 13.5, FontFamily = Theme.Font, Foreground = Theme.Green }, 3);
            C(new TextBlock { Text = r.BalanceText, FontSize = 13.5, FontWeight = FontWeights.Bold, FontFamily = Theme.Font, Foreground = Theme.Text }, 4);

            _rows.Children.Add(new Border
            {
                BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 6, 14, 6), Child = g
            });
        }
        if (rows.Count == 0)
            _rows.Children.Add(new TextBlock
            {
                Text = "مفيش حركات على العميل ده في الفترة المختارة.",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(14, 20, 14, 20)
            });
    }

    private static Border Kpi(string label, string value, string sub, Brush color)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = label, FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font });
        stack.Children.Add(new TextBlock
        {
            Text = value, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = color,
            FontFamily = Theme.Font, Margin = new Thickness(0, 3, 0, 3)
        });
        stack.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Theme.Muted, FontFamily = Theme.Font });
        return new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 10), Margin = new Thickness(4, 0, 4, 0),
            Child = stack
        };
    }

    private static DateTime ParseDate(string s) => DateTime.TryParse(s, out var d) ? d : DateTime.Today;

    private static string DisplayDate(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        var d = ParseDate(s);
        return d.Year == DateTime.Today.Year ? ArDate.DayName(d) + " " + d.Day + " " + ArDate.Long(d).Split(' ')[2] : d.ToString("yyyy-MM-dd");
    }

    private void Print()
    {
        if (_table == null) { Ui.Warn("اختار عميل الأول."); return; }
        PrintService.PrintTable(_table, S.Settings);
    }

    private void Export()
    {
        if (_table == null) { Ui.Warn("اختار عميل الأول."); return; }
        var dlg = new SaveFileDialog
        {
            FileName = "كشف-حساب-" + (_party.SelectedItem as Party)?.Name + ".pdf",
            Filter = "PDF|*.pdf|Excel|*.xlsx"
        };
        if (dlg.ShowDialog() != true) return;
        if (dlg.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            ExcelExporter.Export(_table, dlg.FileName, S.Settings);
        else
        {
            PdfExporter.Export(_table, dlg.FileName, S.Settings);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
        }
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }
}
