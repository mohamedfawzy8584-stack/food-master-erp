using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui;

/// <summary>نافذة تسجيل الدخول. تظهر فقط لو تسجيل الدخول مفعّل وفيه مستخدم بكلمة مرور.</summary>
public sealed class LoginWindow : Window
{
    public UserRow? User { get; private set; }

    private readonly TextBox _user = Ui.Tb("", 220);
    private readonly PasswordBox _pass = new() { Width = 220, FontFamily = Theme.Font, FontSize = 13, Margin = new Thickness(0, 0, 8, 0) };
    private readonly TextBlock _error = Ui.T("", 12, false, Theme.Red);

    public LoginWindow(AppServices s)
    {
        Title = "تسجيل الدخول - FOOD MASTER ERP";
        Width = 460;
        Height = 340;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FlowDirection = FlowDirection.RightToLeft;
        Background = Theme.Bg;
        FontFamily = Theme.Font;

        var first = s.Users.List().FirstOrDefault(u => u.IsActive && u.HasPassword);
        if (first != null) _user.Text = first.Username;

        var body = Ui.Col(
            Ui.T("FOOD MASTER ERP", 18, true, Theme.Navy),
            Ui.Muted("ادخل بيانات المستخدم للمتابعة"),
            Ui.Field("اسم الدخول", _user),
            Ui.Field("كلمة المرور", _pass),
            _error,
            Ui.Row(
                Ui.Btn("دخول", () => TryLogin(s), true),
                Ui.Btn("خروج", () => { DialogResult = false; Close(); })));

        Content = new Border { Padding = new Thickness(22), Child = Ui.Card(body, "تسجيل الدخول") };
        Loaded += (_, _) => { _pass.Focus(); };
        _pass.KeyDown += (_, e) => { if (e.Key == Key.Enter) TryLogin(s); };
        _user.KeyDown += (_, e) => { if (e.Key == Key.Enter) TryLogin(s); };
    }

    private void TryLogin(AppServices s)
    {
        var row = s.Users.Authenticate(_user.Text, _pass.Password);
        if (row == null)
        {
            _error.Text = "اسم الدخول أو كلمة المرور غير صحيحة، أو الحساب موقوف.";
            _pass.Clear();
            _pass.Focus();
            return;
        }
        User = row;
        DialogResult = true;
        Close();
    }
}

/// <summary>مسار استعادة محلي: إعادة تعيين كلمة مرور مدير النظام عند نسيانها.</summary>
public sealed class ResetPasswordWindow : Window
{
    private readonly PasswordBox _p1 = new() { Width = 220, FontFamily = Theme.Font, FontSize = 13, Margin = new Thickness(0, 0, 8, 0) };
    private readonly PasswordBox _p2 = new() { Width = 220, FontFamily = Theme.Font, FontSize = 13, Margin = new Thickness(0, 0, 8, 0) };

    public ResetPasswordWindow(AppServices s)
    {
        Title = "إعادة تعيين كلمة مرور مدير النظام";
        Width = 520;
        Height = 320;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FlowDirection = FlowDirection.RightToLeft;
        Background = Theme.Bg;
        FontFamily = Theme.Font;

        var body = Ui.Col(
            Ui.T("استعادة الوصول", 15, true, Theme.Navy),
            Ui.Muted("اكتب كلمة مرور جديدة لحساب مدير النظام. الحساب: " +
                     (s.Users.List().FirstOrDefault()?.Username ?? "admin")),
            Ui.Field("كلمة المرور الجديدة", _p1),
            Ui.Field("تأكيد كلمة المرور", _p2),
            Ui.Row(
                Ui.Btn("حفظ", () => Save(s), true),
                Ui.Btn("إلغاء", () => { DialogResult = false; Close(); })));

        Content = new Border { Padding = new Thickness(22), Child = Ui.Card(body) };
    }

    private void Save(AppServices s)
    {
        try
        {
            if (_p1.Password != _p2.Password) throw new AppException("كلمتا المرور غير متطابقتين.");
            var admin = s.Users.List().FirstOrDefault(u => u.Role == Roles.Admin) ?? s.Users.EnsureAdmin();
            s.Users.SetPassword(admin.Id, _p1.Password);
            Ui.Info("تم تغيير كلمة المرور. تقدر تدخل الآن باسم الدخول: " + admin.Username);
            DialogResult = true;
            Close();
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }
}
