using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FoodMasterERP.App.Ui;
using FoodMasterERP.Core;

namespace FoodMasterERP.App;

/// <summary>
/// يفتح كل شاشة حقيقية (من نفس XAML/الكود المستخدم في التشغيل) ويرسمها إلى PNG.
/// يعمل على قاعدة بيانات مؤقتة فارغة تماماً - لا تُدخل أي بيانات وهمية.
/// </summary>
public static class ScreenshotRunner
{
    private static readonly string[] PageKeys =
    {
        "dashboard", "sales-new", "sales-list", "quotes", "sales-returns",
        "purchase-new", "purchase-list", "purchase-orders", "purchase-returns",
        "transfer", "adjust", "stock", "itemcard", "products", "lookups",
        "customers", "suppliers", "treasury", "cash", "statements",
        "reports", "settings", "audit"
    };

    private static readonly Dictionary<string, string> PageNames = new()
    {
        ["dashboard"] = "لوحة التحكم", ["sales-new"] = "فاتورة بيع جديدة", ["sales-list"] = "فواتير البيع",
        ["quotes"] = "عروض الأسعار", ["sales-returns"] = "مرتجع بيع", ["purchase-new"] = "فاتورة شراء جديدة",
        ["purchase-list"] = "فواتير الشراء", ["purchase-orders"] = "أوامر الشراء", ["purchase-returns"] = "مرتجع شراء",
        ["transfer"] = "تحويل بين المخازن", ["adjust"] = "تسوية مخزون", ["stock"] = "المخزون والأرصدة",
        ["itemcard"] = "كارت صنف", ["products"] = "الأصناف", ["lookups"] = "البيانات الأساسية",
        ["customers"] = "العملاء", ["suppliers"] = "الموردون", ["treasury"] = "الخزينة والبنوك",
        ["cash"] = "المقبوضات والمدفوعات", ["statements"] = "كشوف الحسابات", ["reports"] = "التقارير",
        ["settings"] = "الإعدادات والنسخ الاحتياطي", ["audit"] = "سجل التدقيق"
    };

    public static int Run(string outDir, string sizeSpec)
    {
        var (w, h) = ParseSize(sizeSpec);
        Directory.CreateDirectory(outDir);

        var tempRoot = Path.Combine(Path.GetTempPath(), "fm-screenshots-db");
        Directory.CreateDirectory(tempRoot);
        var dbPath = Path.Combine(tempRoot, "screenshots.db");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            if (File.Exists(dbPath + suffix)) File.Delete(dbPath + suffix);

        var db = new Db(dbPath);
        db.Initialize();
        var services = new AppServices(db);

        var failures = new List<string>();
        var written = new List<string>();
        var index = 0;

        var shell = new ShellView(services);
        var host = new Window
        {
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize,
            Left = -20000,
            Top = -20000,
            Width = w,
            Height = h,
            Content = shell,
            Background = Theme.Bg,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = Theme.Font
        };
        host.Show();
        Pump();

        foreach (var key in PageKeys)
        {
            index++;
            var name = $"{index:00}_{key}.png";
            try
            {
                shell.Navigate(key);
                Pump();
                Render(shell, Path.Combine(outDir, name), w, h);
                written.Add(name);
            }
            catch (Exception ex)
            {
                failures.Add($"{key}: {ex.GetType().Name}: {ex.Message}");
            }
        }
        host.Close();

        index++;
        TryWindow(new FirstRunWindow(services), "first-run", Path.Combine(outDir, $"{index:00}_first-run.png"), w, h, written, failures);
        index++;
        TryWindow(new ReportWindow(services.Reports.StockValue(null, true), services.Settings),
            "report-preview", Path.Combine(outDir, $"{index:00}_report-preview.png"), w, h, written, failures);

        var manifest = new List<string>
        {
            "FOOD MASTER ERP - لقطات الشاشة",
            $"المقاس: {w}x{h}",
            "قاعدة البيانات: نسخة مؤقتة فارغة، بدون أي بيانات وهمية.",
            $"تم إنشاء {written.Count} صورة، فشل {failures.Count}.",
            ""
        };
        foreach (var f in written) manifest.Add("OK   " + f + "   " + PageNames.GetValueOrDefault(f.Substring(3, f.Length - 7), ""));
        foreach (var f in failures) manifest.Add("FAIL " + f);
        File.WriteAllLines(Path.Combine(outDir, "manifest.txt"), manifest);
        foreach (var line in manifest) Console.WriteLine(line);
        return failures.Count == 0 ? 0 : 2;
    }

    private static void TryWindow(Window win, string key, string path, int w, int h, List<string> written, List<string> failures)
    {
        try
        {
            win.WindowStyle = WindowStyle.None;
            win.ShowInTaskbar = false;
            win.Left = -20000;
            win.Top = -20000;
            win.Width = w;
            win.Height = h;
            win.Show();
            Pump();
            if (win.Content is Visual v) Render(v, path, w, h);
            else throw new InvalidOperationException("النافذة بلا محتوى");
            written.Add(Path.GetFileName(path));
            win.Close();
        }
        catch (Exception ex)
        {
            failures.Add($"{key}: {ex.GetType().Name}: {ex.Message}");
            try { win.Close(); } catch { }
        }
    }

    private static void Render(Visual visual, string path, int w, int h)
    {
        if (visual is FrameworkElement fe)
        {
            fe.Width = w;
            fe.Height = h;
            fe.Measure(new Size(w, h));
            fe.Arrange(new Rect(0, 0, w, h));
            fe.UpdateLayout();
        }
        Pump();
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        BitmapSource frameSource = rtb;
        // WPF يرسم العناصر RTL معكوسة أفقياً عند الرسم خارج الشجرة المرئية، فنعيد قلبها.
        if (visual is FrameworkElement rtl && rtl.FlowDirection == FlowDirection.RightToLeft)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(-1, 1, w / 2.0, 0));
                dc.DrawImage(rtb, new Rect(0, 0, w, h));
                dc.Pop();
            }
            var fixedBmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            fixedBmp.Render(dv);
            frameSource = fixedBmp;
        }
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(frameSource));
        using var stream = File.Create(path);
        encoder.Save(stream);
        if (new FileInfo(path).Length < 2000) throw new InvalidOperationException("الصورة فارغة");
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static (int, int) ParseSize(string spec)
    {
        var parts = (spec ?? "").Split('x', 'X');
        if (parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h) && w > 400 && h > 300)
            return (w, h);
        return (1280, 800);
    }
}
