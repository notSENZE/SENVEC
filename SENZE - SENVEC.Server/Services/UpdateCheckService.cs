using System.Net.Http.Headers;
using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SemRange = SemanticVersioning.Range;
using SemVersion = SemanticVersioning.Version;

namespace Senvec.Server.Services;

[Injectable(InjectionType.Singleton)]
public sealed class UpdateCheckService(ISptLogger<UpdateCheckService> logger)
{
    private static readonly HttpClient HttpClient = CreateHttpClient();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public async Task CheckAsync(string manifestUrl, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(manifestUrl, UriKind.Absolute, out var manifestUri)
            || (manifestUri.Scheme != Uri.UriSchemeHttps && manifestUri.Scheme != Uri.UriSchemeHttp))
        {
            logger.Warning($"{SenvecInfo.LogPrefix} update manifest URL is invalid; update check skipped.");
            return;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            var json = await HttpClient.GetStringAsync(manifestUri, timeout.Token);
            var manifest = JsonSerializer.Deserialize<VersionManifest>(json, JsonOptions);
            var installedVersion = new SemVersion(SenvecInfo.Version);
            var sptAssemblyVersion = typeof(IOnLoad).Assembly.GetName().Version;
            if (manifest?.Releases == null || sptAssemblyVersion == null)
            {
                return;
            }

            var installedSptVersion = new SemVersion(
                sptAssemblyVersion.Major,
                sptAssemblyVersion.Minor,
                sptAssemblyVersion.Build);
            var latest = manifest.Releases
                .Select(ParseRelease)
                .Where(release => release != null && release.SptRange.IsSatisfied(installedSptVersion))
                .OrderByDescending(release => release!.Version)
                .FirstOrDefault();

            if (latest != null && latest.Version > installedVersion)
            {
                logger.Warning(
                    $"{SenvecInfo.LogPrefix} A new version is available!\n"
                    + $"Installed: {installedVersion}\n"
                    + $"Latest compatible version: {latest.Version}\n"
                    + $"Download: {latest.DownloadUrl}");
            }
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }
        catch (JsonException)
        {
        }
        catch (ArgumentException)
        {
        }
    }

    private static ParsedRelease? ParseRelease(VersionRelease release)
    {
        if (!SemVersion.TryParse(release.Version, out var version)
            || !SemRange.TryParse(release.SptVersion, out var sptRange)
            || !Uri.TryCreate(release.DownloadUrl, UriKind.Absolute, out _))
        {
            return null;
        }

        return new ParsedRelease(version, sptRange, release.DownloadUrl);
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("SENVEC", SenvecInfo.Version));
        return client;
    }

    private sealed class VersionManifest
    {
        public List<VersionRelease>? Releases { get; set; }
    }

    private sealed class VersionRelease
    {
        public string Version { get; set; } = string.Empty;
        public string SptVersion { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
    }

    private sealed record ParsedRelease(
        SemVersion Version,
        SemRange SptRange,
        string DownloadUrl);
}
