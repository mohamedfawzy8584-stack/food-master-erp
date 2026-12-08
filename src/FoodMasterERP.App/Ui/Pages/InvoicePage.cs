using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class InvoicePage : PageBase
{
    private readonly string _type;
    private Document _doc = new();
    private readonly List<DocumentLine> _lines = new();

    private readonly TextBox _no = Ui.Tb("", 110, true);
    private readonly DatePicker _date = Ui.Dp(Ui.Today);
    private readonly ComboBox _party = Ui.CbRaw(Array.Empty<object>(), null, 220);
    private readonly ComboBox _wh = Ui.CbRaw(Array.Empty<object>(), null, 170, "Name");
    private readonly ComboBox _toWh = Ui.CbRaw(Array.Empty<object>(), null, 170, "Name");
    private readonly ComboBox _payMethod = Ui.CbRaw(new object[] { "آجل", "نقدي" }, "آجل", 110);
    private readonly TextBox _supplierInv = Ui.Tb("", 140);
    private readonly TextBox _notes = Ui.Tb("", 260);
    private readonly TextBox _barcode = Ui.Tb("", 220);
    private readonly TextBox _discount = Ui.Tb("0", 90);
    private readonly TextBox _additional = Ui.Tb("0", 90);
    private readonly TextBox _paid = Ui.Tb("0", 90);
    private readonly TextBlock _lblSub = Ui.T("0", 13, true);
    private readonly TextBlock _lblTax = Ui.T("0.00", 13, true);
    private readonly TextBlock _lblDisc = Ui.T("0.00", 13, true);
    private readonly TextBlock _lblGrand = Ui.T("0.00", 16, true, Theme.Green);
    private readonly TextBlock _lblRemaining = Ui.T("0.00", 13, true, Theme.Red);
    private readonly TextBlock _lblCount = Ui.Muted("0 بند");
    private readonly ContentControl _linesHost = new();
    private DataGrid? _linesGrid;
    private readonly StackPanel _headerFields = new();
    private readonly ComboBox _unitCombo = Ui.CbRaw(Array.Empty<object>(), null, 120, "Name");

    public override string PageTitle => _type switch
    {
        "SalesInvoice" => "فاتورة بيع جديدة",
        "PurchaseInvoice" => "فاتورة شراء جديدة",
        "SalesReturn" => "مرتجع بيع",
        "PurchaseReturn" => "مرتجع شراء",
        "Quotation" => "عرض سعر",
        "PurchaseOrder" => "أمر شراء",
        "Transfer" => "تحويل بين المخازن",
        "Adjustment" => "جرد وتسوية",
        _ => "مستند"
    };

    public InvoicePage(AppServices s, ShellView shell, string type) : base(s, shell)
    {
        _type = type;
        BuildHeader();
        var quick = Ui.Strip(
            Ui.Group(Ui.T("باركود / كود", 12, false, Theme.Muted), _barcode),
            Ui.Group(Ui.Btn("إضافة", AddByBarcode, true, false, 80)),
            Ui.Group(Ui.Btn("اختيار صنف", AddByPicker, false, false, 110)),
            Ui.Group(_lblCount));
        _barcode.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) AddByBarcode(); };

        var actions = Ui.Strip(
            Ui.Btn("حفظ كمسودة", () => Save(false), false, false, 110),
            Ui.Btn("ترحيل", () => Save(true), true, false, 90),
            Ui.Btn("طباعة A4", () => Print(false), false, false, 95),
            Ui.Btn("حراري 80مم", () => Print(true), false, false, 100),
            Ui.Btn("PDF", ExportPdf, false, false, 70),
            Ui.Btn("مستند جديد", NewDoc, false, false, 100));

        var totals = new StackPanel { Width = 300 };
        void Row2(string label, TextBlock value)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = Ui.T(label, 12, false, Theme.Muted);
            Grid.SetColumn(l, 0);
            Grid.SetColumn(value, 1);
            g.Children.Add(l);
            g.Children.Add(value);
            g.Margin = new Thickness(0, 0, 0, 6);
            totals.Children.Add(g);
        }
        Row2("الإجمالي قبل الخصم", _lblSub);
        Row2("الخصم", _lblDisc);
        Row2("الضريبة", _lblTax);
        Row2("الصافي", _lblGrand);
        Row2("المتبقي", _lblRemaining);

        var extra = Ui.Col(
            Ui.Field("خصم المستند", _discount),
            Ui.Field("مصاريف إضافية", _additional),
            Ui.Field("المدفوع", _paid));
        if (_type is not ("SalesInvoice" or "PurchaseInvoice")) extra.Visibility = Visibility.Collapsed;

        var bottom = new Grid();
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(actions, 0);
        Grid.SetColumn(extra, 1);
        bottom.Children.Add(actions);
        bottom.Children.Add(new Border { Child = extra, Width = 320, HorizontalAlignment = HorizontalAlignment.Left });

        Children.Add(Ui.Col(
            Ui.PageHeader(PageTitle, "المستند يُرقّم تلقائياً، والترحيل يحرك المخزون فعلياً داخل معاملة واحدة", Ui.Btn("مستند جديد", NewDoc, true)),
            Ui.Card(_headerFields, "بيانات المستند"),
            Ui.Card(Ui.Col(quick, _linesHost), "بنود المستند"),
            Ui.Card(Ui.Col(bottom, new Border { Height = 8 }, totals), "الإجماليات والتنفيذ")));

        _discount.TextChanged += (_, _) => Recalc();
        _additional.TextChanged += (_, _) => Recalc();
        _paid.TextChanged += (_, _) => Recalc();
        _payMethod.SelectionChanged += (_, _) => OnPayMethod();
        NewDoc();
    }

    private void BuildHeader()
    {
        var isTransfer = _type == "Transfer";
        var hasParty = _type is "SalesInvoice" or "PurchaseInvoice" or "SalesReturn" or "PurchaseReturn" or "Quotation" or "PurchaseOrder";
        var hasPayment = _type is "SalesInvoice" or "PurchaseInvoice";

        _party.Visibility = hasParty ? Visibility.Visible : Visibility.Collapsed;
        _payMethod.Visibility = hasPayment ? Visibility.Visible : Visibility.Collapsed;
        _supplierInv.Visibility = _type == "PurchaseInvoice" ? Visibility.Visible : Visibility.Collapsed;

        _headerFields.Children.Add(Ui.Strip(
            Ui.Group(Ui.T("رقم المستند", 12, false, Theme.Muted), _no),
            Ui.Group(Ui.T("التاريخ", 12, false, Theme.Muted), _date),
            Ui.Group(Ui.T(isTransfer ? "من مخزن" : "المخزن", 12, false, Theme.Muted), _wh)));
        if (hasParty)
            _headerFields.Children.Add(Ui.Strip(
                Ui.Group(Ui.T(_type is "SalesInvoice" or "SalesReturn" or "Quotation" ? "العميل" : "المورد", 12, false, Theme.Muted), _party),
                Ui.Group(Ui.T("طريقة الدفع", 12, false, Theme.Muted), _payMethod),
                Ui.Group(Ui.T("فاتورة المورد", 12, false, Theme.Muted), _supplierInv)));
        if (isTransfer)
            _headerFields.Children.Add(Ui.Strip(Ui.Group(Ui.T("إلى مخزن", 12, false, Theme.Muted), _toWh)));
        _headerFields.Children.Add(Ui.Strip(Ui.Group(Ui.T("ملاحظات", 12, false, Theme.Muted), _notes)));
    }

    private void OnPayMethod()
    {
        if (_payMethod.SelectedItem as string == "نقدي")
            _paid.Text = Money.FromMinor(ComputeGrand()).ToString("0.00");
    }

    private long ComputeGrand()
    {
        var doc = new Document { InvoiceDiscountMinor = Ui.ParseMoney(_discount.Text), AdditionalCostsMinor = Ui.ParseMoney(_additional.Text) };
        Documents.ComputeTotals(doc, _lines);
        return doc.GrandTotalMinor;
    }

    private void Recalc()
    {
        var doc = new Document { InvoiceDiscountMinor = Ui.ParseMoney(_discount.Text), AdditionalCostsMinor = Ui.ParseMoney(_additional.Text) };
        Documents.ComputeTotals(doc, _lines);
        _lblSub.Text = Money.Text(doc.SubtotalMinor);
        _lblDisc.Text = Money.Text(doc.DiscountTotalMinor);
        _lblTax.Text = Money.Text(doc.TaxTotalMinor);
        _lblGrand.Text = Money.Text(doc.GrandTotalMinor);
        var paid = Ui.ParseMoney(_paid.Text);
        _lblRemaining.Text = Money.Text(doc.GrandTotalMinor - paid);
        _lblCount.Text = _lines.Count + " بند";
    }

    private void NewDoc()
    {
        _doc = new Document
        {
            Type = _type,
            DocumentDate = Ui.Today,
            DocumentNo = S.Md.PeekNextNo(_type)
        };
        _lines.Clear();
        _no.Text = _doc.DocumentNo;
        _date.SelectedDate = DateTime.Today;
        _discount.Text = "0";
        _additional.Text = "0";
        _paid.Text = "0";
        _notes.Text = "";
        _supplierInv.Text = "";
        _payMethod.SelectedIndex = 0;

        var whs = S.Md.Warehouses(true);
        _wh.Items.Clear();
        foreach (var w in whs) _wh.Items.Add(w);
        if (_wh.Items.Count > 0) _wh.SelectedIndex = 0;
        _toWh.Items.Clear();
        foreach (var w in whs) _toWh.Items.Add(w);
        if (_toWh.Items.Count > 1) _toWh.SelectedIndex = 1;

        _party.Items.Clear();
        var kind = Documents.PartyKindFor(_type);
        if (kind != "")
            foreach (var p in S.Md.Parties(kind, null, true)) _party.Items.Add(p);
        if (_party.Items.Count > 0) _party.SelectedIndex = 0;

        RefreshLines();
    }

    private void RefreshLines()
    {
        _linesGrid = Ui.Grid(_lines, ("الصنف", "ProductName", 0), ("الوحدة", "UnitName", 80), ("الكمية", "QtyText", 80),
            ("سعر الوحدة", "UnitPriceText", 90), ("الخصم", "DiscountText", 80), ("الضريبة", "TaxText", 80),
            ("الإجمالي", "LineTotalText", 100), ("الكمية بالأساس", "QtyBaseText", 100));
        _linesGrid.Height = 220;
        _linesGrid.MouseDoubleClick += (_, _) => EditLine();
        _linesHost.Content = new StackPanel
        {
            Children = { _linesGrid, Ui.Row(Ui.Btn("تعديل البند", EditLine, false, false, 100), Ui.Btn("حذف البند", RemoveLine, false, true, 100)) }
        };
        Recalc();
    }

    private void AddByBarcode()
    {
        var code = _barcode.Text.Trim();
        if (string.IsNullOrEmpty(code)) return;
        var p = S.Md.FindByCodeOrBarcode(code);
        if (p == null) { Ui.Warn("لا يوجد صنف مطابق للكود أو الباركود: " + code); return; }
        AddProduct(p);
        _barcode.Text = "";
    }

    private void AddByPicker()
    {
        var p = ProductPicker.Pick(S);
        if (p != null) AddProduct(p);
    }

    private void AddProduct(Product p)
    {
        var isPurchase = _type is "PurchaseInvoice" or "PurchaseReturn";
        var price = isPurchase ? p.PurchasePriceMinor : p.RetailPriceMinor;
        var taxRate = S.Settings.TaxEnabled ? p.DefaultTaxRate : 0m;
        var existing = _lines.FirstOrDefault(l => l.ProductId == p.Id && l.UnitId == p.BaseUnitId);
        if (existing != null) { existing.Qty += 1; }
        else
        {
            _lines.Add(new DocumentLine
            {
                ProductId = p.Id, ProductCode = p.Code, ProductName = p.Name,
                UnitId = p.BaseUnitId, UnitName = p.BaseUnitName, FactorToBase = 1, Qty = 1,
                UnitPriceMinor = price, TaxRate = taxRate
            });
        }
        RefreshLines();
    }

    private void EditLine()
    {
        var line = Ui.Selected<DocumentLine>(_linesGrid);
        if (line == null) { Ui.Warn("اختر بنداً."); return; }
        var product = S.Md.GetProduct(line.ProductId);
        if (product == null) return;
        var units = new List<object> { new Unit { Id = product.BaseUnitId, Name = product.BaseUnitName } };
        units.AddRange(S.Md.ProductUnits(product.Id));
        var qty = Ui.Tb(line.Qty.ToString("0.###"), 100);
        var unitCombo = Ui.CbRaw(units, units[0], 140, "Name");
        var price = Ui.Tb(Money.FromMinor(line.UnitPriceMinor).ToString("0.00"), 110);
        var disc = Ui.Tb(Money.FromMinor(line.DiscountMinor).ToString("0.00"), 100);
        var tax = Ui.Tb(line.TaxRate.ToString("0.##"), 90);
        var lot = Ui.Tb(line.LotNumber, 130);
        var expiry = Ui.Tb(line.ExpiryDate, 120);
        var sign = Ui.CbRaw(new object[] { "زيادة", "نقص" }, line.Sign >= 0 ? "زيادة" : "نقص", 100);
        var body = Ui.Col(
            Ui.T("الصنف: " + product.Name + "  —  المتاح: " + S.Inv.QtyOnHand(product.Id, (_wh.SelectedItem as Warehouse)?.Id).ToString("N3"), 12, true),
            Ui.Field("الكمية *", qty), Ui.Field("الوحدة", unitCombo), Ui.Field("سعر الوحدة", price),
            Ui.Field("الخصم", disc), Ui.Field("ضريبة %", tax));
        if (product.TrackExpiry || _type is "PurchaseInvoice" or "SalesReturn")
            body.Children.Add(Ui.Field("رقم التشغيلة", lot));
        if (product.TrackExpiry)
            body.Children.Add(Ui.Field("تاريخ الانتهاء", expiry));
        if (_type == "Adjustment")
            body.Children.Add(Ui.Field("اتجاه التسوية", sign));

        if (Ui.EditDialog("تعديل بند", body, () =>
        {
            line.Qty = Ui.ParseDec(qty.Text);
            if (line.Qty <= 0) throw new AppException("الكمية يجب أن تكون أكبر من صفر.");
            var sel = unitCombo.SelectedItem;
            if (sel is ProductUnit pu) { line.UnitId = pu.UnitId; line.UnitName = pu.UnitName; line.FactorToBase = pu.FactorToBase; }
            else if (sel is Unit u) { line.UnitId = u.Id; line.UnitName = u.Name; line.FactorToBase = 1; }
            line.UnitPriceMinor = Ui.ParseMoney(price.Text);
            line.DiscountMinor = Ui.ParseMoney(disc.Text);
            line.TaxRate = Ui.ParseDec(tax.Text);
            line.LotNumber = lot.Text.Trim();
            line.ExpiryDate = expiry.Text.Trim();
            line.Sign = sign.SelectedItem as string == "نقص" ? -1 : 1;
            RefreshLines();
        }, 460, 520)) RefreshLines();
    }

    private void RemoveLine()
    {
        var line = Ui.Selected<DocumentLine>(_linesGrid);
        if (line == null) return;
        _lines.Remove(line);
        RefreshLines();
    }

    private Document BuildDoc()
    {
        _doc.DocumentDate = _date.SelectedDate?.ToString("yyyy-MM-dd") ?? Ui.Today;
        _doc.PartyId = (_party.SelectedItem as Party)?.Id;
        _doc.WarehouseId = (_wh.SelectedItem as Warehouse)?.Id ?? 0;
        _doc.ToWarehouseId = (_toWh.SelectedItem as Warehouse)?.Id;
        _doc.Notes = _notes.Text;
        _doc.SupplierInvoiceNo = _supplierInv.Text;
        _doc.InvoiceDiscountMinor = Ui.ParseMoney(_discount.Text);
        _doc.AdditionalCostsMinor = Ui.ParseMoney(_additional.Text);
        _doc.PaidTotalMinor = _payMethod.SelectedItem as string == "نقدي"
            ? ComputeGrand()
            : Math.Min(Ui.ParseMoney(_paid.Text), ComputeGrand());
        return _doc;
    }

    private void Save(bool post)
    {
        try
        {
            var doc = BuildDoc();
            if (_payMethod.SelectedItem as string == "نقدي" && post)
                doc.PaidTotalMinor = ComputeGrand();
            var kind = Documents.PartyKindFor(_type);
            if (post && kind == "Customer")
            {
                var warn = S.Docs.CreditLimitWarning(kind, doc.PartyId ?? 0, ComputeGrand());
                if (warn != null && !Ui.Confirm(warn)) return;
            }
            if (post && !Ui.Confirm("ترحيل المستند؟ سيتم تحريك المخزون ولا يمكن التراجع إلا بالإلغاء.")) return;
            var id = S.Docs.Save(doc, _lines, post);
            var saved = S.Docs.Get(id);
            Ui.Info(post
                ? "تم ترحيل المستند " + (saved?.DocumentNo ?? "") + " بنجاح."
                : "تم حفظ المسودة " + (saved?.DocumentNo ?? "") + ".");
            NewDoc();
            Shell.Refresh();
        }
        catch (AppException ex) { Ui.Warn(ex.Message); }
    }

    private void ExportPdf()
    {
        var doc = S.Docs.Get(_doc.Id) ?? BuildDoc();
        var items = S.Docs.Items(_doc.Id);
        if (_doc.Id == 0 || items.Count == 0)
        {
            Ui.Warn("احفظ المستند أولاً (كمسودة على الأقل) قبل إصدار PDF.");
            return;
        }
        var path = Path.Combine(Path.GetTempPath(), "FoodMasterERP", doc.DocumentNo + ".pdf");
        PdfExporter.Invoice(doc, items, S.Settings, path, false);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void Print(bool thermal)
    {
        if (_doc.Id == 0) { Ui.Warn("احفظ المستند أولاً قبل الطباعة."); return; }
        var doc = S.Docs.Get(_doc.Id);
        if (doc == null) return;
        var items = S.Docs.Items(_doc.Id);
        PrintService.Print(doc, items, S.Settings, thermal);
    }
}
