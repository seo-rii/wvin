# wvin 기기별 보정

## 자동 인식

Windows가 제공하는 제조사와 모델명, 제품군, SKU, 메인보드 모델을 내장 목록과 대조합니다. 일치하는 기종이 하나이고 [오디오 출력 유형](https://learn.microsoft.com/en-us/windows/win32/coreaudio/pkey-audioendpoint-formfactor)이 내장 스피커에 해당해야 노트북 보정을 적용합니다. USB 스피커, 모니터, 헤드폰 단자에는 노트북 보정을 적용하지 않습니다. 같은 제품군에 여러 모델이 있거나 펌웨어 표기가 다르면 모델을 직접 선택하세요. [Surface SKU 표](https://learn.microsoft.com/en-us/surface/surface-system-sku-reference)처럼 화면 크기와 세대가 구별되는 코드도 사용합니다.

블루투스 출력 이름에 Buds4 Pro, 버즈 4 프로 또는 [SM-R640](https://www.samsung.com/ca/support/model/SM-R640NZDAXAC/)이 들어 있으면 Galaxy Buds4 Pro로 인식합니다. 이름에 소유자명이 붙어 있어도 동작합니다. 모델명을 완전히 지운 별칭은 자동으로 식별하기 어렵습니다. 기기를 인식하는 데 쓰는 정보는 외부로 전송하지 않습니다.

자동 보정은 기기별로 선택합니다. wvin은 기존 수동 보정 곡선을 보관하고 자동 보정 강도를 별도로 기억합니다. 자동 모드에서 10밴드 EQ와 출력 조정값을 바꾸면 수동 모드에도 반영됩니다. JSON 내보내기는 현재 사용하는 곡선과 강도를 담습니다. 다른 기기에 가져올 때 자동 전환 설정은 복사하지 않습니다.

트레이에서 wvin이 실행 중이면 연결, 해제, 기본 장치와 이름 변경을 감지합니다. 오디오 엔진이 이미 설치된 버즈에는 연결 직후 예전 음색이 들리지 않도록 앱 시작 때 설정을 미리 준비합니다. Windows가 스피커를 계속 기본 장치로 사용하면 시스템 소리 설정에서 재생할 기기를 선택하세요.

## 직접 선택하기

전체 창에서 먼저 출력 기기를 고릅니다. **기기 보정**에서 노트북을 선택하거나 **Galaxy Buds4 Pro**를 누릅니다. 검색창에서는 `갤럭시북6 울트라`, `그램 17`, `T14 Gen5`, `버즈 4 프로`처럼 입력할 수 있습니다. 내장 프리셋은 인터넷 연결 없이 동작합니다.

프리셋을 고르면 해당 출력 기기의 보정 곡선이 바뀌고 강도는 100%로 설정됩니다. 10밴드 EQ와 출력 조정값은 유지됩니다. **지우기**를 누르면 기기 보정만 해제됩니다. 이전 설정을 다시 쓰려면 변경 전에 JSON으로 내보내세요.

## 보정 강도

자동 인식과 직접 선택 모두 **기기 보정**에서 0~200%까지 5% 단위로 조절합니다. 0%에서는 프리셋을 선택한 채 기기 보정 효과만 끌 수 있습니다. 가운데 표시와 **100%로** 버튼은 원래 강도에 해당합니다.

강도는 기기 보정 곡선의 dB 값에만 곱합니다. 예를 들어 원래 +2 dB인 대역은 150%에서 +3 dB, 200%에서 +4 dB가 됩니다. −2 dB인 대역은 각각 −3 dB, −4 dB가 됩니다. 10밴드 EQ와 등청감 보정은 별도로 더합니다. 합산한 대역별 값은 −40~+24 dB 범위로 제한되며, 자동 프리앰프가 켜져 있으면 증폭이 커질수록 전체 레벨이 낮아질 수 있습니다.

## 노트북 내장 스피커

아래 44개 모델에 대해 Notebookcheck 리뷰의 스피커 분석을 참고했습니다. 링크에서 모델명과 **audio analysis**를 검색하세요. 일부 모델의 수치는 다른 기종 리뷰의 비교 표에 있습니다. 저음, 중음, 고음의 전반적인 경향을 보고 wvin에서 적용할 중심 주파수와 증감량을 정했습니다. 표에는 wvin의 조정값을 표시합니다. 제조사 보정값이나 개별 기기의 실측 응답과 차이가 있을 수 있습니다.

저음은 90 Hz 이하에서 추가로 증폭하지 않습니다. 중음과 고음의 중심 주파수는 각각 950 Hz와 6 kHz입니다. 강도 100%에서 대역별 증감량은 최대 2 dB입니다. 세 대역이 모두 균형을 이루는 XPS 15 9530은 기본 음색을 유지합니다. 기종, 스피커 구성, 드라이버, 제조사 음향 모드, 책상 표면에 따라 체감이 달라지므로 보정 강도를 조절해 비교해 보세요.

| 모델 | 저음 중심 | 저음 dB | 중음 dB | 고음 dB | 참고한 리뷰 |
|---|---:|---:|---:|---:|---|
| Samsung Galaxy Book6 Ultra | 160 Hz | +1.5 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book6-Ultra-Review-Impressive-multimedia-laptop-with-gorgeous-OLED-RTX-5070.1242686.0.html) |
| Samsung Galaxy Book5 Pro 14 · 940XHA | 215 Hz | +2 | -0.9 | 0 | [Notebookcheck](https://www.notebookcheck.net/Snapdragon-X2-Plus-is-much-faster-Microsoft-Surface-Laptop-13-8-2026-Review.1334131.0.html) |
| Samsung Galaxy Book4 Pro 16 | 195 Hz | +1.8 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Galaxy-Book4-Pro-16-Laptop-Review-Samsung-s-alternative-to-the-Apple-MacBook-Air-15.821005.0.html) |
| Samsung Galaxy Book5 Pro 360 | 175 Hz | +1.6 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book5-Pro-360-laptop-review-The-large-OLED-convertible-benefits-from-Intel-Lunar-Lake.937637.0.html) |
| Samsung Galaxy Book4 Pro 360 | 175 Hz | +1.3 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book5-Pro-360-laptop-review-The-large-OLED-convertible-benefits-from-Intel-Lunar-Lake.937637.0.html) |
| LG gram Pro 16 · 16Z90TS | – | 0 | -1.2 | +1.2 | [Notebookcheck](https://www.notebookcheck.net/Lightweight-with-power-and-20-hours-of-endurance-LG-Gram-Pro-16-laptop-review.992325.0.html) |
| LG gram 14 · 14Z90Q | 245 Hz | +1.9 | 0 | +0.8 | [Notebookcheck](https://www.notebookcheck.net/LG-Gram-14-2022-laptop-review-Sleek-lightweight-economical.660041.0.html) |
| LG gram 17 · 17Z90TL | 180 Hz | +1.6 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/New-model-original-design-LG-Gram-17-2025-Lunar-Lake-laptop-review.1157955.0.html) |
| LG gram 17 · 17Z90S | 190 Hz | +1.3 | -0.7 | 0 | [Notebookcheck](https://www.notebookcheck.net/New-model-original-design-LG-Gram-17-2025-Lunar-Lake-laptop-review.1157955.0.html) |
| LG gram Pro 2-in-1 · 16T90SP | – | 0 | -1.4 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book5-Pro-360-laptop-review-The-large-OLED-convertible-benefits-from-Intel-Lunar-Lake.937637.0.html) |
| Acer Nitro 5 · AN515-46 | 235 Hz | +1.8 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Acer-Nitro-5-AN515-46-review-powerful-FHD-gaming-with-USB-4.665843.0.html) |
| Acer Swift Go 14 AI | 225 Hz | +2 | -0.9 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-Zenbook-A14-laptop-review-The-14-inch-OLED-subnotebook-with-a-Snapdragon-X-only-weighs-978-grams.955023.0.html) |
| ASUS ROG Zephyrus G14 · GA403WW | – | 0 | 0 | +0.9 | [Notebookcheck](https://www.notebookcheck.net/Slimmer-and-with-OLED-but-only-the-RTX-5070-Laptop-Razer-Blade-14-2025-Review.1042764.0.html) |
| ASUS TUF Gaming A15 · FA507UV | 195 Hz | +0.9 | -1 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-TUF-Gaming-A15-2024-review-RTX-4060-power-moderate-price-long-battery-life.864614.0.html) |
| ASUS Vivobook S 14 OLED · S5406SA | 245 Hz | +1.6 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-Zenbook-A14-laptop-review-The-14-inch-OLED-subnotebook-with-a-Snapdragon-X-only-weighs-978-grams.955023.0.html) |
| ASUS Zenbook 14 OLED · UM3406HA | 240 Hz | +1.7 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-Zenbook-A14-laptop-review-The-14-inch-OLED-subnotebook-with-a-Snapdragon-X-only-weighs-978-grams.955023.0.html) |
| ASUS Zenbook 14 OLED · UX3405MA | 185 Hz | +1.6 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-Zenbook-14-OLED-review-The-1-2-kg-subnotebook-with-120-Hz-OLED-and-Core-Ultra-7.805236.0.html) |
| ASUS Zenbook A14 · UX3407QA | 250 Hz | +1.5 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-Zenbook-A14-laptop-review-The-14-inch-OLED-subnotebook-with-a-Snapdragon-X-only-weighs-978-grams.955023.0.html) |
| ASUS Zenbook A14 · UX3704NA | 225 Hz | +1.9 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Snapdragon-X2-Plus-is-much-faster-Microsoft-Surface-Laptop-13-8-2026-Review.1334131.0.html) |
| Dell 16 Premium · DA16250 | 170 Hz | +1.4 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book6-Ultra-Review-Impressive-multimedia-laptop-with-gorgeous-OLED-RTX-5070.1242686.0.html) |
| Dell Inspiron 16 2-in-1 · 7640 | 205 Hz | +1.5 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book5-Pro-360-laptop-review-The-large-OLED-convertible-benefits-from-Intel-Lunar-Lake.937637.0.html) |
| Dell XPS 13 · 9350 (2024) | 185 Hz | +1.6 | -0.8 | -0.7 | [Notebookcheck](https://www.notebookcheck.net/Dell-XPS-13-9350-laptop-review-Intel-Lunar-Lake-is-the-perfect-fit.911314.0.html) |
| Dell XPS 15 · 9530 RTX 4070 | – | 0 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Dell-XPS-15-9530-RTX-4070-laptop-review-Both-impressive-and-underwhelming.709129.0.html) |
| HP EliteBook 845 G10 | 240 Hz | +1.8 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/AMD-much-faster-than-Intel-Lenovo-ThinkPad-T14-Gen-5-laptop-review.936653.0.html) |
| HP EliteBook X G1i 14 AI | 205 Hz | +1.8 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Trading-efficiency-for-optional-5G-and-Lunar-Lake-for-Arrow-Lake-Lenovo-ThinkPad-X1-Carbon-Gen-13-laptop-review.1144426.0.html) |
| HP Envy x360 16 · 16-ad0097nr | 185 Hz | +1 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book5-Pro-360-laptop-review-The-large-OLED-convertible-benefits-from-Intel-Lunar-Lake.937637.0.html) |
| HP OMEN 16 · 16-wf000 | 225 Hz | +1.7 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/HP-Omen-16-2023-laptop-review-145-W-GeForce-RTX-4080-performance.728507.0.html) |
| HP OmniBook 7 Aero · 13-bg1077nr | 230 Hz | +1.7 | -0.8 | 0 | [Notebookcheck](https://www.notebookcheck.net/Snapdragon-X2-Plus-is-much-faster-Microsoft-Surface-Laptop-13-8-2026-Review.1334131.0.html) |
| HP OmniBook Ultra 14 | 190 Hz | +1.7 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Ryzen-AI-9-HX-375-performance-debut-HP-OmniBook-Ultra-14-laptop-review.893965.0.html) |
| HP OmniBook X 14 | 260 Hz | +1.4 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-Zenbook-A14-laptop-review-The-14-inch-OLED-subnotebook-with-a-Snapdragon-X-only-weighs-978-grams.955023.0.html) |
| Lenovo IdeaPad Pro 5 · 14AHP9 | 230 Hz | +1.8 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Asus-Zenbook-A14-laptop-review-The-14-inch-OLED-subnotebook-with-a-Snapdragon-X-only-weighs-978-grams.955023.0.html) |
| Lenovo Legion Pro 5 · 16IAX10 RTX 5070 | 255 Hz | +1.5 | -0.8 | 0 | [Notebookcheck](https://www.notebookcheck.net/Affordable-quieter-cooler-more-efficient-Lenovo-Legion-Pro-5-16-with-RTX-5070-non-Ti-review.1146387.0.html) |
| Lenovo LOQ · 15IRX9 | 200 Hz | +1.6 | 0 | -0.8 | [Notebookcheck](https://www.notebookcheck.net/Asus-TUF-Gaming-A15-2024-review-RTX-4060-power-moderate-price-long-battery-life.864614.0.html) |
| Lenovo ThinkPad T14 Gen 5 · AMD | 220 Hz | +1.8 | -0.8 | 0 | [Notebookcheck](https://www.notebookcheck.net/AMD-much-faster-than-Intel-Lenovo-ThinkPad-T14-Gen-5-laptop-review.936653.0.html) |
| Lenovo ThinkPad T1g Gen 8 | 190 Hz | +1.6 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book6-Ultra-Review-Impressive-multimedia-laptop-with-gorgeous-OLED-RTX-5070.1242686.0.html) |
| Lenovo ThinkPad X1 Carbon Gen 13 | 195 Hz | +1.7 | -1 | 0 | [Notebookcheck](https://www.notebookcheck.net/Trading-efficiency-for-optional-5G-and-Lunar-Lake-for-Arrow-Lake-Lenovo-ThinkPad-X1-Carbon-Gen-13-laptop-review.1144426.0.html) |
| Lenovo Yoga 7 2-in-1 · 16IML9 | 205 Hz | +1.7 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book5-Pro-360-laptop-review-The-large-OLED-convertible-benefits-from-Intel-Lunar-Lake.937637.0.html) |
| Lenovo Yoga Pro 9i 16 · RTX 5070 | 165 Hz | +1.3 | 0 | +1 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book6-Ultra-Review-Impressive-multimedia-laptop-with-gorgeous-OLED-RTX-5070.1242686.0.html) |
| Lenovo Yoga Slim 7i Pro · 14IAP G7 | 240 Hz | +1.9 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/LG-Gram-14-2022-laptop-review-Sleek-lightweight-economical.660041.0.html) |
| Microsoft Surface Laptop 7 · 13.8″ | 215 Hz | +1.9 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Snapdragon-X2-Plus-is-much-faster-Microsoft-Surface-Laptop-13-8-2026-Review.1334131.0.html) |
| Microsoft Surface Laptop 8 · 13.8″ | 210 Hz | +1.8 | 0 | 0 | [Notebookcheck](https://www.notebookcheck.net/Snapdragon-X2-Plus-is-much-faster-Microsoft-Surface-Laptop-13-8-2026-Review.1334131.0.html) |
| MSI Prestige 13 AI+ · A3MG | 230 Hz | +2 | -1 | -0.7 | [Notebookcheck](https://www.notebookcheck.net/Snapdragon-X2-Plus-is-much-faster-Microsoft-Surface-Laptop-13-8-2026-Review.1334131.0.html) |
| MSI Summit A16 AI+ · A3HMTG | 220 Hz | +1.9 | -0.9 | 0 | [Notebookcheck](https://www.notebookcheck.net/Samsung-Galaxy-Book5-Pro-360-laptop-review-The-large-OLED-convertible-benefits-from-Intel-Lunar-Lake.937637.0.html) |
| Razer Blade 14 · 2025 | 185 Hz | +1.6 | -1.3 | 0 | [Notebookcheck](https://www.notebookcheck.net/Slimmer-and-with-OLED-but-only-the-RTX-5070-Laptop-Razer-Blade-14-2025-Review.1042764.0.html) |

## Galaxy Buds4 Pro

[SoundGuys](https://www.soundguys.com/samsung-galaxy-buds-4-pro-review-153435/)와 [RTINGS](https://www.rtings.com/headphones/reviews/samsung/galaxy-buds4-pro)의 리뷰를 참고해 만든 wvin용 EQ입니다. 강도 100%에서 저음을 최대 2.5 dB 줄이고 6.5 kHz 부근을 최대 1.2 dB 올립니다. 이어팁과 착용 상태에 따라 강도를 조절하세요. 이어버드 자체의 EQ나 노이즈 캔슬링 설정은 바뀌지 않습니다.

## 출력과 등청감

- 자동 프리앰프는 기기 보정과 10밴드 EQ, 등청감 보정을 합친 뒤 가장 많이 증폭된 대역만큼 레벨을 낮춥니다. 감쇠기는 여기서 0~30 dB를 더 줄입니다. 합산 프리앰프의 최솟값은 −60 dB입니다.
- 채널 밸런스는 한쪽의 레벨만 낮춥니다. 리미터는 출력 상한을 −30~0 dBFS, 복귀 시간을 5~1000 ms 범위에서 설정합니다.
- 등청감은 [ISO 226:2003](https://preview.sist.si/sist-preview/34222/d93363dbdafa470aab734f04d091065b/ISO-226-2003.pdf#page=9)의 40 phon과 80 phon 곡선 차이를 1 kHz 기준으로 근사합니다. 초고역의 보정을 점차 줄이고 추가 증폭은 9 dB로 제한합니다.
- Windows 볼륨 연동을 켜면 선택한 출력의 볼륨을 약 1초 간격으로 읽습니다. 0 dB에서 보정이 사라지고 −40 dB 이하에서 지정한 강도에 도달합니다. 볼륨을 읽을 수 없으면 지정한 강도를 그대로 씁니다. 실제 청취 위치의 음압은 측정하지 않습니다. 연동하려면 wvin이 트레이에서 실행 중이어야 합니다.

## 파일 호환성

프로필 파일 크기는 최대 1 MiB입니다. JSON은 wvin의 기기별 음향 설정 전체를 담습니다. Windows 장치 ID, 로그인 자동 시작, 트레이 동작, 오디오 엔진 설치 정보는 포함하지 않습니다.

강도 상한이 100%였던 구버전은 100%를 넘는 값이 저장된 프로필을 읽을 수 없습니다. 구버전으로 옮길 때는 현재 보정 결과를 TXT로 내보내세요.

TXT는 [Equalizer APO 형식](https://sourceforge.net/p/equalizerapo/wiki/Configuration%20reference/) 중 한 줄의 `GraphicEQ` 또는 최대 64개의 `PK`, `PEQ`, `LSC`, `HSC` 필터와 선택 항목인 `Preamp`를 지원합니다. 파라메트릭 필터는 [Audio EQ Cookbook](https://www.w3.org/TR/audio-eq-cookbook/)의 필터 응답을 48 kHz 기준으로 계산하고 20 Hz~20 kHz의 127개 지점에 근사합니다. 위상과 개별 필터 구조는 보존되지 않습니다. 예시 파일은 다음과 같습니다.

```text
Preamp: -3 dB
Filter 1: ON PK Fc 120 Hz Gain 2 dB Q 0.8
Filter 2: ON HSC Fc 6500 Hz Gain 1 dB Q 0.707
```

TXT를 가져오면 EQ와 프리앰프가 교체됩니다. 기존 슬라이더와 감쇠기는 0으로 돌아가며 등청감 보정은 꺼집니다. 파일에 프리앰프가 없으면 자동 모드를 사용합니다. 채널 밸런스와 리미터는 유지합니다. TXT를 내보내면 현재 시점에 합산된 EQ와 최종 프리앰프가 저장됩니다. 개별 조절값과 볼륨 연동까지 복원하려면 JSON을 사용하세요.
