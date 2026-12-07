using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Microsoft.Win32;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui;

public sealed class ReportRow
{
    public string[] Cells { get; init; } = Array.Empty<string>();
    public string this[int index] => index >= 0 && index < Cells.Length ? Cells[index] : "";
}

public sealed class ReportWindow : Window
{
    private readonly ReportTable _table;
    private readonly CompanySettings _settings;

    public ReportWindow(ReportTable table, CompanySettings? settings = null)
    {
        _table = table;
        _settings = settings ?? new CompanySettings();
        Title = table.Title;
        Width = 1100;
        Height = 680;
        FlowDirection = FlowDirection.RightToLeft;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Theme.Bg;
        FontFamily = Theme.Font;

        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            FontFamily = Theme.Font,
            FontSize = 11.5,
            RowHeight = 26,
            AlternatingRowBackground = Theme.Bg,
            RowBackground = Theme.White,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HorizontalGridLinesBrush = Theme.Line
        };
        var headerStyle = new Style(typeof(DataGridColumnHeader));
        headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Navy));
        headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, Theme.White));
        headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6)));
        headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        grid.ColumnHeaderStyle = headerStyle;
        for (var i = 0; i < table.Columns.Count; i++)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = table.Columns[i].Header,
                Binding = new Binding($"[{i}]"),
                Width = new DataGridLength(table.Columns[i].Width <= 0 ? 1 : table.Columns[i].Width, DataGridLengthUnitType.Star)
            });
        }
        grid.ItemsSource = table.Rows.Select(r => new ReportRow
        {
            Cells = Enumerable.Range(0, table.Columns.Count).Select(i => ReportTable.Format(i < r.Length ? r[i] : null, table.Columns[i].Format)).ToArray()
        }).ToList();

        var buttons = Ui.Row(
            Ui.Btn("Excel", ToExcel, true),
            Ui.Btn("PDF", ToPdf),
            Ui.Btn("طباعة", () => PrintService.PrintTable(table, _settings)),
            Ui.Btn("إغلاق", Close));
        var root = new DockPanel();
        var top = new Border { Background = Theme.White, Padding = new Thickness(12), BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1) };
        top.Child = Ui.Col(Ui.T(table.Title, 15, true, Theme.Navy), Ui.Muted(table.Subtitle + "   |   عدد السجلات: " + table.Rows.Count));
        DockPanel.SetDock(top, Dock.Top);
        var bottom = new Border { Background = Theme.White, Padding = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = buttons };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(bottom);
        root.Children.Add(new Border { Padding = new Thickness(10), Child = grid });
        Content = root;
    }

    private void ToExcel()
    {
        var dlg = new SaveFileDialog { FileName = _table.Title + "-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx", Filter = "Excel|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        ExcelExporter.Export(_table, dlg.FileName, _settings);
        Ui.Info("تم التصدير إلى:\n" + dlg.FileName);
    }

    private void ToPdf()
    {
        var dlg = new SaveFileDialog { FileName = _table.Title + "-" + DateTime.Today.ToString("yyyy-MM-dd") + ".pdf", Filter = "PDF|*.pdf" };
        if (dlg.ShowDialog() != true) return;
        PdfExporter.Export(_table, dlg.FileName, _settings);
        Ui.Info("تم إنشاء الملف:\n" + dlg.FileName);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
    }
}
