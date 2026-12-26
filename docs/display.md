# Display settings and privacy

[wvin](../README.md) · [한국어](display.ko.md)

The display follows the output you select in wvin. Changing the view leaves your EQ and playback settings alone. You can use the display without installing the audio effect.

## EQ backgrounds

Under **전체 설정 → 앱** (Full settings → App), choose **전체 창 배경** (Main window) and **빠른 설정 배경** (Tray panel) separately. Both default to ten frequency bars aligned with the EQ sliders. Select **파형** for a history of peak levels. Turn off **실시간 파형 표시** to hide both backgrounds while keeping the separate display available.

## Separate display

Select the expand button beside the EQ heading or right-click the tray icon and choose **파형 디스플레이**. The separate window remembers its own mode and palette.

| Action | Control |
| --- | --- |
| Switch modes | Press **M** or select **이퀄라이저** (Equalizer) or **파형** (Waveform) on the toolbar. |
| Change colors | Use the palette button to cycle through Aurora, Sunset and Deep Sea. |
| Hide the toolbar | Leave the pointer still outside the toolbar. Move it to reveal the controls. |
| Move the window | Drag the top edge. |
| Toggle full screen | Double-click the display or press **F11**. |
| Close | Press **Esc** to leave full screen, then **Esc** again to close. |

**Waveform** draws curves from recent peak levels on the selected output.

![Waveform with the Aurora palette](images/display.png)

**Equalizer** shows 46 frequency bands from bass to treble. The short line above a bar marks its recent peak.

![Spectrum display with peak markers](images/spectrum.png)

*Both examples use simulated input.*

## What wvin reads

Waveform mode reads the Windows peak meter. While any frequency bars are visible, wvin uses [Windows loopback](https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording) to analyze the mix of all apps playing through the selected output. The windows share a single stream. Analysis stops when the last bar view is hidden, including when you scroll past the sliders. To avoid loopback, use waveform mode for the backgrounds and the separate display.

Analysis runs in memory. wvin never opens the microphone, saves audio to disk or transmits it. To check whether correction is active, play audio and look for **작동 중** under **앱 → 오디오 엔진**.

## When the display looks empty

- Check that audio is playing through the selected output. Exclusive or protected playback may be unavailable for analysis.
- `−∞` indicates near silence. `—` means that peak information is unavailable.
- Windows high contrast or disabled animations hide EQ backgrounds.
