using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FoodMasterERP.Core;

namespace FoodMasterERP.App;

/// <summary>
/// فحص تشغيل حقيقي: يفتح النافذة الرئيسية فعلاً على ويندوز، ويتأكد إن فيه شاشة معروضة
/// وإن المحتوى مرسوم فعلاً (مش شاشة بيضاء)، ثم يقفل ويرجع كود نجاح/فشل.
/// </summary>
public static class SelfTest
{
    public static int Run()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), "fm-selftest-" + Guid.NewGuid().ToString("N") + ".db");
        var db = new Db(dbPath);
        db.Initialize();
        var services = new AppServices(db);
        services.Users.EnsureAdmin(); // نفس اللي بيحصل عند بدء التشغيل الحقيقي: حساب مدير افتراضي واحد

        var win = new MainWindow(services) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000 };
        var ok = true;
        string message;
        try
        {
            win.Show();
            Pump();
            Pump();

            var page = win.Shell.CurrentPage;
            if (page == null)
            {
                ok = false;
                message = "SELFTEST FAIL: لا توجد شاشة معروضة داخل الـShell عند بدء التشغيل";
            }
            else if (page.Children.Count == 0)
            {
                ok = false;
                message = "SELFTEST FAIL: الشاشة الابتدائية لا تحتوي أي عناصر";
            }
            else
            {
                var w = (int)Math.Max(800, win.ActualWidth);
                var h = (int)Math.Max(600, win.ActualHeight);
                var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                bmp.Render((Visual)win.Content);
                var colors = CountColors(bmp, w, h);
                if (colors < 3)
                {
                    ok = false;
                    message = "SELFTEST FAIL: النافذة مرسومة لكن منطقة المحتوى فاضية (ألوان=" + colors + ")";
                }
                else
                {
                    message = "SELFTEST OK: الشاشة الابتدائية \"" + page.PageTitle + "\" معروضة وفيها " + page.Children.Count + " عنصر، ألوان المحتوى=" + colors;
                }
            }
        }
        catch (Exception ex)
        {
            ok = false;
            message = "SELFTEST FAIL: استثناء " + ex.GetType().Name + ": " + ex.Message;
        }
        finally
        {
            try { win.Close(); } catch { }
        }
        Console.WriteLine(message);
        return ok ? 0 : 1;
    }

    private static int CountColors(RenderTargetBitmap bmp, int w, int h)
    {
        var stride = w * 4;
        var pixels = new byte[stride * h];
        bmp.CopyPixels(pixels, stride, 0);
        var colors = new HashSet<int>();
        var x0 = 8;
        var x1 = Math.Max(x0 + 1, w - 240);
        var y0 = 70;
        var y1 = Math.Max(y0 + 1, h - 40);
        for (var y = y0; y < y1; y += 7)
            for (var x = x0; x < x1; x += 7)
            {
                var o = y * stride + x * 4;
                colors.Add(pixels[o] | (pixels[o + 1] << 8) | (pixels[o + 2] << 16));
                if (colors.Count > 12) return colors.Count;
            }
        return colors.Count;
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
