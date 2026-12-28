using OpenBoardView.Core.Formats;

namespace OpenBoardView.Core;

public static class BoardLoader
{
    public static BoardFile Load(string path, uint[]? fzKey = null, uint[]? caeKey = null)
    {
        bool Is(string extension) => Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase);

        if (Is(".asc") || Is(".bom")) return AscReader.Read(path);
        var data = File.ReadAllBytes(path);
        // These can only be told apart by their extension.
        if (Is(".fz")) return FzReader.Read(data, fzKey);
        if (Is(".cae")) return FzReader.Read(data, caeKey, cae: true);
        if (Is(".cst")) return CstReader.Read(data);
        return Read(data);
    }

    public static BoardFile Read(byte[] data)
    {
        if (GenCadReader.Matches(data)) return GenCadReader.Read(data);
        if (PanelCadReader.Matches(data)) return PanelCadReader.Read(data);
        if (BrdReader.Matches(data)) return BrdReader.Read(data);
        if (Brd2Reader.Matches(data)) return Brd2Reader.Read(data);
        if (BdvReader.Matches(data)) return BdvReader.Read(data);
        if (BvrReader.Matches(data)) return BvrReader.Read(data);
        if (Bvr3Reader.Matches(data)) return Bvr3Reader.Read(data);
        throw new InvalidDataException("Unrecognized or unsupported file format.");
    }
}
