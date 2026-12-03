using System;
using System.Threading;
using Avalonia;

namespace GoHome;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // 트레이 아이콘이 두 개 생기는 걸 막는다.
        using var singleInstance = new Mutex(initiallyOwned: true, @"Local\GoHome.SingleInstance", out bool isFirst);
        if (!isFirst) return;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
