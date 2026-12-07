using ClosedXML.Excel;

namespace FoodMasterERP.Core;

public static class ExcelExporter
{
    public static void Export(ReportTable table, string path, CompanySettings company)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("التقرير");
        ws.RightToLeft = true;
        var colCount = Math.Max(1, table.Columns.Count);

        ws.Cell(1, 1).Value = string.IsNullOrWhiteSpace(company.CompanyName) ? "FOOD MASTER ERP" : company.CompanyName;
        ws.Range(1, 1, 1, colCount).Merge();
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        ws.Cell(2, 1).Value = table.Title;
        ws.Range(2, 1, 2, colCount).Merge();
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontSize = 12;
        ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        ws.Cell(3, 1).Value = table.Subtitle + "  |  تاريخ الاستخراج: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  |  العملة: " + company.CurrencyCode;
        ws.Range(3, 1, 3, colCount).Merge();
        ws.Cell(3, 1).Style.Font.FontSize = 9;
        ws.Cell(3, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        const int headerRow = 5;
        for (var i = 0; i < table.Columns.Count; i++)
        {
            var cell = ws.Cell(headerRow, i + 1);
            cell.Value = table.Columns[i].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#172536");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        }

        var row = headerRow + 1;
        foreach (var dataRow in table.Rows)
        {
            for (var i = 0; i < table.Columns.Count && i < dataRow.Length; i++)
            {
                var cell = ws.Cell(row, i + 1);
                var value = dataRow[i];
                var col = table.Columns[i];
                switch (value)
                {
                    case null: break;
                    case string s: cell.Value = s; break;
                    case decimal d: cell.Value = d; break;
                    case long l when col.Format == "money": cell.Value = Money.FromMinor(l); break;
                    case long l: cell.Value = l; break;
                    case int n: cell.Value = n; break;
                    case double db: cell.Value = db; break;
                    default: cell.Value = value.ToString(); break;
                }
                if (col.Numeric) cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                if (col.Format == "money") cell.Style.NumberFormat.Format = "#,##0.00";
                if (col.Format == "qty") cell.Style.NumberFormat.Format = "#,##0.000";
                if (col.Format == "cost") cell.Style.NumberFormat.Format = "#,##0.0000";
            }
            row++;
        }

        if (table.Totals != null)
        {
            for (var i = 0; i < table.Columns.Count && i < table.Totals.Length; i++)
            {
                var cell = ws.Cell(row, i + 1);
                var value = table.Totals[i];
                var col = table.Columns[i];
                if (value is long l && col.Format == "money") cell.Value = Money.FromMinor(l);
                else if (value is long l2) cell.Value = l2;
                else if (value is decimal d) cell.Value = d;
                else if (value is int n) cell.Value = n;
                else if (value != null) cell.Value = value.ToString();
                if (col.Format == "money") cell.Style.NumberFormat.Format = "#,##0.00";
                if (col.Format == "qty") cell.Style.NumberFormat.Format = "#,##0.000";
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F0E4CB");
                cell.Style.Border.TopBorder = XLBorderStyleValues.Thin;
            }
        }

        ws.SheetView.FreezeRows(headerRow);
        if (table.Rows.Count > 0)
            ws.Range(headerRow, 1, headerRow + table.Rows.Count, colCount).SetAutoFilter();
        ws.Columns().AdjustToContents(10, 45);

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        wb.SaveAs(path);
    }
}
