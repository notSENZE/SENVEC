using SPTarkov.Server.Core.Models.Spt.Mod;
using SemRange = SemanticVersioning.Range;
using SemVersion = SemanticVersioning.Version;

namespace Senvec.Server;

public sealed record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = SenvecInfo.Guid;
    public string Name { get; init; } = SenvecInfo.Name;
    public string Author { get; init; } = "Senze";
    public List<string>? Contributors { get; init; }
    public SemVersion Version { get; init; } = new(SenvecInfo.Version);
    public SemRange SptVersion { get; init; } = new(">=4.1.6 <4.3.0");
    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemRange>? ModDependencies { get; init; } = new()
    {
        ["com.wtt.commonlib"] = new SemRange(">=3.0.6 <4.0.0"),
        ["com.wtt.contentbackport"] = new SemRange(">=2.0.4 <3.0.0")
    };
    public string? Url { get; init; } = "https://github.com/notSENZE/SENVEC";
    public string License { get; init; } = "All Rights Reserved";
}
