using System.IO;
using System.Windows;
using System.Windows.Threading;
using FoodMasterERP.App.Ui;
using FoodMasterERP.App.Ui.Pages;
using FoodMasterERP.Core;

namespace FoodMasterERP.App;

public static class Program
{
    private static string LogDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FoodMasterERP", "logs");

    [STAThread]
    public static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Db? db = null;
        try
        {
            if (args.Length > 0 && args[0] == "--selftest")
                return SelfTest.Run();

            if (args.Length > 0 && args[0] == "--screenshots")
            {
                // مسار الرسم بيشتغل بدون نافذة (على السيرفر)، فممنوع يعرض أي رسالة تنتظر ضغطة موافق.
                try
                {
                var outDir = args.Length > 1 ? args[1] : "screenshots";
                var size = args.Length > 2 ? args[2] : "1280x800";
                var sourceDb = args.Length > 3 ? args[3] : null;
                var code = ScreenshotRunner.Run(outDir, size, sourceDb);
                // رسم إضافي ببيانات: لو فيه نسخة قاعدة إصدار 1.0.95 في مجلد الاختبارات (بيئة البناء بس)،
                // بنرسم نفس الشاشات عليها في مجلد data-<المقاس> جنب اللقطات الفاضية، عشان نتأكد إن الشاشات
                // بتترسم صح وفيها بيانات حقيقية. مفيش أي أثر لدلوقتي في نسخة المستخدم: المجلد مش موجود عنده.
                if (sourceDb == null)
                {
                    var fixture = Path.Combine("tests", "FoodMasterERP.Tests", "Fixtures", "v1_0_95.db");
                    if (File.Exists(fixture))
                    {
                        var parent = Path.GetDirectoryName(Path.GetFullPath(outDir)) ?? outDir;
                        var dataDir = Path.Combine(parent, "data-" + size);
                        var dataCode = ScreenshotRunner.Run(dataDir, size, fixture);
                        if (dataCode != 0) code = dataCode;
                        // كمان على أصغر شاشة متوقعة، عشان نتأكد إن الجداول بتستحمل 1024 من غير ما تقطع الأسماء
                        if (size != "1024x768")
                        {
                            var smallCode = ScreenshotRunner.Run(Path.Combine(parent, "data-1024x768"), "1024x768", fixture);
                            if (smallCode != 0) code = smallCode;
                        }
                    }
                }
                    return code;
                }
                catch (Exception shotEx)
                {
                    Console.Error.WriteLine("SCREENSHOTS FAILED: " + shotEx);
                    return 3;
                }
            }

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                LogError(e.ExceptionObject as Exception, "UnhandledException");
            app.DispatcherUnhandledException += (_, e) =>
            {
                LogError(e.Exception, "DispatcherUnhandledException");
                ShowError(e.Exception);
                e.Handled = true;
            };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>
                LogError(e.Exception, "UnobservedTaskException");

            db = new Db();
            db.Initialize();
            var services = new AppServices(db);

            // مسار الاستعادة المحلي لو نسيت كلمة مرور مدير النظام.
            if (args.Length > 0 && args[0] == "--reset-admin-password")
            {
                services.Users.EnsureAdmin();
                var reset = new ResetPasswordWindow(services);
                return reset.ShowDialog() == true ? 0 : 2;
            }

            services.Users.EnsureAdmin();

            var openArgIdx = Array.IndexOf(args, "--open");
            var evidenceKey = openArgIdx >= 0 && args.Length > openArgIdx + 1 ? args[openArgIdx + 1] : null;

            // فتح شاشة محددة في نافذة حقيقية (للأدلة والفحص البصري) — من غير معالج أول تشغيل.
            if (evidenceKey == "a5")
            {
                var inv = services.Docs.List("SalesInvoice", "Posted", null, null, null, null, null, null, 1).FirstOrDefault();
                if (inv == null) { Console.Error.WriteLine("مفيش فاتورة بيع مرحّلة لمعاينتها."); return 4; }
                var a5 = new A5PreviewWindow(services, inv, services.Docs.Items(inv.Id));
                app.MainWindow = a5;
                app.Run(a5);
                return 0;
            }

            // أدلة كشف الحساب: نبدأ بأول عميل عنده رصيد عشان الشاشة تطلع مليانة مش فاضية
            if (evidenceKey == "statements")
            {
                var firstCustomer = services.Md.Parties("Customer", null, true).FirstOrDefault();
                if (firstCustomer != null) StatementsPage.PendingPartyId = firstCustomer.Id;
            }

            if (evidenceKey == null && (!services.Md.Warehouses().Any() || string.IsNullOrWhiteSpace(services.Settings.CompanyName)))
            {
                var setup = new FirstRunWindow(services);
                if (setup.ShowDialog() != true)
                {
                    app.Shutdown();
                    return 0;
                }
                services.ReloadSettings();
            }
            if (services.Users.LoginEnabled && services.Users.CanSignIn())
            {
                var login = new LoginWindow(services);
                if (login.ShowDialog() != true || login.User == null)
                {
                    app.Shutdown();
                    return 0;
                }
                services.CurrentUser = login.User;
            }

            var win = new MainWindow(services);
            app.MainWindow = win;
            if (evidenceKey != null)
                win.Loaded += (_, _) => win.Shell.Navigate(evidenceKey);
            app.Run(win);
            return 0;
        }
        catch (Exception ex)
        {
            var log = LogError(ex, "Startup");
            MessageBox.Show(
                "تعذر تشغيل البرنامج:\n" + ex.Message +
                (db == null ? "" : "\n\nمسار قاعدة البيانات:\n" + db.DbPath) +
                "\n\nتم تسجيل التفاصيل في:\n" + log,
                "FOOD MASTER ERP", MessageBoxButton.OK, MessageBoxImage.Error,
                MessageBoxResult.OK, MessageBoxOptions.RtlReading);
            return 1;
        }
    }

    private static void ShowError(Exception? ex)
    {
        if (ex == null) return;
        var log = LogError(ex, "UI");
        MessageBox.Show("حدث خطأ غير متوقع:\n" + ex.Message + "\n\nتم تسجيل التفاصيل في:\n" + log,
            "FOOD MASTER ERP", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.RtlReading);
    }

    /// <summary>يكتب الخطأ في ملف لوج يومي ويرجع مساره.</summary>
    public static string LogError(Exception? ex, string context)
    {
        try
        {
            Directory.CreateDirectory(LogDir);
            var path = Path.Combine(LogDir, "errors-" + DateTime.Now.ToString("yyyy-MM-dd") + ".log");
            var text = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + context + Environment.NewLine +
                       (ex?.ToString() ?? "(بدون تفاصيل)") + Environment.NewLine +
                       new string('-', 60) + Environment.NewLine;
            File.AppendAllText(path, text);
            return path;
        }
        catch
        {
            return LogDir;
        }
    }
}
