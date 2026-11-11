using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Support;

/// <summary>
/// The one place the tests find the files that ship with the plugin: the repository root, the manifest and the size of
/// a
/// WebP picture. The metadata, listing, ownership and manifest tests all read through it.
/// </summary>
internal static class PluginFiles
{
    /// <summary>The name of the solution file that marks the repository root.</summary>
    private const string SolutionPattern = "*.sln";

    /// <summary>The name of the manifest at the repository root.</summary>
    private const string ManifestFile = "plugin.json";

    /// <summary>The shortest file that can hold the header of a WebP picture.</summary>
    private const int MinWebpLength = 30;

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    public static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles(SolutionPattern).Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Builds the path of a file of the repository.</summary>
    /// <param name="parts">The path below the repository root.</param>
    /// <returns>The absolute path.</returns>
    public static string FileOf(params string[] parts)
    {
        return Path.Combine([RepositoryRoot(), .. parts]);
    }

    /// <summary>Reads a text file of the repository.</summary>
    /// <param name="parts">The path below the repository root.</param>
    /// <returns>The text of the file.</returns>
    public static string ReadText(params string[] parts)
    {
        return File.ReadAllText(FileOf(parts));
    }

    /// <summary>Reads the manifest as written in the repository.</summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return ReadText(ManifestFile);
    }

    /// <summary>Parses the manifest as written in the repository.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ParseManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a WebP image of a known kind.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < MinWebpLength
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        var chunk = Encoding.ASCII.GetString(bytes, 12, 4);
        if (chunk == "VP8 ")
        {
            return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
        }

        if (chunk == "VP8L")
        {
            var bits = BitConverter.ToUInt32(bytes, 21);
            return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk == "VP8X")
        {
            return (
                (bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1,
                (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1);
        }

        return null;
    }
}
