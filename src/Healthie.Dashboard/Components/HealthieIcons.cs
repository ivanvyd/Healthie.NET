using Microsoft.AspNetCore.Components;

namespace Healthie.Dashboard.Components;

/// <summary>
/// Inline SVG icons for the Healthie dashboard. Lucide-style, stroke-based,
/// using currentColor for CSS color inheritance.
/// </summary>
internal static class HealthieIcons
{
    // Status icons
    public static MarkupString Heart => Svg(
        "<path d='M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z'/>");

    public static MarkupString AlertTriangle => Svg(
        "<path d='m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z'/><path d='M12 9v4'/><path d='M12 17h.01'/>");

    public static MarkupString XCircle => Svg(
        "<circle cx='12' cy='12' r='10'/><path d='m15 9-6 6'/><path d='m9 9 6 6'/>");

    public static MarkupString HelpCircle => Svg(
        "<circle cx='12' cy='12' r='10'/><path d='M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3'/><path d='M12 17h.01'/>");

    public static MarkupString LayoutGrid => Svg(
        "<rect x='3' y='3' width='7' height='7' rx='1'/><rect x='14' y='3' width='7' height='7' rx='1'/><rect x='3' y='14' width='7' height='7' rx='1'/><rect x='14' y='14' width='7' height='7' rx='1'/>");

    public static MarkupString Pulse => Svg("<path d='M1 12h6l3-8 4 16 3-8h6'/>");

    public static MarkupString Bell => Svg(
        "<path d='M18 9a6 6 0 0 0-12 0c0 7-3 7-3 8h18c0-1-3-1-3-8ZM10 21h4'/>");

    public static MarkupString Settings => Svg(
        "<path d='M3 6h4m4 0h10M3 18h10m4 0h4M7 4v4h4V4ZM13 16v4h4v-4Z'/>");

    // Action icons
    public static MarkupString Play => Svg(
        "<polygon points='5 3 19 12 5 21 5 3'/>");

    public static MarkupString Pause => Svg(
        "<rect x='6' y='4' width='4' height='16' rx='1'/><rect x='14' y='4' width='4' height='16' rx='1'/>");

    public static MarkupString Zap => Svg(
        "<polygon points='13 2 3 14 12 14 11 22 21 10 12 10 13 2'/>");

    public static MarkupString Square => Svg(
        "<rect x='3' y='3' width='18' height='18' rx='2' ry='2'/>");

    public static MarkupString ChevronDown => Svg(
        "<path d='m6 9 6 6 6-6'/>");

    public static MarkupString Trash => Svg(
        "<polyline points='3 6 5 6 21 6'/><path d='M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2'/>");

    public static MarkupString RotateCcw => Svg(
        "<polyline points='1 4 1 10 7 10'/><path d='M3.51 15a9 9 0 1 0 2.13-9.36L1 10'/>");

    public static MarkupString Check => Svg(
        "<polyline points='20 6 9 17 4 12'/>");

    public static MarkupString Search => Svg(
        "<circle cx='11' cy='11' r='8'/><path d='m21 21-4.35-4.35'/>");

    public static MarkupString Pin => Svg(
        "<path d='M12 17v5'/><path d='M9 10.76a2 2 0 0 1-1.11 1.79l-1.78.9A2 2 0 0 0 5 15.24V16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-.76a2 2 0 0 0-1.11-1.79l-1.78-.9A2 2 0 0 1 15 10.76V7a1 1 0 0 1 1-1 2 2 0 0 0 0-4H8a2 2 0 0 0 0 4 1 1 0 0 1 1 1z'/>");

    public static MarkupString X => Svg(
        "<path d='M18 6 6 18'/><path d='m6 6 12 12'/>");

    public static MarkupString Menu => Svg(
        "<path d='M4 6h16'/><path d='M4 12h16'/><path d='M4 18h16'/>");

    public static MarkupString Rows => Svg(
        "<rect x='3' y='4' width='18' height='4' rx='1'/><rect x='3' y='10' width='18' height='4' rx='1'/><rect x='3' y='16' width='18' height='4' rx='1'/>");

    public static MarkupString Cards => Svg(
        "<rect x='3' y='3' width='8' height='8' rx='1'/><rect x='13' y='3' width='8' height='8' rx='1'/><rect x='3' y='13' width='8' height='8' rx='1'/><rect x='13' y='13' width='8' height='8' rx='1'/>");

    public static MarkupString ChevronRight => Svg(
        "<path d='m9 18 6-6-6-6'/>");

    public static MarkupString Expand => Svg(
        "<path d='M15 3h6v6'/><path d='M9 21H3v-6'/><path d='M21 3l-7 7'/><path d='M3 21l7-7'/>");

    // Theme toggle icons
    public static MarkupString Sun => Svg(
        "<circle cx='12' cy='12' r='5'/><line x1='12' y1='1' x2='12' y2='3'/><line x1='12' y1='21' x2='12' y2='23'/><line x1='4.22' y1='4.22' x2='5.64' y2='5.64'/><line x1='18.36' y1='18.36' x2='19.78' y2='19.78'/><line x1='1' y1='12' x2='3' y2='12'/><line x1='21' y1='12' x2='23' y2='12'/><line x1='4.22' y1='19.78' x2='5.64' y2='18.36'/><line x1='18.36' y1='5.64' x2='19.78' y2='4.22'/>");

    public static MarkupString Moon => Svg(
        "<path d='M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z'/>");

    private static MarkupString Svg(string content) => (MarkupString)
        $"<svg class='healthie-icon' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>{content}</svg>";
}
