using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;
using Wvin.Core;
using static Wvin.App.Layout;

namespace Wvin.App;

internal sealed partial class MainWindow
{
    private readonly ComboBox laptops = new()
    {
        PlaceholderText = "노트북 내장 스피커 선택", HorizontalAlignment = HorizontalAlignment.Stretch,
        IsTextSearchEnabled = true, MaxDropDownHeight = 360
    };
    private readonly Button buds = new() { Content = DevicePresets.Buds };
    private readonly ToggleSwitch automatic = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly TextBlock detected = Note("");
    private Grid automaticRow = null!;
    private readonly Button import = new() { Content = "가져오기" };
    private readonly Button export = new() { Content = "내보내기" };
    private readonly TextBlock fileStatus = Note("");
    private readonly TextBlock strengthLabel = Note("");
    private readonly Button resetStrength = new() { Content = "100%로" };
    private int correctionRequest;
    private bool picking;

    private void BuildPresets(StackPanel page)
    {
        Name(automatic, "기기에 맞춰 자동 보정");
        automaticRow = Row(Describe("기기에 맞춰 자동 보정", detected), automatic);
        automatic.Toggled += (_, _) =>
        {
            if (loading)
                return;
            correctionRequest++;
            fileStatus.Visibility = Visibility.Collapsed;
            session.SetAutomatic(automatic.IsOn);
        };
        ToolTipService.SetToolTip(automatic, "끄면 이 기기의 수동 보정으로 돌아갑니다. 직접 선택하거나 가져오면 수동으로 전환됩니다.");
        Name(laptops, "노트북 내장 스피커");
        foreach (string model in DevicePresets.LaptopNames)
            laptops.Items.Add(model);
        laptops.SelectionChanged += (_, _) =>
        {
            if (!loading && laptops.SelectedItem is string name)
                ApplyPreset(name);
        };
        buds.Click += (_, _) => ApplyPreset(DevicePresets.Buds);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Children = { import, export }
        };
        import.Click += async (_, _) => await PickProfileAsync(save: false);
        export.Click += async (_, _) => await PickProfileAsync(save: true);
        Name(resetStrength, "기기 보정 강도를 100%로 되돌리기");
        resetStrength.Click += (_, _) => session.SetStrength(1);
        ToolTipService.SetToolTip(strength, "가운데가 기본값(100%)입니다. 최대 200%까지 기기 보정만 강해집니다.");
        strengthLabel.MinWidth = 68;
        strengthLabel.VerticalAlignment = VerticalAlignment.Center;
        var strengthActions = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Children = { strengthLabel, resetStrength }
        };
        fileStatus.Visibility = Visibility.Collapsed;
        page.Children.Add(Row(Section("기기 보정"), buttons));
        page.Children.Add(Card(Stack(automaticRow, Row(laptops, buds), search, Row(headphone, clear),
            Row(strength, strengthActions), fileStatus)));
        ToolTipService.SetToolTip(buds, "기본 EQ에서 강조된 저음을 줄이고 고음을 살짝 보완합니다.");
        ToolTipService.SetToolTip(laptops, "공개 측정 경향을 참고한 wvin 프리셋입니다. 모델과 세대를 확인하세요.");
        ToolTipService.SetToolTip(import, "wvin 프로필(.json), GraphicEQ 또는 파라메트릭 EQ(.txt)");
        ToolTipService.SetToolTip(export, "전체 설정은 JSON, 현재 합성 EQ와 프리앰프는 TXT로 저장합니다.");
    }

    private void ApplyPreset(string model)
    {
        correctionRequest++;
        search.Text = "";
        fileStatus.Visibility = Visibility.Collapsed;
        session.SetManual(p => DevicePresets.Apply(p, model));
    }

    private void RenderPresets(Profile p)
    {
        string? model = session.Device?.DetectedPreset;
        automaticRow.Visibility = model is null ? Visibility.Collapsed : Visibility.Visible;
        automatic.IsOn = session.Automatic;
        detected.Text = session.Automatic ? $"{model}  ·  자동 선택됨" : $"감지된 기기  ·  {model}";
        laptops.IsEnabled = buds.IsEnabled = search.IsEnabled = session.Device is not null;
        import.IsEnabled = export.IsEnabled = !picking && session.Device is not null;
        laptops.SelectedIndex = p.Headphone is null ? -1 : laptops.Items.IndexOf(p.Headphone);
        headphone.Text = p.Headphone switch
        {
            null => "기기 보정을 선택하세요.",
            DevicePresets.Buds => "Galaxy Buds4 Pro  ·  wvin 추천 보정",
            _ when laptops.SelectedIndex >= 0 && p.Correction.All(point => point.Db == 0) => "내장 스피커  ·  기본 음색 유지",
            _ when laptops.SelectedIndex >= 0 => "내장 스피커  ·  wvin 추천 보정",
            _ => p.Headphone
        };
        clear.IsEnabled = strength.IsEnabled = p.Correction.Length > 0;
        strength.Value = p.CorrectionStrength * 100;
        strengthLabel.Text = $"강도  {p.CorrectionStrength * 100:0}%";
        resetStrength.IsEnabled = strength.IsEnabled && p.CorrectionStrength != 1;
    }

    private void FileResult(string message)
    {
        fileStatus.Text = message;
        fileStatus.Visibility = Visibility.Visible;
    }

    private async Task PickProfileAsync(bool save)
    {
        if (picking || session.Device is not { } target)
            return;
        picking = true;
        import.IsEnabled = export.IsEnabled = false;
        nint owner = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var snapshot = session.Profile;
        try
        {
            if (save)
            {
                var dsp = session.Dsp;
                var picker = new FileSavePicker { SuggestedFileName = "wvin-profile" };
                WinRT.Interop.InitializeWithWindow.Initialize(picker, owner);
                picker.FileTypeChoices.Add("wvin 전체 프로필", new List<string> { ".json" });
                picker.FileTypeChoices.Add("Equalizer APO · 프리앰프 및 GraphicEQ", new List<string> { ".txt" });
                var file = await picker.PickSaveFileAsync();
                if (file is null)
                    return;
                bool eq = file.FileType.Equals(".txt", StringComparison.OrdinalIgnoreCase);
                string text = eq ? ProfileExchange.ExportEq(dsp) : ProfileExchange.Export(snapshot);
                await FileIO.WriteTextAsync(file, text);
                FileResult(eq ? $"{file.Name}에 EQ와 프리앰프를 저장했습니다." : $"{file.Name}에 전체 프로필을 저장했습니다.");
                return;
            }

            var open = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(open, owner);
            open.FileTypeFilter.Add(".json");
            open.FileTypeFilter.Add(".txt");
            var source = await open.PickSingleFileAsync();
            if (source is null)
                return;
            if ((await source.GetBasicPropertiesAsync()).Size > ProfileExchange.MaxBytes)
                throw new FormatException("1 MB 이하의 파일만 불러올 수 있습니다.");
            string data = await FileIO.ReadTextAsync(source);
            bool TargetUnchanged()
            {
                if (target.Id == session.Device?.Id && ReferenceEquals(snapshot, session.Profile))
                    return true;
                FileResult("기기나 설정이 바뀌어 적용하지 않았습니다. 파일을 다시 선택하세요.");
                return false;
            }
            if (!TargetUnchanged())
                return;
            var profile = ProfileExchange.Import(source.Name, data, snapshot);
            string scope = source.FileType.Equals(".txt", StringComparison.OrdinalIgnoreCase)
                ? "EQ와 프리앰프를 바꾸고 감쇠기를 0 dB로 설정한 뒤 등청감 보정을 끕니다. 밸런스와 리미터는 유지합니다."
                : "이 출력 기기의 음향 설정 전체를 바꿉니다.";
            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot, Title = "프로필을 적용할까요?",
                Content = Note($"{source.Name}\n{target.Name}\n\n{scope}"),
                PrimaryButtonText = "적용", CloseButtonText = "취소", DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;
            if (!TargetUnchanged())
                return;
            correctionRequest++;
            search.Text = "";
            session.SetManual(_ => profile);
            FileResult($"{source.Name}을 적용했습니다.");
        }
        catch (FormatException ex) { FileResult(ex.Message); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            FileResult($"파일을 처리하지 못했습니다. {ex.Message}");
        }
        finally
        {
            picking = false;
            import.IsEnabled = export.IsEnabled = session.Device is not null;
        }
    }
}
