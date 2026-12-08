using System.Windows;
using System.Windows.Controls;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui;

public sealed class FirstRunWindow : Window
{
    private readonly AppServices _s;
    private readonly TextBox _company = Ui.Tb("", 300);
    private readonly TextBox _phone = Ui.Tb("", 200);
    private readonly TextBox _address = Ui.Tb("", 320);
    private readonly TextBox _tax = Ui.Tb("", 200);
    private readonly TextBox _whName = Ui.Tb("المخزن الرئيسي", 240);
    private readonly TextBox _whCode = Ui.Tb("W1", 120);

    public FirstRunWindow(AppServices s)
    {
        _s = s;
        Title = "الإعداد الأولي - FOOD MASTER ERP";
        Width = 560;
        Height = 560;
        FlowDirection = FlowDirection.RightToLeft;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Theme.Bg;
        FontFamily = Theme.Font;

        var body = Ui.Col(
            Ui.T("مرحباً", 20, true, Theme.Navy),
            Ui.Muted("قبل البدء: أدخل بيانات شركتك والمخزن الأول. لا نضع أي بيانات وهمية — هذه البيانات تظهر على الفواتير والتقارير."),
            new Border { Height = 10 },
            Ui.Field("اسم الشركة *", _company),
            Ui.Field("الهاتف", _phone),
            Ui.Field("العنوان", _address),
            Ui.Field("الرقم الضريبي", _tax),
            new Border { Height = 8 },
            Ui.T("المخزن الأول", 13, true, Theme.Navy),
            Ui.Field("اسم المخزن *", _whName),
            Ui.Field("كود المخزن *", _whCode));

        var save = Ui.Btn("ابدأ الاستخدام", () =>
        {
            try
            {
                var st = _s.Md.Settings();
                st.CompanyName = _company.Text.Trim();
                st.Phone = _phone.Text.Trim();
                st.Address = _address.Text.Trim();
                st.TaxNumber = _tax.Text.Trim();
                _s.Md.SaveSettings(st);
                _s.Md.SaveWarehouse(new Warehouse { Code = _whCode.Text.Trim(), Name = _whName.Text.Trim(), IsActive = true });
                _s.Treasury.EnsureDefaultCashAccount();
                _s.ReloadSettings();
                DialogResult = true;
                Close();
            }
            catch (AppException ex) { Ui.Warn(ex.Message); }
            catch (Exception ex) { Ui.Warn("تعذر الحفظ: " + ex.Message); }
        }, true);
        var cancel = Ui.Btn("إلغاء", () => { DialogResult = false; Close(); });

        // RTL صريح على جذر المحتوى كمان، مش بس على النافذة، لضمان اتجاه العناوين والحقول.
        var root = new DockPanel { FlowDirection = FlowDirection.RightToLeft };
        var bottom = new Border { Background = Theme.White, Padding = new Thickness(12), BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = Ui.Row(save, cancel) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(new ScrollViewer { Content = new Border { Padding = new Thickness(18), Child = body }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
    }
}
