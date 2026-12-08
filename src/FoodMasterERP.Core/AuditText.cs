using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace FoodMasterERP.Core;

/// <summary>
/// بيحوّل القيم المخزّنة في سجل التدقيق (JSON) إلى جملة عربية قصيرة يقرأها صاحب العمل.
/// الـJSON نفسه بيفضل مخزّن في قاعدة البيانات زي ما هو، ده للعرض بس.
/// </summary>
public static class AuditText
{
    const int MaxParts = 3;
    const int MaxChars = 58;

    public static string Describe(string entityType, string action, string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "";
        var trimmed = json.TrimStart();
        if (!trimmed.StartsWith("{")) return "";
        var parts = new List<(int Rank, string Text)>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return "";
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (parts.Count >= MaxParts) break;
                var text = Render(p.Name, p.Value);
                if (!string.IsNullOrWhiteSpace(text)) parts.Add((Rank(p.Name), text!));
            }
        }
        catch
        {
            // أي JSON مش مفهوم: منعرضش خام أبداً
            return "";
        }
        if (parts.Count == 0) return "";
        // الأهم الأول: اسم السجل أو رقم المستند، بعده المبلغ، وبعده باقي التفاصيل.
        // بنضيف الجزء كامل أو بنسيبه، مش بنقص في نص كلمة.
        var ordered = parts.OrderBy(x => x.Rank).Take(MaxParts).Select(x => x.Text).ToList();
        var kept = new List<string>();
        foreach (var t in ordered)
        {
            if (kept.Count > 0 && string.Join(" · ", kept.Append(t)).Length > MaxChars) break;
            kept.Add(t);
        }
        var s = string.Join(" · ", kept);
        if (s.Length > MaxChars)
        {
            var cut = s.LastIndexOf(' ', MaxChars - 1);
            s = (cut > 20 ? s[..cut] : s[..(MaxChars - 1)]).TrimEnd(' ', '·') + "…";
        }
        return s;
    }

    static string? Render(string name, JsonElement value)
    {
        if (name.EndsWith("Id", StringComparison.Ordinal) || name == "LogoPath") return null;
        var isNum = value.ValueKind == JsonValueKind.Number;
        var isBool = value.ValueKind is JsonValueKind.True or JsonValueKind.False;
        var isText = value.ValueKind == JsonValueKind.String;
        var num = isNum ? value.GetDecimal() : 0m;

        switch (name)
        {
            // ---- مبالغ مخزّنة بالقروش ----
            case "GrandTotalMinor": return "الإجمالي " + Money.Text(value.GetInt64()) + " ج.م";
            case "Amount": return "القيمة " + Money.Text(value.GetInt64()) + " ج.م";
            case "AmountMinor": return "القيمة " + Money.Text(value.GetInt64()) + " ج.م";
            case "BalanceMinor": return "الرصيد " + Money.Text(value.GetInt64()) + " ج.م";
            case "OpeningBalanceMinor": return "رصيد افتتاحي " + Money.Text(value.GetInt64()) + " ج.م";

            // ---- أرقام ونصوص معروفة ----
            case "No": return isText ? "رقم " + value.GetString() : null;
            case "DocumentNo": return isText ? "المستند " + value.GetString() : null;
            case "Type": return isText ? DocType(value.GetString() ?? "") : null;
            case "Direction": return isText ? Direction(value.GetString() ?? "") : null;
            case "Name": return isText ? "الاسم " + value.GetString() : null;
            case "CompanyName": return isText ? "اسم الشركة " + value.GetString() : null;
            case "AlternateName": return isText ? "اسم بديل " + value.GetString() : null;
            case "Code": return isText ? "الكود " + value.GetString() : null;
            case "Barcode": return isText ? "الباركود " + value.GetString() : null;
            case "Phone": return isText ? "الهاتف " + value.GetString() : null;
            case "Address": return isText ? "العنوان " + value.GetString() : null;
            case "TaxNumber": return isText ? "الرقم الضريبي " + value.GetString() : null;
            case "CurrencyCode": return isText ? "العملة " + value.GetString() : null;
            case "Location": return isText ? "الموقع " + value.GetString() : null;
            case "Kind": return isText ? (value.GetString() == "Supplier" ? "مورد" : "عميل") : null;
            case "Notes": return isText ? "ملاحظات " + value.GetString() : null;
            case "Description": return isText ? "الوصف " + value.GetString() : null;
            case "InvoiceFooterNote": return isText ? "ملاحظة أسفل الفاتورة" : null;
            case "ExpiryDate": return isText ? "تاريخ الانتهاء " + value.GetString() : null;
            case "Path": return isText ? "الملف " + value.GetString() : null;
            case "From": return isText ? "من ملف " + value.GetString() : null;
            case "Safety": return isText ? "نسخة أمان " + value.GetString() : null;

            case "Lines": return isNum ? "عدد البنود " + value.GetInt32() : null;
            case "Size": return isNum ? "الحجم " + value.GetInt64().ToString("N0", CultureInfo.InvariantCulture) + " بايت" : null;
            case "CartonFactor": return isNum ? "الكرتونة = " + Num(num) + " وحدة" : null;
            case "LoadCartons": return isNum ? "الحمولة = " + Num(num) + " كرتونة" : null;
            case "CartonSalePrice": return isNum ? "سعر بيع الكرتونة " + Num(num) + " ج.م" : null;
            case "CartonCost": return isNum ? "تكلفة الكرتونة " + Num(num) + " ج.م" : null;
            case "PurchasePrice": return isNum ? "سعر الشراء " + Num(num) + " ج.م" : null;
            case "RetailPrice": return isNum ? "سعر القطاعي " + Num(num) + " ج.م" : null;
            case "WholesalePrice": return isNum ? "سعر الجملة " + Num(num) + " ج.م" : null;
            case "MinQty": return isNum ? "حد أدنى " + Num(num) : null;
            case "ReorderQty": return isNum ? "كمية إعادة الطلب " + Num(num) : null;
            case "TaxRate": return isNum ? "الضريبة " + Num(num) + "%" : null;
            case "DefaultTaxRate": return isNum ? "الضريبة الافتراضية " + Num(num) + "%" : null;
            case "CreditLimit": return isNum ? "حد الائتمان " + Num(num) + " ج.م" : null;
            case "OpeningBalance": return isNum ? "رصيد افتتاحي " + Num(num) + " ج.م" : null;
            case "Balance": return isNum ? "الرصيد " + Num(num) + " ج.م" : null;
            case "PaymentTerms": return isNum ? "مدة السداد " + Num(num) + " يوم" : null;
            case "ExpiryAlertDays": return isNum ? "أيام تنبيه الصلاحية " + Num(num) : null;

            case "IsActive": return isBool ? (value.GetBoolean() ? "مفعّل" : "موقوف") : null;
            case "TaxEnabled": return isBool ? (value.GetBoolean() ? "الضريبة مفعّلة" : "الضريبة متوقفة") : null;
            case "AllowNegativeStock": return isBool ? (value.GetBoolean() ? "المخزون السالب مسموح" : "المخزون السالب ممنوع") : null;
            default: return null;
        }
    }

    static string Num(decimal v) => Money.Text(v);

    /// <summary>ترتيب ظهور الحقول: الاسم/رقم المستند الأول، بعده المبالغ، وبعده الباقي.</summary>
    static int Rank(string key) => key switch
    {
        "Name" or "DocumentNo" or "No" or "CompanyName" => 0,
        "GrandTotalMinor" or "Amount" or "AmountMinor" or "BalanceMinor" or "OpeningBalanceMinor" => 1,
        _ => 2
    };

    public static string DocType(string t) => t switch
    {
        "SalesInvoice" => "فاتورة بيع",
        "PurchaseInvoice" => "فاتورة شراء",
        "SalesReturn" => "مرتجع بيع",
        "PurchaseReturn" => "مرتجع شراء",
        "Quotation" => "عرض سعر",
        "PurchaseOrder" => "أمر شراء",
        "Transfer" => "تحويل بين المخازن",
        "Adjustment" => "جرد وتسوية",
        "" => "",
        _ => t
    };

    static string Direction(string d) => d switch
    {
        "Receipt" => "سند قبض",
        "Payment" => "سند صرف",
        _ => d
    };
}
