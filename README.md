# wvin

Windows 11용 헤드폰 이퀄라이저입니다. 출력 기기마다 보정값을 기억하고, Windows 오디오 엔진 안에서 모든 앱의 소리를 보정합니다.

> 개인용 초기 빌드입니다. DSP, 모듈 로드, 설치와 복구는 자동 테스트를 거쳤지만 **실제 Windows PC의 소리와 화면은 아직 확인하지 않았습니다.**

## 기능

- AutoEq 헤드폰 보정 검색과 강도 조절
- 10밴드 이퀄라이저, 자동 프리앰프, 좌우 밸런스, 리미터
- 기기별 프로필과 기본 출력 기기 자동 추적
- 알림 영역 아이콘, 로그인할 때 시작

## 처음 실행하기

1. `wvin` 폴더를 PC에 복사하고 `wvin.exe`를 실행합니다.
2. **이 기기에 설정**을 누르고 관리자 권한을 허용합니다. 소리가 잠시 끊깁니다.
3. 소리를 재생한 뒤 창 아래 **오디오 엔진**이 `작동 중`인지 확인합니다.

모듈에 Microsoft 서명이 없어서 설정할 때 PC 전체의 보호된 오디오 프로세스 기능(`DisableProtectedAudioDG`)을 끕니다. 저작권 보호 콘텐츠의 재생이 제한될 수 있습니다.

## 되돌리기

관리자 터미널에서 실행하세요. 모든 기기의 효과 설정과 위 기능을 원래 값으로 되돌립니다.

```powershell
.\wvin-setup.exe uninstall
```

소리가 나지 않을 때도 이 명령을 쓰면 됩니다. `.\wvin-setup.exe status`는 기기별 상태를, `%TEMP%\wvin-setup.log`는 오류를 보여 줍니다.

창이 열리지 않으면 `%LOCALAPPDATA%\wvin\error.log`를 확인하세요.

## 제한

WASAPI 독점 모드와 ASIO로 재생하는 소리는 보정되지 않습니다. 드라이버를 업데이트하면 기기 설정이 풀릴 수 있으며, 이때는 앱에서 다시 설정하면 됩니다.

## 빌드

Linux에서 clang-cl, CMake, Ninja, .NET 10 SDK, [xwin](https://github.com/Jake-Shadle/xwin) SDK로 빌드합니다.

```bash
WVIN_WINSDK=/path/to/xwin/sdk ./scripts/build.sh   # artifacts/wvin
```

구조와 교체 지점은 [docs/design.md](docs/design.md)에 있습니다. 헤드폰 보정 데이터는 [AutoEq](https://github.com/jaakkopasanen/AutoEq)(MIT)에서 받습니다.
