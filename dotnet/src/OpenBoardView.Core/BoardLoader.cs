using OpenBoardView.Core.Formats;

namespace OpenBoardView.Core;

public static class BoardLoader
{
    public static BoardFile Load(string path, uint[]? fzKey = null)
    {
        var data = File.ReadAllBytes(path);
        // FZ files are encrypted, so only the extension can tell them apart.
        return Path.GetExtension(path).Equals(".fz", StringComparison.OrdinalIgnoreCase)
            ? FzReader.Read(data, fzKey)
            : Read(data);
    }

    public static BoardFile Read(byte[] data)
    {
        if (GenCadReader.Matches(data)) return GenCadReader.Read(data);
        if (BrdReader.Matches(data)) return BrdReader.Read(data);
        if (Brd2Reader.Matches(data)) return Brd2Reader.Read(data);
        throw new InvalidDataException("Unrecognized file format. This version reads BRD, BRD2, GenCAD and FZ.");
    }
}
