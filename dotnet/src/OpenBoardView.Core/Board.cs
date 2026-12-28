namespace OpenBoardView.Core;

public sealed record Bounds(double Left, double Bottom, double Right, double Top)
{
    public double Width => Right - Left;
    public double Height => Top - Bottom;

    public static Bounds Of(IReadOnlyCollection<BoardPoint> points) => points.Count == 0
        ? new(0, 0, 0, 0)
        : new(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
}

public sealed record Component(Part Part, IReadOnlyList<Pin> Pins, Bounds Bounds, PartShape Shape)
{
    public string Name => Part.Name;
    public bool IsTestPads => Name.StartsWith(BoardFile.TestPadPart, StringComparison.Ordinal);
}

/// <summary>A loaded file, arranged for drawing and searching.</summary>
public sealed class Board
{
    private const int Margin = 200;

    public Board(BoardFile file)
    {
        Pins = file.Pins;
        var pinsByPart = file.Pins.ToLookup(p => p.Part);
        Components = file.Parts.Select((part, i) =>
        {
            var pins = pinsByPart[i + 1].ToList();
            var points = pins.Count > 0 ? pins.Select(p => p.Position).ToList() : [part.P1, part.P2];
            var bounds = Bounds.Of(points);
            var shape = PartShape.For(part.Name, pins.Select(p => p.Position).ToList(), bounds);
            // As in the original, the drawn pin size comes from the kind of part, not from the file.
            foreach (var pin in pins) pin.Radius = shape.PinRadius;
            return new Component(part, pins, bounds, shape);
        }).ToList();
        Nets = file.Pins.Where(p => IsConnected(p.Net)).ToLookup(p => p.Net, StringComparer.OrdinalIgnoreCase);

        Segments = file.Segments;
        Outline = file.Outline;
        if (Outline.Count < 3 && Segments.Count < 3)
        {
            var b = Bounds.Of(file.Pins.Select(p => p.Position).ToList());
            int l = (int)b.Left - Margin, r = (int)b.Right + Margin, d = (int)b.Bottom - Margin, u = (int)b.Top + Margin;
            Outline = [new(l, d), new(r, d), new(r, u), new(l, u), new(l, d)];
        }
        Bounds = Bounds.Of([.. Outline, .. Segments.SelectMany(s => new[] { s.From, s.To })]);
    }

    public IReadOnlyList<BoardPoint> Outline { get; }
    public IReadOnlyList<(BoardPoint From, BoardPoint To)> Segments { get; }
    public IReadOnlyList<Pin> Pins { get; }
    public IReadOnlyList<Component> Components { get; }
    public ILookup<string, Pin> Nets { get; }
    public Bounds Bounds { get; }

    public static bool IsConnected(string net) =>
        net.Length > 0 && !net.StartsWith("UNCONNECTED", StringComparison.Ordinal);

    public Component ComponentOf(Pin pin) => Components[pin.Part - 1];

    /// <summary>Parts in natural order (R2 before R10), without the test pads.</summary>
    public IReadOnlyList<Component> PartList(string filter = "") => Components
        .Where(c => !c.IsTestPads && c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
        .OrderBy(c => c.Name, NaturalOrder.Instance)
        .ToList();

    /// <summary>Connected nets in natural order.</summary>
    public IReadOnlyList<IGrouping<string, Pin>> NetList(string filter = "") => Nets
        .Where(n => n.Key.Contains(filter, StringComparison.OrdinalIgnoreCase))
        .OrderBy(n => n.Key, NaturalOrder.Instance)
        .ToList();

    public Component? FindComponent(string name) =>
        Components.FirstOrDefault(c => !c.IsTestPads && c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
