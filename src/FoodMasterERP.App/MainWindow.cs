using System.Windows;
using FoodMasterERP.App.Ui;

namespace FoodMasterERP.App;

public sealed class MainWindow : Window
{
    public ShellView Shell { get; }

    public MainWindow(AppServices services)
    {
        Title = "FOOD MASTER ERP";
        FlowDirection = FlowDirection.RightToLeft;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // على شاشة أصغر من 1366 النافذة تتصغّر على قد مساحة الشاشة بدل ما تطلع بره الشاشة
        var wa = SystemParameters.WorkArea;
        MinWidth = Math.Min(1280, wa.Width);
        MinHeight = Math.Min(720, wa.Height);
        Width = Math.Min(1366, wa.Width);
        Height = Math.Min(800, wa.Height);
        Background = Ui.Theme.Bg;
        FontFamily = Ui.Theme.Font;
        Shell = new ShellView(services);
        Content = Shell;
    }
}
