using System.Text;
using OpenBoardView.Core;
using OpenBoardView.Core.Formats;

// "--dump <file> [fz key]" prints what was read, for comparison with the C++ readers.
if (args is ["--dump", var dumpPath, ..])
{
    var f = BoardLoader.Load(dumpPath, FzReader.ParseKey(args.ElementAtOrDefault(2)));
    var o = new StringBuilder();
    var full = !dumpPath.EndsWith(".brd") && !dumpPath.EndsWith(".brd2");
    foreach (var p in f.Outline) o.Append($"O {p.X} {p.Y}\n");
    foreach (var (a, b) in f.Segments) o.Append($"S {a.X} {a.Y} {b.X} {b.Y}\n");
    foreach (var p in f.Parts)
        o.Append($"P {p.Name} {(int)p.Side} {(p.ThroughHole ? 1 : 0)}{(full ? "" : $" {p.PinIndex}")} {p.P1.X} {p.P1.Y} {p.P2.X} {p.P2.Y}\n");
    foreach (var p in f.Pins)
        o.Append($"I {p.Position.X} {p.Position.Y} {p.Probe} {p.Part} {(int)p.Side} {p.Net}" +
                 (full ? $" {p.Number ?? "-"} {p.Name ?? "-"} {p.Radius.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)}" : "") + "\n");
    foreach (var n in f.Nails) o.Append($"N {n.Probe} {n.Position.X} {n.Position.Y} {(int)n.Side} {n.Net}\n");
    Console.OutputEncoding = new UTF8Encoding(false);
    Console.Write(o);
    return 0;
}

var samples = Path.Combine(AppContext.BaseDirectory, "../../../../../samples");
var failed = 0;
void Check(string name, bool ok)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}");
    if (!ok) failed++;
}

var brd = BoardLoader.Load(Path.Combine(samples, "demo.brd"));
Check("BRD counts", brd.Parts.Count == 3 && brd.Pins.Count == 5 && brd.Nails.Count == 2);
Check("BRD net taken from nail", brd.Pins[2].Net == "LENOVO_NET");
Check("BRD UTF-8 net name", brd.Nails[1].Net == "MüNET");
var encoded = BoardLoader.Load(Path.Combine(samples, "demo-encoded.brd"));
Check("encoded BRD matches plain", encoded.Pins.Select(p => (p.Position, p.Net)).SequenceEqual(brd.Pins.Select(p => (p.Position, p.Net))));

var file = BoardLoader.Load(Path.Combine(samples, "demo.brd2"));
var board = new Board(file);
Check("BRD2 loads without warnings", file.Warnings.Count == 0);
Check("BRD2 pins belong to parts", board.Components.Sum(c => c.Pins.Count) == file.Pins.Count);
Check("search ignores case", board.FindComponent("u1") is { Pins.Count: 64 });
Check("nets are grouped", board.Nets["gnd"].Any());

var view = new ViewTransform();
view.Resize(800, 600);
view.Fit(board.Bounds);
var roundTrips = true;
for (var turn = 0; turn < 8; turn++)
{
    var (sx, sy) = view.ToScreen(123, 456);
    var (x, y) = view.ToBoard(sx, sy);
    roundTrips &= Math.Abs(x - 123) < 1e-6 && Math.Abs(y - 456) < 1e-6;
    var under = view.ToBoard(100, 50);
    view.Zoom(1.5, 100, 50);
    var after = view.ToBoard(100, 50);
    roundTrips &= Math.Abs(under.X - after.X) < 1e-6 && Math.Abs(under.Y - after.Y) < 1e-6;
    var before = view.ToScreen(123, 456);
    view.Pan(10, -20);
    var moved = view.ToScreen(123, 456);
    roundTrips &= Math.Abs(moved.X - before.X - 10) < 1e-6 && Math.Abs(moved.Y - before.Y + 20) < 1e-6;
    view.Rotate();
    if (turn == 3) view.Flip();
}
Check("view transform: all rotations and both sides", roundTrips);

var cad = BoardLoader.Load(Path.Combine(samples, "demo.cad"));
Check("GenCAD drops the duplicate component", cad.Parts.Count == 7 && cad.Segments.Count > 8);
Check("GenCAD outline comes from the segments", new Board(cad).Bounds is { Width: 1000, Height: 900 });

var fzKey = FzReader.ParseKey(File.ReadAllText(Path.Combine(samples, "demo.fz.key")));
var fz = BoardLoader.Load(Path.Combine(samples, "demo.fz"), fzKey);
Check("encrypted FZ loads with its key", fz.Parts.Count == 2 && fz.Pins.Count == 3 && fz.Parts[1].ManufacturerCode == "CAP 1uF");

string Error(uint[]? key)
{
    try { BoardLoader.Load(Path.Combine(samples, "demo.fz"), key); return ""; }
    catch (InvalidDataException e) { return e.Message; }
}
Check("FZ without a key says so", Error(null).Contains("encrypted"));
var wrong = fzKey!.ToArray();
wrong[5] ^= 3; // same parity, different key
Check("FZ with a wrong key is rejected", FzReader.IsValidKey(wrong) && Error(wrong).Length > 0);

PartShape Shape(string name, params (int X, int Y)[] at)
{
    var points = at.Select(p => new BoardPoint(p.X, p.Y)).ToList();
    return PartShape.For(name, points, Bounds.Of(points));
}
var resistor = Shape("R1", (0, 0), (30, 0));
Check("0402 passive gets its pin size", resistor.PinRadius == 10 && resistor.Outline.Count == 4);
var capacitor = Shape("C1", (0, 0), (100, 100));
Check("large capacitor is angled and marked", capacitor.Circle is not null && capacitor.Outline.Any(p => p.X % 1 != 0));
var tilted = Shape("U1", (0, 0), (100, 100), (50, 150), (-50, 50), (25, 75));
double Side(int i) => Math.Sqrt(Math.Pow(tilted.Outline[i + 1].X - tilted.Outline[i].X, 2) + Math.Pow(tilted.Outline[i + 1].Y - tilted.Outline[i].Y, 2));
Check("tilted IC gets the smallest rectangle",
    tilted.Hull.Count == 4 && Math.Abs(Side(0) * Side(1) - (100 * Math.Sqrt(2) + 14 + 6) * (50 * Math.Sqrt(2) + 14 + 6)) < 1e-6);
Check("parts with coinciding pins do not fail", Shape("U2", (5, 5), (5, 5), (5, 5), (5, 5)).Outline.Count == 4);
Check("natural order", new[] { "R10", "r2", "C1", "R2A" }.Order(NaturalOrder.Instance).SequenceEqual(["C1", "r2", "R2A", "R10"]));
Check("part list is filtered and sorted", board.PartList("c1").Select(c => c.Name).SequenceEqual(["C1", "C10", "C11", "C12"]));
Check("net list is filtered", board.NetList("i2c").Select(n => n.Key).SequenceEqual(["I2C_SCL", "I2C_SDA"]));

foreach (var (sample, parts, pins) in new[]
         {
             ("demo.bdv", 2, 3), ("demo-long.bdv", 1, 199), ("demo.bvr", 2, 3), ("demo.bvr3", 2, 3),
             ("demo-panel.cad", 2, 3), ("demo.cst", 4, 4), ("asc/pins.asc", 2, 3),
         })
{
    var loaded = BoardLoader.Load(Path.Combine(samples, sample));
    Check($"{sample} loads", loaded.Parts.Count == parts && loaded.Pins.Count == pins && new Board(loaded).Bounds.Width > 0);
}
Check("CAE takes its own key, not an FZ key", !FzReader.IsValidKey(fzKey, cae: true));

var folder = Directory.CreateTempSubdirectory().FullName;
var notes = new AnnotationStore(Path.Combine(folder, "my.board.brd"));
Check("annotation database is named like the original's", notes.DatabasePath.EndsWith("my.board_brd.sqlite3"));
Check("reading does not create a database", notes.Load().Count == 0 && !File.Exists(notes.DatabasePath));
notes.Add(1, -50, 70, "GND", "U1", "A1", "kurz gegen Masse – \"C5\"");
notes.Add(0, 1, 2, "", "", "", "second");
var saved = notes.Load();
Check("annotations are saved", saved.Count == 2 && saved[0] is { Side: 1, X: -50, Y: 70, Part: "U1" } && saved[0].Note.EndsWith("\"C5\""));
notes.Update(saved[0].Id, "changed");
notes.Remove(saved[1].Id);
Check("annotations can be changed and removed", notes.Load() is [{ Note: "changed" }]);
Directory.Delete(folder, true);

var mirrored = new ViewTransform();
mirrored.Resize(800, 600);
mirrored.Mirror();
mirrored.Rotate(-1);
var (mx, my) = mirrored.ToScreen(12, 34);
var back = mirrored.ToBoard(mx, my);
Check("mirrored and turned view maps back", mirrored.Rotation == 3 && Math.Abs(back.X - 12) < 1e-9 && Math.Abs(back.Y - 34) < 1e-9);

var rejected = false;
try { BoardLoader.Read("hello"u8.ToArray()); } catch (InvalidDataException) { rejected = true; }
Check("unknown file is rejected", rejected);

return failed == 0 ? 0 : 1;
