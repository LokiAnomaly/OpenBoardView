using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Media;
using OpenBoardView.Core;

namespace OpenBoardView.Desktop;

/// <summary>The panel beside the board: what is loaded and what is selected.</summary>
public partial class MainWindow
{
    private const int PartsShown = 8;

    private sealed record PinEntry(Pin Pin)
    {
        public override string ToString() => $"{Pin.Name ?? Pin.Number,4}  {Pin.Net}";
    }

    private void ShowInfo()
    {
        InfoContent.Children.Clear();
        var board = View.Board;
        BoardSummary.Text = board is null
            ? "No board loaded."
            : $"Pins: {board.Pins.Count}    Parts: {board.Components.Count(c => !c.IsTestPads)}\n" +
              $"Nets: {board.Nets.Count}    Size: {board.Bounds.Width / 1000:0.00} x {board.Bounds.Height / 1000:0.00}\"";
        if (board is null || !InfoPanel.IsVisible) return;

        var parts = View.SelectedParts;
        if (parts.Count == 0)
        {
            InfoContent.Children.Add(new TextBlock { Text = "Nothing selected.", Opacity = 0.6 });
            return;
        }
        InfoContent.Children.Add(new TextBlock { Text = parts.Count == 1 ? "1 part selected" : $"{parts.Count} parts selected" });
        // The one picked last comes first.
        foreach (var part in parts.Reverse().Take(PartsShown))
            InfoContent.Children.Add(PartInfo(part));
        if (parts.Count > PartsShown)
            InfoContent.Children.Add(new TextBlock { Text = $"and {parts.Count - PartsShown} more", Opacity = 0.6 });
    }

    private StackPanel PartInfo(Component part)
    {
        var buttons = new WrapPanel();
        Button Add(string text, string tip, Action click)
        {
            var button = new Button { Content = text, Margin = new Avalonia.Thickness(0, 0, 4, 4) };
            ToolTip.SetTip(button, tip);
            button.Click += (_, _) => click();
            buttons.Children.Add(button);
            return button;
        }
        Add("Go to", "Show only this part", () => View.ShowPart(part));
        Add("Copy", "Copy the part and its pins", () => Copy(part));
        Add("PDF", "Find in the PDF", () => Info.Text = _config is null
            ? "Open a board file first."
            : PdfLink.Search(_config.PdfPath, part.Name, _settings.SumatraPath));

        var pins = part.Pins.Select(p => new PinEntry(p)).ToList();
        var list = new ListBox
        {
            ItemsSource = pins,
            SelectedItem = pins.FirstOrDefault(e => e.Pin == View.SelectedPin),
            MaxHeight = 360,
            FontSize = 12,
            Background = Brushes.Transparent,
        };
        list.SelectionChanged += (_, _) =>
        {
            // Posted, because showing the pin rebuilds this very list.
            if (list.SelectedItem is PinEntry entry && entry.Pin != View.SelectedPin)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => View.ShowPin(entry.Pin));
        };

        var stack = new StackPanel { Spacing = 4 };
        stack.Children.Add(new TextBlock
        {
            Text = $"{part.Name}    {Pins(part.Pins.Count)}",
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        if (part.Part.ManufacturerCode is { Length: > 0 } code)
            stack.Children.Add(new TextBlock { Text = code, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        stack.Children.Add(buttons);
        stack.Children.Add(list);
        return stack;
    }

    private async void Copy(Component part)
    {
        var lines = part.Pins.Select(p => $"{p.Name ?? p.Number} {p.Net}")
            .Prepend($"{part.Name} {part.Part.ManufacturerCode}".TrimEnd());
        try
        {
            if (Clipboard is { } clipboard) await clipboard.SetTextAsync(string.Join(Environment.NewLine, lines));
            Info.Text = $"Copied {part.Name}.";
        }
        catch (Exception e) // another program can hold the clipboard
        {
            Info.Text = $"Could not copy: {e.Message}";
        }
    }
}
