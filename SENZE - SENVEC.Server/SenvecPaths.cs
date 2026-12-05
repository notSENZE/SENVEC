using System.Reflection;

namespace Senvec.Server;

internal sealed class SenvecPaths
{
    internal SenvecPaths(Assembly assembly)
    {
        Root = Path.GetDirectoryName(assembly.Location)
            ?? throw new InvalidOperationException("The mod directory could not be resolved.");
    }

    internal string Root { get; }
    internal string ConfigFile => Path.Combine(Root, "config", "config.jsonc");
    internal string Items => Path.Combine(Root, "db", "CustomItems");
    internal string Locales => Path.Combine(Root, "db", "CustomLocales");
    internal string Buffs => Path.Combine(Root, "db", "CustomBuffs");
}
