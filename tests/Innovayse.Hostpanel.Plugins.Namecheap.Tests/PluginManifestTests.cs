using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Application;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests;

/// <summary>
/// Tests for <c>plugin.json</c>, read the way the host reads it: the SDK's <see cref="PluginManifest"/> with
/// case-insensitive names and camel case enum names. They pin what an installation relies on: the plugin id, the type,
/// the capabilities that must agree with the interfaces the class implements, and the settings the host maps to the
/// account.
/// </summary>
public sealed partial class PluginManifestTests
{
    /// <summary>The JSON options the host deserialises manifests with.</summary>
    private static readonly JsonSerializerOptions HostJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The locales every manifest text must exist in.</summary>
    private static readonly string[] RequiredLocales = ["en", "ru", "hy"];

    /// <summary>
    /// The settings the host collects and maps onto the account it hands every call. The keys are the ones the built in
    /// provider stored its values under, so a saved account carries over under the same plugin id.
    /// </summary>
    private static readonly string[] ExpectedSettingKeys =
        ["api_username", "api_key", "client_ip", "api_url", "test_mode"];

    /// <summary>Matches a text key: dot separated words with no spaces, such as <c>setting.apiKey</c>.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"\A[a-zA-Z][a-zA-Z0-9]*(\.[a-zA-Z][a-zA-Z0-9]*)+\z")]
    private static partial Regex TextKeyPattern();

    /// <summary>Reads the manifest the way the host does.</summary>
    /// <returns>The parsed manifest.</returns>
    private static PluginManifest ReadManifest()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), HostJsonOptions)!;
    }

    /// <summary>
    /// The id, the type, the owner and the manifest version are the ones the installation is built on.
    /// </summary>
    [Fact]
    public void Manifest_IsAVersion2RegistrarPluginOwnedByInnovayse()
    {
        var manifest = ReadManifest();

        manifest.ManifestVersion.Should().Be(2);
        manifest.Id.Should().Be("namecheap", "stored settings refer to this id");
        manifest.Id.Should().Be(NamecheapRegistrarPlugin.PluginId);
        manifest.Type.Should().Be(PluginType.Registrar);
        manifest.Author.Should().Be("Innovayse");
        manifest.SdkVersion.Should().Be("1.0", "the host accepts exactly this manifest level today");
    }

    /// <summary>The manifest version is the assembly version, so a release cannot ship one without the other.</summary>
    [Fact]
    public void Manifest_VersionEqualsTheAssemblyVersion()
    {
        var manifest = ReadManifest();
        var assemblyVersion = typeof(NamecheapRegistrarPlugin).Assembly.GetName().Version!;

        manifest.Version.Should().Be($"{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}");
    }

    /// <summary>
    /// The entry point names a public type of the plugin assembly that implements the registrar contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsARegistrarPluginInThePluginAssembly()
    {
        var manifest = ReadManifest();

        var entry = typeof(NamecheapRegistrarPlugin).Assembly.GetType(manifest.EntryPoint, throwOnError: false);

        entry.Should().NotBeNull();
        entry!.IsPublic.Should().BeTrue();
        typeof(IRegistrarPlugin).IsAssignableFrom(entry).Should().BeTrue();
        typeof(IRegistrarOperationsPlugin).IsAssignableFrom(entry).Should().BeTrue();
    }

    /// <summary>
    /// The capability list agrees with the code: each capability is listed exactly when its interface is implemented.
    /// </summary>
    [Fact]
    public void Manifest_CapabilitiesAgreeWithTheImplementedInterfaces()
    {
        var plugin = typeof(NamecheapRegistrarPlugin);
        var expected = new Dictionary<string, Type>
        {
            [PluginCapabilities.RegistrarOperations] = typeof(IRegistrarOperationsPlugin),
            [PluginCapabilities.RegistrarEmailForwarding] = typeof(IRegistrarEmailForwardingPlugin),
            [PluginCapabilities.RegistrarDnsManagement] = typeof(IRegistrarDnsManagementPlugin),
            [PluginCapabilities.RegistrarWhois] = typeof(IRegistrarWhoisPlugin),
            [PluginCapabilities.RegistrarDomainList] = typeof(IRegistrarDomainListPlugin),
        };

        ReadManifest().Capabilities.Should().BeEquivalentTo(expected.Keys);
        foreach (var (capability, contract) in expected)
        {
            contract.IsAssignableFrom(plugin).Should().BeTrue($"the plugin lists {capability}");
        }
    }

    /// <summary>The plugin serves no server module: that is for hosting panels.</summary>
    [Fact]
    public void Manifest_ServesNoServerModule()
    {
        ReadManifest().ServerModules.Should().BeEmpty();
    }

    /// <summary>
    /// The settings are the ones the host maps onto the account, typed, with the key and the user required and the key
    /// secret.
    /// </summary>
    [Fact]
    public void Settings_AreTheAccountSettings()
    {
        var manifest = ReadManifest();
        var settings = manifest.GetSettings().ToDictionary(setting => setting.Key);

        manifest.Fields.Should().BeEmpty();
        settings.Keys.Should().BeEquivalentTo(ExpectedSettingKeys);
        settings["api_key"].Type.Should().Be(PluginSettingType.Secret);
        settings["api_key"].Required.Should().BeTrue();
        settings["api_username"].Required.Should().BeTrue();
        settings["client_ip"].Required.Should().BeTrue();
        settings["api_url"].Type.Should().Be(PluginSettingType.Url);
        settings["api_url"].Required.Should().BeFalse();
        settings["test_mode"].Type.Should().Be(PluginSettingType.Boolean);
        settings["test_mode"].Default.Should().Be(
            "false",
            "the live API is the default and the sandbox is chosen on purpose");
    }

    /// <summary>
    /// The settings declare which member of the connection each one fills, so the host builds the connection from them
    /// whatever they are called.
    /// </summary>
    [Fact]
    public void Settings_DeclareTheConnectionRoleOfEverySetting()
    {
        var roles = ReadManifest().GetSettings()
            .ToDictionary(setting => setting.Key, setting => setting.ConnectionRole);

        roles.Should().Equal(new Dictionary<string, RegistrarConnectionRole?>
        {
            ["api_username"] = RegistrarConnectionRole.AccountName,
            ["api_key"] = RegistrarConnectionRole.ApiKey,
            ["client_ip"] = RegistrarConnectionRole.ClientIp,
            ["api_url"] = RegistrarConnectionRole.ApiUrl,
            ["test_mode"] = RegistrarConnectionRole.TestMode,
        });
    }

    /// <summary>English, Russian and Armenian define the same keys.</summary>
    [Fact]
    public void Locales_DefineTheSameKeysInEveryLanguage()
    {
        var locales = ReadManifest().Locales;

        locales.Keys.Should().BeEquivalentTo(RequiredLocales);
        foreach (var locale in RequiredLocales)
        {
            locales[locale].Keys.Should().BeEquivalentTo(locales["en"].Keys, $"{locale} must mirror en");
            locales[locale].Values.Should().OnlyContain(text => !string.IsNullOrWhiteSpace(text));
        }
    }

    /// <summary>Every label and description that is written as a key exists in the English locale.</summary>
    [Fact]
    public void Settings_TextKeysExistInTheEnglishLocale()
    {
        var manifest = ReadManifest();
        var english = manifest.Locales["en"];

        foreach (var setting in manifest.GetSettings())
        {
            foreach (var text in new[] { setting.Label, setting.Description })
            {
                if (text is not null && TextKeyPattern().IsMatch(text))
                {
                    english.Should().ContainKey(text);
                }
            }
        }
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = PluginFiles.ParseManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        icon.Should().Be("assets/icon.svg");
        manifest.RootElement.GetProperty("color").GetString().Should().MatchRegex("^#[0-9a-fA-F]{6}$");

        var path = PluginFiles.FileOf(icon!);
        File.Exists(path).Should().BeTrue("The icon named by plugin.json must exist in the repository.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = System.Xml.Linq.XDocument.Load(path).Root!;
        root.Name.LocalName.Should().Be("svg");
        root.Name.NamespaceName.Should().Be("http://www.w3.org/2000/svg");

        var forbidden = new[]
        {
            "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            forbidden.Should().NotContain(element.Name.LocalName);

            foreach (var attribute in element.Attributes())
            {
                attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase).Should()
                    .BeFalse($"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    attribute.Value.Should().StartWith("#");
                }

                var isNamespaceDeclaration = attribute.Name.LocalName == "xmlns"
                    || attribute.Name.NamespaceName == "http://www.w3.org/2000/xmlns/";
                if (!isNamespaceDeclaration)
                {
                    attribute.Value.ToLowerInvariant().Should().NotContain("javascript:");
                    attribute.Value.ToLowerInvariant().Should().NotContain("http:");
                    attribute.Value.ToLowerInvariant().Should().NotContain("https:");
                    attribute.Value.ToLowerInvariant().Should().NotContain("data:");
                }
            }
        }
    }
}
