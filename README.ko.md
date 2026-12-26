# wvin

**Windows 11 x64용 기기별 이퀄라이저** · [English](README.md) · [MIT](LICENSE)

노트북 스피커와 이어폰에 서로 다른 EQ를 설정하세요. wvin은 출력 기기마다 설정을 기억하고 트레이에서 바로 10개 대역을 조절할 수 있습니다. Galaxy Buds4 Pro와 [노트북 44종](docs/devices.md)의 내장 스피커에는 기기에 맞는 프리셋을 자동으로 적용할 수 있습니다.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/tray-dark.png">
  <img src="docs/images/tray-light.png" alt="Galaxy Buds4 Pro 프리셋과 10밴드 EQ, 좌우 밸런스를 보여 주는 트레이 빠른 설정" width="340">
</picture>

*예시 기기와 테스트 신호로 촬영한 빠른 설정 화면입니다.*

## 시작하기

1. [GitHub Actions](https://github.com/seo-rii/wvin/actions/workflows/build.yml)에서 **main**의 성공한 빌드와 커밋을 확인하고 **Artifacts → wvin-win-x64**를 받습니다. GitHub 로그인이 필요하며 파일은 만료될 수 있습니다. [직접 빌드](CONTRIBUTING.md)도 가능합니다.
2. ZIP 전체를 전용 폴더에 풉니다. DLL, `resources.pri`, `wvin-setup.exe`와 [구성 요소별 고지문](THIRD_PARTY_NOTICES.md)을 같은 폴더에 두세요. `wvin.exe`를 실행하면 엔진을 설치하기 전에도 설정을 살펴보고 프로필을 편집할 수 있습니다.
3. Windows에서 소리를 재생하는 출력 기기를 고릅니다. 앱의 기기 선택은 편집할 프로필을 정합니다. 실제 재생 경로는 Windows에서 바꿀 수 있습니다.

> [!WARNING]
> **EQ를 적용하려면 서명되지 않은 실험용 오디오 엔진을 설치해야 합니다.** 설치를 승인하면 관리자 권한으로 **PC 전체의 보호된 오디오 프로세스 기능을 끕니다**(`DisableProtectedAudioDG=1`). Windows 오디오 서비스를 다시 시작하면서 소리가 잠시 끊기고, 보호된 콘텐츠가 재생되지 않을 수 있습니다.
>
> 앱을 종료하거나 기기 한 대에서 엔진을 제거해도 보호 기능은 꺼진 상태로 남습니다. 설치 전 [전체 제거와 복구](#전체-제거와-복구)를 읽어 주세요.

변경에 동의하면 보정할 출력마다 **이 기기에 설정**을 누르고 기기 이름을 확인합니다. 보정을 켜고 소리를 재생한 뒤 **앱 → 오디오 엔진**에 **작동 중**이 표시되는지 확인하세요.

## 기기별로 소리 조절하기

트레이 아이콘을 눌러 **10밴드 EQ**와 **좌우 밸런스**를 조절하세요. **Esc**를 누르거나 창 밖을 클릭하면 닫힙니다. **전체 설정**을 열면 아래 항목을 조절할 수 있습니다.

| 원하는 작업 | 설정 방법 |
| --- | --- |
| 기기에 맞추기 | **기기 보정**에서 자동 보정을 켜거나 내장 프리셋을 선택합니다. 헤드폰은 [AutoEq](https://github.com/jaakkopasanen/AutoEq)에서도 검색할 수 있습니다. [프리셋 안내](docs/presets.ko.md) |
| 보정 전후 비교 | **강도**를 0~200%로 조절합니다. 0%에서는 기기 보정만 빠지고 직접 조절한 EQ와 출력 설정은 유지됩니다. **100%로**를 누르면 원래 강도로 돌아갑니다. |
| 출력 조절 | **출력**에서 자동 프리앰프, 감쇠기, 리미터와 Windows 볼륨 연동 등청감 보정을 설정합니다. [출력 설정 안내](docs/presets.ko.md#출력과-등청감) |
| 백업과 공유 | **내보내기**와 **가져오기**로 설정을 옮깁니다. JSON은 개별 설정을 보존하고 TXT는 합산된 EQ와 프리앰프를 담습니다. [파일 호환성](docs/presets.ko.md#파일-호환성) |
| 로그인할 때 트레이에서 시작 | **앱 → 로그인할 때 시작**을 켭니다. 트레이 아이콘을 누를 때 열리는 창도 선택할 수 있습니다. |

## 문제 해결과 개인정보

- **소리가 달라지지 않나요?** Windows의 재생 기기, 보정 스위치와 엔진 상태를 확인하세요. WASAPI 독점 모드와 ASIO는 보정을 우회할 수 있습니다. 드라이버를 업데이트한 뒤에는 기기 연결 상태를 다시 확인하세요.
- **개인정보** · 기기 인식은 PC에서 처리합니다. 기본 EQ 배경이 보이는 동안 선택한 출력에서 재생되는 모든 앱의 소리를 메모리에서 분석합니다. 마이크를 사용하거나 소리를 저장·전송하지 않습니다. [표시 설정과 개인정보](docs/display.ko.md)
- **검색** · `raw.githubusercontent.com`에서 AutoEq 목록을 받아 14일간 캐시합니다. 검색어는 PC에서 비교하고 온라인 모델을 선택하면 해당 곡선을 내려받습니다.
- **진단 기록** · 시작 오류는 `%LOCALAPPDATA%\wvin\error.log`, 설치 오류는 `%TEMP%\wvin-setup.log`에서 확인하세요. [이슈를 올리기](https://github.com/seo-rii/wvin/issues) 전에 사용자 이름, 경로와 장치 ID를 가리세요.

## 전체 제거와 복구

보관할 프로필을 내보내고 **로그인할 때 시작**을 끈 뒤 트레이 메뉴에서 **종료**를 선택하세요. 압축을 푼 폴더에서 관리자 권한으로 PowerShell을 열고 다음 명령을 실행합니다.

```powershell
.\wvin-setup.exe status
.\wvin-setup.exe uninstall
.\wvin-setup.exe status
```

전체 제거는 백업한 모든 출력의 효과와 PC의 이전 보호 설정을 복원하고 설치된 엔진과 공유 설정을 삭제합니다. 소리가 정상이고 `installed: False`가 표시되는지 확인한 뒤 앱 폴더를 삭제하세요. 프로필과 캐시(`%LOCALAPPDATA%\wvin`), 앱 환경설정(`HKCU\Software\wvin`)은 남습니다.

[기여 및 빌드](CONTRIBUTING.md) · [설계](docs/design.ko.md) · [보안 제보](SECURITY.md) · [MIT 라이선스](LICENSE) · [외부 구성 요소](THIRD_PARTY_NOTICES.md)
