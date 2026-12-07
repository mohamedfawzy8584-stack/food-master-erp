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
        MinWidth = 1280;
        MinHeight = 760;
        Width = 1366;
        Height = 800;
        Background = Ui.Theme.Bg;
        FontFamily = Ui.Theme.Font;
        Shell = new ShellView(services);
        Content = Shell;
    }
}
