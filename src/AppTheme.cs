using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

internal enum TextTone { Normal, Muted, Accent, Error }

internal sealed class AppTheme
{
    private const int ImmersiveDarkMode = 20;
    internal readonly bool IsDark;
    internal readonly Color Background;
    internal readonly Color Surface;
    internal readonly Color Border;
    internal readonly Color Text;
    internal readonly Color Muted;
    internal readonly Color Accent;
    internal readonly Color Subtle;
    internal readonly Color Primary;
    internal readonly Color OnPrimary;
    internal readonly Color Error;

    internal AppTheme(bool dark)
    {
        IsDark = dark;
        Background = Hex(dark ? 0x151A1C : 0xF5F8F5);
        Surface = Hex(dark ? 0x21292B : 0xFFFFFF);
        Border = Hex(dark ? 0x3A4B49 : 0xD9E5DC);
        Text = Hex(dark ? 0xF1F6F4 : 0x182922);
        Muted = Hex(dark ? 0xACBFBA : 0x4B6357);
        Accent = Hex(dark ? 0xA9E2CB : 0x175640);
        Subtle = Hex(dark ? 0x284139 : 0xDEF0E4);
        Primary = Hex(dark ? 0xA9E2CB : 0x175640);
        OnPrimary = Hex(dark ? 0x132F25 : 0xFFFFFF);
        Error = Hex(dark ? 0xFFB29E : 0x913D22);
    }

    internal static bool WindowsUsesDarkApps()
    {
        const string settings = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        return Equals(Registry.GetValue(settings, "AppsUseLightTheme", 1), 0);
    }

    internal Color ColorFor(TextTone tone)
    {
        switch (tone)
        {
            case TextTone.Muted: return Muted;
            case TextTone.Accent: return Accent;
            case TextTone.Error: return Error;
            default: return Text;
        }
    }

    internal void ApplyWindowFrame(IntPtr window)
    {
        int enabled = IsDark ? 1 : 0;
        if (DwmSetWindowAttribute(window, ImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(window, 19, ref enabled, sizeof(int));
    }

    internal void ApplyNativeField(Control field)
    {
        if (field.IsHandleCreated)
            SetWindowTheme(field.Handle, IsDark ? "DarkMode_Explorer" : null, null);
    }

    private static Color Hex(int color) { return Color.FromArgb(unchecked((int)0xFF000000) | color); }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetWindowTheme(IntPtr window, string appName, string idList);
}
