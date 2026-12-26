using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Wvin.Core;

namespace Wvin.App;

/// <summary>The same 10 bands edit the selected device in both windows.</summary>
internal sealed partial class EqualizerBands : Grid
{
    private readonly Session session;
    private readonly Slider[] sliders = new Slider[Profile.SliderHz.Length];
    private bool loading;
    public event Action<string>? BandHighlighted;

    public EqualizerBands(Window owner, Session session, bool compact = false)
    {
        this.session = session;
        double height = compact ? 112 : 150;
        var backdrop = Waveform.Backdrop(owner, session, height, compact);
        SetColumnSpan(backdrop, sliders.Length);
        Children.Add(backdrop);
        for (int i = 0; i < sliders.Length; i++)
        {
            int index = i;
            double hz = Profile.SliderHz[i];
            string label = hz >= 1000 ? $"{hz / 1000:0}k" : $"{hz:0}";
            var slider = sliders[i] = new Slider
            {
                Orientation = Orientation.Vertical, Minimum = -12, Maximum = 12, StepFrequency = 0.5,
                Height = height, HorizontalAlignment = HorizontalAlignment.Center,
                TickFrequency = 12, TickPlacement = compact ? TickPlacement.None : TickPlacement.Outside
            };
            AutomationProperties.SetName(slider, $"{label} 헤르츠");
            string frequency = hz >= 1000 ? $"{hz / 1000:0} kHz" : $"{hz:0} Hz";
            void Highlight() => BandHighlighted?.Invoke($"{frequency}   {slider.Value:+0.0;−0.0;0.0} dB");
            slider.PointerEntered += (_, _) => Highlight();
            slider.GotFocus += (_, _) => Highlight();
            slider.ValueChanged += (_, e) =>
            {
                if (loading)
                    return;
                Highlight();
                session.Update(p =>
                {
                    var next = (double[])p.Sliders.Clone();
                    next[index] = e.NewValue;
                    return p with { Sliders = next };
                });
            };
            var text = new TextBlock
            {
                Text = label, Opacity = 0.75, FontSize = compact ? 12 : 13,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            ColumnDefinitions.Add(new ColumnDefinition());
            var column = new StackPanel { Spacing = compact ? 4 : 10, Children = { slider, text } };
            SetColumn(column, i);
            Children.Add(column);
        }
    }

    public void Show(Profile profile)
    {
        loading = true;
        try
        {
            for (int i = 0; i < sliders.Length; i++)
            {
                sliders[i].IsEnabled = session.Device is not null;
                sliders[i].Value = profile.Sliders[i];
            }
        }
        finally { loading = false; }
    }

    public void Reset() => session.Update(p => p with { Sliders = new double[sliders.Length] });
}
