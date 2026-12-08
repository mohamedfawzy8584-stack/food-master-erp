using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui;

/// <summary>معاينة الفاتورة على ورق A5 قبل الطباعة — نفس اللي هيطلع من الطابعة.</summary>
public sealed class A5PreviewWindow : Window
{
    public A5PreviewWindow(AppServices s, Document doc, List<DocumentItem> items)
    {
        Title = "معاينة الفاتورة A5 — " + doc.DocumentNo;
        Width = 640;
        Height = 900;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FlowDirection = FlowDirection.RightToLeft;
        Background = Theme.Bg;
        FontFamily = Theme.Font;

        long? balanceAfter = null;
        if (doc.PartyId.HasValue && Documents.IsSale(doc.Type))
        {
            var open = s.Treasury.OpenDocuments("Customer", doc.PartyId.Value);
            balanceAfter = open.Sum(x => x.GrandTotalMinor - x.PaidTotalMinor);
        }

        var flow = PrintService.BuildA5(doc, items, s.Settings, balanceAfter);
        var viewer = new FlowDocumentPageViewer
        {
            Document = flow,
            Zoom = 100,
            Background = Theme.B(0xE8, 0xEC, 0xF1),
            Padding = new Thickness(10)
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 10, 12, 12) };
        var print = Ui.Btn("طباعة A5", () => PrintService.PrintA5(doc, items, s.Settings), true, false, 130);
        print.Background = Theme.Navy;
        var pdf = Ui.Btn("PDF", () =>
        {
            var path = Path.Combine(Path.GetTempPath(), "FoodMasterERP", doc.DocumentNo + ".pdf");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            PdfExporter.Invoice(doc, items, s.Settings, path, false);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }, false, false, 90);
        var close = Ui.Btn("إغلاق", Close, false, false, 90);
        buttons.Children.Add(print);
        buttons.Children.Add(pdf);
        buttons.Children.Add(close);
        var hint = Ui.Muted("معاينة بمقاس A5 (148×210 مم) — دي نفس الورقة اللي بتطلع من الطابعة", 11.5);
        hint.Margin = new Thickness(14, 0, 0, 0);
        hint.VerticalAlignment = VerticalAlignment.Center;
        buttons.Children.Add(hint);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(viewer);
        Grid.SetRow(buttons, 1);
        root.Children.Add(new Border { Background = Theme.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = buttons });
        Content = root;
    }
}
