# Device presets and profiles

[wvin](../README.md) · [한국어](presets.ko.md) · [Supported laptops](devices.md) · [File formats](#file-formats)

Select the output you want to edit at the top of the main window. Each Windows output has its own profile. Choose **전체 설정** (Full settings) in the tray panel to see all controls.

## Automatic matching

When wvin recognizes a device, **기기에 맞춰 자동 보정** (Automatic correction) selects its built-in preset. Switch it off to return to your saved manual correction. Each mode remembers its own strength. Both share your ten EQ sliders and output settings.

- **Laptop speakers.** wvin compares the manufacturer, model, product family, SKU and motherboard model reported by Windows with [44 supported models](devices.md). It requires a single match and the built-in speaker [output type](https://learn.microsoft.com/en-us/windows/win32/coreaudio/pkey-audioendpoint-formfactor). Model codes such as [Surface SKUs](https://learn.microsoft.com/en-us/surface/surface-system-sku-reference) can distinguish sizes and generations. Pick a preset manually if the model is ambiguous.
- **Galaxy Buds4 Pro.** The Bluetooth output name can contain an owner’s name as long as it still includes Buds4 Pro, 버즈 4 프로 or [SM-R640](https://www.samsung.com/ca/support/model/SM-R640NZDAXAC/). A custom name without a model identifier may prevent detection.

Keep wvin running in the tray to detect connections and changes to the default output. When the buds connect, wvin selects their profile. If playback stays on the speakers, select the buds in Windows sound settings. When the selected output disappears, wvin follows the Windows default again.

## Choose a preset

In **기기 보정** (Device correction), pick a laptop or select **Galaxy Buds4 Pro**. Try searching for `Galaxy Book6 Ultra`, `gram 17` or `T14 Gen5`. Built-in presets work offline. The search box also offers [AutoEq](https://github.com/jaakkopasanen/AutoEq) headphone profiles when available.

Choosing a preset switches to manual mode and sets strength to 100%. It keeps your EQ sliders and output controls. **지우기** (Clear) removes the device curve. Export your current profile first if you want to keep a copy.

### Galaxy Buds4 Pro

At 100%, the preset cuts bass by up to 2.5 dB and lifts the region around 6.5 kHz by up to 1.2 dB. It leaves the earbuds’ onboard EQ and noise cancellation settings alone. Adjust the strength to suit the fit of your ear tips. The tuning draws on reviews by [SoundGuys](https://www.soundguys.com/samsung-galaxy-buds-4-pro-review-153435/) and [RTINGS](https://www.rtings.com/headphones/reviews/samsung/galaxy-buds4-pro).

## Correction strength

Move **강도** in steps of five percentage points. Select **100%로** to reset the strength. A preset with a +2 dB boost and a −2 dB cut changes as follows.

| Strength | Boost | Cut |
| --- | ---: | ---: |
| 0% | 0 dB | 0 dB |
| 100% | +2 dB | −2 dB |
| 150% | +3 dB | −3 dB |
| 200% | +4 dB | −4 dB |

At 0%, the preset stays selected. Your own EQ and loudness compensation still apply. wvin adds them after scaling the device curve and limits the result to −40 through +24 dB per band. With automatic preamp enabled, stronger boosts can reduce the overall level.

## Output controls

| Control under **출력** | What it changes |
| --- | --- |
| **프리앰프** (Preamp) | Automatic mode lowers the level by the largest positive gain in the combined EQ to leave headroom. |
| **감쇠기** (Attenuator) | Reduces the level by another 0–30 dB. The combined preamp setting bottoms out at −60 dB. |
| **좌우 밸런스** (Balance) | Reduces one channel to shift the balance. |
| **리미터** (Limiter) | Sets an output ceiling from −30 to 0 dBFS and a release time from 5 to 1000 ms. |
| **등청감 보정** (Loudness compensation) | Adjusts the tonal balance at lower volumes. Additional boost is capped at 9 dB. |

Loudness compensation approximates the difference between the 40 and 80 phon curves in [ISO 226:2003](https://preview.sist.si/sist-preview/34222/d93363dbdafa470aab734f04d091065b/ISO-226-2003.pdf#page=9), relative to 1 kHz, and tapers at the high end.

With **Windows 볼륨 연동** enabled, wvin checks the selected output volume about once a second while running. Compensation falls to zero at 0 dB and reaches the strength you chose at −40 dB or below. If the volume is unavailable, wvin uses your chosen strength. The Windows volume setting gives no measurement of sound pressure at your ears.

## File formats

Use **내보내기** (Export) and **가져오기** (Import) under **기기 보정**. The import limit is 1 MiB. Check the output name before confirming an import. Importing switches that output to manual mode.

- **JSON** preserves the active curve and strength, ten slider values, output settings and volume linking. It excludes automatic device selection, Windows device IDs, login and tray preferences, and installation details. Older versions capped at 100% cannot read profiles with higher strengths.
- **TXT** captures the combined EQ and final preamp at the time of export. Use it for [Equalizer APO](https://sourceforge.net/p/equalizerapo/wiki/Configuration%20reference/) or earlier wvin builds. Import replaces the EQ and preamp, zeros the sliders and attenuation, and disables loudness compensation to avoid applying them twice. Balance and limiter settings stay in place. If the file omits the preamp, wvin uses automatic gain.

TXT accepts one `GraphicEQ` line or up to 64 `PK`, `PEQ`, `LSC` and `HSC` filters, plus an optional `Preamp`. wvin uses the [Audio EQ Cookbook](https://www.w3.org/TR/audio-eq-cookbook/) formulas at 48 kHz and samples the response at 127 frequencies from 20 Hz to 20 kHz. This preserves an approximation of the magnitude response. Phase and individual filter parameters are lost.

```text
Preamp: -3 dB
Filter 1: ON PK Fc 120 Hz Gain 2 dB Q 0.8
Filter 2: ON HSC Fc 6500 Hz Gain 1 dB Q 0.707
```
