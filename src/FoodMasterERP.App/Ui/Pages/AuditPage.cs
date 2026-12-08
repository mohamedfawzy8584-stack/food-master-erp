using System.Windows;
using System.Windows.Controls;
using FoodMasterERP.Core;

namespace FoodMasterERP.App.Ui.Pages;

public sealed class AuditPage : PageBase
{
    public override string PageTitle => "سجل التدقيق";
    private readonly TextBox _search = Ui.Tb("", 240);
    private readonly ContentControl _host = new();

    public AuditPage(AppServices s, ShellView shell) : base(s, shell)
    {
        var bar = Ui.Strip(
            Ui.Group(Ui.T("بحث", 12, false, Theme.Muted), _search),
            Ui.Group(Ui.Btn("عرض", Reload, true, false, 70)),
            Ui.Group(Ui.Btn("تصدير / طباعة", () => new ReportWindow(S.Reports.AuditReport(1000, _search.Text), S.Settings).ShowDialog())));
        Children.Add(Ui.Col(Ui.PageHeader(PageTitle, "كل إضافة وتعديل وترحيل وإلغاء واستعادة مسجّل بالتاريخ والسبب", bar),
            Ui.Card(_host, "الحركات", 0)));
        Reload();
    }

    private void Reload()
    {
        var rows = S.Md.AuditLog(500, null).Select(a =>
        {
            var details = AuditText.Describe(a.EntityType, a.Action, a.NewValuesJson);
            return new
            {
                a.ActionDate,
                Entity = S.Md.EntityName(a.EntityType),
                a.EntityId,
                a.ActionText,
                Reason = string.IsNullOrWhiteSpace(a.Reason) ? "—" : a.Reason,
                Details = details.Length == 0 ? "—" : details
            };
        }).ToList();
        // البحث على النص اللي بيشوفه هو، مش على JSON فيه و بدل الحروف العربية
        var q = _search.Text.Trim();
        if (q.Length > 0)
            rows = rows.Where(r => (r.Entity + " " + r.EntityId.ToString() + " " + r.ActionText + " " + r.Reason + " " + r.Details)
                .Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        var g = Ui.Grid(rows, ("التاريخ", "ActionDate", 140), ("الكيان", "Entity", 90), ("المعرّف", "EntityId", 70),
            ("العملية", "ActionText", 80), ("السبب", "Reason", 150));
        Ui.WrapColumn(g, "التفاصيل", "Details");
        _host.Content = g;
    }
}
