using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenBoardView.Core;
using OpenBoardView.Core.Formats;

namespace OpenBoardView.Desktop;

public partial class MainWindow : Window
{
    private readonly string? _startFile;
    private readonly bool _smokeTest;
    private readonly Settings _settings = Settings.Load();

    public MainWindow() : this(null, false) { }

    public MainWindow(string? startFile, bool smokeTest)
    {
        (_startFile, _smokeTest) = (startFile, smokeTest);
        InitializeComponent();
        FzKeyBox.Text = _settings.FzKey;
        // Mica where Windows 11 offers it, otherwise the theme's normal background.
        TransparencyLevelHint = [WindowTransparencyLevel.Mica, WindowTransparencyLevel.None];
        View.Selected += text => Info.Text = text;
        Nav.SelectedIndex = 0;
        KeyDown += OnShortcut;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (ActualTransparencyLevel == WindowTransparencyLevel.Mica) Background = Brushes.Transparent;
        var loaded = _startFile is not null && LoadBoard(_startFile);
        if (!_smokeTest) return;
        // Used by the build: check that the window opens and draws the board.
        DispatcherTimer.RunOnce(() =>
        {
            Environment.ExitCode = loaded && View.HasDrawn ? 0 : 1;
            Console.WriteLine($"Smoke test: loaded={loaded} drawn={View.HasDrawn} backdrop={ActualTransparencyLevel}");
            Environment.Exit(Environment.ExitCode);
        }, TimeSpan.FromSeconds(3));
    }

    private bool LoadBoard(string path)
    {
        try
        {
            var file = BoardLoader.Load(path, FzReader.ParseKey(_settings.FzKey));
            View.Board = new Board(file);
            Title = $"{Path.GetFileName(path)} - OpenBoardView";
            Status.Text = $"{View.Board.Components.Count(c => !c.IsTestPads)} parts\n{file.Pins.Count} pins";
            Info.Text = string.Join(" ", file.Warnings);
            return true;
        }
        catch (Exception ex) // a damaged file must not close the program
        {
            Info.Text = $"Could not open {Path.GetFileName(path)}: {ex.Message}";
            return false;
        }
    }

    private async void OnOpen(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open a board file",
            FileTypeFilter = [new FilePickerFileType("Board files") { Patterns = ["*.brd", "*.brd2", "*.cad", "*.fz"] }, FilePickerFileTypes.All],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) LoadBoard(path);
    }

    private void OnSearch(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(Search.Text)) return;
        if (!View.Find(Search.Text.Trim())) Info.Text = $"No part or net named \"{Search.Text.Trim()}\".";
    }

    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox || !BoardPage.IsVisible) return;
        if (e.Key == Key.Space) View.Flip();
        else if (e.Key == Key.R) View.Rotate();
        else if (e.Key == Key.F) View.Fit();
        else return;
        e.Handled = true;
    }

    private void OnFlip(object? sender, RoutedEventArgs e) => View.Flip();
    private void OnRotate(object? sender, RoutedEventArgs e) => View.Rotate();
    private void OnFit(object? sender, RoutedEventArgs e) => View.Fit();

    private void OnNavigate(object? sender, SelectionChangedEventArgs e)
    {
        // Also raised while the window is still being built.
        if (BoardPage is null || SettingsPage is null || AboutPage is null) return;
        BoardPage.IsVisible = Nav.SelectedIndex == 0;
        SettingsPage.IsVisible = Nav.SelectedIndex == 1;
        AboutPage.IsVisible = Nav.SelectedIndex == 2;
    }

    private void OnSaveKey(object? sender, RoutedEventArgs e)
    {
        var text = FzKeyBox.Text?.Trim() ?? "";
        if (text.Length > 0 && !FzReader.IsValidKey(FzReader.ParseKey(text)))
        {
            KeyStatus.Text = "That is not a valid FZ key. It was not saved.";
            return;
        }
        _settings.FzKey = text;
        try
        {
            _settings.Save();
            KeyStatus.Text = "Saved.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            KeyStatus.Text = $"Could not save: {ex.Message}";
        }
    }
}
