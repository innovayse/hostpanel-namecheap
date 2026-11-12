using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests;

/// <summary>
/// Who owns and publishes the plugin, pinned in the files that state it: Innovayse is the owner, the code is AGPL
/// licensed and the notice names the Hostpanel contributors whose code it came from.
/// </summary>
public sealed class OwnershipTests
{
    /// <summary>
    /// The notice names Innovayse as the owner and the Hostpanel contributors for the portions they wrote.
    /// </summary>
    [Fact]
    public void Notice_NamesInnovayseAndTheHostpanelContributors()
    {
        var notice = PluginFiles.ReadText("NOTICE");

        notice.Should().Contain("Copyright (c) 2026 Innovayse");
        notice.Should().Contain("Hostpanel contributors");
    }

    /// <summary>The build properties name Innovayse as company, author and copyright holder.</summary>
    [Fact]
    public void BuildProperties_NameInnovayseAsTheOwner()
    {
        var props = PluginFiles.ReadText("Directory.Build.props");

        props.Should().Contain("<Company>Innovayse</Company>");
        props.Should().Contain("<Authors>Innovayse</Authors>");
        props.Should().Contain("<Copyright>Copyright (c) 2026 Innovayse</Copyright>");
    }

    /// <summary>The README names Innovayse as the owner and publisher.</summary>
    [Fact]
    public void Readme_NamesInnovayseAsTheOwnerAndPublisher()
    {
        PluginFiles.ReadText("README.md").Should().Contain("Owned and published by Innovayse");
    }

    /// <summary>The README names the same licence identifier as the manifest, so the two cannot disagree.</summary>
    [Fact]
    public void Readme_NamesTheLicenceOfTheManifest()
    {
        using var manifest = PluginFiles.ParseManifest();
        var licence = manifest.RootElement.GetProperty("license").GetString();

        PluginFiles.ReadText("README.md").Should().Contain($"`{licence}`");
    }

    /// <summary>
    /// The manifest carries the licence of the host the code continues: the AGPL, version 3 or any later version.
    /// </summary>
    [Fact]
    public void Manifest_NamesTheAgplOfTheHost_OrAnyLaterVersion()
    {
        using var manifest = PluginFiles.ParseManifest();

        manifest.RootElement.GetProperty("license").GetString().Should().Be("AGPL-3.0-or-later");
    }

    /// <summary>The licence file is the AGPL, the same as the host the code came from.</summary>
    [Fact]
    public void Licence_IsTheAgpl()
    {
        PluginFiles.ReadText("LICENSE").Should().Contain("GNU AFFERO GENERAL PUBLIC LICENSE");
    }
}
