using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class SettingsPage : PageBase
{
    public override string PageTitle => "الإعدادات والنسخ الاحتياطي";
    private readonly TextBox _name = Ui.Tb("", 300);
    private readonly TextBox _phone = Ui.Tb("", 200);
    private readonly TextBox _address = Ui.Tb("", 320);
    private readonly TextBox _tax = Ui.Tb("", 200);
    private readonly TextBox _currency = Ui.Tb("EGP", 100);
    private readonly TextBox _defaultTax = Ui.Tb("0", 100);
    private readonly TextBox _expiryDays = Ui.Tb("30", 100);
    private readonly TextBox _footer = Ui.Tb("", 320);
    private readonly CheckBox _taxEnabled = Ui.Chk("تفعيل الضريبة");
    private readonly CheckBox _allowNegative = Ui.Chk("السماح بالمخزون السالب");
    private readonly TextBox _backupPath = Ui.Tb("", 300);
    private readonly ContentControl _seqHost = new();
    private readonly ContentControl _backupHost = new();

    public SettingsPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var st = S.Settings;
        _name.Text = st.CompanyName;
        _phone.Text = st.Phone;
        _address.Text = st.Address;
        _tax.Text = st.TaxNumber;
        _currency.Text = st.CurrencyCode;
        _defaultTax.Text = st.DefaultTaxRate.ToString("0.##");
        _expiryDays.Text = st.ExpiryAlertDays.ToString();
        _footer.Text = st.InvoiceFooterNote;
        _taxEnabled.IsChecked = st.TaxEnabled;
        _allowNegative.IsChecked = st.AllowNegativeStock;
        _backupPath.Text = st.BackupPath;

        var company = Ui.Card(Ui.Col(
            Ui.Field("اسم الشركة", _name), Ui.Field("الهاتف", _phone), Ui.Field("العنوان", _address),
            Ui.Field("الرقم الضريبي", _tax), Ui.Field("العملة", _currency), Ui.Field("ضريبة افتراضية %", _defaultTax),
            Ui.Field("أيام تنبيه الصلاحية", _expiryDays), Ui.Field("ملاحظة أسفل الفاتورة", _footer),
            Ui.Row(_taxEnabled, _allowNegative),
            Ui.Row(Ui.Btn("حفظ الإعدادات", SaveSettings, true))), "بيانات الشركة والإعدادات");

        var backupButtons = Ui.Strip(
            Ui.Btn("نسخة احتياطية الآن", () => { S.Backup.CreateBackup(); ReloadBackups(); Ui.Info("تم إنشاء النسخة الاحتياطية."); }, true),
            Ui.Btn("استعادة من ملف", Restore),
            Ui.Btn("فتح مجلد النسخ", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(S.Backup.DefaultBackupFolder) { UseShellExecute = true })),
            Ui.Btn("فتح مجلد قاعدة البيانات", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(S.Db.RootDir) { UseShellExecute = true })));
        var backupCard = Ui.Card(Ui.Col(
            Ui.Muted("مسار قاعدة البيانات: " + S.Db.DbPath),
            Ui.Field("مجلد النسخ الاحتياطي", _backupPath),
            backupButtons, _backupHost), "النسخ الاحتياطي والاستعادة", 8);

        var loginChk = Ui.Chk("طلب تسجيل الدخول عند فتح البرنامج", S.Users.LoginEnabled);
        var loginCard = Ui.Card(Ui.Col(
            Ui.Muted("الحساب الافتراضي: admin وبدون كلمة مرور. عيّن كلمة مرور من شاشة المستخدمين قبل التفعيل."),
            Ui.Row(loginChk),
            Ui.Row(
                Ui.Btn("حفظ إعداد الدخول", () =>
                {
                    try
                    {
                        var enable = loginChk.IsChecked == true;
                        if (enable && !S.Users.CanSignIn())
                            throw new AppException("حدد كلمة مرور لمستخدم مفعّل من شاشة المستخدمين الأول.");
                        S.Users.LoginEnabled = enable;
                        Ui.Info("تم حفظ إعداد الدخول.");
                    }
                    catch (AppException ex) { Ui.Warn(ex.Message); loginChk.IsChecked = S.Users.LoginEnabled; }
                }, true),
                Ui.Btn("فتح شاشة المستخدمين", () => Shell.Navigate("users")))), "تسجيل الدخول والصلاحيات", 8);

        Children.Add(Ui.Scroll(Ui.Col(
            Ui.PageHeader(PageTitle, "إعدادات الشركة والترقيم والنسخ الاحتياطي"),
            loginCard,
            company,
            Ui.Card(_seqHost, "ترقيم المستندات", 8),
            backupCard)));
        ReloadSequences();
        ReloadBackups();
    }

    private void SaveSettings()
    {
        try
        {
            var st = S.Md.Settings();
            st.CompanyName = _name.Text.Trim();
            st.Phone = _phone.Text.Trim();
            st.Address = _address.Text.Trim();
            st.TaxNumber = _tax.Text.Trim();
            st.CurrencyCode = _currency.Text.Trim();
            st.DefaultTaxRate = Ui.ParseDec(_defaultTax.Text);
            st.ExpiryAlertDays = (int)Ui.ParseDec(_expiryDays.Text);
            st.InvoiceFooterNote = _footer.Text;
            st.TaxEnabled = _taxEnabled.IsChecked == true;
            st.AllowNegativeStock = _allowNegative.IsChecked == true;
            st.BackupPath = _backupPath.Text.Trim();
            S.Md.SaveSettings(st);
            S.ReloadSettings();
            Ui.Info("تم حفظ الإعدادات.");
            Shell.Refresh();
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }

    private void ReloadSequences()
    {
        var panel = new StackPanel();
        foreach (var (type, prefix, next, pad) in S.Md.Sequences())
        {
            var prefixBox = Ui.Tb(prefix, 90);
            var nextBox = Ui.Tb(next.ToString(), 80);
            var padBox = Ui.Tb(pad.ToString(), 60);
            var t = type;
            panel.Children.Add(Ui.Strip(Ui.Group(
                Ui.T(SeqName(type), 12, false, Theme.Muted), prefixBox, nextBox, padBox,
                Ui.Btn("حفظ", () =>
                {
                    S.Md.SaveSequence(t, prefixBox.Text, (long)Ui.ParseDec(nextBox.Text, 1), (int)Ui.ParseDec(padBox.Text, 5));
                    Ui.Info("تم الحفظ.");
                }, false, false, 70))));
        }
        _seqHost.Content = panel;
    }

    private static string SeqName(string type) => type switch
    {
        "SalesInvoice" => "فاتورة بيع", "PurchaseInvoice" => "فاتورة شراء", "SalesReturn" => "مرتجع بيع",
        "PurchaseReturn" => "مرتجع شراء", "Quotation" => "عرض سعر", "PurchaseOrder" => "أمر شراء",
        "Transfer" => "تحويل", "Adjustment" => "تسوية", "Receipt" => "سند قبض", "Payment" => "سند صرف",
        "Expense" => "مصروف", _ => type
    };

    private void ReloadBackups()
    {
        var list = S.Backup.List().Take(10).Select(b => new { b.Date, Name = Path.GetFileName(b.Path), Size = (b.Size / 1024) + " KB", b.Status }).ToList();
        _backupHost.Content = Ui.Grid(list, ("التاريخ", "Date", 150), ("الملف", "Name", 0), ("الحجم", "Size", 90), ("الحالة", "Status", 70));
    }

    private void Restore()
    {
        var dlg = new OpenFileDialog { Filter = "قاعدة بيانات SQLite|*.db|كل الملفات|*.*" };
        if (dlg.ShowDialog() != true) return;
        if (!Ui.Confirm("سيتم استبدال البيانات الحالية بالنسخة المختارة، مع أخذ نسخة أمان قبل الاستعادة. هل تريد المتابعة؟")) return;
        try
        {
            S.Backup.Restore(dlg.FileName);
            S.ReloadSettings();
            Ui.Info("تمت الاستعادة بنجاح.");
            ReloadBackups();
            Shell.Refresh();
        }
        catch (Exception ex) { Ui.Warn("تعذرت الاستعادة: " + ex.Message); }
    }
}
