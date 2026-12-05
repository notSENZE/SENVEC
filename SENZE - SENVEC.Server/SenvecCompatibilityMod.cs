using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using Senvec.Server.Compat;
using Senvec.Server.Configuration;

namespace Senvec.Server;

[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.PostLoad + 1_000)]
public sealed class SenvecCompatibilityMod(
    ConfigReader configReader,
    CompatibilityService compatibilityService) : IOnLoad
{
    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var paths = new SenvecPaths(Assembly.GetExecutingAssembly());
        var config = await configReader.ReadAsync(paths.ConfigFile, cancellationToken);
        if (config.EnableCompatibilityRules)
        {
            await compatibilityService.LoadAsync(config.DebugLogging, cancellationToken);
        }
    }
}
