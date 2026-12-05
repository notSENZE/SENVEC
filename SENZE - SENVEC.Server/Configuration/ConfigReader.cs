using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Utils;

namespace Senvec.Server.Configuration;

[Injectable(InjectionType.Singleton)]
public sealed class ConfigReader(ISptLogger<ConfigReader> logger)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public async Task<SenvecConfig> ReadAsync(string file, CancellationToken cancellationToken)
    {
        if (!File.Exists(file))
        {
            logger.Warning($"{SenvecInfo.LogPrefix} config/config.jsonc was not found; defaults are active.");
            return new SenvecConfig();
        }

        try
        {
            var json = await File.ReadAllTextAsync(file, cancellationToken);
            return JsonSerializer.Deserialize<SenvecConfig>(json, Options) ?? new SenvecConfig();
        }
        catch (JsonException ex)
        {
            logger.Error($"{SenvecInfo.LogPrefix} config/config.jsonc is invalid: {ex.Message}");
            return new SenvecConfig();
        }
    }
}
