using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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
        "customers", "suppliers", "receipt", "payment", "accounts", "treasury", "cash", "statements",
        "reports", "settings", "users", "audit"
    };

    private static readonly Dictionary<string, string> PageNames = new()
    {
        ["dashboard"] = "شاشة النهارده", ["sales-new"] = "فاتورة بيع جديدة", ["sales-list"] = "فواتير البيع",
        ["quotes"] = "عروض الأسعار", ["sales-returns"] = "مرتجع بيع", ["purchase-new"] = "فاتورة شراء",
        ["purchase-list"] = "فواتير الشراء", ["purchase-orders"] = "أوامر الشراء", ["purchase-returns"] = "مرتجع شراء",
        ["transfer"] = "تحويل بين المخازن", ["adjust"] = "تسوية مخزون", ["stock"] = "المخزون والأرصدة",
        ["itemcard"] = "كارت صنف", ["products"] = "الأصناف", ["lookups"] = "البيانات الأساسية",
        ["customers"] = "العملاء", ["suppliers"] = "الموردون", ["receipt"] = "سند قبض", ["accounts"] = "الحسابات", ["payment"] = "سند صرف", ["treasury"] = "الخزينة والبنوك",
        ["cash"] = "المقبوضات والمدفوعات", ["statements"] = "كشف حساب عميل", ["reports"] = "التقارير",
        ["settings"] = "الإعدادات والنسخ الاحتياطي", ["users"] = "المستخدمون والصلاحيات", ["audit"] = "سجل التدقيق"
    };

    public static int Run(string outDir, string sizeSpec, string? sourceDb = null)
    {
        var (w, h) = ParseSize(sizeSpec);
        Directory.CreateDirectory(outDir);

        // مجلد مؤقت فريد لكل تشغيل: قاعدة التشغيل السابق بتفضل مفتوحة في الـ pool،
        // ومحاولة حذف ملف مفتوح على ويندوز بترمي استثناء وبتوقف الرسم كله.
        var tempRoot = Path.Combine(Path.GetTempPath(), "fm-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        var dbPath = Path.Combine(tempRoot, "screenshots.db");
        // لو اتبعتت قاعدة بيانات (نسخة من قاعدة إصدار قديم) بنشتغل عليها، عشان الشاشات تترسم وفيها بيانات حقيقية.
        var usedSource = !string.IsNullOrWhiteSpace(sourceDb) && File.Exists(sourceDb);
        if (usedSource) File.Copy(sourceDb!, dbPath, true);

        var db = new Db(dbPath);
        db.Initialize();
        var services = new AppServices(db);
        services.Users.EnsureAdmin(); // نفس اللي بيحصل عند بدء التشغيل الحقيقي: حساب مدير افتراضي واحد

        var progressPath = Path.Combine(outDir, "progress.txt");
        var currentStep = "بداية الرسم";
        var lastTick = Environment.TickCount64;
        using var watchdog = new System.Threading.Timer(_ =>
        {
            if (Environment.TickCount64 - Interlocked.Read(ref lastTick) < 90000) return;
            try { File.WriteAllText(Path.Combine(outDir, "hang.txt"), currentStep); } catch { }
            Environment.Exit(9);
        }, null, 15000, 5000);

        void Step(string what)
        {
            currentStep = what;
            Interlocked.Exchange(ref lastTick, Environment.TickCount64);
            try { File.WriteAllText(progressPath, what); } catch { }
        }

        var failures = new List<string>();
        var written = new List<string>();
        var index = 0;

        var root = new Border
        {
            Width = w,
            Height = h,
            Background = Theme.Bg,
            FlowDirection = FlowDirection.LeftToRight
        };

        var shell = new ShellView(services);
        root.Child = shell;
        foreach (var key in PageKeys)
        {
            index++;
            var name = $"{index:00}_{key}.png";
            try
            {
                Step("شاشة " + key);
                shell.Navigate(key);
                var page = shell.CurrentPage ?? throw new InvalidOperationException("لم تُعرض أي شاشة");
                if (page.Children.Count == 0) throw new InvalidOperationException("الشاشة لا تحتوي أي عناصر");
                RenderRoot(root, Path.Combine(outDir, name), w, h);
                written.Add(name);
            }
            catch (Exception ex)
            {
                failures.Add($"{key}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // لقطة إضافية: بند القائمة في حالة مرور الماوس، مع فحص تباين النص فعلياً من البكسلات.
        index++;
        try
        {
            Step("قائمة الماوس");
            shell.Navigate("dashboard");
            shell.PreviewHover("sales-new");
            var hoverName = $"{index:00}_nav-hover.png";
            var hoverBmp = RenderRoot(root, Path.Combine(outDir, hoverName), w, h);
            var button = shell.NavButton("sales-new");
            if (button == null) throw new InvalidOperationException("بند القائمة غير موجود");
            var bounds = button.TransformToAncestor(root).TransformBounds(new Rect(button.RenderSize));
            if (bounds.Width < 2 || bounds.Height < 2)
                throw new InvalidOperationException("بند القائمة مش ظاهر (مطوي أو مخفي)، مش ممكن نقيس التباين");
            var (minLum, maxLum) = LuminanceRange(hoverBmp, bounds, w, h);
            if (maxLum - minLum < 90)
                throw new InvalidOperationException($"تباين بند القائمة عند المرور ضعيف (فرق الإضاءة {maxLum - minLum})");
            written.Add(hoverName);
            shell.ResetNavStyles();
        }
        catch (Exception ex)
        {
            failures.Add("nav-hover: " + ex.GetType().Name + ": " + ex.Message);
        }

        root.Child = null;
        index++;
        Step("شاشة أول تشغيل");
        TryWindowContent(root, () => new FirstRunWindow(services), "first-run", Path.Combine(outDir, $"{index:00}_first-run.png"), w, h, written, failures);
        index++;
        Step("معاينة تقرير");
        TryWindowContent(root, () => new ReportWindow(services.Reports.StockValue(null, true), services.Settings),
            "report-preview", Path.Combine(outDir, $"{index:00}_report-preview.png"), w, h, written, failures);

        // معاينة A5: بنرسم صفحة الورقة نفسها من الـ paginator.
        // FlowDocumentPageViewer مش بيترسم بره نافذة حقيقية (بيطلع شرايط)، فالرسم المباشر للصفحة هو الدليل الصحيح.
        var sample = services.Docs.List("SalesInvoice", "Posted", null, null, null, null, null, null, 1).FirstOrDefault();
        if (sample != null)
        {
            index++;
            var a5Name = $"{index:00}_a5-preview.png";
            try
            {
                Step("معاينة A5");
                var flow = PrintService.BuildA5(sample, services.Docs.Items(sample.Id), services.Settings);
                var paginator = ((IDocumentPaginatorSource)flow).DocumentPaginator;
                paginator.PageSize = new Size(flow.PageWidth, flow.PageHeight);
                paginator.ComputePageCount();
                var page = paginator.GetPage(0);
                var pw = (int)Math.Ceiling(flow.PageWidth);
                var ph = (int)Math.Ceiling(flow.PageHeight);
                var a5bmp = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
                a5bmp.Render(page.Visual);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(a5bmp));
                using (var st = File.Create(Path.Combine(outDir, a5Name))) enc.Save(st);
                EnsureContentDrawn(a5bmp, pw, ph);
                written.Add(a5Name);
            }
            catch (Exception ex)
            {
                failures.Add("a5-preview: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        var manifest = new List<string>
        {
            "FOOD MASTER ERP - لقطات الشاشة",
            $"المقاس: {w}x{h}",
            usedSource
                ? "قاعدة البيانات: نسخة من قاعدة إصدار 1.0.95 (بيانات اختبار) - للتأكد إن الشاشات بتترسم وفيها بيانات."
                : "قاعدة البيانات: نسخة مؤقتة فارغة، بدون أي بيانات وهمية.",
            "الرسم: جذر ثابت المقاس بدون نافذة (بدون window chrome).",
            $"تم إنشاء {written.Count} صورة، فشل {failures.Count}.",
            ""
        };
        foreach (var f in written) manifest.Add("OK   " + f + "   " + PageNames.GetValueOrDefault(f.Substring(3, f.Length - 7), ""));
        foreach (var f in failures) manifest.Add("FAIL " + f);
        File.WriteAllLines(Path.Combine(outDir, "manifest.txt"), manifest);
        foreach (var line in manifest) Console.WriteLine(line);
        Step("تم");
        try { File.Delete(progressPath); } catch { }
        Db.ReleasePools();
        try { Directory.Delete(tempRoot, true); } catch { }
        return failures.Count == 0 ? 0 : 2;
    }

    private static void TryWindowContent(Border root, Func<Window> factory, string key, string path, int w, int h, List<string> written, List<string> failures)
    {
        try
        {
            var win = factory();
            if (win.Content is not UIElement content) throw new InvalidOperationException("النافذة بلا محتوى");
            win.Content = null;
            if (content is FrameworkElement fe)
            {
                fe.FlowDirection = FlowDirection.RightToLeft;
                // النافذة بتحتفظ بمقاسها الحقيقي، وبنصغّرها بالـ Viewbox لو أطول من الكادر
                // بدل ما تتقص وتطلع شرايط زي ما حصل في معاينة A5.
                if (!double.IsNaN(win.Width) && win.Width > 0) fe.Width = win.Width;
                if (!double.IsNaN(win.Height) && win.Height > 0) fe.Height = win.Height;
            }
            root.Child = new Viewbox
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = content
            };
            RenderRoot(root, path, w, h);
            root.Child = null;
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
    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var grand in Descendants(child)) yield return grand;
        }
    }

    private static RenderTargetBitmap RenderRoot(Border root, string path, int w, int h)
    {
        root.Measure(new Size(w, h));
        root.Arrange(new Rect(0, 0, w, h));
        root.UpdateLayout();
        Pump();

        // نفس تنظيف منتقي التاريخ اللي بيحصل في النافذة الحقيقية، عشان اللقطة تشبه الشاشة فعلاً
        foreach (var dp in Descendants(root).OfType<System.Windows.Controls.DatePicker>().ToList())
        {
            // أي منتقي تاريخ في البرنامج لازم يبقى فيه تاريخ — الفاضي معناه فلتر مش شغال
            if (dp.SelectedDate == null)
                throw new InvalidOperationException("منتقي تاريخ ظاهر من غير تاريخ محدد");
            FoodMasterERP.App.Ui.Ui.CleanDatePicker(dp);
        }
        root.UpdateLayout();
        Pump();

        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var stream = File.Create(path);
        encoder.Save(stream);
        if (new FileInfo(path).Length < 3000) throw new InvalidOperationException("الصورة فارغة");
        EnsureContentDrawn(rtb, w, h);
        return rtb;
    }

    /// <summary>
    /// يتأكد إن منطقة المحتوى فيها رسم فعلي (ألوان متعددة) وليست خلفية فاضية،
    /// حتى لا نسلّم لقطات لشاشة بيضاء.
    /// </summary>
    private static void EnsureContentDrawn(RenderTargetBitmap bmp, int w, int h)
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
        {
            for (var x = x0; x < x1; x += 7)
            {
                var o = y * stride + x * 4;
                colors.Add(pixels[o] | (pixels[o + 1] << 8) | (pixels[o + 2] << 16));
                if (colors.Count > 12) return;
            }
        }
        if (colors.Count < 3)
            throw new InvalidOperationException("منطقة المحتوى فاضية (لا يوجد رسم)");
    }

    /// <summary>أقل وأعلى إضاءة داخل مستطيل محدد (لقياس تباين النص مع الخلفية).</summary>
    private static (int Min, int Max) LuminanceRange(RenderTargetBitmap bmp, Rect area, int w, int h)
    {
        var stride = w * 4;
        var pixels = new byte[stride * h];
        bmp.CopyPixels(pixels, stride, 0);
        var x0 = Math.Max(0, (int)area.X);
        var x1 = Math.Min(w - 1, (int)(area.X + area.Width));
        var y0 = Math.Max(0, (int)area.Y);
        var y1 = Math.Min(h - 1, (int)(area.Y + area.Height));
        var min = 255;
        var max = 0;
        for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
            {
                var o = y * stride + x * 4;
                var lum = (int)(0.299 * pixels[o] + 0.587 * pixels[o + 1] + 0.114 * pixels[o + 2]);
                if (lum < min) min = lum;
                if (lum > max) max = lum;
            }
        return (min, max);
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
