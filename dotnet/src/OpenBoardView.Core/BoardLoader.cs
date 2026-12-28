using OpenBoardView.Core.Formats;

namespace OpenBoardView.Core;

public static class BoardLoader
{
    public static BoardFile Load(string path) => Read(File.ReadAllBytes(path));

    public static BoardFile Read(byte[] data)
    {
        if (BrdReader.Matches(data)) return BrdReader.Read(data);
        if (Brd2Reader.Matches(data)) return Brd2Reader.Read(data);
        throw new InvalidDataException("Unrecognized file format. This version reads BRD and BRD2 only.");
    }
}
