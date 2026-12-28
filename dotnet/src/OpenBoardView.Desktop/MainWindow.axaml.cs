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

        PartsFilter.TextChanged += (_, _) => FillParts();
        NetsFilter.TextChanged += (_, _) => FillNets();
        PartsList.DoubleTapped += (_, _) => ShowPart();
        NetsList.DoubleTapped += (_, _) => ShowNet();
        PartsList.KeyDown += (_, e) => { if (e.Key == Key.Enter) ShowPart(); };
        NetsList.KeyDown += (_, e) => { if (e.Key == Key.Enter) ShowNet(); };

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        FillRecent();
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
            FillParts();
            FillNets();
            if (!_smokeTest) Remember(path);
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
        var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (control && e.Key == Key.O) OnOpen(this, new RoutedEventArgs());
        else if (control && e.Key == Key.F)
        {
            Nav.SelectedIndex = 0;
            Search.Focus();
        }
        else if (control || e.Source is TextBox || !BoardPage.IsVisible) return;
        else if (e.Key == Key.Space) View.Flip();
        else if (e.Key == Key.R) View.Rotate();
        else if (e.Key == Key.F) View.Fit();
        else if (e.Key == Key.Escape) View.ClearSelection();
        else return;
        e.Handled = true;
    }

    private sealed record Entry(string Name, string Text)
    {
        public override string ToString() => Text;
    }

    private static string Pins(int count) => count == 1 ? "1 pin" : $"{count} pins";

    private void FillParts()
    {
        var parts = View.Board?.PartList(PartsFilter.Text?.Trim() ?? "") ?? [];
        PartsList.ItemsSource = parts
            .Select(p => new Entry(p.Name, $"{p.Name}    {Pins(p.Pins.Count)}    {p.Part.ManufacturerCode}"))
            .ToList();
        PartsCount.Text = View.Board is null ? "Open a board file first." : $"{parts.Count} parts";
    }

    private void FillNets()
    {
        var nets = View.Board?.NetList(NetsFilter.Text?.Trim() ?? "") ?? [];
        NetsList.ItemsSource = nets.Select(n => new Entry(n.Key, $"{n.Key}    {Pins(n.Count())}")).ToList();
        NetsCount.Text = View.Board is null ? "Open a board file first." : $"{nets.Count} nets";
    }

    private void ShowPart()
    {
        if (PartsList.SelectedItem is not Entry entry) return;
        Nav.SelectedIndex = 0;
        View.FindPart(entry.Name);
    }

    private void ShowNet()
    {
        if (NetsList.SelectedItem is not Entry entry) return;
        Nav.SelectedIndex = 0;
        View.FindNet(entry.Name);
    }

    private void Remember(string path)
    {
        _settings.AddRecent(Path.GetFullPath(path));
        try { _settings.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Info.Text = $"Could not save the recent files: {e.Message}";
        }
        FillRecent();
    }

    private void FillRecent()
    {
        var menu = new MenuFlyout();
        foreach (var path in _settings.RecentFiles)
        {
            // A TextBlock, because a plain string would lose its underscores to access keys.
            var item = new MenuItem { Header = new TextBlock { Text = Path.GetFileName(path) } };
            ToolTip.SetTip(item, path);
            item.Click += (_, _) => LoadBoard(path);
            menu.Items.Add(item);
        }
        RecentButton.Flyout = menu;
        RecentButton.IsEnabled = _settings.RecentFiles.Count > 0;
    }

    private void OnDragOver(object? sender, DragEventArgs e) =>
        e.DragEffects = e.DataTransfer.Formats.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
        Nav.SelectedIndex = 0;
        LoadBoard(path);
    }

    private void OnFlip(object? sender, RoutedEventArgs e) => View.Flip();
    private void OnRotate(object? sender, RoutedEventArgs e) => View.Rotate();
    private void OnFit(object? sender, RoutedEventArgs e) => View.Fit();

    private void OnNavigate(object? sender, SelectionChangedEventArgs e)
    {
        // Also raised while the window is still being built.
        Control?[] pages = [BoardPage, PartsPage, NetsPage, SettingsPage, AboutPage];
        for (var i = 0; i < pages.Length; i++)
            if (pages[i] is { } page) page.IsVisible = Nav.SelectedIndex == i;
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
