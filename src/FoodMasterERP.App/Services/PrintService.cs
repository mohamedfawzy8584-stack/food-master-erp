using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using FoodMasterERP.Core;
using FoodMasterERP.App.Ui;

namespace FoodMasterERP.App;

public static class PrintService
{
    public static void Print(Document doc, List<DocumentItem> items, CompanySettings c, bool thermal)
    {
        var dialog = new PrintDialog();
        if (thermal)
        {
            var ticket = dialog.PrintTicket;
            if (ticket != null)
            {
                ticket.PageMediaSize = new System.Printing.PageMediaSize(80 * 1000.0 / 25.4, 297 * 1000.0 / 25.4);
                ticket.PageOrientation = System.Printing.PageOrientation.Portrait;
            }
        }
        if (dialog.ShowDialog() != true) return;
        var flow = BuildInvoice(doc, items, c, thermal);
        flow.PageWidth = dialog.PrintableAreaWidth;
        flow.ColumnWidth = dialog.PrintableAreaWidth;
        if (!thermal) flow.PageHeight = dialog.PrintableAreaHeight;
        var paginator = ((IDocumentPaginatorSource)flow).DocumentPaginator;
        dialog.PrintDocument(paginator, "FOOD MASTER ERP - " + doc.DocumentNo);
    }

    public static void PrintTable(ReportTable table, CompanySettings c)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;
        var flow = BuildTable(table, c);
        flow.PageWidth = dialog.PrintableAreaWidth;
        flow.ColumnWidth = dialog.PrintableAreaWidth;
        flow.PageHeight = dialog.PrintableAreaHeight;
        var paginator = ((IDocumentPaginatorSource)flow).DocumentPaginator;
        dialog.PrintDocument(paginator, "FOOD MASTER ERP - " + table.Title);
    }

    private static FlowDocument NewDoc(double fontSize)
        => new()
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = Theme.Font,
            FontSize = fontSize,
            PagePadding = new Thickness(18),
            ColumnWidth = double.PositiveInfinity
        };

    private static Paragraph P(string text, double size, bool bold = false, Brush? brush = null, TextAlignment align = TextAlignment.Right)
        => new(new Run(text))
        {
            FontSize = size,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = brush ?? Theme.Text,
            TextAlignment = align,
            Margin = new Thickness(0, 0, 0, 3)
        };

    private static FlowDocument BuildInvoice(Document doc, List<DocumentItem> items, CompanySettings c, bool thermal)
    {
        var flow = NewDoc(thermal ? 9 : 11);
        var title = new Paragraph { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 2) };
        title.Inlines.Add(new Run(string.IsNullOrWhiteSpace(c.CompanyName) ? "FOOD MASTER ERP" : c.CompanyName) { FontSize = thermal ? 12 : 18, FontWeight = FontWeights.Bold });
        flow.Blocks.Add(title);
        if (!thermal)
        {
            flow.Blocks.Add(P(c.Address + (string.IsNullOrWhiteSpace(c.Phone) ? "" : " — هاتف: " + c.Phone), 10, false, Theme.Muted, TextAlignment.Center));
            if (!string.IsNullOrWhiteSpace(c.TaxNumber))
                flow.Blocks.Add(P("الرقم الضريبي: " + c.TaxNumber, 10, false, Theme.Muted, TextAlignment.Center));
        }
        flow.Blocks.Add(P(doc.TypeText, thermal ? 12 : 15, true, Theme.Navy, TextAlignment.Center));

        var info = new Table { CellSpacing = 0 };
        info.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        info.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        var ir = new TableRowGroup();
        var r1 = new TableRow();
        r1.Cells.Add(new TableCell(new Paragraph(new Run("رقم المستند: " + doc.DocumentNo)) { FontSize = thermal ? 9 : 10 }));
        r1.Cells.Add(new TableCell(new Paragraph(new Run("التاريخ: " + doc.DocumentDate)) { FontSize = thermal ? 9 : 10 }));
        ir.Rows.Add(r1);
        var r2 = new TableRow();
        r2.Cells.Add(new TableCell(new Paragraph(new Run((Documents.IsSale(doc.Type) ? "العميل: " : "المورد: ") + doc.PartyName)) { FontSize = thermal ? 9 : 10, FontWeight = FontWeights.Bold }));
        r2.Cells.Add(new TableCell(new Paragraph(new Run("المخزن: " + doc.WarehouseName)) { FontSize = thermal ? 9 : 10 }));
        ir.Rows.Add(r2);
        info.RowGroups.Add(ir);
        flow.Blocks.Add(info);

        var table = new Table { CellSpacing = 0, BorderBrush = Theme.Line, BorderThickness = new Thickness(0.5) };
        foreach (var w in new[] { 3.0, 1.0, 1.0, 1.0, 1.0, 1.2 })
            table.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });
        var head = new TableRowGroup();
        var hr = new TableRow { Background = Theme.Navy };
        foreach (var h in new[] { "الصنف", "الكمية", "الوحدة", "السعر", "الخصم", "الإجمالي" })
            hr.Cells.Add(new TableCell(new Paragraph(new Run(h)) { FontSize = thermal ? 8 : 9, FontWeight = FontWeights.Bold, Foreground = Brushes.White }));
        head.Rows.Add(hr);
        table.RowGroups.Add(head);
        var body = new TableRowGroup();
        foreach (var it in items)
        {
            var row = new TableRow();
            foreach (var cell in new[] { it.ProductName, it.Qty.ToString("N3"), it.UnitName, it.UnitPriceText, it.DiscountText, it.LineTotalText })
                row.Cells.Add(new TableCell(new Paragraph(new Run(cell)) { FontSize = thermal ? 8 : 9 }));
            body.Rows.Add(row);
        }
        table.RowGroups.Add(body);
        flow.Blocks.Add(table);

        void Total(string label, string value, bool bold = false)
            => flow.Blocks.Add(P(label + " : " + value + " " + c.CurrencyCode, thermal ? 9 : 11, bold, bold ? Theme.Green : Theme.Text));

        Total("الإجمالي قبل الخصم", doc.SubtotalText);
        if (doc.DiscountTotalMinor != 0) Total("الخصم", doc.DiscountText);
        if (doc.TaxTotalMinor != 0) Total("الضريبة", doc.TaxText);
        if (doc.AdditionalCostsMinor != 0) Total("مصاريف إضافية", Money.Text(doc.AdditionalCostsMinor));
        Total("الصافي", doc.GrandTotalText, true);
        Total("المدفوع", doc.PaidText);
        Total("المتبقي", doc.RemainingText);
        if (!string.IsNullOrWhiteSpace(doc.Notes)) flow.Blocks.Add(P("ملاحظات: " + doc.Notes, thermal ? 8 : 10, false, Theme.Muted));
        if (!string.IsNullOrWhiteSpace(c.InvoiceFooterNote)) flow.Blocks.Add(P(c.InvoiceFooterNote, thermal ? 8 : 10, false, Theme.Muted, TextAlignment.Center));
        return flow;
    }


    /// <summary>ورقة A5 (148×210 مم) لفاتورة البيع — دي الورقة اللي بتطلع في المحل.</summary>
    public static FlowDocument BuildA5(Document doc, List<DocumentItem> items, CompanySettings c, long? balanceAfterMinor = null)
    {
        var flow = NewDoc(10);
        flow.PagePadding = new Thickness(22);
        flow.PageWidth = 148 * 96 / 25.4;
        flow.PageHeight = 210 * 96 / 25.4;
        flow.ColumnWidth = flow.PageWidth;

        flow.Blocks.Add(P(string.IsNullOrWhiteSpace(c.CompanyName) ? "FOOD MASTER ERP" : c.CompanyName, 15, true, Theme.Navy, TextAlignment.Center));
        var contact = (string.IsNullOrWhiteSpace(c.Address) ? "" : c.Address)
                      + (string.IsNullOrWhiteSpace(c.Phone) ? "" : (string.IsNullOrWhiteSpace(c.Address) ? "" : " — ") + "هاتف: " + c.Phone);
        if (contact.Length > 0) flow.Blocks.Add(P(contact, 9, false, Theme.Muted, TextAlignment.Center));
        if (!string.IsNullOrWhiteSpace(c.TaxNumber)) flow.Blocks.Add(P("الرقم الضريبي: " + c.TaxNumber, 9, false, Theme.Muted, TextAlignment.Center));
        flow.Blocks.Add(P(doc.TypeText + " رقم " + doc.DocumentNo, 12, true, Theme.Text, TextAlignment.Center));

        var info = new Table { CellSpacing = 0, Margin = new Thickness(0, 6, 0, 6) };
        info.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        info.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        var ig = new TableRowGroup();
        var r1 = new TableRow();
        r1.Cells.Add(new TableCell(new Paragraph(new Run("التاريخ: " + doc.DocumentDate)) { FontSize = 9.5 }));
        r1.Cells.Add(new TableCell(new Paragraph(new Run("المخزن: " + doc.WarehouseName)) { FontSize = 9.5 }));
        ig.Rows.Add(r1);
        var r2 = new TableRow();
        r2.Cells.Add(new TableCell(new Paragraph(new Run((Documents.IsSale(doc.Type) ? "العميل: " : "المورد: ") + doc.PartyName)) { FontSize = 9.5, FontWeight = FontWeights.Bold }));
        r2.Cells.Add(new TableCell(new Paragraph(new Run(string.IsNullOrWhiteSpace(doc.DueDate) ? "" : "الاستحقاق: " + doc.DueDate)) { FontSize = 9.5 }));
        ig.Rows.Add(r2);
        info.RowGroups.Add(ig);
        flow.Blocks.Add(info);

        var table = new Table { CellSpacing = 0, BorderBrush = Theme.Line, BorderThickness = new Thickness(0.5) };
        foreach (var w in new[] { 3.0, 0.8, 0.9, 0.9, 1.2 })
            table.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });
        var head = new TableRowGroup();
        var hr = new TableRow { Background = Theme.Navy };
        var a5Head = new[] { "الصنف", "الكمية", "الوحدة", "السعر", "الإجمالي" };
        for (var hi = 0; hi < a5Head.Length; hi++)
            hr.Cells.Add(new TableCell(new Paragraph(new Run(a5Head[hi]))
            {
                FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
                Padding = new Thickness(3, 2, 3, 2),
                TextAlignment = hi == 0 ? TextAlignment.Right : TextAlignment.Center
            }));
        head.Rows.Add(hr);
        table.RowGroups.Add(head);
        var body = new TableRowGroup();
        foreach (var it in items)
        {
            var row = new TableRow();
            var a5Cells = new[] { it.ProductName, it.Qty.ToString("0.###"), it.UnitName, it.UnitPriceText, it.LineTotalText };
            for (var ci = 0; ci < a5Cells.Length; ci++)
                row.Cells.Add(new TableCell(new Paragraph(new Run(a5Cells[ci]))
                {
                    FontSize = 8.5, Padding = new Thickness(3, 2, 3, 2),
                    TextAlignment = ci == 0 ? TextAlignment.Right : TextAlignment.Center
                }));
            body.Rows.Add(row);
        }
        table.RowGroups.Add(body);
        flow.Blocks.Add(table);

        void Line(string label, string value, bool bold = false, Brush? color = null)
        {
            var par = new Paragraph { TextAlignment = TextAlignment.Left, Margin = new Thickness(0, 0, 0, 2) };
            par.Inlines.Add(new Run(label + "  ") { FontSize = bold ? 11 : 9.5, Foreground = bold ? Theme.Navy : Theme.Muted });
            par.Inlines.Add(new Run(value + " " + c.CurrencyCode) { FontSize = bold ? 12 : 9.5, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = color ?? Theme.Text });
            flow.Blocks.Add(par);
        }

        Line("الإجمالي قبل الخصم", doc.SubtotalText);
        if (doc.DiscountTotalMinor != 0) Line("الخصم", doc.DiscountText);
        if (doc.TaxTotalMinor != 0) Line("الضريبة", doc.TaxText);
        Line("الصافي", doc.GrandTotalText, true, Theme.Green);
        Line("المدفوع", doc.PaidText);
        Line("المتبقي", doc.RemainingText);
        if (balanceAfterMinor.HasValue && balanceAfterMinor.Value > 0)
            Line("الرصيد بعد الفاتورة", Money.Text(balanceAfterMinor.Value), true, Theme.Navy);
        if (!string.IsNullOrWhiteSpace(doc.Notes)) flow.Blocks.Add(P("ملاحظات: " + doc.Notes, 8.5, false, Theme.Muted));
        if (!string.IsNullOrWhiteSpace(c.InvoiceFooterNote))
            flow.Blocks.Add(P(c.InvoiceFooterNote, 8.5, false, Theme.Muted, TextAlignment.Center));
        flow.Blocks.Add(P("شكراً لتعاملكم معانا", 9, false, Theme.Muted, TextAlignment.Center));
        return flow;
    }

    public static void PrintA5(Document doc, List<DocumentItem> items, CompanySettings c)
    {
        var dialog = new PrintDialog();
        var ticket = dialog.PrintTicket;
        if (ticket != null)
        {
            ticket.PageMediaSize = new System.Printing.PageMediaSize(System.Printing.PageMediaSizeName.ISOA5);
            ticket.PageOrientation = System.Printing.PageOrientation.Portrait;
        }
        if (dialog.ShowDialog() != true) return;
        var flow = BuildA5(doc, items, c);
        flow.PageWidth = dialog.PrintableAreaWidth;
        flow.ColumnWidth = dialog.PrintableAreaWidth;
        flow.PageHeight = dialog.PrintableAreaHeight;
        var paginator = ((IDocumentPaginatorSource)flow).DocumentPaginator;
        dialog.PrintDocument(paginator, "FOOD MASTER ERP - " + doc.DocumentNo);
    }

    private static FlowDocument BuildTable(ReportTable t, CompanySettings c)
    {
        var flow = NewDoc(9);
        flow.Blocks.Add(P(string.IsNullOrWhiteSpace(c.CompanyName) ? "FOOD MASTER ERP" : c.CompanyName, 16, true, Theme.Navy, TextAlignment.Center));
        flow.Blocks.Add(P(t.Title, 13, true, Theme.Text, TextAlignment.Center));
        flow.Blocks.Add(P(t.Subtitle + "  |  تاريخ الاستخراج: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  |  العملة: " + c.CurrencyCode, 9, false, Theme.Muted, TextAlignment.Center));

        var table = new Table { CellSpacing = 0, BorderBrush = Theme.Line, BorderThickness = new Thickness(0.5) };
        foreach (var col in t.Columns)
            table.Columns.Add(new TableColumn { Width = new GridLength(col.Width <= 0 ? 1 : col.Width, GridUnitType.Star) });
        var head = new TableRowGroup();
        var hr = new TableRow { Background = Theme.Navy };
        foreach (var col in t.Columns)
            hr.Cells.Add(new TableCell(new Paragraph(new Run(col.Header)) { FontSize = 8, FontWeight = FontWeights.Bold, Foreground = Brushes.White }));
        head.Rows.Add(hr);
        table.RowGroups.Add(head);
        var body = new TableRowGroup();
        foreach (var row in t.Rows)
        {
            var tr = new TableRow();
            for (var i = 0; i < t.Columns.Count; i++)
                tr.Cells.Add(new TableCell(new Paragraph(new Run(ReportTable.Format(i < row.Length ? row[i] : null, t.Columns[i].Format))) { FontSize = 8 }));
            body.Rows.Add(tr);
        }
        table.RowGroups.Add(body);
        if (t.Totals != null)
        {
            var tot = new TableRowGroup();
            var tr = new TableRow { Background = Theme.GoldLight };
            for (var i = 0; i < t.Columns.Count; i++)
                tr.Cells.Add(new TableCell(new Paragraph(new Run(ReportTable.Format(i < t.Totals.Length ? t.Totals[i] : null, t.Columns[i].Format))) { FontSize = 8.5, FontWeight = FontWeights.Bold }));
            tot.Rows.Add(tr);
            table.RowGroups.Add(tot);
        }
        flow.Blocks.Add(table);
        return flow;
    }
}
