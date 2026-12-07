using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FoodMasterERP.App.Ui;
using FoodMasterERP.Core;

namespace FoodMasterERP.App;

/// <summary>
/// يفتح كل شاشة حقيقية (من نفس الكود المستخدم في التشغيل) ويرسمها إلى PNG.
/// الرسم يتم في جذر ثابت المقاس بدون نافذة ولا window chrome، حتى لا يتأثر بدقة شاشة الجهاز.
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
        foreach (var key in PageKeys)
        {
            index++;
            var name = $"{index:00}_{key}.png";
            try
            {
                shell.Navigate(key);
                RenderRoot(shell, Path.Combine(outDir, name), w, h);
                written.Add(name);
            }
            catch (Exception ex)
            {
                failures.Add($"{key}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        index++;
        TryWindowContent(() => new FirstRunWindow(services), "first-run", Path.Combine(outDir, $"{index:00}_first-run.png"), w, h, written, failures);
        index++;
        TryWindowContent(() => new ReportWindow(services.Reports.StockValue(null, true), services.Settings),
            "report-preview", Path.Combine(outDir, $"{index:00}_report-preview.png"), w, h, written, failures);

        var manifest = new List<string>
        {
            "FOOD MASTER ERP - لقطات الشاشة",
            $"المقاس: {w}x{h}",
            "قاعدة البيانات: نسخة مؤقتة فارغة، بدون أي بيانات وهمية.",
            "الرسم: جذر ثابت المقاس بدون نافذة (بدون window chrome).",
            $"تم إنشاء {written.Count} صورة، فشل {failures.Count}.",
            ""
        };
        foreach (var f in written) manifest.Add("OK   " + f + "   " + PageNames.GetValueOrDefault(f.Substring(3, f.Length - 7), ""));
        foreach (var f in failures) manifest.Add("FAIL " + f);
        File.WriteAllLines(Path.Combine(outDir, "manifest.txt"), manifest);
        foreach (var line in manifest) Console.WriteLine(line);
        return failures.Count == 0 ? 0 : 2;
    }

    private static void TryWindowContent(Func<Window> factory, string key, string path, int w, int h, List<string> written, List<string> failures)
    {
        try
        {
            var win = factory();
            if (win.Content is not UIElement content) throw new InvalidOperationException("النافذة بلا محتوى");
            win.Content = null;
            if (content is FrameworkElement fe) fe.FlowDirection = FlowDirection.RightToLeft;
            RenderRoot(content, path, w, h);
            written.Add(Path.GetFileName(path));
        }
        catch (Exception ex)
        {
            failures.Add($"{key}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// يرسم أي عنصر داخل جذر ثابت المقاس اتجاهه LTR (والمحتوى نفسه RTL)، ثم يحفظ PNG.
    /// </summary>
    private static void RenderRoot(UIElement content, string path, int w, int h)
    {
        var root = new Border
        {
            Width = w,
            Height = h,
            Background = Theme.Bg,
            FlowDirection = FlowDirection.LeftToRight,
            Child = content
        };
        root.Measure(new Size(w, h));
        root.Arrange(new Rect(0, 0, w, h));
        root.UpdateLayout();
        Pump();

        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(root);
        BitmapSource frameSource = rtb;
        // المحتوى RTL: WPF يرسمه معكوساً أفقياً عند الرسم خارج الشجرة المرئية، فنعيد قلبه.
        if (content is FrameworkElement rtlContent && rtlContent.FlowDirection == FlowDirection.RightToLeft)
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
        if (new FileInfo(path).Length < 3000) throw new InvalidOperationException("الصورة فارغة");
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
