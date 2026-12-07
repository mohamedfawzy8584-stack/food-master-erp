using System.Windows;
using FoodMasterERP.App.Ui;
using FoodMasterERP.Core;

namespace FoodMasterERP.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        try
        {
            if (args.Length > 0 && args[0] == "--screenshots")
            {
                var outDir = args.Length > 1 ? args[1] : "screenshots";
                var size = args.Length > 2 ? args[2] : "1280x800";
                return ScreenshotRunner.Run(outDir, size);
            }

            var db = new Db();
            db.Initialize();
            var services = new AppServices(db);
            if (!services.Md.Warehouses().Any() || string.IsNullOrWhiteSpace(services.Settings.CompanyName))
            {
                var setup = new FirstRunWindow(services);
                if (setup.ShowDialog() != true)
                {
                    app.Shutdown();
                    return 0;
                }
                services.ReloadSettings();
            }
            var win = new MainWindow(services);
            app.MainWindow = win;
            app.Run(win);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("تعذر تشغيل البرنامج:\n" + ex.Message, "FOOD MASTER ERP", MessageBoxButton.OK, MessageBoxImage.Error,
                MessageBoxResult.OK, MessageBoxOptions.RtlReading);
            return 1;
        }
    }
}
