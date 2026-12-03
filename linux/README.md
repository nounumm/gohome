# 집에가자 — Linux

Windows 판(`../windows`)을 리눅스로 옮긴 것. 트레이 아이콘 + 팝업까지 담았다. 화면은 Avalonia(11.3)로 새로 짰고, 출근 판정·퇴근 계산·저장은 Windows 판 파일을 그대로 연결해서 쓴다.

우분투 26.04.1 LTS(GNOME 50, Wayland) arm64 VM 에서 확인했다.

## 빌드

.NET 8 SDK 필요. 우분투 VM 에서만 빌드해 봤다 (`dotnet publish -r linux-*` 라 다른 OS 에서도 될 것으로 추정).

```bash
cd linux
./build.sh
```

`dist/linux-x64/GoHome`, `dist/linux-arm64/GoHome` 두 파일이 나온다. 런타임을 포함한 단일 실행 파일이라 받는 PC 에 .NET 이 없어도 된다.

개발 중에는:

```bash
cd linux/GoHome
dotnet run
```

## 설치

1. PC 에 맞는 파일 하나를 원하는 곳에 둔다 (예: `~/apps/gohome/GoHome`). 인텔·AMD PC 는 `linux-x64`, ARM PC 는 `linux-arm64`.
2. `chmod +x GoHome` 후 실행한다.
3. 상단 바의 집 아이콘 → **로그인 시 자동 실행** 을 켠다. 상주해야 잠금 해제를 감지하므로 켜두는 게 맞다.

자동 실행은 `~/.config/autostart/gohome.desktop` 에 지금 실행 파일 경로를 적는다. 파일을 다른 곳으로 옮기면 메뉴에서 껐다 다시 켠다.

### 트레이가 보이려면

상단 바에 앱 아이콘을 띄우는 기능(AppIndicator)이 있어야 한다. 우분투는 `Ubuntu AppIndicators` 확장이 기본으로 켜져 있어 따로 할 일이 없다 (26.04 에서 확인). 순정 GNOME 을 쓰는 배포판은 이 확장을 따로 설치해야 할 것으로 추정한다.

## 구성

| 파일 | 역할 | Windows 판 대응 |
|---|---|---|
| `TrayApp.cs` | 트레이 아이콘, 메뉴, 팝업 토글, 30초 갱신, 퇴근 알림 | `TrayApp.cs` |
| `PopupWindow.axaml(.cs)` | 정보 창 (메인 / 출근 내역 / 설정) | `PopupWindow.xaml(.cs)` |
| `Services/SessionWatcher.cs` | 잠금 해제 / 사용자 전환 복귀 / 절전 복귀 감지 → 자동 출근 | `SessionWatcher.cs` |
| `Services/TrayIconRenderer.cs` | 집 모양 아이콘을 상태별 색으로 그림 (같은 벡터 경로·색 규칙) | `TrayIconRenderer.cs` |
| `Services/NotificationService.cs` | 퇴근 10분 전 / 정각 데스크톱 알림 | `NotifyIcon.ShowBalloonTip` |
| `Services/StartupService.cs` | 로그인 시 자동 실행 (`~/.config/autostart`) | 레지스트리 Run |
| `Services/ThemeInfo.cs` | 라이트/다크 판별 | 레지스트리 |
| `../windows/GoHome/Services/WorkService.cs` 외 3개 | 상태 판정, 퇴근 예정 계산, 저장, KST 시간 | 같은 파일 (csproj 에서 연결) |

`WorkService.cs`·`StorageService.cs`·`KoreaTime.cs`·`Models/WorkRecord.cs` 는 복사본이 아니라 Windows 판 파일 자체다. 규칙을 고치면 두 판에 같이 반영된다. 대신 이 네 파일에 Windows 전용 API(레지스트리, WinForms 등)를 쓰면 리눅스 빌드가 깨진다. Pretendard 폰트도 Windows 판 파일을 그대로 내장한다.

## 동작

출근 판정, 반차 자동 판정, 퇴근 예정 계산, 아이콘 색, 퇴근 알림, 출근 시각 수정, 최근 기록 10일치는 Windows 판과 같다 (`../windows/README.md` 의 "동작" 참고). 저장 파일은 `~/.config/gohome/work_records.json` 이고 형식도 같아서 Windows 판 파일을 그대로 옮겨 쓸 수 있다.

자동 출근 신호는 systemd-logind 에서 받는다.

- 잠금 해제 — 그래픽 세션의 `LockedHint` 가 true → false
- 사용자 전환으로 돌아옴 — 세션의 `Active` 가 false → true
- 절전 복귀 — `PrepareForSleep(false)`

GNOME 은 잠금 화면을 내릴 때 `LockedHint` 를 바꾼다 (우분투 26.04 에서 확인). 다른 데스크톱도 `LockedHint` 를 쓰면 그대로 동작하겠지만 확인하지 않았다. 앱이 켜지는 것 자체는 출근으로 치지 않는다 (macOS·Windows 판과 같음).

## Windows 판과 다른 점

- **트레이 클릭.** 우분투 상단 바는 아이콘을 한 번 누르면 메뉴를 열고, 두 번 누르면 앱에 클릭을 넘긴다 (`ubuntu-appindicators` 확장의 동작). 그래서 메뉴 맨 위 **열기** 로 팝업을 열고, 더블클릭하면 바로 팝업이 열리고 닫힌다.
- **팝업 위치.** 작업표시줄이 아래에 있는 Windows 와 달리 트레이가 상단 바 오른쪽에 있어서, 주 모니터 오른쪽 위(상단 바 바로 아래)에 붙인다.
- **퇴근 알림.** 트레이 풍선 대신 데스크톱 알림(`org.freedesktop.Notifications`)을 쓴다.
- **아이콘 기본색.** 우분투 상단 바는 라이트 모드에서도 검정이라 기본색을 늘 밝은 색으로 둔다.
- **WPF 전용 우회는 뺐다.** 소프트웨어 렌더링 강제, 그림자 실패 시 그림자 없이 다시 띄우기는 WPF 그래픽 드라이버 문제 대응이라 옮기지 않았다. 팝업을 띄우다 실패하면 창을 버리고 다음 클릭에 새로 만드는 처리는 남겼다.

## 확인한 것 / 못 한 것

우분투 26.04.1 arm64 VM(UTM) 에서 확인:

- 트레이 아이콘·메뉴·더블클릭, 팝업 위치와 둥근 모서리, 바깥 클릭 시 닫힘
- 잠금 → 해제 시 자동 출근 (실제 비밀번호 입력, `loginctl` 둘 다), 잠금이 풀리면 트레이 아이콘이 다시 뜸
- 13~15시 사이 출근이면 반차가 자동으로 켜짐
- 재부팅 뒤 로그인하면 자동 실행으로 켜짐
- 반차 계산, 출근 시각 수정, 출근 내역·설정 화면, 퇴근하기
- 퇴근 10분 전 알림, 남은 시간에 따른 아이콘 색
- 다크 모드 배색
- 자동 실행 파일 생성·삭제
- `linux-arm64` 단일 파일을 .NET 없이 실행

확인 못 함:

- 절전 복귀, 사용자 전환 복귀
- `linux-x64` 파일 실행 (x64 PC 가 없었다)
- 우분투 24.04 (X11 세션이 남아 있는 판), KDE 등 다른 데스크톱
- 다중 모니터, 화면 배율 200%
- 트레이 툴팁 (값은 넣지만 우분투 상단 바에 보이는지 못 봤다)
