using System.Windows;
using System.Windows.Controls;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class CashPage : PageBase
{
    public override string PageTitle => "الخزائن والمصروفات";
    private readonly ContentControl _accountsHost = new();
    private readonly ContentControl _expensesHost = new();
    private readonly DatePicker _from = Ui.Dp(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("yyyy-MM-dd"));
    private readonly DatePicker _to = Ui.Dp(Ui.Today);
    private DataGrid? _accGrid, _expGrid;

    public CashPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var accActions = Ui.Strip(
            Ui.Group(Ui.Btn("خزينة / بنك جديد", AddAccount, true)),
            Ui.Group(Ui.Btn("تعديل", EditAccount)));
        var expActions = Ui.Strip(
            Ui.Group(Ui.Btn("مصروف جديد", AddExpense, true)),
            Ui.Group(Ui.Btn("حذف", DeleteExpense, false, true)),
            Ui.Group(Ui.Btn("تصنيف جديد", AddCategory)),
            Ui.Group(Ui.T("من", 12, false, Theme.Muted), _from, Ui.T("إلى", 12, false, Theme.Muted), _to),
            Ui.Group(Ui.Btn("عرض", Reload, false, false, 70)));
        Children.Add(Ui.Scroll(Ui.Col(
            Ui.PageHeader(PageTitle, "أرصدة الخزائن = الرصيد الافتتاحي + المقبوضات − المدفوعات − المصروفات"),
            Ui.Card(Ui.Col(accActions, _accountsHost), "الخزائن والبنوك", 8),
            Ui.Card(Ui.Col(expActions, _expensesHost), "المصروفات والإيرادات", 8))));
        Reload();
    }

    private void Reload()
    {
        _accGrid = Ui.Grid(S.Treasury.CashAccounts(false), ("الاسم", "Name", 0), ("النوع", "TypeText", 90),
            ("الرصيد الافتتاحي", "OpeningText", 130), ("الرصيد الحالي", "BalanceText", 130));
        _accGrid.Height = 160;
        _accountsHost.Content = _accGrid;
        _expGrid = Ui.Grid(S.Treasury.Expenses(_from.SelectedDate?.ToString("yyyy-MM-dd"), _to.SelectedDate?.ToString("yyyy-MM-dd")),
            ("الرقم", "ExpenseNo", 110), ("التاريخ", "ExpenseDate", 95), ("النوع", "DirectionText", 80), ("التصنيف", "CategoryName", 120),
            ("الوصف", "Description", 0), ("الخزينة", "CashAccountName", 130), ("القيمة", "AmountText", 100));
        _expGrid.Height = 220;
        _expensesHost.Content = _expGrid;
    }

    private void AddAccount()
    {
        var a = new CashAccount { AccountType = "Cash", IsActive = true };
        if (EditAccountDialog(a)) Reload();
    }

    private void EditAccount()
    {
        var a = Ui.Selected<CashAccount>(_accGrid);
        if (a == null) { Ui.Warn("اختر خزينة."); return; }
        if (EditAccountDialog(a)) Reload();
    }

    private bool EditAccountDialog(CashAccount a)
    {
        var name = Ui.Tb(a.Name, 240);
        var type = Ui.CbRaw(new object[] { "خزينة نقدية", "حساب بنكي" }, a.AccountType == "Bank" ? "حساب بنكي" : "خزينة نقدية", 160);
        var opening = Ui.Tb(a.OpeningBalance.ToString("0.00"), 130);
        var active = Ui.Chk("نشط", a.IsActive);
        var body = Ui.Col(Ui.Field("الاسم *", name), Ui.Field("النوع", type), Ui.Field("رصيد افتتاحي", opening), active);
        return Ui.EditDialog(a.Id == 0 ? "خزينة جديدة" : "تعديل خزينة", body, () =>
        {
            a.Name = name.Text.Trim();
            a.AccountType = type.SelectedIndex == 1 ? "Bank" : "Cash";
            a.OpeningBalance = Ui.ParseDec(opening.Text);
            a.IsActive = active.IsChecked == true;
            S.Treasury.SaveCashAccount(a);
        }, 460, 380);
    }

    private void AddExpense()
    {
        var accounts = S.Treasury.CashAccounts();
        if (accounts.Count == 0) { Ui.Warn("أضف خزينة أولاً."); return; }
        var cats = S.Treasury.ExpenseCategories();
        var date = Ui.Dp(Ui.Today);
        var dir = Ui.CbRaw(new object[] { "مصروف", "إيراد" }, "مصروف", 120);
        var cat = Ui.CbRaw(cats.Cast<object>(), cats.FirstOrDefault(), 180, "Name");
        var acc = Ui.CbRaw(accounts.Cast<object>(), accounts[0], 180, "Name");
        var desc = Ui.Tb("", 300);
        var amount = Ui.Tb("0", 120);
        var notes = Ui.Tb("", 300);
        var body = Ui.Col(Ui.Field("التاريخ", date), Ui.Field("النوع", dir), Ui.Field("التصنيف", cat),
            Ui.Field("الخزينة", acc), Ui.Field("الوصف *", desc), Ui.Field("القيمة *", amount), Ui.Field("ملاحظات", notes));
        if (Ui.EditDialog("مصروف / إيراد جديد", body, () =>
        {
            S.Treasury.SaveExpense(new Expense
            {
                ExpenseDate = date.SelectedDate?.ToString("yyyy-MM-dd") ?? Ui.Today,
                Direction = dir.SelectedIndex == 1 ? "Income" : "Expense",
                CategoryId = (cat.SelectedItem as ExpenseCategory)?.Id,
                CashAccountId = (acc.SelectedItem as CashAccount)?.Id ?? 0,
                Description = desc.Text.Trim(),
                AmountMinor = Ui.ParseMoney(amount.Text),
                Notes = notes.Text
            });
        }, 520, 520)) Reload();
    }

    private void DeleteExpense()
    {
        var e = Ui.Selected<Expense>(_expGrid);
        if (e == null) { Ui.Warn("اختر مصروفاً."); return; }
        if (!Ui.Confirm("حذف المصروف " + e.ExpenseNo + "؟ سيُسجل في سجل التدقيق.")) return;
        S.Treasury.DeleteExpense(e.Id);
        Reload();
    }

    private void AddCategory()
    {
        var name = Ui.AskText("اسم تصنيف المصروف:", "تصنيف جديد");
        if (string.IsNullOrWhiteSpace(name)) return;
        S.Treasury.SaveExpenseCategory(name);
        Ui.Info("تمت إضافة التصنيف.");
    }
}
