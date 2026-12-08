using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>
/// سند قبض / سند صرف: بتسجّل اللي اتدفع، وتوزّعه على الفواتير المفتوحة (الأقدم الأول) — والرصيد يتحدّث فوراً.
/// </summary>
public sealed class ReceiptPage : PageBase
{
    public override string PageTitle => _direction == "Receipt" ? "سند قبض" : "سند صرف";

    public static long? PendingPartyId;

    private sealed class AllocRow
    {
        public Document Doc = new();
        public CheckBox Check = new();
        public TextBox Amount = new();
        public long RemainingMinor => Doc.GrandTotalMinor - Doc.PaidTotalMinor;
    }

    private readonly string _direction;
    private readonly ComboBox _party = Ui.CbRaw(Array.Empty<object>(), null, 0, "Name");
    private readonly ComboBox _cash = Ui.CbRaw(Array.Empty<object>(), null, 0, "Name");
    private readonly TextBox _amount = new();
    private readonly TextBox _notes = Ui.Tb("", 320);
    private readonly TextBox _reference = Ui.Tb("", 200);
    private readonly StackPanel _allocRows = new();
    private readonly TextBlock _partyHint = Ui.Muted("", 11.5);
    private readonly TextBlock _allocated = new() { FontSize = 15, FontWeight = FontWeights.Bold, FontFamily = Theme.Font, Foreground = Theme.Text };
    private readonly TextBlock _unallocated = new() { FontSize = 15, FontWeight = FontWeights.Bold, FontFamily = Theme.Font, Foreground = Theme.Green };
    private readonly TextBlock _balanceAfter = new() { FontSize = 13.5, FontWeight = FontWeights.Bold, FontFamily = Theme.Font, Foreground = Theme.Text };
    private readonly List<AllocRow> _rows = new();
    private readonly Button _cashBtn;
    private readonly Button _transferBtn;
    private readonly Button _chequeBtn;
    private string _method = "نقدي";

    public ReceiptPage(AppServices s, ShellView shell, string direction) : base(s, shell)
    {
        _direction = direction;
        _cashBtn = Segment("نقدي", () => SetMethod("نقدي"));
        _transferBtn = Segment("تحويل", () => SetMethod("تحويل"));
        _chequeBtn = Segment("شيك", () => SetMethod("شيك"));

        Margin = new Thickness(12, 8, 12, 2);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel();
        head.Children.Add(Ui.T(PageTitle, 26, true, Theme.Text));
        head.Children.Add(new TextBlock
        {
            Text = _direction == "Receipt"
                ? "بتسجّل اللي العميل دفعه، وتوزّعه على فواتيره المفتوحة — والرصيد يتحدّث فوراً."
                : "بتسجّل اللي دفعته للمورد، وتوزّعه على فواتيره المفتوحة — والرصيد يتحدّث فوراً.",
            FontSize = 13.5, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(0, 5, 0, 12)
        });
        SetRow(head, 0);
        Children.Add(head);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(BuildForm());
        var alloc = BuildAllocation();
        SetColumn(alloc, 1);
        body.Children.Add(alloc);
        SetRow(body, 1);
        Children.Add(body);

        _party.SelectionChanged += (_, _) => OnPartyChanged();
        _amount.TextChanged += (_, _) => RecalcAlloc();
        LoadLookups();
    }

    private static Button Segment(string text, Action click)
    {
        var b = new Button
        {
            Content = text, FontFamily = Theme.Font, FontSize = 13.5, BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand, Background = Brushes.Transparent, Foreground = Theme.Muted,
            Height = 34
        };
        b.Click += (_, _) => click();
        return b;
    }

    private void SetMethod(string method)
    {
        _method = method;
        foreach (var (btn, name) in new[] { (_cashBtn, "نقدي"), (_transferBtn, "تحويل"), (_chequeBtn, "شيك") })
        {
            var on = name == method;
            btn.Background = on ? Theme.Navy : Brushes.Transparent;
            btn.Foreground = on ? Theme.White : Theme.Muted;
            btn.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
        }
    }

    private UIElement BuildForm()
    {
        _party.Width = double.NaN;
        _party.HorizontalAlignment = HorizontalAlignment.Stretch;
        _party.Height = 38;
        _party.FontSize = 14;
        _party.FontWeight = FontWeights.Bold;

        _amount.Width = double.NaN;
        _amount.HorizontalAlignment = HorizontalAlignment.Stretch;
        _amount.Height = 52;
        _amount.FontSize = 24;
        _amount.FontWeight = FontWeights.Bold;
        _amount.TextAlignment = TextAlignment.Left;
        _amount.VerticalContentAlignment = VerticalAlignment.Center;
        _amount.Text = "0.00";
        _amount.BorderBrush = Theme.Gold;
        _amount.BorderThickness = new Thickness(1.4);
        _amount.FontFamily = Theme.Font;

        _cash.Width = double.NaN;
        _cash.HorizontalAlignment = HorizontalAlignment.Stretch;
        _cash.Height = 38;
        _cash.FontSize = 13.5;

        var seg = new Border
        {
            Background = Theme.B(0xF7, 0xF9, 0xFB), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4), Margin = new Thickness(0, 6, 0, 0)
        };
        var segGrid = new Grid();
        for (var i = 0; i < 3; i++) segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        SetColumn(_cashBtn, 0); SetColumn(_transferBtn, 1); SetColumn(_chequeBtn, 2);
        segGrid.Children.Add(_cashBtn);
        segGrid.Children.Add(_transferBtn);
        segGrid.Children.Add(_chequeBtn);
        seg.Child = segGrid;
        SetMethod("نقدي");

        var stack = new StackPanel();
        stack.Children.Add(Label(_direction == "Receipt" ? "العميل" : "المورد"));
        stack.Children.Add(_party);
        stack.Children.Add(_partyHint);
        stack.Children.Add(Label("المبلغ المستلم", 14));
        stack.Children.Add(_amount);
        stack.Children.Add(Label("طريقة الدفع", 14));
        stack.Children.Add(seg);
        stack.Children.Add(Label(_direction == "Receipt" ? "يدخل على خزنة" : "يخرج من خزنة", 14));
        stack.Children.Add(_cash);
        stack.Children.Add(Label("مرجع / رقم الشيك", 14));
        stack.Children.Add(_reference);
        stack.Children.Add(Label("ملاحظة", 14));
        stack.Children.Add(_notes);

        var save = Ui.Btn("حفظ وطباعة السند", () => Save(true), false, false, 0);
        save.Background = Theme.Gold;
        save.Foreground = Theme.Navy;
        save.FontWeight = FontWeights.Bold;
        save.FontSize = 15;
        save.Height = 42;
        save.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(save);

        var saveOnly = Ui.Btn("حفظ فقط", () => Save(false), false, false, 0);
        saveOnly.Height = 38;
        saveOnly.Margin = new Thickness(0, 6, 0, 0);
        stack.Children.Add(saveOnly);

        return new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 10),
            Margin = new Thickness(0, 0, 14, 0),
            Child = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
    }

    private static TextBlock Label(string text, double top = 0) => new()
    {
        Text = text, FontSize = 12.5, Foreground = Theme.Muted, FontFamily = Theme.Font,
        Margin = new Thickness(0, top == 0 ? 6 : top - 4, 0, 3)
    };

    private UIElement BuildAllocation()
    {
        var card = new Border
        {
            Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 12, 16, 12)
        };
        var stack = new Grid();
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new StackPanel();
        top.Children.Add(new TextBlock
        {
            Text = "توزيع المبلغ على الفواتير المفتوحة", FontSize = 15.5, FontWeight = FontWeights.Bold,
            Foreground = Theme.Text, FontFamily = Theme.Font, Margin = new Thickness(0, 0, 0, 6)
        });
        var h = new Grid();
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        h.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        void H(string t, int c) { var el = Ui.Muted(t, 12.5); SetColumn(el, c); el.HorizontalAlignment = HorizontalAlignment.Left; h.Children.Add(el); }
        H("", 0); H("الفاتورة", 1); H("المستحق", 2); H("المخصص", 3); H("المتبقي", 4);
        top.Children.Add(new Border
        {
            Background = Theme.B(0xF7, 0xF9, 0xFB), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(12, 9, 12, 9), Child = h
        });
        stack.Children.Add(top);

        var scroller = new ScrollViewer
        {
            Content = _allocRows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 4, 0, 0)
        };
        SetRow(scroller, 1);
        stack.Children.Add(scroller);

        var footer = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        var totals = new Grid();
        totals.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        totals.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = new StackPanel();
        left.Children.Add(Ui.Muted("المبلغ الموزّع", 12.5));
        left.Children.Add(_allocated);
        var right = new StackPanel();
        right.Children.Add(Ui.Muted("باقي غير موزّع", 12.5));
        right.Children.Add(_unallocated);
        totals.Children.Add(left);
        SetColumn(right, 1);
        totals.Children.Add(right);
        footer.Children.Add(totals);

        var balanceRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        balanceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        balanceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var lbl = Ui.Muted("الرصيد بعد السند", 13);
        SetColumn(lbl, 0);
        SetColumn(_balanceAfter, 1);
        balanceRow.Children.Add(lbl);
        balanceRow.Children.Add(_balanceAfter);
        footer.Children.Add(balanceRow);

        footer.Children.Add(new TextBlock
        {
            Text = "الدفعة توزّع أوتوماتيك على الأقدم الأول — وتقدر تعدّل أي مبلغ بنفسك.",
            FontSize = 12, Foreground = Theme.Muted, FontFamily = Theme.Font,
            Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap
        });
        SetRow(footer, 2);
        stack.Children.Add(footer);

        card.Child = stack;
        return card;
    }

    private void LoadLookups()
    {
        S.Treasury.EnsureDefaultCashAccount();
        _cash.Items.Clear();
        foreach (var a in S.Treasury.CashAccounts(true)) _cash.Items.Add(a);
        if (_cash.Items.Count > 0) _cash.SelectedIndex = 0;

        _party.Items.Clear();
        var kind = _direction == "Receipt" ? "Customer" : "Supplier";
        foreach (var p in S.Md.Parties(kind, null, true)) _party.Items.Add(p);
        if (PendingPartyId.HasValue)
        {
            var match = _party.Items.Cast<Party>().FirstOrDefault(x => x.Id == PendingPartyId.Value);
            if (match != null) _party.SelectedItem = match;
            PendingPartyId = null;
        }
        if (_party.SelectedItem == null && _party.Items.Count > 0) _party.SelectedIndex = 0;
        OnPartyChanged();
    }

    private void OnPartyChanged()
    {
        var party = _party.SelectedItem as Party;
        _rows.Clear();
        _allocRows.Children.Clear();
        if (party == null)
        {
            _partyHint.Text = _direction == "Receipt" ? "مفيش عملاء لسه" : "مفيش موردين لسه";
            RecalcAlloc();
            return;
        }
        var kind = _direction == "Receipt" ? "Customer" : "Supplier";
        var open = S.Treasury.OpenDocuments(kind, party.Id);
        var due = open.Sum(x => x.GrandTotalMinor - x.PaidTotalMinor);
        _partyHint.Text = due > 0
            ? "إجمالي المستحق عليه " + Money.Text(party.Balance) + " ج.م — منها " + Money.Text(due) + " ج.م في "
              + Ui.Count(open.Count, "فاتورة واحدة مفتوحة", "فاتورتين مفتوحتين", "فواتير مفتوحة")
            : "مفيش فواتير مفتوحة — السند هيتسجل على حسابه كدفعة";
        if (_direction == "Payment")
            _partyHint.Text = due > 0
                ? "ليه " + Money.Text(due) + " ج.م — " + Ui.Count(open.Count, "فاتورة واحدة مفتوحة", "فاتورتين مفتوحتين", "فواتير مفتوحة")
                : "مفيش فواتير مفتوحة — السند هيتسجل على حسابه كدفعة";

        foreach (var doc in open)
        {
            var row = new AllocRow { Doc = doc };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });

            row.Check.IsChecked = true;
            row.Check.VerticalAlignment = VerticalAlignment.Center;
            row.Check.Foreground = Theme.Gold;
            row.Check.Checked += (_, _) => RecalcAlloc();
            row.Check.Unchecked += (_, _) => RecalcAlloc();
            SetColumn(row.Check, 0);
            g.Children.Add(row.Check);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = "فاتورة بيع رقم " + doc.DocumentNo, FontSize = 13.5, FontFamily = Theme.Font,
                Foreground = Theme.Text, FontWeight = FontWeights.Bold
            });
            info.Children.Add(new TextBlock
            {
                Text = doc.DocumentDate + (string.IsNullOrWhiteSpace(doc.DueDate) ? "" : " · استحقاق " + doc.DueDate),
                FontSize = 11.5, FontFamily = Theme.Font, Foreground = Theme.Muted
            });
            SetColumn(info, 1);
            g.Children.Add(info);

            var dueCell = new TextBlock
            {
                Text = Money.Text(doc.GrandTotalMinor), FontSize = 13.5, FontFamily = Theme.Font,
                Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            SetColumn(dueCell, 2);
            g.Children.Add(dueCell);

            row.Amount.Text = "0.00";
            row.Amount.Width = 96;
            row.Amount.FontSize = 13.5;
            row.Amount.FontWeight = FontWeights.Bold;
            row.Amount.FontFamily = Theme.Font;
            row.Amount.BorderBrush = Theme.Gold;
            row.Amount.TextAlignment = TextAlignment.Left;
            row.Amount.VerticalAlignment = VerticalAlignment.Center;
            row.Amount.HorizontalAlignment = HorizontalAlignment.Left;
            row.Amount.TextChanged += (_, _) => UpdateFooter();
            SetColumn(row.Amount, 3);
            g.Children.Add(row.Amount);

            var left = new TextBlock
            {
                Text = Money.Text(row.RemainingMinor), FontSize = 13.5, FontFamily = Theme.Font,
                Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            SetColumn(left, 4);
            g.Children.Add(left);

            _allocRows.Children.Add(new Border
            {
                BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 6, 12, 6), Child = g
            });
            _rows.Add(row);
        }

        if (_rows.Count == 0)
            _allocRows.Children.Add(new TextBlock
            {
                Text = "مفيش فواتير مفتوحة على الطرف ده. السند هيتسجل كدفعة على الحساب.",
                FontSize = 13, Foreground = Theme.Muted, FontFamily = Theme.Font, Margin = new Thickness(12, 18, 12, 18)
            });

        RecalcAlloc();
    }

    /// <summary>توزيع أوتوماتيك على الأقدم الأول، مع احترام أي مبلغ عدّله المستخدم بنفسه.</summary>
    private void RecalcAlloc()
    {
        var amount = Ui.ParseMoney(_amount.Text);
        var auto = true;
        foreach (var r in _rows)
        {
            if (r.Amount.Text != "0.00" && r.Amount.Text.Trim().Length > 0 && Ui.ParseMoney(r.Amount.Text) != 0) { auto = false; break; }
        }
        if (auto)
        {
            var left = amount;
            foreach (var r in _rows)
            {
                if (r.Check.IsChecked != true) { r.Amount.Text = "0.00"; continue; }
                var take = Math.Min(left, r.RemainingMinor);
                if (take < 0) take = 0;
                r.Amount.Text = Money.Text(take);
                left -= take;
            }
        }
        UpdateFooter();
    }

    private void UpdateFooter()
    {
        var amount = Ui.ParseMoney(_amount.Text);
        var allocated = _rows.Sum(r => Ui.ParseMoney(r.Amount.Text));
        _allocated.Text = Money.Text(allocated) + " من " + Money.Text(amount);
        var rest = amount - allocated;
        _unallocated.Text = Money.Text(rest);
        _unallocated.Foreground = rest > 0 ? Theme.B(0x9A, 0x6B, 0x1E) : Theme.Green;

        var party = _party.SelectedItem as Party;
        var baseBalance = party == null ? 0 : Money.ToMinor(party.Balance);
        _balanceAfter.Text = Money.Text(_direction == "Receipt" ? baseBalance - amount : baseBalance + amount);
    }

    private void Save(bool print)
    {
        try
        {
            if (_party.SelectedItem is not Party party) { Ui.Warn("اختر الطرف الأول."); return; }
            if (_cash.SelectedItem is not CashAccount cash) { Ui.Warn("اختر الخزنة."); return; }
            var amount = Ui.ParseMoney(_amount.Text);
            if (amount <= 0) { Ui.Warn("اكتب مبلغ أكبر من صفر."); return; }
            var allocs = _rows
                .Where(r => r.Check.IsChecked == true && Ui.ParseMoney(r.Amount.Text) > 0)
                .Select(r => (r.Doc.Id, Ui.ParseMoney(r.Amount.Text)))
                .ToList();
            if (!Ui.Confirm("حفظ " + PageTitle + " بمبلغ " + Money.Text(amount) + " ج.م؟")) return;

            var payment = new Payment
            {
                PaymentDate = Ui.Today,
                Direction = _direction,
                PartyType = _direction == "Receipt" ? "Customer" : "Supplier",
                PartyId = party.Id,
                CashAccountId = cash.Id,
                Method = _method,
                AmountMinor = amount,
                ReferenceNo = _reference.Text.Trim(),
                Notes = _notes.Text.Trim()
            };
            var id = S.Treasury.SavePayment(payment, allocs);
            var saved = S.Treasury.GetPayment(id);
            Ui.Info("اتحفظ " + PageTitle + " " + (saved?.PaymentNo ?? "") + ".");
            if (print && saved != null) PrintService.PrintTable(ReceiptTable(saved, allocs), S.Settings);

            _amount.Text = "0.00";
            _notes.Text = "";
            _reference.Text = "";
            OnPartyChanged();
            Shell.Refresh();
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }

    private ReportTable ReceiptTable(Payment p, List<(long DocumentId, long AmountMinor)> allocs)
    {
        var t = new ReportTable
        {
            Title = p.DirectionText + " رقم " + p.PaymentNo,
            Subtitle = p.PaymentDate + " — " + p.PartyName,
            Columns = new List<ReportColumn> { new("البيان"), new("القيمة", true, "money") }
        };
        t.Rows.Add(new object?[] { "المبلغ", p.AmountMinor });
        t.Rows.Add(new object?[] { "طريقة الدفع", p.Method });
        t.Rows.Add(new object?[] { "الخزنة", p.CashAccountName });
        foreach (var a in allocs)
        {
            var doc = _rows.FirstOrDefault(r => r.Doc.Id == a.DocumentId)?.Doc;
            if (doc != null) t.Rows.Add(new object?[] { "على فاتورة رقم " + doc.DocumentNo, a.AmountMinor });
        }
        var party = _party.SelectedItem as Party;
        if (party != null)
            t.Rows.Add(new object?[] { "الرصيد بعد السند", Money.ToMinor(party.Balance) + (_direction == "Receipt" ? -p.AmountMinor : p.AmountMinor) });
        t.Totals = new object?[] { "الإجمالي", p.AmountMinor };
        return t;
    }
}
