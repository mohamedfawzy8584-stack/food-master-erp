using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class TreasuryPage : PageBase
{
    public override string PageTitle => "سندات القبض والصرف";
    private readonly ComboBox _dir = Ui.CbRaw(new object[] { "الكل", "سند قبض", "سند صرف" }, "الكل", 110);
    private readonly DatePicker _from = Ui.Dp(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("yyyy-MM-dd"));
    private readonly DatePicker _to = Ui.Dp(Ui.Today);
    private readonly TextBox _search = Ui.Tb("", 180);
    private readonly ContentControl _host = new();
    private DataGrid? _grid;

    public TreasuryPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var filters = Ui.Strip(
            Ui.Group(Ui.T("النوع", 12, false, Theme.Muted), _dir),
            Ui.Group(Ui.T("من", 12, false, Theme.Muted), _from, Ui.T("إلى", 12, false, Theme.Muted), _to),
            Ui.Group(Ui.T("بحث", 12, false, Theme.Muted), _search),
            Ui.Group(Ui.Btn("عرض", Reload, true, false, 70)));
        var actions = Ui.Row(
            Ui.Btn("سند قبض جديد", () => { if (VoucherDialog.Open(S, "Receipt")) Reload(); }, true),
            Ui.Btn("سند صرف جديد", () => { if (VoucherDialog.Open(S, "Payment")) Reload(); }, false, false, 120),
            Ui.Btn("إلغاء السند", CancelVoucher, false, true, 100),
            Ui.Btn("تصدير Excel", Export));
        Children.Add(Ui.Col(Ui.PageHeader(PageTitle, "تحصيل من العملاء وسداد للموردين مع تخصيص على الفواتير", filters),
            Ui.Card(_host, "السندات", 0), actions));
        Reload();
    }

    private void Reload()
    {
        var direction = _dir.SelectedIndex switch { 1 => "Receipt", 2 => "Payment", _ => null };
        var list = S.Treasury.Payments(direction, _from.SelectedDate?.ToString("yyyy-MM-dd"), _to.SelectedDate?.ToString("yyyy-MM-dd"), null, null, _search.Text);
        _grid = Ui.Grid(list, ("الرقم", "PaymentNo", 110), ("التاريخ", "PaymentDate", 95), ("النوع", "DirectionText", 90),
            ("الطرف", "PartyName", 0), ("الخزينة", "CashAccountName", 120), ("الطريقة", "Method", 90),
            ("القيمة", "AmountText", 100), ("المخصص", "AllocatedText", 100), ("الحالة", "StatusText", 70));
        _host.Content = _grid;
    }

    private void CancelVoucher()
    {
        var p = Ui.Selected<Payment>(_grid);
        if (p == null) { Ui.Warn("اختر سنداً."); return; }
        var reason = Ui.AskText("سبب إلغاء السند:", "إلغاء " + p.PaymentNo);
        if (string.IsNullOrWhiteSpace(reason)) return;
        S.Treasury.CancelPayment(p.Id, reason);
        Ui.Info("تم إلغاء السند.");
        Reload();
    }

    private void Export()
    {
        var direction = _dir.SelectedIndex switch { 1 => "Receipt", 2 => "Payment", _ => null };
        var t = S.Reports.PaymentsReport(direction, _from.SelectedDate?.ToString("yyyy-MM-dd"), _to.SelectedDate?.ToString("yyyy-MM-dd"));
        var dlg = new SaveFileDialog { FileName = "السندات-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(t, dlg.FileName, S.Settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }
}

public static class VoucherDialog
{
    public static bool Open(AppServices s, string direction)
    {
        var isReceipt = direction == "Receipt";
        var kind = isReceipt ? "Customer" : "Supplier";
        var parties = s.Md.Parties(kind, null, true);
        if (parties.Count == 0) { Ui.Warn(isReceipt ? "أضف عميلاً أولاً." : "أضف مورداً أولاً."); return false; }
        var accounts = s.Treasury.CashAccounts();
        if (accounts.Count == 0) { s.Treasury.EnsureDefaultCashAccount(); accounts = s.Treasury.CashAccounts(); }

        var party = Ui.CbRaw(parties.Cast<object>(), parties[0], 240, "Name");
        var cash = Ui.CbRaw(accounts.Cast<object>(), accounts[0], 200, "Name");
        var date = Ui.Dp(Ui.Today);
        var amount = Ui.Tb("0", 120);
        var method = Ui.CbRaw(new object[] { "نقدي", "تحويل بنكي", "شيك", "أخرى" }, "نقدي", 130);
        var reference = Ui.Tb("", 150);
        var notes = Ui.Tb("", 260);

        var allocHost = new StackPanel();
        var allocations = new List<(long DocId, TextBox Box, long Remaining)>();
        void LoadDocs()
        {
            allocHost.Children.Clear();
            allocations.Clear();
            if (party.SelectedItem is not Party p) return;
            var open = s.Treasury.OpenDocuments(kind, p.Id);
            if (open.Count == 0)
            {
                allocHost.Children.Add(Ui.Muted("لا توجد فواتير مفتوحة لهذا الطرف — سيُسجل المبلغ على الحساب."));
                return;
            }
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            int row = 0;
            void Head(string t, int col)
            {
                var tb = Ui.T("", 0);
                tb.Text = t;
                tb.FontSize = 11.5;
                tb.Foreground = Theme.Muted;
                Grid.SetRow(tb, 0);
                Grid.SetColumn(tb, col);
                grid.Children.Add(tb);
            }
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Head("المستند", 0); Head("الإجمالي", 1); Head("المتبقي", 2); Head("المخصص", 3);
            foreach (var d in open)
            {
                row++;
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var no = Ui.T(d.DocumentNo, 11.5);
                var total = Ui.T(d.GrandTotalText, 11.5);
                var rem = Ui.T(Money.Text(s.Treasury.RemainingOnDocument(d.Id)), 11.5);
                var box = Ui.Tb("0", 120);
                Grid.SetRow(no, row); Grid.SetColumn(no, 0);
                Grid.SetRow(total, row); Grid.SetColumn(total, 1);
                Grid.SetRow(rem, row); Grid.SetColumn(rem, 2);
                Grid.SetRow(box, row); Grid.SetColumn(box, 3);
                grid.Children.Add(no); grid.Children.Add(total); grid.Children.Add(rem); grid.Children.Add(box);
                allocations.Add((d.Id, box, s.Treasury.RemainingOnDocument(d.Id)));
            }
            allocHost.Children.Add(grid);
        }
        party.SelectionChanged += (_, _) => LoadDocs();
        LoadDocs();

        var body = Ui.Col(
            Ui.Field("التاريخ", date),
            Ui.Field(isReceipt ? "العميل" : "المورد", party),
            Ui.Field("الخزينة / البنك", cash),
            Ui.Field("القيمة *", amount),
            Ui.Field("طريقة الدفع", method),
            Ui.Field("رقم المرجع", reference),
            Ui.Field("ملاحظات", notes),
            Ui.T("تخصيص على الفواتير", 12.5, true, Theme.Navy),
            allocHost);

        var saved = false;
        if (Ui.EditDialog(isReceipt ? "سند قبض جديد" : "سند صرف جديد", body, () =>
        {
            var p = party.SelectedItem as Party ?? throw new AppException("اختر الطرف.");
            var acc = cash.SelectedItem as CashAccount ?? throw new AppException("اختر الخزينة.");
            var total = Ui.ParseMoney(amount.Text);
            var allocs = allocations
                .Select(a => (a.DocId, Amount: Ui.ParseMoney(a.Box.Text)))
                .Where(a => a.Amount > 0)
                .ToList();
            s.Treasury.SavePayment(new Payment
            {
                Direction = direction, PartyType = kind, PartyId = p.Id, PaymentDate = date.SelectedDate?.ToString("yyyy-MM-dd") ?? Ui.Today,
                CashAccountId = acc.Id, Method = method.SelectedItem as string ?? "نقدي", AmountMinor = total,
                ReferenceNo = reference.Text, Notes = notes.Text
            }, allocs);
            saved = true;
        }, 700, 640)) { }
        return saved;
    }

}
