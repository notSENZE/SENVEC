namespace Senvec.Server.Configuration;

public sealed class SenvecConfig
{
    public bool DebugLogging { get; init; }
    public bool StrictMode { get; init; }
    public bool CheckForUpdates { get; init; } = true;
    public bool EnableCompatibilityRules { get; init; } = true;
    public string UpdateManifestUrl { get; init; } =
        "https://raw.githubusercontent.com/notSENZE/SENVEC/main/SENZE%20-%20SENVEC.Server/version.json";
    public ContentOptions Content { get; init; } = new();
}

public sealed class ContentOptions
{
    public bool Items { get; init; } = true;
    public bool BarbedWire { get; init; } = true;
    public bool Locales { get; init; } = true;
    public bool StimBuffs { get; init; } = true;
}
