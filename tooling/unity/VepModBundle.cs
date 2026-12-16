using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class VepModBundle
{
    // Lists, per asset of vepmod_prefabs, the missing scripts and the object references that point to nothing.
    public static string Check()
    {
        var lines = new List<string>();
        foreach (var path in AssetDatabase.GetAssetPathsFromAssetBundle("vepmod_prefabs"))
        {
            int missingScripts = 0, brokenRefs = 0;
            var broken = new List<string>();
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj == null) continue;
                if (obj is GameObject go) missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                var so = new SerializedObject(obj);
                var it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (it.objectReferenceValue == null && it.objectReferenceInstanceIDValue != 0)
                    {
                        brokenRefs++;
                        if (broken.Count < 12) broken.Add(obj.name + "." + it.propertyPath);
                    }
                }
            }
            lines.Add($"{path}: missingScripts={missingScripts} brokenRefs={brokenRefs} {string.Join(", ", broken)}");
        }
        lines.Add("pipeline=" + (UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline == null ? "built-in" : UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.name));
        return string.Join("\n", lines);
    }

    // Builds vepmod_prefabs alone, as the AssetBundle Browser's one-bundle build does, into a scratch folder,
    // then copies the bundle file to the output path.
    public static string Build(string output)
    {
        var scratch = Path.Combine(Path.GetTempPath(), "vepmod_bundle_build");
        if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        Directory.CreateDirectory(scratch);
        var build = new AssetBundleBuild
        {
            assetBundleName = "vepmod_prefabs",
            assetNames = AssetDatabase.GetAssetPathsFromAssetBundle("vepmod_prefabs"),
        };
        var manifest = BuildPipeline.BuildAssetBundles(scratch, new[] { build }, BuildAssetBundleOptions.None, BuildTarget.StandaloneWindows64);
        if (manifest == null) return "build failed (see console)";
        var built = Path.Combine(scratch, "vepmod_prefabs");
        File.Copy(built, output, true);
        return $"built {new FileInfo(output).Length} bytes, {build.assetNames.Length} assets: {string.Join(", ", build.assetNames.Select(Path.GetFileName))}";
    }
}
