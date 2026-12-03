using Avalonia;
using Avalonia.Platform;

namespace GoHome.Services;

/// <summary>라이트/다크 판별. 윈도우판은 레지스트리를 읽었고, 여기서는 Avalonia 가 데스크톱 설정에서 읽어 온 값을 쓴다.</summary>
public static class ThemeInfo
{
    /// <summary>
    /// 상단 바(트레이 자리)가 어두운가. 트레이 아이콘 색을 정할 때 쓴다.
    /// 우분투 GNOME 상단 바는 라이트 모드에서도 검정이라 항상 어둡게 본다.
    /// </summary>
    public static bool IsTrayDark() => true;

    /// <summary>앱 창이 어두운 테마인가. 팝업 배색에 쓴다.</summary>
    public static bool IsAppDark() =>
        Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark;
}
