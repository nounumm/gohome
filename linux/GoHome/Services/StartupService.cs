using System;
using System.IO;

namespace GoHome.Services;

/// <summary>
/// 로그인 시 자동 실행. macOS 의 로그인 항목, 윈도우판 레지스트리 Run 키 대응.
/// 리눅스 데스크톱 공통 규칙(XDG Autostart)대로 ~/.config/autostart 에 .desktop 파일을 둔다.
/// 이 앱은 상주해야 잠금 해제를 감지할 수 있으므로 사실상 필수 기능이다.
/// </summary>
public static class StartupService
{
    private static string EntryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), // ~/.config
        "autostart", "gohome.desktop");

    public static bool IsEnabled
    {
        get
        {
            try { return File.Exists(EntryPath); }
            catch { return false; }
        }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            if (enabled)
            {
                // 단일 파일 배포에서도 올바른 경로를 주는 건 ProcessPath 다.
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return;

                Directory.CreateDirectory(Path.GetDirectoryName(EntryPath)!);
                File.WriteAllText(EntryPath,
                    "[Desktop Entry]\n" +
                    "Type=Application\n" +
                    "Name=집에가자\n" +
                    $"Exec=\"{exe.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"\n" +
                    "NoDisplay=true\n" +
                    "X-GNOME-Autostart-enabled=true\n");
            }
            else if (File.Exists(EntryPath))
            {
                File.Delete(EntryPath);
            }
        }
        catch
        {
            // 쓰기가 막힌 환경이면 조용히 무시한다.
        }
    }
}
