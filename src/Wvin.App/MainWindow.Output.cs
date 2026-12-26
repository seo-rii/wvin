using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Wvin.Core;
using static Wvin.App.Layout;

namespace Wvin.App;

internal sealed partial class MainWindow
{
    private readonly Slider attenuation = new() { Maximum = 30, StepFrequency = 0.5 };
    private readonly Slider ceiling = new() { Minimum = -30, Maximum = 0, StepFrequency = 0.1 };
    private readonly Slider release = new() { Minimum = 5, Maximum = 1000, StepFrequency = 5 };
    private readonly Slider loudnessStrength = new() { Maximum = 100, StepFrequency = 5 };
    private readonly ToggleSwitch loudness = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly ToggleSwitch followVolume = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly TextBlock attenuationValue = Note(""), ceilingValue = Note(""), releaseValue = Note("");
    private readonly TextBlock balanceValue = Note(""), amountValue = Note(""), volumeValue = Note("");

    private void BuildOutput(StackPanel page)
    {
        Name(attenuation, "감쇠량");
        Name(ceiling, "리미터 상한");
        Name(release, "리미터 복귀 시간");
        Name(loudness, "등청감 보정");
        Name(followVolume, "Windows 볼륨 연동");
        Name(loudnessStrength, "등청감 보정 강도");

        var center = new Button { Content = "가운데로" };
        center.Click += (_, _) => session.Update(p => p with { Balance = 0 });
        page.Children.Add(Section("출력"));
        page.Children.Add(Card(Stack(
            Row(Describe("프리앰프", preampValue), autoPreamp), preamp,
            Row(new TextBlock { Text = "감쇠기  ·  Attenuator" }, attenuationValue), attenuation,
            Row(Describe("좌우 밸런스  ·  Channel balance", balanceValue), center), balance)));
        page.Children.Add(Card(Stack(
            Row(Describe("리미터  ·  Limiter", Note("출력 피크가 상한을 넘으면 신호를 줄입니다.")), limiter),
            Row(new TextBlock { Text = "출력 상한" }, ceilingValue), ceiling,
            Row(new TextBlock { Text = "복귀 시간" }, releaseValue), release)));
        page.Children.Add(Card(Stack(
            Row(Describe("등청감 보정  ·  Equal loudness", Note("작은 음량에서 덜 들리는 저음과 고음을 보완합니다.")), loudness),
            Row(new TextBlock { Text = "보정 강도" }, amountValue), loudnessStrength,
            Row(Describe("Windows 볼륨 연동", volumeValue), followVolume))));
    }

    private void RenderOutput(Profile p, DspSettings dsp)
    {
        autoPreamp.IsOn = p.AutoPreamp;
        preamp.IsEnabled = !p.AutoPreamp;
        preamp.Value = p.AutoPreamp ? dsp.PreampDb + p.AttenuationDb : p.PreampDb;
        preampValue.Text = $"{preamp.Value:0.0} dB   ·   감쇠 후 {dsp.PreampDb:0.0} dB";
        attenuation.Value = p.AttenuationDb;
        attenuationValue.Text = $"{p.AttenuationDb:0.0} dB";
        balance.Value = p.Balance * 100;
        balanceValue.Text = p.Balance == 0 ? "가운데" :
            $"{(p.Balance < 0 ? "왼쪽" : "오른쪽")} {Math.Abs(p.Balance) * 100:0}%   ·   L {dsp.LeftDb:0.0} / R {dsp.RightDb:0.0} dB";
        limiter.IsOn = p.Limiter;
        ceiling.IsEnabled = release.IsEnabled = p.Limiter;
        ceiling.Value = p.CeilingDb;
        release.Value = p.ReleaseMs;
        ceilingValue.Text = $"{p.CeilingDb:0.0} dBFS";
        releaseValue.Text = $"{p.ReleaseMs:0} ms";
        loudness.IsOn = p.EqualLoudness;
        loudnessStrength.IsEnabled = followVolume.IsEnabled = p.EqualLoudness;
        loudnessStrength.Value = p.LoudnessStrength * 100;
        amountValue.Text = $"{p.LoudnessStrength * 100:0}%";
        followVolume.IsOn = p.FollowVolume;
        volumeValue.Text = session.VolumeDb is double db ? $"현재 {db:0.0} dB  ·  볼륨이 낮을수록 보정이 커집니다."
            : p.EqualLoudness && p.FollowVolume ? "볼륨을 읽지 못해 설정한 강도로 보정합니다."
            : "Windows 볼륨이 낮을수록 더 많이 보정합니다.";
    }
}
