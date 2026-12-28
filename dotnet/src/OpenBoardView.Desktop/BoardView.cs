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
    private static readonly IBrush Background = Brush("#000000");
    private static readonly IBrush BoardFill = Brush("#2a2a2a");
    private static readonly IBrush PartFill = Brush("#111111");
    private static readonly IBrush FoundFill = Brush("#333333");
    private static readonly IBrush FoundLabel = Brush("#cccc22");
    private static readonly IPen HullPen = new Pen(Brush("#80808080"));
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

    private static readonly IPen DimPinPen = new Pen(Brush("#4d4040ff"));
    private static readonly IPen DimUnconnectedPen = new Pen(Brush("#4daaaaaa"));
    private static readonly IPen WebPen = new Pen(Brush("#8000ff00"));
    private static readonly IBrush NoteBox = Brush("#cccc22");
    private static readonly IPen NotePen = new Pen(Brush("#ffffff"));

    private readonly ViewTransform _view = new();
    private Pin? _pin;
    private IReadOnlyList<Annotation> _notes = [];
    private bool _showPins = true, _showNetWeb;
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

    /// <summary>A note was clicked, or a place was right-clicked to add one.</summary>
    public event Action<NoteTarget>? NoteRequested;

    public IReadOnlyList<Annotation> Notes
    {
        get => _notes;
        set { _notes = value; InvalidateVisual(); }
    }

    public bool ShowNetWeb
    {
        get => _showNetWeb;
        set { _showNetWeb = value; InvalidateVisual(); }
    }

    public bool HasDrawn { get; private set; }

    public Board? Board
    {
        get => _board;
        set
        {
            (_board, _part, _net, _pin, _notes, _needsFit, HasDrawn) = (value, null, null, null, [], true, false);
            InvalidateVisual();
        }
    }

    public void Fit() { _needsFit = true; InvalidateVisual(); }
    public void Flip() { _view.Flip(); InvalidateVisual(); }
    public void Rotate(int quarterTurns = 1) { _view.Rotate(quarterTurns); InvalidateVisual(); }
    public void Mirror() { _view.Mirror(); InvalidateVisual(); }
    public void TogglePins() { _showPins = !_showPins; InvalidateVisual(); }
    public void Pan(double dx, double dy) { _view.Pan(dx, dy); InvalidateVisual(); }
    public void Zoom(double factor) { _view.Zoom(factor, Bounds.Width / 2, Bounds.Height / 2); InvalidateVisual(); }

    /// <summary>Highlights a part, or failing that a net, and brings it into view.</summary>
    public bool Find(string name) => FindPart(name) || FindNet(name);

    public bool FindPart(string name)
    {
        if (_board?.FindComponent(name) is not { } part) return false;
        (_part, _net, _pin) = (part, null, null);
        Show(part.Part.Side, part.Bounds);
        Selected?.Invoke($"{part.Name}: {part.Pins.Count} pins  {part.Part.ManufacturerCode}");
        return true;
    }

    public bool FindNet(string name)
    {
        var pins = _board?.Nets[name].ToList();
        if (pins is null || pins.Count == 0) return false;
        (_part, _net, _pin) = (null, pins[0].Net, null);
        // Stay on this side if the net can be seen here.
        var side = pins.Any(p => _view.Shows(p.Side)) ? _view.BottomSide ? Side.Bottom : Side.Top : pins[0].Side;
        Show(side, AreaOf(pins.Where(p => p.Side == Side.Both || p.Side == side)));
        Selected?.Invoke($"Net {_net}: {pins.Count} pins");
        return true;
    }

    public void ClearSelection()
    {
        (_part, _net, _pin) = (null, null, null);
        Selected?.Invoke("");
        InvalidateVisual();
    }

    private static Core.Bounds AreaOf(IEnumerable<Pin> pins) => Core.Bounds.Of(pins.Select(p => p.Position).ToList());

    private void Show(Side side, Core.Bounds area)
    {
        if (!_view.Shows(side)) _view.Flip();
        _view.Focus(area);
        _needsFit = false;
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

        foreach (var part in _board.Components)
        {
            if (part.IsTestPads || !(_view.Shows(part.Part.Side) || part == _part)) continue;
            if (ScreenBox(part).Intersects(visible)) DrawPart(context, part);
        }

        if (_showNetWeb && _pin is not null && _net is not null)
        {
            var from = Screen(_pin.Position.X, _pin.Position.Y);
            foreach (var other in _board.Nets[_net])
                if (_view.Shows(other.Side)) context.DrawLine(WebPen, from, Screen(other.Position.X, other.Position.Y));
        }

        foreach (var pin in _showPins ? _board.Pins : [])
        {
            if (!_view.Shows(pin.Side)) continue;
            var at = Screen(pin.Position.X, pin.Position.Y);
            if (!visible.Contains(at)) continue;
            var sameNet = _net is not null && pin.Net.Equals(_net, StringComparison.OrdinalIgnoreCase);
            var fill = sameNet ? SameNet
                : _board.ComponentOf(pin).IsTestPads ? TestPad
                : pin.Net is "GND" or "GROUND" ? Ground : null;
            // With a net selected, the other pins step back.
            var dim = _net is not null && !sameNet;
            var pen = sameNet ? SelectedPen
                : Board.IsConnected(pin.Net) ? (dim ? DimPinPen : PinPen)
                : dim ? DimUnconnectedPen : UnconnectedPen;
            var radius = Math.Max(1.5, pin.Radius * _view.Scale);
            context.DrawEllipse(fill, pen, at, radius, radius);
            if (radius > 16) DrawCentred(context, pin.Net, at, Math.Min(12, radius / 3), Brushes.White);
        }

        // Names go on top of the pins, sized to fit the part and left out where they would be unreadable.
        foreach (var part in _board.Components)
        {
            if (part.IsTestPads || part == _part || !_view.Shows(part.Part.Side)) continue;
            var box = ScreenBox(part);
            if (!box.Intersects(visible) || box.Width < 14 || box.Height < 7) continue;
            var size = Text(part.Name, 12, PartText);
            var fitted = Math.Min(16, 12 * Math.Min(box.Width * 0.8 / size.Width, box.Height * 0.8 / size.Height));
            if (fitted >= 6) DrawCentred(context, part.Name, box.Center, fitted, PartText);
        }
        if (_part is not null && _view.Shows(_part.Part.Side)) DrawLabel(context, _part);
        DrawNotes(context);
        HasDrawn = true;
    }

    private void DrawPart(DrawingContext context, Component part)
    {
        var shape = part.Shape;
        var found = part == _part;
        context.DrawGeometry(found ? FoundFill : PartFill, found ? FoundPen : PartPen, Polygon(shape.Outline));
        if (shape.Hull.Count > 1) context.DrawGeometry(null, HullPen, Polygon(shape.Hull));
        if (shape.Circle is { } circle)
        {
            var radius = circle.Radius * _view.Scale;
            context.DrawEllipse(null, HullPen, Screen(circle.Centre.X, circle.Centre.Y), radius, radius);
        }
    }

    private StreamGeometry Polygon(IReadOnlyList<PointD> points)
    {
        var geometry = new StreamGeometry();
        using var path = geometry.Open();
        path.BeginFigure(Screen(points[0].X, points[0].Y), true);
        for (var i = 1; i < points.Count; i++) path.LineTo(Screen(points[i].X, points[i].Y));
        path.EndFigure(true);
        return geometry;
    }

    /// <summary>The selected part's name, above it.</summary>
    private void DrawLabel(DrawingContext context, Component part)
    {
        var box = ScreenBox(part);
        var text = Text(part.Name, 13, Brushes.Black);
        var at = new Point(box.Center.X - text.Width / 2, box.Top - text.Height - 6);
        context.FillRectangle(FoundLabel, new Rect(at.X - 3, at.Y - 1, text.Width + 6, text.Height + 2));
        context.DrawText(text, at);
    }

    private int CurrentSide => _view.BottomSide ? 1 : 0;

    private static Rect NoteRect(Point at) => new(at.X + 8, at.Y - 20, 12, 12);

    private void DrawNotes(DrawingContext context)
    {
        foreach (var note in _notes)
        {
            if (note.Side != CurrentSide) continue;
            var at = Screen(note.X, note.Y);
            var box = NoteRect(at);
            context.DrawLine(NotePen, at, box.BottomLeft);
            context.DrawEllipse(NoteBox, null, at, 2.5, 2.5);
            context.DrawRectangle(NoteBox, NotePen, box);
        }
    }

    private Annotation? NoteAt(Point at) =>
        _notes.LastOrDefault(n => n.Side == CurrentSide && NoteRect(Screen(n.X, n.Y)).Inflate(3).Contains(at));

    private Pin? PinAt(Point at)
    {
        var (x, y) = _view.ToBoard(at.X, at.Y);
        var reach = 6 / _view.Scale;
        return _board?.Pins
            .Where(p => _view.Shows(p.Side))
            .Select(p => (Pin: p, Distance: Math.Sqrt(Math.Pow(p.Position.X - x, 2) + Math.Pow(p.Position.Y - y, 2))))
            .Where(p => p.Distance <= Math.Max(p.Pin.Radius, reach))
            .OrderBy(p => p.Distance)
            .Select(p => p.Pin)
            .FirstOrDefault();
    }

    private Component? PartAt(Point at) => _board?.Components
        .Where(c => !c.IsTestPads && _view.Shows(c.Part.Side))
        .Select(c => (Part: c, Box: ScreenBox(c)))
        .Where(c => c.Box.Contains(at))
        .OrderBy(c => c.Box.Width * c.Box.Height)
        .Select(c => c.Part)
        .FirstOrDefault();

    private void RequestNote(Point at)
    {
        if (_board is null) return;
        if (NoteAt(at) is { } existing)
        {
            NoteRequested?.Invoke(new NoteTarget(existing, existing.Side, existing.X, existing.Y,
                existing.Net, existing.Part, existing.Pin));
            return;
        }
        var pin = PinAt(at);
        var part = pin is null ? PartAt(at) : _board.ComponentOf(pin);
        var (x, y) = _view.ToBoard(at.X, at.Y);
        NoteRequested?.Invoke(new NoteTarget(null, CurrentSide,
            pin?.Position.X ?? (int)x, pin?.Position.Y ?? (int)y,
            pin?.Net ?? "", part is null || part.IsTestPads ? "" : part.Name,
            pin?.Name ?? pin?.Number ?? ""));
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

    private Rect ScreenBox(Component part)
    {
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var corner in part.Shape.Outline)
        {
            var p = Screen(corner.X, corner.Y);
            (left, top) = (Math.Min(left, p.X), Math.Min(top, p.Y));
            (right, bottom) = (Math.Max(right, p.X), Math.Max(bottom, p.Y));
        }
        return new Rect(left, top, right - left, bottom - top);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var buttons = e.GetCurrentPoint(this).Properties;
        if (buttons.IsRightButtonPressed) RequestNote(e.GetPosition(this));
        if (!buttons.IsLeftButtonPressed) return;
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
        if (NoteAt(at) is not null)
        {
            RequestNote(at);
            return;
        }
        var pin = PinAt(at);
        _pin = pin;
        if (pin is null)
        {
            // Not on a pin: take the smallest part under the pointer.
            _net = null;
            _part = PartAt(at);
            Selected?.Invoke(_part is null ? "" : $"{_part.Name}: {_part.Pins.Count} pins  {_part.Part.ManufacturerCode}");
        }
        else
        {
            var owner = _board.ComponentOf(pin);
            _part = owner.IsTestPads ? null : owner;
            _net = Board.IsConnected(pin.Net) ? pin.Net : null;
            Selected?.Invoke($"{Describe(owner, pin)}  net {(pin.Net.Length == 0 ? "(none)" : pin.Net)}" +
                (_net is null ? "" : $"  (pins on this net: {_board.Nets[_net].Count()})"));
        }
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

/// <param name="Existing">The note that was clicked, or null for a new one.</param>
public sealed record NoteTarget(Annotation? Existing, int Side, int X, int Y, string Net, string Part, string Pin);
