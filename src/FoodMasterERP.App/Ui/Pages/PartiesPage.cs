using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class PartiesPage : PageBase
{
    private readonly string _kind;
    public override string PageTitle => _kind == "Customer" ? "العملاء" : "الموردون";
    private readonly TextBox _search = Ui.Tb("", 240);
    private readonly ContentControl _gridHost = new();
    private DataGrid? _grid;

    public PartiesPage(AppServices s, ShellView shell, string kind) : base(s, shell)
    {
        _kind = kind;
        _search.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Reload(); };
        var toolbar = Ui.Strip(
            Ui.Group(Ui.T("بحث", 12, false, Theme.Muted), _search),
            Ui.Btn("عرض", Reload, false, false, 70),
            Ui.Btn(_kind == "Customer" ? "عميل جديد" : "مورد جديد", AddNew, true),
            Ui.Btn("تعديل", Edit),
            Ui.Btn("إيقاف / تشغيل", Toggle),
            Ui.Btn("كشف حساب", Statement),
            Ui.Btn("تصدير Excel", Export));
        Children.Add(Ui.Col(Ui.PageHeader(PageTitle,
            _kind == "Customer" ? "العملاء وأرصدتهم وحدود الائتمان" : "الموردون وأرصدتهم وشروط السداد", toolbar), _gridHost));
        Reload();
    }

    private void Reload()
    {
        var items = S.Md.Parties(_kind, _search.Text, false);
        _grid = _kind == "Customer"
            ? Ui.Grid(items, ("الكود", "Code", 80), ("العميل", "Name", 0), ("الهاتف", "Phone", 120), ("المنطقة", "Area", 110),
                ("حد الائتمان", "CreditLimit", 100), ("الرصيد", "BalanceText", 110), ("الحالة", "StatusText", 70))
            : Ui.Grid(items, ("الكود", "Code", 80), ("المورد", "Name", 0), ("الهاتف", "Phone", 120), ("المنطقة", "Area", 110),
                ("شروط السداد", "PaymentTermsDays", 100), ("الرصيد", "BalanceText", 110), ("الحالة", "StatusText", 70));
        _gridHost.Content = _grid;
    }

    private void AddNew()
    {
        var p = new Party { Kind = _kind, Code = S.Md.NextPartyCode(_kind), IsActive = true };
        if (Edit(p)) Reload();
    }

    private void Edit()
    {
        var p = Ui.Selected<Party>(_grid);
        if (p == null) { Ui.Warn("اختر سجلاً أولاً."); return; }
        if (Edit(p)) Reload();
    }

    private bool Edit(Party p)
    {
        var code = Ui.Tb(p.Code, 120);
        var name = Ui.Tb(p.Name, 280);
        var phone = Ui.Tb(p.Phone, 160);
        var email = Ui.Tb(p.Email, 200);
        var area = Ui.Tb(p.Area, 160);
        var address = Ui.Tb(p.Address, 300);
        var tax = Ui.Tb(p.TaxNumber, 160);
        var credit = Ui.Tb(p.CreditLimit.ToString("0.00"), 120);
        var terms = Ui.Tb(p.PaymentTermsDays.ToString(), 90);
        var opening = Ui.Tb(p.OpeningBalance.ToString("0.00"), 120);
        var notes = Ui.Tb(p.Notes, 300);
        var active = Ui.Chk("نشط", p.IsActive);
        var body = Ui.Col(
            Ui.Field("الكود *", code), Ui.Field("الاسم *", name), Ui.Field("الهاتف", phone), Ui.Field("البريد", email),
            Ui.Field("المنطقة", area), Ui.Field("العنوان", address), Ui.Field("الرقم الضريبي", tax),
            Ui.Field("حد الائتمان", credit), Ui.Field("مدة السماح (يوم)", terms), Ui.Field("رصيد افتتاحي", opening),
            Ui.Field("ملاحظات", notes), active);
        return Ui.EditDialog(p.Id == 0 ? "إضافة" : "تعديل", body, () =>
        {
            p.Code = code.Text.Trim();
            p.Name = name.Text.Trim();
            p.Phone = phone.Text.Trim();
            p.Email = email.Text.Trim();
            p.Area = area.Text.Trim();
            p.Address = address.Text.Trim();
            p.TaxNumber = tax.Text.Trim();
            p.CreditLimit = Ui.ParseDec(credit.Text);
            p.PaymentTermsDays = (int)Ui.ParseDec(terms.Text);
            p.OpeningBalance = Ui.ParseDec(opening.Text);
            p.Notes = notes.Text;
            p.IsActive = active.IsChecked == true;
            S.Md.SaveParty(p);
        }, 560, 620);
    }

    private void Toggle()
    {
        var p = Ui.Selected<Party>(_grid);
        if (p == null) { Ui.Warn("اختر سجلاً أولاً."); return; }
        if (!Ui.Confirm((p.IsActive ? "إيقاف" : "تشغيل") + " " + p.Name + "؟")) return;
        S.Md.SetPartyActive(_kind, p.Id, !p.IsActive);
        Reload();
    }

    private void Statement()
    {
        var p = Ui.Selected<Party>(_grid);
        if (p == null) { Ui.Warn("اختر سجلاً أولاً."); return; }
        var table = S.Reports.PartyStatement(_kind, p.Id, null, null);
        new ReportWindow(table).ShowDialog();
    }

    private void Export()
    {
        var items = S.Md.Parties(_kind, _search.Text, false);
        var t = new ReportTable
        {
            Title = PageTitle, Subtitle = "عدد السجلات: " + items.Count,
            Columns = new List<ReportColumn>
            {
                new("الكود"), new("الاسم"), new("الهاتف"), new("المنطقة"), new("العنوان"), new("الرقم الضريبي"),
                new("حد الائتمان", true, "money"), new("الرصيد", true, "money"), new("الحالة")
            }
        };
        foreach (var p in items)
            t.Rows.Add(new object?[] { p.Code, p.Name, p.Phone, p.Area, p.Address, p.TaxNumber, Money.ToMinor(p.CreditLimit), Money.ToMinor(p.Balance), p.StatusText });
        var dlg = new SaveFileDialog { FileName = PageTitle + "-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(t, dlg.FileName, S.Settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }
}
