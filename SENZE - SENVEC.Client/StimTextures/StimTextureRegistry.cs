using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Senvec.Client.StimTextures;

internal static class StimTextureRegistry
{
    private static readonly Dictionary<string, Texture2D> Textures =
        new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

    internal static int Load(string assemblyPath)
    {
        Release();
        var pluginDirectory = Path.GetDirectoryName(assemblyPath);
        var textureDirectory = string.IsNullOrWhiteSpace(pluginDirectory)
            ? null
            : Path.Combine(pluginDirectory, "textures", "stims");

        if (textureDirectory == null || !Directory.Exists(textureDirectory))
        {
            return 0;
        }

        var skipped = 0;
        foreach (var file in Directory.GetFiles(textureDirectory, "*.png", SearchOption.TopDirectoryOnly))
        {
            var templateId = Path.GetFileNameWithoutExtension(file);
            if (!IsTemplateId(templateId))
            {
                skipped++;
                continue;
            }

            Texture2D texture = null;
            try
            {
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = $"Senvec_Stim_{templateId}",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };

                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(file), false))
                {
                    throw new InvalidDataException("Unity rejected the PNG data.");
                }

                if (Textures.TryGetValue(templateId, out var previous))
                {
                    UnityEngine.Object.Destroy(previous);
                }

                Textures[templateId] = texture;
            }
            catch (Exception ex)
            {
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }

                skipped++;
                SenvecPlugin.Logger.LogWarning($"Stim hand texture '{Path.GetFileName(file)}' was skipped: {ex.Message}");
            }
        }

        if (skipped > 0)
        {
            SenvecPlugin.Logger.LogWarning($"Skipped {skipped} invalid stim hand texture file(s).");
        }

        return Textures.Count;
    }

    internal static bool TryGet(string templateId, out Texture2D texture)
    {
        texture = null;
        return !string.IsNullOrWhiteSpace(templateId)
            && Textures.TryGetValue(templateId, out texture)
            && texture != null;
    }

    internal static void Release()
    {
        foreach (var texture in Textures.Values)
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
            }
        }

        Textures.Clear();
    }

    private static bool IsTemplateId(string value)
    {
        if (value == null || value.Length != 24)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!Uri.IsHexDigit(character))
            {
                return false;
            }
        }

        return true;
    }
}
