using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using VepMod.VepFramework;

namespace VepMod.Enemies.Whispral;

public static class HallucinationPrefabLoader
{
    private const string BundleFileName = "vepmod_prefabs";
    private const string PrefabName = "MyDroid";
    private const string EmbeddedBundleResourceName = "VepMod.Resources.vepmod_prefabs";
    private const string WhisperSoundPrefix = "Whisper";
    private const string AlteredLookPrefix = "Altered Look - ";
    private static readonly VepLogger LOG = VepLogger.Create(nameof(HallucinationPrefabLoader));

    private static AssetBundle? _bundle;

    public static GameObject? Prefab { get; private set; }

    /// <summary>Empty until the bundle has loaded, and in a bundle built without them.</summary>
    public static AudioClip[] WhisperSounds { get; private set; } = Array.Empty<AudioClip>();

    /// <summary>
    ///     The candidates for the altered look, ordered by name. Empty until the bundle has loaded, and in a bundle built
    ///     without them.
    /// </summary>
    public static Material[] AlteredLooks { get; private set; } = Array.Empty<Material>();

    public static bool IsAvailable => Prefab != null;

    public static bool IsLoading { get; private set; }

    /// <summary>
    ///     True once loading has ended, successfully or not.
    /// </summary>
    public static bool LoadCompleted { get; private set; }

    public static IEnumerator PreloadAsync(Action<bool>? onComplete = null)
    {
        if (LoadCompleted || IsLoading)
        {
            onComplete?.Invoke(IsAvailable);
            yield break;
        }

        IsLoading = true;
        LOG.Debug("Starting async preload of Hallucination prefab...");

        var embeddedLoaded = false;
        using (var stream = typeof(HallucinationPrefabLoader).Assembly.GetManifestResourceStream(EmbeddedBundleResourceName))
        {
            if (stream != null)
            {
                LOG.Debug("Found embedded AssetBundle resource, loading from DLL...");
                byte[] bytes;
                using (var ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    bytes = ms.ToArray();
                }

                var bundleRequest = AssetBundle.LoadFromMemoryAsync(bytes);
                yield return bundleRequest;

                _bundle = bundleRequest.assetBundle;
                if (_bundle != null)
                {
                    LOG.Debug("AssetBundle loaded successfully from embedded resource");
                    embeddedLoaded = true;
                }
                else
                {
                    LOG.Warning("Failed to load AssetBundle from embedded resource, falling back to file...");
                }
            }
            else
            {
                LOG.Debug("No embedded AssetBundle found, falling back to file...");
            }
        }

        if (!embeddedLoaded)
        {
            var bundlePath = FindBundlePath();
            if (string.IsNullOrEmpty(bundlePath))
            {
                LOG.Warning("VepMod AssetBundle not found - Hallucinations disabled");
                FinishLoading(false, onComplete);
                yield break;
            }

            var bundleRequest = AssetBundle.LoadFromFileAsync(bundlePath);
            yield return bundleRequest;

            _bundle = bundleRequest.assetBundle;
            if (_bundle == null)
            {
                LOG.Error($"Failed to load AssetBundle from {bundlePath}");
                FinishLoading(false, onComplete);
                yield break;
            }

            LOG.Debug($"AssetBundle loaded from file: {bundlePath}");
        }

        // Both branches above set _bundle or yield break: the compiler loses that across the yields.
        var soundsRequest = _bundle!.LoadAllAssetsAsync<AudioClip>();
        yield return soundsRequest;

        var whisperSounds = new List<AudioClip>();
        foreach (var asset in soundsRequest.allAssets)
        {
            if (asset is AudioClip clip && clip.name.StartsWith(WhisperSoundPrefix)) whisperSounds.Add(clip);
        }

        WhisperSounds = whisperSounds.ToArray();
        LOG.Info($"{WhisperSounds.Length} Whisper sounds loaded from the bundle");

        // The bundle holds other materials, those of the prefab.
        var looksRequest = _bundle.LoadAllAssetsAsync<Material>();
        yield return looksRequest;

        AlteredLooks = looksRequest.allAssets.OfType<Material>()
            .Where(look => look.name.StartsWith(AlteredLookPrefix, StringComparison.Ordinal))
            .OrderBy(look => look.name, StringComparer.Ordinal)
            .ToArray();
        if (AlteredLooks.Length == 0)
        {
            LOG.Warning("No altered look in the bundle: Hallucinations keep their usual body on Photos");
        }
        else
        {
            LOG.Debug($"{AlteredLooks.Length} altered looks loaded from the bundle: " +
                      string.Join(", ", AlteredLooks.Select(look => look.name)));
        }

        var assetRequest = _bundle.LoadAssetAsync<GameObject>(PrefabName);
        yield return assetRequest;

        if (assetRequest.asset != null)
        {
            Prefab = assetRequest.asset as GameObject;
            LOG.Info("Hallucination prefab loaded directly from bundle");
            FinishLoading(true, onComplete);
            yield break;
        }

        var allAssetNames = _bundle.GetAllAssetNames();
        LOG.Debug($"Bundle contains {allAssetNames.Length} assets");

        foreach (var assetName in allAssetNames)
        {
            if (assetName.ToLower().Contains(PrefabName.ToLower()) && assetName.EndsWith(".prefab"))
            {
                var prefabRequest = _bundle.LoadAssetAsync<GameObject>(assetName);
                yield return prefabRequest;

                if (prefabRequest.asset != null)
                {
                    Prefab = prefabRequest.asset as GameObject;
                    LOG.Info($"Hallucination prefab loaded from: {assetName}");
                    FinishLoading(true, onComplete);
                    yield break;
                }
            }
        }

        LOG.Error("Failed to load Hallucination prefab from bundle - all methods exhausted");
        FinishLoading(false, onComplete);
    }

    private static void FinishLoading(bool success, Action<bool>? onComplete)
    {
        IsLoading = false;
        LoadCompleted = true;
        onComplete?.Invoke(success);
    }

    private static string? FindBundlePath()
    {
        var assemblyLocation = Assembly.GetExecutingAssembly().Location;
        if (!string.IsNullOrEmpty(assemblyLocation))
        {
            var assemblyDir = Path.GetDirectoryName(assemblyLocation);
            if (!string.IsNullOrEmpty(assemblyDir))
            {
                var pluginsDir = Path.GetDirectoryName(assemblyDir);
                if (pluginsDir != null && Directory.Exists(pluginsDir))
                {
                    var files = Directory.GetFiles(pluginsDir, BundleFileName, SearchOption.AllDirectories);
                    if (files.Length > 0) return files[0];
                }

                var localFiles = Directory.GetFiles(assemblyDir, BundleFileName, SearchOption.AllDirectories);
                if (localFiles.Length > 0) return localFiles[0];
            }
        }

        var bepInExPath = Path.Combine(Application.dataPath, "..", "BepInEx", "plugins");
        if (Directory.Exists(bepInExPath))
        {
            var files = Directory.GetFiles(bepInExPath, BundleFileName, SearchOption.AllDirectories);
            if (files.Length > 0) return files[0];
        }

        var parentPath = Path.Combine(Application.dataPath, "..");
        if (Directory.Exists(parentPath))
        {
            var allFiles = Directory.GetFiles(parentPath, BundleFileName, SearchOption.AllDirectories);
            if (allFiles.Length > 0) return allFiles[0];
        }

        return null;
    }
}
