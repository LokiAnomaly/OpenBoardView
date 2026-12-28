using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using OpenBoardView.Core;

namespace OpenBoardView.Desktop;

/// <summary>Draws a board and handles pan, zoom and selection. Colours follow the original's dark scheme.</summary>
public sealed class BoardView : Control
{
    private const double PinRadius = 7;   // mil
    private const double PartMargin = 15; // mil

    private static readonly IBrush Background = Brush("#000000");
    private static readonly IBrush BoardFill = Brush("#2a2a2a");
    private static readonly IBrush PartText = Brush("#c0c0c0");
    private static readonly IBrush TestPad = Brush("#6c5b1f");
    private static readonly IBrush Ground = Brush("#0300c3");
    private static readonly IBrush SameNet = Brush("#9999ff");
    private static readonly IPen OutlinePen = new Pen(Brush("#cc2222"), 1.5);
    private static readonly IPen PartPen = new Pen(Brush("#999999"));
    private static readonly IPen FoundPen = new Pen(Brush("#ffffff"), 2);
    private static readonly IPen PinPen = new Pen(Brush("#4040ff"));
    private static readonly IPen UnconnectedPen = new Pen(Brush("#aaaaaa"));
    private static readonly IPen SelectedPen = new Pen(Brush("#00ff00"), 2);

    private readonly ViewTransform _view = new();
    private Board? _board;
    private Component? _part;
    private string? _net;
    private Point _pressed, _last;
    private bool _dragging, _needsFit;

    public BoardView()
    {
        ClipToBounds = true;
        Focusable = true;
    }

    public event Action<string>? Selected;

    public bool HasDrawn { get; private set; }

    public Board? Board
    {
        get => _board;
        set
        {
            (_board, _part, _net, _needsFit, HasDrawn) = (value, null, null, true, false);
            InvalidateVisual();
        }
    }

    public void Fit() { _needsFit = true; InvalidateVisual(); }
    public void Flip() { _view.Flip(); InvalidateVisual(); }
    public void Rotate() { _view.Rotate(); InvalidateVisual(); }

    /// <summary>Highlights a part, or failing that a net, and brings it into view.</summary>
    public bool Find(string name)
    {
        if (_board is null) return false;
        if (_board.FindComponent(name) is { } part)
        {
            (_part, _net) = (part, null);
            Show(part.Part.Side, (part.Bounds.Left + part.Bounds.Right) / 2, (part.Bounds.Bottom + part.Bounds.Top) / 2);
            Selected?.Invoke($"{part.Name}: {part.Pins.Count} pins  {part.Part.ManufacturerCode}");
            return true;
        }
        var pins = _board.Nets[name].ToList();
        if (pins.Count == 0) return false;
        (_part, _net) = (null, pins[0].Net);
        Show(pins[0].Side, pins[0].Position.X, pins[0].Position.Y);
        Selected?.Invoke($"Net {_net}: {pins.Count} pins");
        return true;
    }

    private void Show(Side side, double x, double y)
    {
        if (!_view.Shows(side)) _view.Flip();
        _view.CenterOn(x, y);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(Bounds.Size);
        context.FillRectangle(Background, area); // also makes the whole control receive the pointer
        if (_board is null)
        {
            var hint = Text("Open a board file to begin", 14, PartText);
            context.DrawText(hint, new Point((area.Width - hint.Width) / 2, (area.Height - hint.Height) / 2));
            return;
        }
        if (area.Width <= 0 || area.Height <= 0) return;
        _view.Resize(area.Width, area.Height);
        if (_needsFit) { _view.Fit(_board.Bounds); _needsFit = false; }

        DrawOutline(context);
        var visible = area.Inflate(20);
        var radius = Math.Max(1.5, PinRadius * _view.Scale);

        foreach (var part in _board.Components)
        {
            if (part.IsTestPads || !_view.Shows(part.Part.Side)) continue;
            var box = ScreenBox(part.Bounds);
            if (!box.Intersects(visible)) continue;
            context.DrawRectangle(null, part == _part ? FoundPen : PartPen, box);
        }

        foreach (var pin in _board.Pins)
        {
            if (!_view.Shows(pin.Side)) continue;
            var at = Screen(pin.Position.X, pin.Position.Y);
            if (!visible.Contains(at)) continue;
            var sameNet = _net is not null && pin.Net.Equals(_net, StringComparison.OrdinalIgnoreCase);
            var fill = sameNet ? SameNet
                : _board.ComponentOf(pin).IsTestPads ? TestPad
                : pin.Net is "GND" or "GROUND" ? Ground : null;
            var pen = sameNet ? SelectedPen : Board.IsConnected(pin.Net) ? PinPen : UnconnectedPen;
            context.DrawEllipse(fill, pen, at, radius, radius);
            if (radius > 16) DrawCentred(context, pin.Net, at, Math.Min(12, radius / 3), Brushes.White);
        }

        // Names go on top of the pins, and only where the part is large enough on screen.
        foreach (var part in _board.Components)
        {
            if (part.IsTestPads || !_view.Shows(part.Part.Side)) continue;
            var box = ScreenBox(part.Bounds);
            if (box.Intersects(visible) && (part == _part || box.Width > 30 && box.Height > 12))
                DrawCentred(context, part.Name, box.Center, 12, part == _part ? Brushes.Yellow : PartText);
        }
        HasDrawn = true;
    }

    private void DrawOutline(DrawingContext context)
    {
        // Separate lines have no order to fill by, so only draw them.
        if (_board!.Segments.Count >= 3)
        {
            foreach (var (from, to) in _board.Segments)
                context.DrawLine(OutlinePen, Screen(from.X, from.Y), Screen(to.X, to.Y));
            return;
        }
        var points = _board!.Outline.Select(p => Screen(p.X, p.Y)).ToList();
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(points[0], true);
            foreach (var point in points.Skip(1)) path.LineTo(point);
            path.EndFigure(true);
        }
        context.DrawGeometry(BoardFill, OutlinePen, shape);
    }

    private Point Screen(double x, double y)
    {
        var (sx, sy) = _view.ToScreen(x, y);
        return new Point(sx, sy);
    }

    private Rect ScreenBox(Bounds b) => new Rect(
        Screen(b.Left - PartMargin, b.Bottom - PartMargin),
        Screen(b.Right + PartMargin, b.Top + PartMargin)).Normalize();

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus();
        _pressed = _last = e.GetPosition(this);
        _dragging = false;
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured != this) return;
        var at = e.GetPosition(this);
        var total = at - _pressed;
        _dragging |= Math.Abs(total.X) + Math.Abs(total.Y) > 4;
        if (!_dragging) return;
        _view.Pan(at.X - _last.X, at.Y - _last.Y);
        _last = at;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer.Captured != this) return;
        e.Pointer.Capture(null);
        if (!_dragging) Select(e.GetPosition(this));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var at = e.GetPosition(this);
        _view.Zoom(Math.Pow(1.2, e.Delta.Y), at.X, at.Y);
        InvalidateVisual();
        e.Handled = true;
    }

    private void Select(Point at)
    {
        if (_board is null) return;
        var (x, y) = _view.ToBoard(at.X, at.Y);
        var reach = Math.Max(PinRadius, 6 / _view.Scale);
        var pin = _board.Pins
            .Where(p => _view.Shows(p.Side))
            .Select(p => (Pin: p, Distance: Math.Sqrt(Math.Pow(p.Position.X - x, 2) + Math.Pow(p.Position.Y - y, 2))))
            .Where(p => p.Distance <= reach)
            .OrderBy(p => p.Distance)
            .Select(p => p.Pin)
            .FirstOrDefault();
        (_part, _net) = pin is null ? (null, null)
            : (_board.ComponentOf(pin), Board.IsConnected(pin.Net) ? pin.Net : null);
        if (_part?.IsTestPads == true) _part = null;
        Selected?.Invoke(pin is null ? ""
            : $"{Describe(_board.ComponentOf(pin), pin)}  net {(pin.Net.Length == 0 ? "(none)" : pin.Net)}" +
              (_net is null ? "" : $"  ({_board.Nets[_net].Count()} pins)"));
        InvalidateVisual();
    }

    private static string Describe(Component part, Pin pin) =>
        string.Join("  ", new[]
        {
            part.Name,
            (pin.Name ?? pin.Number) is { Length: > 0 } label ? $"pin {label}" : null,
            part.Part.ManufacturerCode,
        }.Where(s => !string.IsNullOrEmpty(s)));

    private static void DrawCentred(DrawingContext context, string value, Point centre, double size, IBrush brush)
    {
        var text = Text(value, size, brush);
        context.DrawText(text, new Point(centre.X - text.Width / 2, centre.Y - text.Height / 2));
    }

    private static FormattedText Text(string value, double size, IBrush brush) =>
        new(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, size, brush);

    private static SolidColorBrush Brush(string colour) => new(Color.Parse(colour));
}
