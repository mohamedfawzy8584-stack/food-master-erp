namespace FoodMasterERP.App.Ui;

/// <summary>صياغة التاريخ والوقت بالعربي من غير الاعتماد على إعدادات اللغة في ويندوز (عشان الأرقام تفضل لاتينية زي باقي البرنامج).</summary>
public static class ArDate
{
    private static readonly string[] Days = { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };
    private static readonly string[] ShortDays = { "ح", "ن", "ث", "ر", "خ", "ج", "س" };
    private static readonly string[] Months =
    {
        "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو",
        "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"
    };

    public static string DayName(DateTime d) => Days[(int)d.DayOfWeek];

    /// <summary>حرف اليوم اللي بيتحط تحت عمود الرسم البياني.</summary>
    public static string ShortDay(DateTime d) => ShortDays[(int)d.DayOfWeek];

    public static string DayMonth(DateTime d) => d.Day + " " + Months[d.Month - 1];

    public static string Long(DateTime d) => DayName(d) + " " + d.Day + " " + Months[d.Month - 1] + " " + d.Year;

    public static string Time(DateTime d)
    {
        var h = d.Hour % 12;
        if (h == 0) h = 12;
        return h + ":" + d.Minute.ToString("00") + " " + (d.Hour < 12 ? "ص" : "م");
    }

    public static string TimeFrom(string? stamp)
    {
        if (string.IsNullOrWhiteSpace(stamp)) return "";
        return DateTime.TryParse(stamp, out var d) ? Time(d) : "";
    }
}
