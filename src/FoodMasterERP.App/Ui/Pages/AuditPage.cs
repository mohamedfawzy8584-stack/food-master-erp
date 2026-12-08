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
        var rows = S.Md.AuditLog(500, _search.Text).Select(a => new
        {
            a.ActionDate,
            Entity = S.Md.EntityName(a.EntityType),
            a.EntityId,
            a.ActionText,
            a.Reason,
            Details = a.NewValuesJson.Length > 120 ? a.NewValuesJson[..120] + "…" : a.NewValuesJson
        }).ToList();
        _host.Content = Ui.Grid(rows, ("التاريخ", "ActionDate", 150), ("الكيان", "Entity", 100), ("المعرّف", "EntityId", 70),
            ("العملية", "ActionText", 90), ("السبب", "Reason", 160), ("التفاصيل", "Details", 0));
    }
}
