using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace GoHome.Services;

/// <summary>
/// macOS ScreenWakeService · 윈도우판 SessionWatcher 대응. systemd-logind 신호를 시스템 버스에서 받는다.
///
///   LockedHint true → false — 잠금 해제 (윈도우 SessionUnlock, com.apple.screenIsUnlocked 에 해당)
///   Active false → true     — 사용자 전환으로 돌아옴 (윈도우 ConsoleConnect, sessionDidBecomeActive 에 해당)
///   PrepareForSleep(false)  — 절전 복귀 (윈도우 PowerModes.Resume, didWake 에 해당)
///
/// GNOME 은 잠금 화면을 띄우고 내릴 때 logind 의 LockedHint 를 바꾼다 (우분투 26.04 에서 확인).
/// 다른 데스크톱도 LockedHint 를 쓰면 그대로 동작한다 (KDE 등은 확인 못 함).
/// 감시할 세션은 user/self 의 Display(그래픽 세션)로 고른다. 자동 실행으로 뜬 앱은 세션이 아니라
/// 사용자 관리자 쪽에 속해서, 자기 PID 로 세션을 찾으면 엉뚱한 세션을 보게 된다.
///
/// 주의: 콜백은 D-Bus 수신 스레드에서 온다. UI 를 만지는 쪽으로 마샬링하는 건 호출자 책임.
/// </summary>
public sealed class SessionWatcher : IDisposable
{
    private const string Login1 = "org.freedesktop.login1";

    private readonly Action _onWake;
    private Connection? _connection;
    private readonly List<IDisposable> _subscriptions = new();
    private bool _started;

    public SessionWatcher(Action onWake) => _onWake = onWake;

    public void Start()
    {
        if (_started) return;
        _started = true;
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            var connection = new Connection(Address.System!);
            await connection.ConnectAsync();
            _connection = connection;

            _subscriptions.Add(await connection.AddMatchAsync(
                new MatchRule
                {
                    Type = MessageType.Signal,
                    Sender = Login1,
                    Path = "/org/freedesktop/login1",
                    Interface = "org.freedesktop.login1.Manager",
                    Member = "PrepareForSleep",
                },
                static (Message m, object? _) => m.GetBodyReader().ReadBool(),
                (Exception? ex, bool goingToSleep, object? _, object? _) =>
                {
                    if (ex is null && !goingToSleep) _onWake();
                },
                ObserverFlags.None, null, null, false));

            var sessionPath = await GetDisplaySessionPathAsync(connection);
            if (sessionPath is null) return;

            _subscriptions.Add(await connection.AddMatchAsync(
                new MatchRule
                {
                    Type = MessageType.Signal,
                    Sender = Login1,
                    Path = sessionPath,
                    Interface = "org.freedesktop.DBus.Properties",
                    Member = "PropertiesChanged",
                },
                static (Message m, object? _) => ReadSessionChange(m),
                (Exception? ex, bool woke, object? _, object? _) =>
                {
                    if (ex is null && woke) _onWake();
                },
                ObserverFlags.None, null, null, false));
        }
        catch (Exception ex)
        {
            // D-Bus 가 없거나 막힌 환경이면 자동 출근만 빠지고 나머지는 그대로 돈다.
            Console.Error.WriteLine($"[gohome] 잠금 해제 감지를 시작하지 못했습니다: {ex.Message}");
        }
    }

    /// <summary>/org/freedesktop/login1/user/self 의 Display 속성 (so) 에서 세션 경로를 꺼낸다.</summary>
    private static async Task<string?> GetDisplaySessionPathAsync(Connection connection)
    {
        var request = CreateGetDisplayRequest(connection);

        var path = await connection.CallMethodAsync(request, static (Message m, object? _) =>
        {
            var reader = m.GetBodyReader();
            reader.ReadSignature("(so)");
            reader.AlignStruct();
            reader.ReadString();
            return reader.ReadObjectPathAsString();
        }, null);

        // 그래픽 세션이 없으면 "/" 가 온다 (SSH 로만 접속한 경우 등).
        return path is null or "/" ? null : path;
    }

    // MessageWriter 는 ref struct 라 async 메서드 안에서 못 쓴다. 메시지 만들기만 따로 뺀다.
    private static MessageBuffer CreateGetDisplayRequest(Connection connection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(
            destination: Login1,
            path: "/org/freedesktop/login1/user/self",
            @interface: "org.freedesktop.DBus.Properties",
            member: "Get",
            signature: "ss",
            flags: MessageFlags.None);
        writer.WriteString("org.freedesktop.login1.User");
        writer.WriteString("Display");
        return writer.CreateMessage();
    }

    /// <summary>
    /// PropertiesChanged(s, a{sv}, as) 에서 LockedHint=false(잠금 해제) 또는 Active=true(세션 복귀)가 있으면 true.
    /// 이 신호는 값이 바뀔 때만 오므로 LockedHint=false 는 곧 true → false 전환이다.
    /// </summary>
    private static bool ReadSessionChange(Message m)
    {
        var reader = m.GetBodyReader();
        if (reader.ReadString() != "org.freedesktop.login1.Session") return false;

        var changed = reader.ReadDictionaryOfStringToVariantValue();
        if (changed.TryGetValue("LockedHint", out var locked) && !locked.GetBool()) return true;
        if (changed.TryGetValue("Active", out var active) && active.GetBool()) return true;
        return false;
    }

    public void Stop()
    {
        foreach (var s in _subscriptions) s.Dispose();
        _subscriptions.Clear();
        _connection?.Dispose();
        _connection = null;
        _started = false;
    }

    public void Dispose() => Stop();
}
