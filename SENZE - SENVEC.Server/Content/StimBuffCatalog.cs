using System.Text.Json;
using SPTarkov.DI.Annotations;

namespace Senvec.Server.Content;

[Injectable(InjectionType.Singleton)]
public sealed class StimBuffCatalog
{
    private static readonly JsonDocumentOptions Options = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    internal async Task<StimBuffBatch> PrepareAsync(string sourceDirectory, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            return StimBuffBatch.Empty;
        }

        var files = Directory.EnumerateFiles(sourceDirectory, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".jsonc", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
        {
            return StimBuffBatch.Empty;
        }

        var staging = Path.Combine(Path.GetTempPath(), $"senvec-buffs-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        var validFiles = 0;
        var invalidFiles = 0;
        var stimCount = 0;

        foreach (var file in files)
        {
            var text = await File.ReadAllTextAsync(file, cancellationToken);
            if (!TryValidate(text, out var stims))
            {
                invalidFiles++;
                continue;
            }

            var name = $"{validFiles:D4}_{Path.GetFileName(file)}";
            await File.WriteAllTextAsync(Path.Combine(staging, name), text, cancellationToken);
            validFiles++;
            stimCount += stims;
        }

        if (validFiles == 0)
        {
            Directory.Delete(staging, true);
            staging = string.Empty;
        }

        return new StimBuffBatch(staging, validFiles, invalidFiles, stimCount);
    }

    private static bool TryValidate(string text, out int stimCount)
    {
        stimCount = 0;
        try
        {
            using var document = JsonDocument.Parse(text, Options);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var stim in document.RootElement.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(stim.Name)
                    || stim.Value.ValueKind != JsonValueKind.Array
                    || stim.Value.GetArrayLength() == 0)
                {
                    return false;
                }

                foreach (var buff in stim.Value.EnumerateArray())
                {
                    if (buff.ValueKind != JsonValueKind.Object
                        || !buff.TryGetProperty("BuffType", out var buffType)
                        || buffType.ValueKind != JsonValueKind.String
                        || string.IsNullOrWhiteSpace(buffType.GetString()))
                    {
                        return false;
                    }
                }

                stimCount++;
            }

            return stimCount > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

public sealed class StimBuffBatch(
    string stagingDirectory,
    int validFiles,
    int invalidFiles,
    int stimCount) : IDisposable
{
    public static StimBuffBatch Empty { get; } = new(string.Empty, 0, 0, 0);

    public string StagingDirectory { get; } = stagingDirectory;
    public int ValidFiles { get; } = validFiles;
    public int InvalidFiles { get; } = invalidFiles;
    public int StimCount { get; } = stimCount;
    public bool HasBuffs => ValidFiles > 0 && Directory.Exists(StagingDirectory);

    public void Dispose()
    {
        if (Directory.Exists(StagingDirectory))
        {
            try
            {
                Directory.Delete(StagingDirectory, true);
            }
            catch
            {
            }
        }
    }
}
