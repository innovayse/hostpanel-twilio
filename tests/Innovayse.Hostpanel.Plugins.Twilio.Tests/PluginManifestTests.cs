using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Notifications;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Twilio.Application;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest as written in the repository.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), Options)!;
    }

    /// <summary>The manifest declares version 2, an App plugin, and the id the code reads its settings under.</summary>
    [Fact]
    public void Manifest_DeclaresAV2AppPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.App, manifest.Type);
        Assert.Equal(TwilioNotificationPlugin.PluginId, manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The plugin declares the endpoints and notification channel capabilities, the admin test route and the status
    /// callback, and implements the contracts behind them. The callback has no permission and does not stream, and no client route is declared.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheTestRouteAndTheStatusCallback()
    {
        var manifest = Load();

        Assert.Equal(
            new[] { PluginCapabilities.Endpoints, PluginCapabilities.NotificationChannel },
            manifest.Capabilities.ToArray());
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(TwilioNotificationPlugin)));
        Assert.True(typeof(INotificationChannelPlugin).IsAssignableFrom(typeof(TwilioNotificationPlugin)));
        Assert.True(typeof(IPluginStatus).IsAssignableFrom(typeof(TwilioNotificationPlugin)));

        var admin = Assert.Single(manifest.Api.Admin);
        Assert.Equal(PluginRouteMethod.Post, admin.Method);
        Assert.Equal(TwilioNotificationPlugin.TestRoute, admin.Path);

        var callback = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, callback.Method);
        Assert.Equal(TwilioNotificationPlugin.StatusRoute, callback.Path);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.ExternalOrigins);
    }

    /// <summary>
    /// The plugin has one public constructor, the factory one the activator calls. It takes the plugin store, which is
    /// how the host's activator knows to pass the plugin-wide store.
    /// </summary>
    [Fact]
    public void Plugin_ExposesOnlyTheFactoryConstructorToTheActivator()
    {
        var constructor = Assert.Single(typeof(TwilioNotificationPlugin).GetConstructors());

        Assert.DoesNotContain(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(TimeProvider));
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IHttpClientFactory));
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IPluginStore));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(TwilioNotificationPlugin).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version!.Major);
    }

    /// <summary>The entry point names the plugin class.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePlugin()
    {
        var type = typeof(TwilioNotificationPlugin).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(TwilioNotificationPlugin), type);
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(TwilioNotificationPlugin).Assembly.GetName().Version!;

        Assert.Equal(Version.Parse(Load().Version), new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>The auth token is the one secret setting, and the credentials and the operator numbers are required.</summary>
    [Fact]
    public void Manifest_DeclaresTypedSettings()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[TwilioConfigKeys.AuthToken].Type);
        Assert.Single(settings.Values, s => s.Type == PluginSettingType.Secret);
        Assert.True(settings[TwilioConfigKeys.AccountSid].Required);
        Assert.True(settings[TwilioConfigKeys.AuthToken].Required);
        Assert.True(settings[TwilioConfigKeys.OperatorNumbers].Required);
        Assert.Equal(PluginSettingType.Url, settings[TwilioConfigKeys.StatusCallbackUrl].Type);
        Assert.Equal(PluginSettingType.Boolean, settings[TwilioConfigKeys.NotifyClients].Type);
        Assert.Equal("false", settings[TwilioConfigKeys.NotifyClients].Default);
    }

    /// <summary>The template defaults in the manifest are the ones the code falls back to.</summary>
    [Fact]
    public void Manifest_TemplateDefaultsMatchTheCode()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(MessageTemplate.DefaultOperator, settings[TwilioConfigKeys.OperatorTemplate].Default);
        Assert.Equal(MessageTemplate.DefaultClient, settings[TwilioConfigKeys.ClientTemplate].Default);
    }

    /// <summary>The host chooses the events, so the manifest declares no per event switch and no admin address.</summary>
    [Fact]
    public void Manifest_DeclaresNoEventSwitchesAndNoAdminAddress()
    {
        var keys = Load().GetSettings().Select(s => s.Key).ToArray();

        Assert.DoesNotContain(keys, key => key.StartsWith("event_", StringComparison.Ordinal));
        Assert.DoesNotContain("admin_url", keys);
    }

    /// <summary>Every setting key the code reads is declared, and nothing is declared that the code ignores.</summary>
    [Fact]
    public void Manifest_DeclaresExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = TwilioConfigKeys.All.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>English, Russian and Armenian define the same keys, none of them empty.</summary>
    [Fact]
    public void Manifest_DefinesTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(texts.Values, text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>Every label and description of a setting is a text key that exists in the English locale.</summary>
    [Fact]
    public void Manifest_SettingTextsAreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>The icon the manifest names ships beside it and is a square PNG of at least 32 pixels.</summary>
    [Fact]
    public void Manifest_IconIsASquarePngInsideThePackage()
    {
        using var manifest = PluginFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.png", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());

        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, icon!));
        byte[] signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        Assert.Equal(signature, bytes[..signature.Length]);
        var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        Assert.Equal(width, height);
        Assert.True(width >= 32);
    }
}
