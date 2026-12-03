using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace GoHome.Services;

/// <summary>
/// 데스크톱 알림. 윈도우판의 트레이 풍선 알림(NotifyIcon.ShowBalloonTip) 대응.
/// 리눅스 데스크톱 공통 알림 서비스(org.freedesktop.Notifications)에 세션 버스로 보낸다.
/// </summary>
public static class NotificationService
{
    private static Task<Connection>? _connection;

    public static void Show(string title, string body) => _ = ShowAsync(title, body);

    private static async Task ShowAsync(string title, string body)
    {
        try
        {
            var connection = await (_connection ??= ConnectAsync());

            await connection.CallMethodAsync(CreateNotifyRequest(connection, title, body));
        }
        catch (Exception ex)
        {
            _connection = null; // 다음 알림에서 다시 연결한다
            Console.Error.WriteLine($"[gohome] 알림을 띄우지 못했습니다: {ex.Message}");
        }
    }

    // MessageWriter 는 ref struct 라 async 메서드 안에서 못 쓴다. 메시지 만들기만 따로 뺀다.
    private static MessageBuffer CreateNotifyRequest(Connection connection, string title, string body)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(
            destination: "org.freedesktop.Notifications",
            path: "/org/freedesktop/Notifications",
            @interface: "org.freedesktop.Notifications",
            member: "Notify",
            signature: "susssasa{sv}i",
            flags: MessageFlags.None);
        writer.WriteString("집에가자");   // app_name
        writer.WriteUInt32(0);            // replaces_id
        writer.WriteString("");           // app_icon
        writer.WriteString(title);        // summary
        writer.WriteString(body);         // body
        writer.WriteArray(Array.Empty<string>());                       // actions
        writer.WriteDictionary(new Dictionary<string, VariantValue>()); // hints
        writer.WriteInt32(5000);          // expire_timeout (ms), 윈도우판 풍선과 같은 5초
        return writer.CreateMessage();
    }

    private static async Task<Connection> ConnectAsync()
    {
        var connection = new Connection(Address.Session!);
        await connection.ConnectAsync();
        return connection;
    }
}
