using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace GoHome;

public partial class App : Application
{
    private TrayApp? _tray;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 창 없이 트레이만 띄우는 앱이므로 창이 다 닫혀도 끝나지 않게 한다.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _tray = new TrayApp(this, desktop);
            desktop.Exit += (_, _) => _tray?.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
