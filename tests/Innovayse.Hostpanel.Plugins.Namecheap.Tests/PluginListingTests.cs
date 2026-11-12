using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the pictures in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The fewest pictures the listing needs: the cover and at least one screenshot.</summary>
    private const int MinPictures = 2;

    /// <summary>The most pictures the marketplace accepts.</summary>
    private const int MaxPictures = 10;

    /// <summary>The largest picture the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>The width every picture in the package is drawn at, in pixels.</summary>
    private const int ExpectedWidth = 1600;

    /// <summary>The height every picture in the package is drawn at, in pixels.</summary>
    private const int ExpectedHeight = 1000;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "namecheap-cover.webp";

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>Reads the tags of the manifest as written in the repository.</summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = PluginFiles.ParseManifest();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        tags.Should().NotBeEmpty();
        tags.Count.Should().BeLessThanOrEqualTo(MaxTags, "a manifest lists at most 10 tags");
        tags.Should().OnlyHaveUniqueItems();
        tags.Should().OnlyContain(tag => TagPattern().IsMatch(tag));
    }

    /// <summary>
    /// The package holds the cover and at most ten pictures in all. Each is a real WebP image within the size the
    /// marketplace accepts, drawn at exactly 1600 by 1000 pixels (which keeps both sides within the marketplace limit),
    /// and each has its editable SVG source in the design folder, drawn at the same size.
    /// </summary>
    [Fact]
    public void Pictures_AreRealWebpImagesWithinTheLimits_AndHaveTheirSources()
    {
        var files = Directory.GetFiles(PluginFiles.FileOf("screenshots"), "*.webp");

        files.Should().Contain(file => Path.GetFileName(file) == CoverFile);
        files.Length.Should().BeInRange(MinPictures, MaxPictures);
        foreach (var file in files)
        {
            var bytes = File.ReadAllBytes(file);
            bytes.Length.Should().BeInRange(1, MaxImageBytes, file);
            PluginFiles.ReadWebpSize(bytes).Should().Be((ExpectedWidth, ExpectedHeight), file);

            var source = PluginFiles.FileOf("design", Path.GetFileNameWithoutExtension(file) + ".svg");
            File.Exists(source).Should().BeTrue(file + " needs its SVG source");
            File.ReadAllText(source).Should().Contain($"viewBox=\"0 0 {ExpectedWidth} {ExpectedHeight}\"", file);
        }
    }
}
