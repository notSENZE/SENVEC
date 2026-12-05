using System.Reflection;
using Senvec.Server.Configuration;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Utils;

namespace Senvec.Server.Content;

[Injectable(InjectionType.Singleton)]
public sealed class ContentCoordinator(
    WTTServerCommonLib.WTTServerCommonLib commonLib,
    ItemCatalog itemCatalog,
    StimBuffCatalog stimBuffCatalog,
    ISptLogger<ContentCoordinator> logger)
{
    internal async Task<ContentSummary> RegisterAsync(
        Assembly assembly,
        SenvecPaths paths,
        SenvecConfig config,
        CancellationToken cancellationToken)
    {
        var contentOptions = config.Content ?? new ContentOptions();
        var summary = new ContentSummary();

        if (contentOptions.Items)
        {
            using var items = await itemCatalog.PrepareAsync(paths.Items, cancellationToken);
            summary.Items = items.Included;
            summary.SkippedItems = items.DependencySkips + items.Invalid;

            if (items.DependencySkips > 0)
            {
                var bases = string.Join(", ", items.MissingBaseTemplates.Take(6));
                var suffix = items.MissingBaseTemplates.Count > 6 ? ", ..." : string.Empty;
                logger.Warning(
                    $"{SenvecInfo.LogPrefix} skipped {items.DependencySkips} item definition(s) because their base templates are unavailable ({bases}{suffix}).");
            }

            if (items.Invalid > 0)
            {
                logger.Warning($"{SenvecInfo.LogPrefix} skipped {items.Invalid} invalid or duplicate item definition(s).");
            }

            if (items.HasItems)
            {
                await commonLib.CustomItemServiceExtended.CreateCustomItems(assembly, items.StagingDirectory);
            }
        }

        if (contentOptions.Locales && HasJson(paths.Locales))
        {
            await commonLib.CustomLocaleService.CreateCustomLocales(assembly, paths.Locales);
            summary.LocaleFiles = CountJson(paths.Locales);
        }

        if (contentOptions.StimBuffs)
        {
            using var buffs = await stimBuffCatalog.PrepareAsync(paths.Buffs, cancellationToken);
            summary.StimBuffs = buffs.StimCount;
            summary.SkippedBuffFiles = buffs.InvalidFiles;

            if (buffs.InvalidFiles > 0)
            {
                logger.Warning($"{SenvecInfo.LogPrefix} skipped {buffs.InvalidFiles} invalid stim buff file(s).");
            }

            if (buffs.HasBuffs)
            {
                await commonLib.CustomBuffService.CreateCustomBuffs(assembly, buffs.StagingDirectory);
            }
        }

        return summary;
    }

    private static bool HasJson(string directory) => CountJson(directory) > 0;

    private static int CountJson(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return 0;
        }

        return Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories)
            .Count(file => file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".jsonc", StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class ContentSummary
{
    public int Items { get; set; }
    public int SkippedItems { get; set; }
    public int LocaleFiles { get; set; }
    public int StimBuffs { get; set; }
    public int SkippedBuffFiles { get; set; }
}
