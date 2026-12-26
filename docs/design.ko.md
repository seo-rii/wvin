# wvin 동작 구조

[wvin](../README.ko.md) · [English](design.md)

```text
Windows 출력 장치 ── Wvin.Windows ── Wvin.App (WinUI 3)
      │                 │                │
      │ 피크 음량        │ 모델 인식        ├── Wvin.Core ── 사용자 프로필
      └─────────────────┘                │        └── 공유 설정 파일
                                         └── wvin-setup.exe (관리자)
                                                    │
Windows 오디오 엔진 (audiodg.exe) ── wvinapo.dll ── native/dsp
```

## 출력 기기와 프로필

[AudioDevices](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Windows/AudioDevices.cs)가 재생 기기와 기본 장치의 변경 알림을 전달합니다. [Session](https://github.com/seo-rii/wvin/blob/main/src/Wvin.App/Session.cs)은 UI 스레드에서 변경을 처리하고, 전환 직전에 저장을 마칩니다. 기본 출력을 따라가다가 사용자가 다른 기기를 직접 고르면 그 선택을 유지합니다. Windows의 기본 출력이 바뀌거나 선택한 기기가 사라지면 기본 출력 추적을 재개합니다.

[HardwareDetection](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Windows/HardwareDetection.cs)과 [PresetDetection](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/PresetDetection.cs)이 자동 보정 대상을 판별합니다. 자동 곡선과 저장된 수동 곡선을 분리해 수동 설정을 복구할 수 있습니다. 앱 시작 및 기기 연결 시 이미 설치된 대상의 설정을 준비합니다. 자세한 조건은 [기기별 보정](presets.ko.md)을 참고하세요.

| 위치 | 용도 |
| --- | --- |
| `%LOCALAPPDATA%\wvin\profiles` | 사용자별 JSON 프로필 |
| `%LOCALAPPDATA%\wvin\cache` | 요청 시 내려받은 AutoEq 목록 |
| `HKCU\Software\wvin` | 트레이 표시 방식, 배경 파형, 디스플레이 모드와 팔레트 |
| `%ProgramData%\wvin\endpoints` | 출력별 공유 설정과 엔진 상태 |
| `%ProgramFiles%\wvin` | 설치한 오디오 모듈 |
| `HKLM\SOFTWARE\wvin\Backup` | 설치 전 기기 효과와 보호 설정의 백업 |

## 신호 처리와 파일 경계

[IAudioBackend](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/AudioBackend.cs)가 출력별 설정을 원자적으로 교체합니다. [config.h](https://github.com/seo-rii/wvin/blob/main/native/dsp/config.h)와 [ConfigBlob](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/ConfigBlob.cs)이 같은 형식을 사용합니다. 두 구현의 호환성은 [공통 테스트 파일](https://github.com/seo-rii/wvin/blob/main/tests/config-v1.bin)로 검사합니다. 일반 사용자도 쓸 수 있는 파일이므로 모듈이 크기, CRC, 유한값과 범위를 확인합니다.

1. 프리앰프와 감쇠를 적용합니다. 기기 보정, 수동 EQ와 등청감 보정은 하나의 곡선으로 합칩니다.
2. 20 Hz~20 kHz의 로그 간격 127개 지점에서 최소 위상 FIR을 구성합니다. 48 kHz에서는 4096탭을 사용합니다. 분할 컨볼루션은 아직 채워지지 않은 블록도 처리합니다.
3. 좌우 밸런스를 적용한 뒤 리미터가 1.5 ms를 미리 봅니다. 리미터를 꺼도 지연을 유지합니다.

필터 생성은 별도 스레드에서 수행합니다. 오디오 스레드는 원자적으로 전달된 필터로 20 ms 동안 교차 전환합니다. 실시간 경로에 할당, 잠금, 파일 접근을 추가하지 마세요.

## 설치와 복구

[Wvin.Setup](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Setup/Program.cs)이 관리자 권한으로 오디오 서비스를 멈추고 모듈을 설치합니다. [RegistryDeployment](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/Deployment.cs)가 원래 값을 백업하고 효과를 연결합니다. 앱은 동의 후 `--allow-unsigned`를 사용하므로 PC 전체에서 보호된 오디오 프로세스가 꺼집니다. 서비스 재시작 중 재생이 끊길 수 있습니다.

`detach`는 선택한 출력의 효과만 복구합니다. `uninstall`은 시스템 보호 설정과 백업된 모든 출력을 복원하고 설치 폴더와 공유 설정을 정리합니다. [전체 제거 절차](../README.ko.md#전체-제거와-복구)를 참고하세요. 서명된 배포 방식을 도입할 때에는 `IDeployment` 구현과 설치 안내를 함께 변경해야 합니다.

## 표시 설정과 재생음 분석

[표시 설정 안내](display.ko.md)에서 모드별 조작법과 단축키를 확인할 수 있습니다.

전체 창과 빠른 설정은 같은 세션을 사용합니다. 주파수 응답 그래프는 적용할 보정 곡선을 그립니다. 슬라이더 뒤의 [배경 파형](https://github.com/seo-rii/wvin/blob/main/src/Wvin.App/Waveform.cs)과 별도 창의 기본 파형은 선택한 재생 장치의 [Windows 피크 음량](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nf-endpointvolume-iaudiometerinformation-getpeakvalue)만 읽습니다. 이 값은 보정 엔진이 작동하는지, 실제 청취 위치에서 얼마나 큰 소리가 나는지 알려 주지 않습니다.

전체 창, 빠른 설정 또는 디스플레이에 주파수 막대가 보일 때만 [OutputSpectrum](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Windows/OutputSpectrum.cs)이 선택한 출력의 공유 모드 루프백 스트림을 엽니다. 작업 스레드에서 [SpectrumAnalyzer](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/SpectrumAnalyzer.cs)가 Hann 창과 FFT로 약 31 Hz부터 16 kHz까지 옥타브당 다섯 구간의 크기를 계산합니다. 좌우 채널의 에너지를 함께 반영하며 저역에서는 여러 막대가 가장 가까운 FFT 구간을 공유할 수 있습니다. UI에는 막대 높이만 전달합니다.

세 창은 한 스트림을 공유합니다. 디스플레이는 46개 구간을 전부 표시하고, 전체 창과 빠른 설정은 각 슬라이더와 가장 가까운 구간들 중 최댓값을 사용합니다. 두 배경 모두 막대가 기본이며 각각 파형으로 변경할 수 있습니다. 스크롤로 이퀄라이저가 화면 밖으로 나가면 해당 창의 분석 요청을 해제합니다. 마지막 막대 화면이 사라지거나 출력이 바뀌면 스트림을 닫고 샘플 버퍼를 비웁니다.

[PeakHistory](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/PeakHistory.cs)는 최근 96개의 표시용 값만 메모리에 보관합니다. 낮은 레벨의 변화도 보이도록 크기를 압축하고, 상승은 즉시 반영하며 하강은 부드럽게 처리합니다. 숫자는 별도로 계산한 최근 피크의 dBFS 값입니다. [디스플레이](https://github.com/seo-rii/wvin/blob/main/src/Wvin.App/WaveArtwork.cs)는 이 이력으로 곡선의 높이를 정합니다. 장치 변경 시 이전 파형을 지웁니다. 숨긴 창과 최소화한 창은 타이머를 멈춥니다.
