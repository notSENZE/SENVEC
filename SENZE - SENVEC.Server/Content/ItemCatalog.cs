using System.Text.Json;
using System.Text.Json.Nodes;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Senvec.Server.Content;

[Injectable(InjectionType.Singleton)]
public sealed class ItemCatalog(TemplateTable templates)
{
    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    internal async Task<ItemBatch> PrepareAsync(string sourceDirectory, CancellationToken cancellationToken)
    {
        var files = FindJson(sourceDirectory);
        if (files.Count == 0)
        {
            return ItemBatch.Empty;
        }

        var sources = new List<ItemSource>();
        var invalid = 0;

        foreach (var file in files)
        {
            try
            {
                var text = await File.ReadAllTextAsync(file, cancellationToken);
                var root = JsonNode.Parse(text, documentOptions: ReadOptions) as JsonObject;
                if (root is null)
                {
                    invalid++;
                    continue;
                }

                sources.Add(new ItemSource(file, root));
            }
            catch (JsonException)
            {
                invalid++;
            }
        }

        var definitions = IndexDefinitions(sources, ref invalid);
        var resolvable = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var missingBaseTemplates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var staging = Path.Combine(Path.GetTempPath(), $"senvec-items-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);

        var included = 0;
        var dependencySkips = 0;
        var fileIndex = 0;

        var pending = sources
            .SelectMany(source => source.Root
                .Where(pair => pair.Value is JsonObject
                    && definitions.TryGetValue(pair.Key, out var definition)
                    && definition.SourceFile.Equals(source.File, StringComparison.OrdinalIgnoreCase))
                .Select(pair => new PendingItem(
                    pair.Key,
                    source.File,
                    (JsonObject)pair.Value!,
                    DependencyDepth(pair.Key, definitions, new HashSet<string>(StringComparer.OrdinalIgnoreCase)))))
            .OrderBy(item => item.Depth)
            .ThenBy(item => item.TemplateId, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var pendingItem in pending)
        {
            if (!CanResolve(
                    pendingItem.TemplateId,
                    definitions,
                    resolvable,
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)))
            {
                dependencySkips++;
                var baseTpl = ReadString(pendingItem.Item["itemTplToClone"]);
                if (!string.IsNullOrWhiteSpace(baseTpl))
                {
                    missingBaseTemplates.Add(baseTpl);
                }
                continue;
            }

            var item = (JsonObject)pendingItem.Item.DeepClone();

            var output = new JsonObject { [pendingItem.TemplateId] = item };
            var name = $"{fileIndex++:D4}_{pendingItem.TemplateId}.json";
            await File.WriteAllTextAsync(
                Path.Combine(staging, name),
                output.ToJsonString(WriteOptions),
                cancellationToken);
            included++;
        }

        if (included == 0)
        {
            Directory.Delete(staging, true);
            staging = string.Empty;
        }

        return new ItemBatch(
            staging,
            included,
            dependencySkips,
            invalid,
            missingBaseTemplates.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private Dictionary<string, ItemDefinition> IndexDefinitions(IEnumerable<ItemSource> sources, ref int invalid)
    {
        var result = new Dictionary<string, ItemDefinition>(StringComparer.OrdinalIgnoreCase);

        foreach (var source in sources)
        {
            foreach (var pair in source.Root)
            {
                if (pair.Value is not JsonObject item)
                {
                    invalid++;
                    continue;
                }

                var baseTpl = ReadString(item["itemTplToClone"]);
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(baseTpl))
                {
                    invalid++;
                    continue;
                }

                var candidate = new ItemDefinition(baseTpl, source.File);
                if (!result.TryGetValue(pair.Key, out var existing))
                {
                    result.Add(pair.Key, candidate);
                }
                else if (IsGeneratedDefinition(source.File) && !IsGeneratedDefinition(existing.SourceFile))
                {
                    result[pair.Key] = candidate;
                }
            }
        }

        return result;
    }

    private bool CanResolve(
        string itemTpl,
        IReadOnlyDictionary<string, ItemDefinition> definitions,
        IDictionary<string, bool> cache,
        ISet<string> chain)
    {
        if (cache.TryGetValue(itemTpl, out var known))
        {
            return known;
        }

        if (!definitions.TryGetValue(itemTpl, out var definition) || !chain.Add(itemTpl))
        {
            cache[itemTpl] = false;
            return false;
        }

        var baseTpl = definition.BaseTpl;
        var resolved = !MongoId.IsValidMongoId(baseTpl)
            || templates.Items.ContainsKey(new MongoId(baseTpl))
            || definitions.ContainsKey(baseTpl) && CanResolve(baseTpl, definitions, cache, chain);

        chain.Remove(itemTpl);
        cache[itemTpl] = resolved;
        return resolved;
    }

    private static int DependencyDepth(
        string itemTpl,
        IReadOnlyDictionary<string, ItemDefinition> definitions,
        ISet<string> chain)
    {
        if (!definitions.TryGetValue(itemTpl, out var definition)
            || !definitions.ContainsKey(definition.BaseTpl)
            || !chain.Add(itemTpl))
        {
            return 0;
        }

        var depth = 1 + DependencyDepth(definition.BaseTpl, definitions, chain);
        chain.Remove(itemTpl);
        return depth;
    }

    private static IReadOnlyList<string> FindJson(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".jsonc", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string ReadString(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue(out string? text)
            ? text?.Trim() ?? string.Empty
            : string.Empty;
    }

    private static bool IsGeneratedDefinition(string file)
    {
        var directory = Path.GetDirectoryName(file);
        return directory != null
               && Path.GetFileName(directory).Equals("generated", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record ItemSource(string File, JsonObject Root);
    private sealed record ItemDefinition(string BaseTpl, string SourceFile);
    private sealed record PendingItem(
        string TemplateId,
        string SourceFile,
        JsonObject Item,
        int Depth);
}

public sealed class ItemBatch(
    string stagingDirectory,
    int included,
    int dependencySkips,
    int invalid,
    IReadOnlyList<string> missingBaseTemplates) : IDisposable
{
    public static ItemBatch Empty { get; } = new(string.Empty, 0, 0, 0, []);

    public string StagingDirectory { get; } = stagingDirectory;
    public int Included { get; } = included;
    public int DependencySkips { get; } = dependencySkips;
    public int Invalid { get; } = invalid;
    public IReadOnlyList<string> MissingBaseTemplates { get; } = missingBaseTemplates;
    public bool HasItems => Included > 0 && Directory.Exists(StagingDirectory);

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
