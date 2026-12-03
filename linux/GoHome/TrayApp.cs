using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Threading;
using GoHome.Services;

namespace GoHome;

/// <summary>
/// 트레이 아이콘 + 메뉴 + 팝업 창을 묶어 관리한다.
/// macOS 의 MenuBarExtra + AppDelegate, 윈도우판 TrayApp 과 같은 역할.
///
/// 우분투 상단 바(AppIndicator 확장)는 아이콘을 한 번 누르면 메뉴를 열고, 두 번 누르면 앱에 클릭을 넘긴다.
/// 그래서 메뉴 맨 위 "열기"가 팝업으로 가는 기본 길이고, 더블클릭은 바로 팝업을 토글한다.
/// </summary>
public sealed class TrayApp : IDisposable
{
    private readonly IClassicDesktopStyleApplicationLifetime _desktop;
    private readonly TrayIcon _trayIcon;
    private readonly NativeMenuItem _startupItem;
    private readonly DispatcherTimer _timer;
    private readonly SessionWatcher _watcher;

    private PopupWindow? _popup;
    private Color? _iconColor;
    private DateTime _popupHiddenAt = DateTime.MinValue;
    private bool _trayShown;

    // 퇴근 임박 알림. 같은 출근 기록에 대해 한 번씩만 띄운다.
    private DateTimeOffset? _notifiedForCheckIn;
    private bool _reminderShown;
    private bool _exactShown;

    public TrayApp(Application app, IClassicDesktopStyleApplicationLifetime desktop)
    {
        _desktop = desktop;

        _startupItem = new NativeMenuItem("로그인 시 자동 실행")
        {
            ToggleType = NativeMenuItemToggleType.CheckBox,
            IsChecked = StartupService.IsEnabled,
        };
        _startupItem.Click += (_, _) =>
        {
            StartupService.SetEnabled(!StartupService.IsEnabled);
            _startupItem.IsChecked = StartupService.IsEnabled;
        };

        var openItem = new NativeMenuItem("열기");
        openItem.Click += (_, _) => ShowPopup();
        var quitItem = new NativeMenuItem("종료");
        quitItem.Click += (_, _) => _desktop.Shutdown();

        var menu = new NativeMenu();
        menu.Add(openItem);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(_startupItem);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(quitItem);

        _trayIcon = new TrayIcon
        {
            Menu = menu,
            ToolTipText = "집에가자",
        };
        _trayIcon.Clicked += (_, _) => OnTrayClicked();

        Refresh();
        _trayIcon.IsVisible = true;
        TrayIcon.SetIcons(app, new TrayIcons { _trayIcon });
        _trayShown = true;

        // 남은 시간에 따라 아이콘 색이 변하므로 주기적으로 다시 그린다.
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(30),
        };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();

        WorkService.Shared.Changed += OnWorkChanged;

        // D-Bus 콜백은 별도 스레드에서 오므로 UI 스레드로 넘긴다.
        _watcher = new SessionWatcher(() =>
            Dispatcher.UIThread.Post(() => WorkService.Shared.HandleWake()));
        _watcher.Start();
    }

    private void OnWorkChanged()
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh();
        else Dispatcher.UIThread.Post(Refresh);
    }

    private void OnTrayClicked()
    {
        // 팝업이 열려 있을 때 아이콘을 누르면 Deactivated 로 먼저 숨겨진다.
        // 그 직후의 클릭을 다시 열기로 처리하면 토글이 안 되므로 짧게 무시한다.
        if ((DateTime.UtcNow - _popupHiddenAt).TotalMilliseconds < 300) return;

        if (_popup is { IsVisible: true }) HidePopup();
        else ShowPopup();
    }

    private void ShowPopup()
    {
        WorkService.Shared.Reload();

        try
        {
            ShowPopupCore();
        }
        catch (Exception ex)
        {
            // 띄우다 실패한 창은 반쯤 만들어진 채 남아 다시 Show 하면 또 실패한다. 버리고 다음 클릭에 새로 만든다.
            Console.Error.WriteLine($"[gohome] 팝업을 띄우지 못했습니다: {ex}");
            DiscardPopup();
        }
    }

    private void ShowPopupCore()
    {
        if (_popup is null)
        {
            var popup = new PopupWindow(() => _desktop.Shutdown());
            // 고정(핀) 켜져 있으면 포커스를 잃어도 자동으로 안 닫는다.
            popup.Deactivated += (_, _) => { if (!popup.IsPinned) HidePopup(); };
            _popup = popup;
        }

        _popup.Refresh();
        _popup.ShowAtCorner();
    }

    private void DiscardPopup()
    {
        var broken = _popup;
        _popup = null;
        if (broken is null) return;
        try { broken.Close(); } catch (Exception) { }
    }

    private void HidePopup()
    {
        if (_popup is null || !_popup.IsVisible) return;
        _popup.Hide();
        _popupHiddenAt = DateTime.UtcNow;
    }

    private void Refresh()
    {
        var svc = WorkService.Shared;
        svc.Reload();

        var remaining = svc.Remaining();
        var color = TrayIconRenderer.ColorFor(svc.State, remaining);

        // 아이콘은 퇴근 30분 전부터만 색이 바뀐다. 같은 색이면 다시 그리지 않는다
        // (윈도우판은 매번 새로 그리고 이전 것을 Dispose 했다. 여기서는 그릴 일 자체를 줄인다).
        if (_iconColor != color)
        {
            _trayIcon.Icon = TrayIconRenderer.Render(color);
            _iconColor = color;
        }
        _trayIcon.ToolTipText = BuildTooltip(svc, remaining);
        _startupItem.IsChecked = StartupService.IsEnabled;

        MaybeNotifyCheckoutApproaching(svc, remaining);

        if (_popup is { IsVisible: true }) _popup.Refresh();
    }

    /// <summary>
    /// macOS 버전의 퇴근 10분 전 / 정각 알림(NotificationService.scheduleCheckout) 대응.
    /// 윈도우판은 트레이 풍선을 썼고, 여기서는 데스크톱 알림을 쓴다.
    /// </summary>
    private void MaybeNotifyCheckoutApproaching(WorkService svc, TimeSpan? remaining)
    {
        // 아이콘이 아직 안 떴으면(생성자 첫 Refresh) 스킵. 다음 30초 틱에 다시 시도된다.
        if (!_trayShown) return;

        if (svc.State != WorkState.Working || remaining is not { } r)
        {
            _notifiedForCheckIn = null;
            _reminderShown = false;
            _exactShown = false;
            return;
        }

        if (_notifiedForCheckIn != svc.Today?.CheckIn)
        {
            _notifiedForCheckIn = svc.Today?.CheckIn;
            _reminderShown = false;
            _exactShown = false;
        }

        if (!_reminderShown && r <= TimeSpan.FromMinutes(10) && r > TimeSpan.Zero)
        {
            NotificationService.Show("10분 후 퇴근이에요 🏠", "오늘도 수고했어요.");
            _reminderShown = true;
        }

        if (!_exactShown && r <= TimeSpan.Zero)
        {
            NotificationService.Show("퇴근 시간이에요 🏠", "오늘도 수고했어요.");
            _exactShown = true;
        }
    }

    private static string BuildTooltip(WorkService svc, TimeSpan? remaining)
    {
        return svc.State switch
        {
            WorkState.Done =>
                $"퇴근 완료 · {KoreaTime.Time(svc.Today?.CheckOut)}",

            WorkState.Working when remaining is { } r && r > TimeSpan.Zero =>
                $"퇴근 {KoreaTime.Time(svc.ExpectedCheckout())} · {KoreaTime.Duration(r)} 남음",

            WorkState.Working =>
                $"퇴근 시간 지남 · 예정 {KoreaTime.Time(svc.ExpectedCheckout())}",

            _ => "집에가자 · 출근 전",
        };
    }

    public void Dispose()
    {
        WorkService.Shared.Changed -= OnWorkChanged;
        _timer.Stop();
        _watcher.Dispose();

        _trayIcon.IsVisible = false;
        _trayIcon.Dispose();

        _popup?.Close();
    }
}
