using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Wvin.App;

internal static class Layout
{
    internal static void ShowDevices(ComboBox device, Session session)
    {
        if (!device.Items.SequenceEqual(session.Devices.Select(d => (object)d.Name)))
        {
            device.Items.Clear();
            foreach (var d in session.Devices)
                device.Items.Add(d.Name);
        }
        device.SelectedIndex = session.Devices.ToList().FindIndex(d => d.Id == session.Device?.Id);
    }

    // Theme brushes come from WinUI, so light, dark and high contrast all follow the system.
    internal static Border Card(UIElement child)
    {
        var card = (Border)XamlReader.Load("""
            <Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                    BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                    BorderThickness="1" CornerRadius="8" Padding="16,14" />
            """);
        card.Child = child;
        return card;
    }

    internal static StackPanel Stack(params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = 10 };
        foreach (var child in children)
            panel.Children.Add(child);
        return panel;
    }

    internal static Grid Row(FrameworkElement content, FrameworkElement action)
    {
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.VerticalAlignment = action.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(action, 1);
        row.Children.Add(content);
        row.Children.Add(action);
        return row;
    }

    internal static StackPanel Describe(string title, TextBlock detail) => new() { Children = { new TextBlock { Text = title }, detail } };
    internal static StackPanel Labeled(string title, UIElement control) => new() { Children = { new TextBlock { Text = title }, control } };
    internal static TextBlock Section(string title) => new() { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 10, 0, 0) };
    internal static TextBlock Note(string text) => new() { Text = text, Opacity = 0.75, FontSize = 13, TextWrapping = TextWrapping.Wrap };
    internal static void Name(DependencyObject control, string name) => AutomationProperties.SetName(control, name);
}
