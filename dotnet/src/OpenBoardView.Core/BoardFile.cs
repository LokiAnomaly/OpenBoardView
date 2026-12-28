namespace OpenBoardView.Core;

/// <summary>Coordinates are in mil (thou), as in the board files.</summary>
public readonly record struct BoardPoint(int X, int Y);

public enum Side { Both, Bottom, Top }

public sealed class Part
{
    public required string Name { get; init; }
    public string? ManufacturerCode { get; set; }
    public Side Side { get; set; }
    public bool ThroughHole { get; set; }
    /// <summary>Meaning depends on the format: the last pin (BRD) or the first pin (BRD2).</summary>
    public int PinIndex { get; set; }
    public BoardPoint P1 { get; set; }
    public BoardPoint P2 { get; set; }
}

public sealed class Pin
{
    public BoardPoint Position { get; set; }
    public int Probe { get; set; }
    /// <summary>1-based index into <see cref="BoardFile.Parts"/>.</summary>
    public int Part { get; set; }
    public Side Side { get; set; }
    public string Net { get; set; } = "";
    /// <summary>Pin number and name, where the format has them.</summary>
    public string? Number { get; set; }
    public string? Name { get; set; }
    /// <summary>In mil.</summary>
    public double Radius { get; set; } = 7;
}

public sealed class Nail
{
    public int Probe { get; set; }
    public BoardPoint Position { get; set; }
    public Side Side { get; set; }
    public string Net { get; set; } = "";
}

/// <summary>The contents of a board file, as read.</summary>
public sealed class BoardFile
{
    /// <summary>Name of the dummy parts that hold test pads.</summary>
    public const string TestPadPart = "...";

    public List<BoardPoint> Outline { get; } = [];
    /// <summary>The outline as separate lines, for formats that do not give it as one polygon.</summary>
    public List<(BoardPoint From, BoardPoint To)> Segments { get; } = [];
    public List<Part> Parts { get; } = [];
    public List<Pin> Pins { get; } = [];
    public List<Nail> Nails { get; } = [];
    /// <summary>Problems that did not stop the file from loading.</summary>
    public List<string> Warnings { get; } = [];
}
