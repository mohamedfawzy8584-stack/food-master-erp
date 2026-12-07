using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FoodMasterERP.Core;

public static class PdfExporter
{
    /// <summary>الخط المستخدم في PDF. على ويندوز: Segoe UI / Arial / Tahoma تدعم العربية.</summary>
    public static string FontFamily = "Segoe UI";

    private static bool _fontRegistered;

    private static void Init()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;
        if (_fontRegistered) return;
        _fontRegistered = true;
        try
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "fonts", "Amiri-Regular.ttf"),
                Path.Combine(AppContext.BaseDirectory, "fonts", "Cairo-Regular.ttf"),
                Environment.GetEnvironmentVariable("FM_PDF_FONT_FILE") ?? ""
            };
            foreach (var file in candidates)
            {
                if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) continue;
                using var stream = File.OpenRead(file);
                QuestPDF.Drawing.FontManager.RegisterFont(stream);
                FontFamily = Path.GetFileNameWithoutExtension(file).Split('-')[0];
                break;
            }
        }
        catch { /* يبقى على خط النظام */ }
    }

    public static void Export(ReportTable table, string path, CompanySettings company)
    {
        Init();
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        QuestPDF.Fluent.Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(table.Wide ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(18);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(8));
                page.ContentFromRightToLeft();

                page.Header().Column(col =>
                {
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().Text(string.IsNullOrWhiteSpace(company.CompanyName) ? "FOOD MASTER ERP" : company.CompanyName)
                            .FontFamily(FontFamily).FontSize(14).Bold();
                        r.ConstantItem(200).AlignLeft().Column(info =>
                        {
                            if (!string.IsNullOrWhiteSpace(company.Phone)) info.Item().Text("هاتف: " + company.Phone).FontFamily(FontFamily).FontSize(7);
                            if (!string.IsNullOrWhiteSpace(company.TaxNumber)) info.Item().Text("الرقم الضريبي: " + company.TaxNumber).FontFamily(FontFamily).FontSize(7);
                            if (!string.IsNullOrWhiteSpace(company.Address)) info.Item().Text(company.Address).FontFamily(FontFamily).FontSize(7);
                        });
                    });
                    col.Item().PaddingTop(4).Text(table.Title).FontFamily(FontFamily).FontSize(12).Bold();
                    col.Item().Text(table.Subtitle + "  |  العملة: " + company.CurrencyCode + "  |  عدد السجلات: " + table.Rows.Count)
                        .FontFamily(FontFamily).FontSize(7).FontColor(Colors.Grey.Darken2);
                    col.Item().PaddingTop(2).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
                });

                page.Content().PaddingVertical(6).Table(t =>
                {
                    t.ColumnsDefinition(cols =>
                    {
                        foreach (var c in table.Columns) cols.RelativeColumn(c.Width <= 0 ? 1 : (float)c.Width);
                    });
                    t.Header(h =>
                    {
                        foreach (var c in table.Columns)
                            h.Cell().Background("#172536").Padding(3).Text(c.Header).FontFamily(FontFamily).FontSize(7.5f)
                                .FontColor(Colors.White).Bold();
                    });
                    foreach (var row in table.Rows)
                    {
                        for (var i = 0; i < table.Columns.Count; i++)
                        {
                            var value = i < row.Length ? row[i] : null;
                            var text = ReportTable.Format(value, table.Columns[i].Format);
                            t.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(2.5f)
                                .Text(text).FontFamily(FontFamily).FontSize(7.5f);
                        }
                    }
                    if (table.Totals != null)
                    {
                        for (var i = 0; i < table.Columns.Count; i++)
                        {
                            var value = i < table.Totals.Length ? table.Totals[i] : null;
                            t.Cell().Background("#F0E4CB").Padding(3).Text(ReportTable.Format(value, table.Columns[i].Format))
                                .FontFamily(FontFamily).FontSize(8).Bold();
                        }
                    }
                });

                page.Footer().Row(r =>
                {
                    r.RelativeItem().Text("FOOD MASTER ERP").FontFamily(FontFamily).FontSize(7).FontColor(Colors.Grey.Darken1);
                    r.RelativeItem().AlignCenter().Text("تم الاستخراج: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm")).FontFamily(FontFamily).FontSize(7).FontColor(Colors.Grey.Darken1);
                    r.ConstantItem(100).AlignLeft().Text(x =>
                    {
                        x.Span("صفحة ").FontFamily(FontFamily).FontSize(7).FontColor(Colors.Grey.Darken1);
                        x.CurrentPageNumber().FontFamily(FontFamily).FontSize(7).FontColor(Colors.Grey.Darken1);
                        x.Span(" من ").FontFamily(FontFamily).FontSize(7).FontColor(Colors.Grey.Darken1);
                        x.TotalPages().FontFamily(FontFamily).FontSize(7).FontColor(Colors.Grey.Darken1);
                    });
                });
            });
        }).GeneratePdf(path);
    }

    public static void Invoice(Document doc, List<DocumentItem> items, CompanySettings company, string path, bool thermal = false)
    {
        Init();
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var isSale = Documents.IsSale(doc.Type);

        QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                if (thermal)
                {
                    page.Size(new PageSize(80, 297, QuestPDF.Infrastructure.Unit.Millimetre));
                    page.Margin(4);
                }
                else
                {
                    page.Size(PageSizes.A4);
                    page.Margin(20);
                }
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(thermal ? 7 : 9));
                page.ContentFromRightToLeft();

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text(string.IsNullOrWhiteSpace(company.CompanyName) ? "FOOD MASTER ERP" : company.CompanyName)
                        .FontFamily(FontFamily).FontSize(thermal ? 10 : 15).Bold();
                    if (!thermal)
                    {
                        col.Item().AlignCenter().Text(company.Address + (string.IsNullOrWhiteSpace(company.Phone) ? "" : " — هاتف: " + company.Phone))
                            .FontFamily(FontFamily).FontSize(8).FontColor(Colors.Grey.Darken2);
                        if (!string.IsNullOrWhiteSpace(company.TaxNumber))
                            col.Item().AlignCenter().Text("الرقم الضريبي: " + company.TaxNumber).FontFamily(FontFamily).FontSize(8).FontColor(Colors.Grey.Darken2);
                    }
                    col.Item().PaddingTop(6).AlignCenter().Text(doc.TypeText).FontFamily(FontFamily).FontSize(thermal ? 9 : 12).Bold();
                    col.Item().PaddingTop(2).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
                });

                page.Content().PaddingVertical(6).Column(col =>
                {
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().Column(c1 =>
                        {
                            c1.Item().Text("رقم المستند: " + doc.DocumentNo).FontFamily(FontFamily).FontSize(thermal ? 7 : 9);
                            c1.Item().Text("التاريخ: " + doc.DocumentDate).FontFamily(FontFamily).FontSize(thermal ? 7 : 9);
                            c1.Item().Text("المخزن: " + doc.WarehouseName).FontFamily(FontFamily).FontSize(thermal ? 7 : 9);
                        });
                        r.RelativeItem().Column(c2 =>
                        {
                            c2.Item().Text((isSale ? "العميل: " : "المورد: ") + doc.PartyName).FontFamily(FontFamily).FontSize(thermal ? 7 : 9).Bold();
                            if (!string.IsNullOrWhiteSpace(doc.SupplierInvoiceNo))
                                c2.Item().Text("فاتورة المورد: " + doc.SupplierInvoiceNo).FontFamily(FontFamily).FontSize(thermal ? 7 : 9);
                            if (!string.IsNullOrWhiteSpace(doc.DueDate))
                                c2.Item().Text("تاريخ الاستحقاق: " + doc.DueDate).FontFamily(FontFamily).FontSize(thermal ? 7 : 9);
                        });
                    });

                    col.Item().PaddingTop(6).Table(t =>
                    {
                        t.ColumnsDefinition(cd =>
                        {
                            cd.RelativeColumn(3);
                            cd.RelativeColumn(1);
                            cd.RelativeColumn(1);
                            cd.RelativeColumn(1);
                            cd.RelativeColumn(1);
                            cd.RelativeColumn(1);
                        });
                        t.Header(h =>
                        {
                            foreach (var title in new[] { "الصنف", "الكمية", "الوحدة", "السعر", "الخصم", "الإجمالي" })
                                h.Cell().Background("#172536").Padding(3).Text(title).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8).FontColor(Colors.White).Bold();
                        });
                        foreach (var it in items)
                        {
                            t.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(2.5f).Text(it.ProductName).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8);
                            t.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(2.5f).Text(it.Qty.ToString("N3")).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8);
                            t.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(2.5f).Text(it.UnitName).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8);
                            t.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(2.5f).Text(it.UnitPriceText).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8);
                            t.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(2.5f).Text(it.DiscountText).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8);
                            t.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(2.5f).Text(it.LineTotalText).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8);
                        }
                    });

                    col.Item().PaddingTop(8).AlignLeft().Width(thermal ? 72 : 260).Column(tot =>
                    {
                        void Line(string label, string value, bool bold = false)
                        {
                            tot.Item().Row(r =>
                            {
                                if (bold)
                                {
                                    r.RelativeItem().Text(label).FontFamily(FontFamily).FontSize(thermal ? 7 : 9).Bold();
                                    r.ConstantItem(thermal ? 40 : 110).AlignLeft().Text(value).FontFamily(FontFamily).FontSize(thermal ? 7 : 9).Bold();
                                }
                                else
                                {
                                    r.RelativeItem().Text(label).FontFamily(FontFamily).FontSize(thermal ? 7 : 9);
                                    r.ConstantItem(thermal ? 40 : 110).AlignLeft().Text(value).FontFamily(FontFamily).FontSize(thermal ? 7 : 9);
                                }
                            });
                        }
                        Line("الإجمالي قبل الخصم", doc.SubtotalText);
                        if (doc.DiscountTotalMinor != 0) Line("الخصم", doc.DiscountText);
                        if (doc.TaxTotalMinor != 0) Line("الضريبة", doc.TaxText);
                        if (doc.AdditionalCostsMinor != 0) Line("مصاريف إضافية", Money.Text(doc.AdditionalCostsMinor));
                        Line("الصافي", doc.GrandTotalText, true);
                        Line("المدفوع", doc.PaidText);
                        Line("المتبقي", doc.RemainingText);
                    });

                    if (!string.IsNullOrWhiteSpace(doc.Notes))
                        col.Item().PaddingTop(8).Text("ملاحظات: " + doc.Notes).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8);
                    if (!string.IsNullOrWhiteSpace(company.InvoiceFooterNote))
                        col.Item().PaddingTop(4).Text(company.InvoiceFooterNote).FontFamily(FontFamily).FontSize(thermal ? 6.5f : 8).FontColor(Colors.Grey.Darken2);
                });

                page.Footer().AlignCenter().Text("FOOD MASTER ERP").FontFamily(FontFamily).FontSize(thermal ? 6 : 8).FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf(path);
    }
}
