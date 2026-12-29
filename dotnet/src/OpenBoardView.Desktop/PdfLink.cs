using System.Diagnostics;

namespace OpenBoardView.Desktop;

/// <summary>Looks a name up in the board's PDF, with SumatraPDF where it is installed.</summary>
public static class PdfLink
{
    /// <returns>What happened, for the user.</returns>
    public static string Search(string pdfPath, string? term, string sumatraPath)
    {
        // The path can come from a file next to the board, so nothing but a PDF is ever opened.
        if (!Path.GetExtension(pdfPath).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            return "The file set as this board's PDF is not a .pdf file.";
        if (!File.Exists(pdfPath))
            return $"No PDF found at {pdfPath}. Choose one under Images & PDF.";
        try
        {
            if (FindSumatra(sumatraPath) is { } sumatra)
            {
                var start = new ProcessStartInfo(sumatra);
                start.ArgumentList.Add("-reuse-instance");
                if (!string.IsNullOrEmpty(term))
                {
                    start.ArgumentList.Add("-search");
                    start.ArgumentList.Add(term);
                }
                start.ArgumentList.Add(pdfPath);
                Process.Start(start)?.Dispose();
                return string.IsNullOrEmpty(term) ? "Opened the PDF." : $"Searching the PDF for {term}.";
            }
            Process.Start(new ProcessStartInfo(pdfPath) { UseShellExecute = true })?.Dispose();
            return "Opened the PDF. Searching it from here needs SumatraPDF.";
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return $"Could not open the PDF: {e.Message}";
        }
    }

    private static string? FindSumatra(string chosen)
    {
        if (!OperatingSystem.IsWindows()) return null;
        const string name = "SumatraPDF.exe";
        string In(Environment.SpecialFolder folder) =>
            Path.Combine(Environment.GetFolderPath(folder), "SumatraPDF", name);
        var places = new List<string>();
        if (Path.GetExtension(chosen).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            places.Add(Path.GetFullPath(chosen, AppContext.BaseDirectory));
        places.Add(Path.Combine(AppContext.BaseDirectory, name));
        places.Add(In(Environment.SpecialFolder.LocalApplicationData));
        places.Add(In(Environment.SpecialFolder.ProgramFiles));
        places.Add(In(Environment.SpecialFolder.ProgramFilesX86));
        return places.FirstOrDefault(File.Exists);
    }
}
