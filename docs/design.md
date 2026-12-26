# 설계

```
Wvin.App (WinUI 3) ── Wvin.Core (프로필, 곡선)
   │ IAudioBackend              │ IDeployment
   ▼                            ▼
%ProgramData%\wvin\endpoints    wvin-setup.exe (관리자)
   │ <기기>.wvin / .status       │ COM·기기 등록, 백업, 복구
   ▼                            ▼
wvinapo.dll (audiodg.exe) ── native/dsp
```

## 신호 처리

프리앰프 → EQ → 밸런스 → 리미터 순서입니다.

- **EQ:** 20 Hz~20 kHz를 로그 간격 127개 점으로 나누고 최소 위상 FIR(48 kHz에서 4096탭)로 바꿉니다. 분할 컨볼루션은 채워지지 않은 블록도 처리하므로 지연을 더하지 않습니다.
- **리미터:** 1.5 ms를 미리 봅니다. 엔진 전체 지연이 이 값이며, 꺼도 같은 지연을 유지해 전환 잡음을 막습니다.
- **설정 변경:** 필터는 별도 스레드에서 만들고 오디오 스레드에는 원자적 포인터로 넘깁니다. 20 ms 동안 교차 페이드합니다. 오디오 스레드는 할당, 잠금, 파일 접근을 하지 않습니다.

## 설정 파일

형식은 `native/dsp/config.h`가 기준이고 `ConfigBlob.cs`가 같은 형식을 씁니다. `tests/config-v1.bin`을 양쪽 테스트가 함께 읽습니다. 사용자가 쓸 수 있는 파일이므로 모듈은 크기, CRC, 유한값을 확인하고 범위를 제한합니다.

## 바꿀 수 있는 부분

| 바꿀 것 | 위치 | 그대로 두는 것 |
| --- | --- | --- |
| 배포 방식 (서명된 INF 등) | `IDeployment` | 앱, 모듈, DSP |
| 처리 엔진 | `IAudioBackend` | 앱, 프로필 |

공개 배포 전에는 `--allow-unsigned`를 없애야 합니다. Windows SDK에 있는 `PKEY_FX_EffectPackSchema_Version`, `PKEY_FX_ApplyToBluetooth`, `PKEY_FX_ApplyToUsb`는 드라이버와 별개로 효과를 배포하는 경로일 가능성이 있어 먼저 조사할 대상입니다.

## 실기 확인 항목

- [ ] USB, 블루투스, 내장 출력에서 `작동 중` 표시와 실제 음색 변화
- [ ] 제조사 효과가 있는 기기에서 `CompositeFX` 연결이 동작하는지
- [ ] 슬라이더 조작 중 잡음, 절전 복귀, 기기 전환, 샘플레이트 변경
- [ ] 공간 음향 및 하드웨어 오프로드와 함께 사용
- [ ] 라이트·다크·고대비 화면, 배율, 키보드와 내레이터
- [ ] `uninstall` 뒤 소리와 레지스트리 복구

## 다음 단계

등청감 보정, 베이스 컴프레서, 공간 효과 순으로 추가합니다.
