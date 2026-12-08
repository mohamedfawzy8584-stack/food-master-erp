using System.Windows;
using System.Windows.Controls;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

/// <summary>شاشة المستخدمين: إضافة، تعديل الدور، تعطيل، إعادة تعيين كلمة المرور، وتفعيل تسجيل الدخول.</summary>
public sealed class UsersPage : PageBase
{
    public override string PageTitle => "المستخدمون والصلاحيات";

    private readonly ContentControl _gridHost = new();
    private readonly CheckBox _loginEnabled = Ui.Chk("طلب تسجيل الدخول عند فتح البرنامج");
    private readonly TextBlock _signedIn = Ui.Muted("");
    private DataGrid? _grid;
    private List<UserRow> _rows = new();

    private sealed class RoleOption
    {
        public string Key { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public UsersPage(AppServices s, ShellView shell) : base(s, shell)
    {
        if (!Roles.CanManageUsers(S.CurrentUser?.Role))
        {
            Children.Add(Ui.Scroll(Ui.Col(
                Ui.PageHeader(PageTitle),
                Ui.Card(Ui.Col(
                    Ui.T("شاشة المستخدمين متاحة لمدير النظام فقط.", 13, true),
                    Ui.Muted("الدور الحالي: " + Roles.Ar(S.CurrentUser?.Role))), "غير مسموح"))));
            return;
        }

        _loginEnabled.IsChecked = S.Users.LoginEnabled;
        _signedIn.Text = S.CurrentUser == null
            ? "تسجيل الدخول غير مفعّل: البرنامج بيفتح على صلاحيات مدير النظام."
            : "المستخدم الحالي: " + (string.IsNullOrWhiteSpace(S.CurrentUser.DisplayName) ? S.CurrentUser.Username : S.CurrentUser.DisplayName)
              + " (" + Roles.Ar(S.CurrentUser.Role) + ")";

        var loginCard = Ui.Card(Ui.Col(
            Ui.Muted("الحساب الافتراضي اسمه admin وبدون كلمة مرور. عيّن له كلمة مرور من الجدول تحت قبل ما تفعّل تسجيل الدخول."),
            Ui.Row(_loginEnabled),
            Ui.Row(
                Ui.Btn("حفظ إعداد الدخول", SaveLogin, true),
                Ui.Btn("إعادة تعيين كلمة المرور للمحدَّد", ChangePassword)),
            _signedIn), "تسجيل الدخول", 8);

        var toolbar = Ui.Strip(
            Ui.Group(Ui.Btn("مستخدم جديد", AddUser, true)),
            Ui.Group(Ui.Btn("تعديل الاسم والدور", EditUser)),
            Ui.Group(Ui.Btn("تعطيل / تفعيل", ToggleActive)));

        Children.Add(Ui.Scroll(Ui.Col(
            Ui.PageHeader(PageTitle, "إضافة مستخدمين وتحديد الأدوار وكلمات المرور"),
            loginCard,
            Ui.Card(Ui.Col(toolbar, _gridHost), "المستخدمون", 8))));

        Reload();
    }

    private void Reload()
    {
        _rows = S.Users.List();
        _grid = Ui.Grid(_rows,
            ("اسم الدخول", "Username", 140),
            ("الاسم", "DisplayName", 0),
            ("الدور", "RoleName", 140),
            ("الحالة", "StatusText", 80),
            ("كلمة المرور", "PasswordText", 110),
            ("آخر دخول", "LastLoginText", 150));
        _gridHost.Content = _grid;
    }

    private UserRow? Pick()
    {
        var row = Ui.Selected<UserRow>(_grid);
        if (row == null) Ui.Warn("اختر مستخدم من الجدول الأول.");
        return row;
    }

    private void AddUser()
    {
        var user = Ui.Tb("", 200);
        var name = Ui.Tb("", 240);
        var role = Ui.CbRaw(
            Roles.All.Select(x => (object)new RoleOption { Key = x.Key, Name = x.Name }).ToList(), null, 200, "Name");
        var pass = new PasswordBox { Width = 200, FontFamily = Theme.Font, FontSize = 12.5, Margin = new Thickness(0, 0, 8, 0) };
        var body = Ui.Col(
            Ui.Field("اسم الدخول", user),
            Ui.Field("الاسم الظاهر", name),
            Ui.Field("الدور", role),
            Ui.Field("كلمة المرور", pass),
            Ui.Muted("كلمة المرور اختيارية، ولو كتبتها لازم تكون 6 حروف على الأقل."));

        Ui.EditDialog("مستخدم جديد", body, () =>
        {
            var key = (role.SelectedItem as RoleOption)?.Key ?? Roles.Admin;
            S.Users.Create(user.Text, name.Text, key, pass.Password);
            Reload();
            Ui.Info("تم إنشاء المستخدم.");
        }, 520, 430);
    }

    private void EditUser()
    {
        var row = Pick();
        if (row == null) return;
        var name = Ui.Tb(row.DisplayName, 240);
        var role = Ui.CbRaw(
            Roles.All.Select(x => (object)new RoleOption { Key = x.Key, Name = x.Name }).ToList(),
            Roles.All.Select(x => (object)new RoleOption { Key = x.Key, Name = x.Name }).First(o => ((RoleOption)o).Key == row.Role),
            200, "Name");
        var body = Ui.Col(
            Ui.Field("اسم الدخول", Ui.Tb(row.Username, 200, true)),
            Ui.Field("الاسم الظاهر", name),
            Ui.Field("الدور", role));
        Ui.EditDialog("تعديل مستخدم", body, () =>
        {
            var key = (role.SelectedItem as RoleOption)?.Key ?? row.Role;
            S.Users.Update(row.Id, name.Text, key);
            Reload();
            Ui.Info("تم تحديث المستخدم.");
        }, 520, 320);
    }

    private void ToggleActive()
    {
        var row = Pick();
        if (row == null) return;
        try
        {
            S.Users.SetActive(row.Id, !row.IsActive);
            Reload();
            Ui.Info(row.IsActive ? "تم تعطيل المستخدم." : "تم تفعيل المستخدم.");
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }

    private void ChangePassword()
    {
        var row = Pick();
        if (row == null) return;
        var p1 = new PasswordBox { Width = 200, FontFamily = Theme.Font, FontSize = 12.5, Margin = new Thickness(0, 0, 8, 0) };
        var p2 = new PasswordBox { Width = 200, FontFamily = Theme.Font, FontSize = 12.5, Margin = new Thickness(0, 0, 8, 0) };
        var body = Ui.Col(
            Ui.T("المستخدم: " + row.Username, 13, true),
            Ui.Field("كلمة المرور الجديدة", p1),
            Ui.Field("تأكيد كلمة المرور", p2),
            Ui.Muted("6 حروف على الأقل."));
        Ui.EditDialog("إعادة تعيين كلمة المرور", body, () =>
        {
            if (p1.Password != p2.Password) throw new AppException("كلمتا المرور غير متطابقتين.");
            S.Users.SetPassword(row.Id, p1.Password);
            Reload();
            Ui.Info("تم تغيير كلمة المرور.");
        }, 520, 320);
    }

    private void SaveLogin()
    {
        try
        {
            var enable = _loginEnabled.IsChecked == true;
            if (enable && !S.Users.CanSignIn())
                throw new AppException("قبل تفعيل تسجيل الدخول لازم تحدد كلمة مرور لمستخدم مفعّل (من زرار إعادة تعيين كلمة المرور).");
            S.Users.LoginEnabled = enable;
            Ui.Info(enable
                ? "تم تفعيل تسجيل الدخول. هيُطلب منك عند فتح البرنامج في المرة القادمة."
                : "تم إيقاف تسجيل الدخول. البرنامج سيفتح مباشرة بصلاحيات مدير النظام.");
            Shell.Refresh();
        }
        catch (AppException ex)
        {
            Ui.Warn(ex.Message);
            _loginEnabled.IsChecked = S.Users.LoginEnabled;
        }
    }
}
