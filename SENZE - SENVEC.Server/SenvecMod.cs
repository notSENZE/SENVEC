using System.Reflection;
using Senvec.Server.Configuration;
using Senvec.Server.Content;
using Senvec.Server.Services;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Utils;

namespace Senvec.Server;

[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.Preload + 20)]
public sealed class SenvecMod(
    ConfigReader configReader,
    ContentCoordinator contentCoordinator,
    UpdateCheckService updateCheckService,
    ISptLogger<SenvecMod> logger) : IOnLoad
{
    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var paths = new SenvecPaths(assembly);
        var config = await configReader.ReadAsync(paths.ConfigFile, cancellationToken);
        if (config.CheckForUpdates)
        {
            await updateCheckService.CheckAsync(config.UpdateManifestUrl, cancellationToken);
        }

        try
        {
            var content = await contentCoordinator.RegisterAsync(
                assembly,
                paths,
                config,
                cancellationToken);

            logger.Success(
                $"{SenvecInfo.LogPrefix} {SenvecInfo.Version} loaded.");

            if (config.DebugLogging)
            {
                logger.Info(
                    $"{SenvecInfo.LogPrefix} items={content.Items}, locales={content.LocaleFiles}, stimBuffs={content.StimBuffs}, skippedItems={content.SkippedItems}, "
                    + $"skippedBuffFiles={content.SkippedBuffFiles}, root={paths.Root}");
            }

        }
        catch (Exception ex)
        {
            logger.Error($"{SenvecInfo.LogPrefix} loading failed: {ex.Message}");
            if (config.StrictMode)
            {
                throw;
            }
        }
    }
}
