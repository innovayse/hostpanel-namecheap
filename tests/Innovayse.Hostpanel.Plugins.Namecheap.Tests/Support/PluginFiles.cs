using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Support;

/// <summary>
/// The one place the tests find the files that ship with the plugin: the repository root, the manifest and the size of
/// a WebP picture. The metadata, listing, ownership and manifest tests all read through it.
/// </summary>
internal static class PluginFiles
{
    /// <summary>The name of the solution file that marks the repository root.</summary>
    private const string SolutionPattern = "*.sln";

    /// <summary>The name of the manifest at the repository root.</summary>
    private const string ManifestFile = "plugin.json";

    /// <summary>The shortest file that can hold the header of a WebP picture.</summary>
    private const int MinWebpLength = 30;

    /// <summary>The marker every WebP file starts with, at offset 0.</summary>
    private const string RiffMarker = "RIFF";

    /// <summary>The marker of a WebP file, at offset 8.</summary>
    private const string WebpMarker = "WEBP";

    /// <summary>The offset of the marker of a WebP file.</summary>
    private const int WebpMarkerOffset = 8;

    /// <summary>The offset of the name of the first chunk of a WebP file.</summary>
    private const int ChunkOffset = 12;

    /// <summary>The length of the marker of a file and of the name of a chunk.</summary>
    private const int TagLength = 4;

    /// <summary>The name of a lossy chunk.</summary>
    private const string LossyChunk = "VP8 ";

    /// <summary>The name of a lossless chunk.</summary>
    private const string LosslessChunk = "VP8L";

    /// <summary>The name of an extended chunk.</summary>
    private const string ExtendedChunk = "VP8X";

    /// <summary>The offset of the width of a lossy picture, in the 16 bit little endian form.</summary>
    private const int LossyWidthOffset = 26;

    /// <summary>The offset of the height of a lossy picture, in the 16 bit little endian form.</summary>
    private const int LossyHeightOffset = 28;

    /// <summary>The mask of the 14 bits that hold a side of a lossy or lossless picture.</summary>
    private const int SideMask = 0x3FFF;

    /// <summary>The offset of the packed width and height of a lossless picture.</summary>
    private const int LosslessSizeOffset = 21;

    /// <summary>The number of bits the width takes in the packed size of a lossless picture.</summary>
    private const int LosslessWidthBits = 14;

    /// <summary>The offset of the 24 bit canvas width of an extended picture, less one.</summary>
    private const int ExtendedWidthOffset = 24;

    /// <summary>The offset of the 24 bit canvas height of an extended picture, less one.</summary>
    private const int ExtendedHeightOffset = 27;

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
            || Encoding.ASCII.GetString(bytes, 0, TagLength) != RiffMarker
            || Encoding.ASCII.GetString(bytes, WebpMarkerOffset, TagLength) != WebpMarker)
        {
            return null;
        }

        return Encoding.ASCII.GetString(bytes, ChunkOffset, TagLength) switch
        {
            LossyChunk => (
                BitConverter.ToUInt16(bytes, LossyWidthOffset) & SideMask,
                BitConverter.ToUInt16(bytes, LossyHeightOffset) & SideMask),
            LosslessChunk => LosslessSize(bytes),
            ExtendedChunk => (
                ReadUInt24(bytes, ExtendedWidthOffset) + 1,
                ReadUInt24(bytes, ExtendedHeightOffset) + 1),
            _ => null,
        };
    }

    /// <summary>Reads the size packed into the header of a lossless picture.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>The width and height.</returns>
    private static (int Width, int Height) LosslessSize(byte[] bytes)
    {
        var bits = BitConverter.ToUInt32(bytes, LosslessSizeOffset);
        return ((int)(bits & SideMask) + 1, (int)((bits >> LosslessWidthBits) & SideMask) + 1);
    }

    /// <summary>Reads a 24 bit little endian number.</summary>
    /// <param name="bytes">The file content.</param>
    /// <param name="offset">Where the number starts.</param>
    /// <returns>The number.</returns>
    private static int ReadUInt24(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
    }
}
