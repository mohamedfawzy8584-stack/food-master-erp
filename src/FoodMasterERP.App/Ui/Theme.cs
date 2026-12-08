using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FoodMasterERP.App.Ui;

public static class Theme
{
    public static Brush B(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    public static readonly Brush Navy = B(0x17, 0x25, 0x36);
    public static readonly Brush NavyLight = B(0x22, 0x35, 0x4A);
    public static readonly Brush Gold = B(0xC6, 0xA1, 0x5B);
    public static readonly Brush GoldLight = B(0xF0, 0xE4, 0xCB);
    public static readonly Brush Bg = B(0xF4, 0xF6, 0xF8);
    public static readonly Brush White = Brushes.White;
    public static readonly Brush Green = B(0x23, 0x84, 0x5B);
    public static readonly Brush Orange = B(0xD9, 0x8B, 0x28);
    public static readonly Brush Red = B(0xC7, 0x48, 0x48);
    public static readonly Brush Text = B(0x20, 0x2A, 0x35);
    public static readonly Brush Muted = B(0x68, 0x75, 0x85);
    public static readonly Brush Line = B(0xDD, 0xE3, 0xEA);
    public static readonly Brush Hover = B(0xEC, 0xF1, 0xF6);
    /// <summary>خلفية بند القائمة عند مرور الماوس (فاتحة بما يكفي مع نص أبيض).</summary>
    public static readonly Brush NavHover = B(0x33, 0x47, 0x5F);
    /// <summary>نص بند القائمة في الحالة العادية.</summary>
    public static readonly Brush NavText = B(0xF2, 0xF5, 0xF9);

    public static readonly FontFamily Font = new("Segoe UI, Tahoma, Arial");
}
