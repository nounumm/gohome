using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace GoHome.Services;

/// <summary>
/// 트레이 아이콘. 윈도우판 TrayIconRenderer 와 같은 house.fill 벡터 경로·같은 색 규칙을 쓴다.
/// (macOS gohomeApp.swift MenuBarIcon, SF Symbol "house.fill" / AppDelegate.updateStatusIcon)
///   - 출근 전 / 퇴근 완료 → 기본색 (트레이 배경에 맞는 흑/백)
///   - 근무 중, 퇴근 30분 이상 남음 → 위와 동일하게 기본색
///   - 근무 중, 퇴근 30분 이내 → 오렌지→빨강 블렌딩 (지날수록 빨강에 가까워지고 초과해도 빨강에 고정)
/// </summary>
public static class TrayIconRenderer
{
    private static readonly Color Orange = Color.FromRgb(255, 149, 0);   // systemOrange
    private static readonly Color Red = Color.FromRgb(255, 59, 48);      // systemRed

    private const double WarningWindowSeconds = 1800; // 퇴근 30분 전부터 물들기 시작

    public static Color ColorFor(WorkState state, TimeSpan? remaining)
    {
        // macOS: 출근 전/퇴근 완료는 둘 다 iconColor = nil → 기본색. 별도 색을 주지 않는다.
        if (state != WorkState.Working) return Foreground();

        if (remaining is not { } r) return Foreground();

        var secs = r.TotalSeconds;
        if (secs > WarningWindowSeconds) return Foreground();

        var t = 1.0 - (secs / WarningWindowSeconds);
        return Blend(Orange, Red, t);
    }

    private static Color Foreground() =>
        ThemeInfo.IsTrayDark()
            ? Color.FromRgb(240, 240, 240)
            : Color.FromRgb(32, 32, 32);

    private static Color Blend(Color from, Color to, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return Color.FromRgb(
            (byte)Math.Round(from.R + (to.R - from.R) * t),
            (byte)Math.Round(from.G + (to.G - from.G) * t),
            (byte)Math.Round(from.B + (to.B - from.B) * t));
    }

    // house.fill SVG 의 viewBox 크기 (SF Symbols 앱에서 내보낸 원본 좌표계).
    private const double ViewBoxWidth = 15;
    private const double ViewBoxHeight = 13;
    private const double ContentFraction = 0.86; // 배경이 없으니 캔버스를 거의 꽉 채운다

    // 상단 바 아이콘은 16px 로 그려지지만 배율 2배 화면을 생각해 32px 로 만들고 줄여 쓰게 한다.
    private const int IconPixels = 32;

    /// <summary>집 모양 아이콘을 지정 색으로 그려 반환한다.</summary>
    public static WindowIcon Render(Color color)
    {
        int w = IconPixels, h = IconPixels;

        double scale = Math.Min(w * ContentFraction / ViewBoxWidth, h * ContentFraction / ViewBoxHeight);
        double offsetX = (w - ViewBoxWidth * scale) / 2;
        double offsetY = (h - ViewBoxHeight * scale) / 2;
        Point P(double x, double y) => new(x * scale + offsetX, y * scale + offsetY);

        var path = new StreamGeometry();
        using (var c = path.Open())
        {
            c.SetFillRule(FillRule.NonZero); // 윈도우판 FillMode.Winding 과 같다

            // subpath 0
            c.BeginFigure(P(0.6035, 6.4688), isFilled: true);
            c.CubicBezierTo(P(0.2285, 6.4688), P(0, 6.2109), P(0, 5.9062));
            c.CubicBezierTo(P(0, 5.7422), P(0.0762, 5.5723), P(0.2285, 5.4434));
            c.LineTo(P(6.334, 0.3164));
            c.CubicBezierTo(P(6.5918, 0.1055), P(6.8731, 0), P(7.1543, 0));
            c.CubicBezierTo(P(7.4356, 0), P(7.7168, 0.1055), P(7.9746, 0.3164));
            c.LineTo(P(10.8691, 2.7539));
            c.LineTo(P(10.8691, 1.7109));
            c.CubicBezierTo(P(10.8691, 1.4531), P(11.0449, 1.2832), P(11.3086, 1.2832));
            c.LineTo(P(12.0996, 1.2832));
            c.CubicBezierTo(P(12.3574, 1.2832), P(12.5273, 1.4531), P(12.5273, 1.7109));
            c.LineTo(P(12.5273, 4.1426));
            c.LineTo(P(14.0801, 5.4434));
            c.CubicBezierTo(P(14.2324, 5.5723), P(14.3086, 5.7422), P(14.3086, 5.9062));
            c.CubicBezierTo(P(14.3086, 6.2109), P(14.0801, 6.4688), P(13.7109, 6.4688));
            c.CubicBezierTo(P(13.5293, 6.4688), P(13.3652, 6.375), P(13.2246, 6.2519));
            c.LineTo(P(7.4062, 1.3711));
            c.CubicBezierTo(P(7.3242, 1.3008), P(7.2363, 1.2715), P(7.1543, 1.2715));
            c.CubicBezierTo(P(7.0723, 1.2715), P(6.9844, 1.3008), P(6.9082, 1.3711));
            c.LineTo(P(1.084, 6.2519));
            c.CubicBezierTo(P(0.9434, 6.375), P(0.7852, 6.4688), P(0.6035, 6.4688));
            c.EndFigure(isClosed: true);

            // subpath 1
            c.BeginFigure(P(1.8984, 11.2031), isFilled: true);
            c.LineTo(P(1.8984, 6.7207));
            c.LineTo(P(6.791, 2.6191));
            c.CubicBezierTo(P(7.0137, 2.4316), P(7.2891, 2.4258), P(7.5117, 2.6191));
            c.LineTo(P(12.4102, 6.7207));
            c.LineTo(P(12.4102, 11.2031));
            c.CubicBezierTo(P(12.4102, 12.0469), P(11.8828, 12.5508), P(11.0156, 12.5508));
            c.LineTo(P(3.2871, 12.5508));
            c.CubicBezierTo(P(2.4258, 12.5508), P(1.8984, 12.0469), P(1.8984, 11.2031));
            c.EndFigure(isClosed: true);

            // subpath 2
            c.BeginFigure(P(5.5664, 11.4258), isFilled: true);
            c.LineTo(P(8.7422, 11.4258));
            c.LineTo(P(8.7422, 8.0449));
            c.CubicBezierTo(P(8.7422, 7.7695), P(8.5664, 7.5938), P(8.291, 7.5938));
            c.LineTo(P(6.0234, 7.5938));
            c.CubicBezierTo(P(5.7481, 7.5938), P(5.5664, 7.7695), P(5.5664, 8.0449));
            c.LineTo(P(5.5664, 11.4258));
            c.EndFigure(isClosed: true);
        }

        var bitmap = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        using (var ctx = bitmap.CreateDrawingContext())
        {
            ctx.DrawGeometry(new SolidColorBrush(color), null, path);
        }
        return new WindowIcon(bitmap);
    }
}
