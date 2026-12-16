using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Renders an Altered look on the Hallucination, grafted as HallucinationVisualsClone does in game, in a throwaway
// scene. The editor's scenes are put back from disk afterwards, so they must hold no unsaved change.
public static class HallucinationLookPreview
{
    private static readonly float[] Distances = { 2f, 5f, 10f };
    // Twice the pixels of a Photo (1280×720), same frame: the look reads in more detail.
    private const int Width = 1920;
    private const int Height = 1080;
    private const float FieldOfView = 60f; // PhotoLens.StartingFieldOfView

    // PhotoRender.LensRig's light.
    private const float LightIntensity = 2f;
    private const float LightRange = 20f;

    // LensStare.AlteredBody's: the player's own texture and colour, which the look may keep.
    private static readonly int AlbedoTexture = Shader.PropertyToID("_AlbedoTexture");
    private static readonly int AlbedoColor = Shader.PropertyToID("_AlbedoColor");
    private static readonly int[] AlbedoPlacement =
    {
        Shader.PropertyToID("_TilingX"), Shader.PropertyToID("_TilingY"),
        Shader.PropertyToID("_OffsetX"), Shader.PropertyToID("_OffsetY")
    };

    public static string Render(string output, string look = "Altered Look - Shadow", string level = "Level - Manor")
    {
        var lookMaterial = LoadAsset<Material>(look);
        var levelAsset = LoadAsset<Level>(level);
        if (!lookMaterial) return $"no material named {look}";
        if (!levelAsset) return $"no Level named {level}";
        var hallucinationPrefab = LoadAsset<GameObject>("MyDroid");
        var playerPrefab = LoadAsset<GameObject>("PlayerAvatar");

        var dirty = Enumerable.Range(0, EditorSceneManager.sceneCount).Select(EditorSceneManager.GetSceneAt)
            .Where(scene => scene.isDirty || scene.path == "").Select(scene => scene.name).ToList();
        if (dirty.Count > 0) return $"save or close the unsaved scenes first: {string.Join(", ", dirty)}";

        var setup = EditorSceneManager.GetSceneManagerSetup();
        var written = new List<string>();
        var floorMaterial = new Material(Shader.Find("Standard")) { color = Color.grey };
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LightLikeLevel(levelAsset);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;

            var hallucination = Object.Instantiate(hallucinationPrefab);
            var rig = Graft(hallucination.transform, playerPrefab.transform);
            Alter(rig, lookMaterial);

            var eyeHeight = playerPrefab.transform.Find("Local Camera").localPosition.y;
            var body = rig.GetComponentsInChildren<Renderer>().Select(r => r.bounds)
                .Aggregate((all, bounds) => { all.Encapsulate(bounds); return all; });
            Directory.CreateDirectory(output);
            foreach (var distance in Distances)
            {
                var file = Path.Combine(output, $"{look} - {distance}m.png");
                File.WriteAllBytes(file, Shoot(new Vector3(0f, eyeHeight, distance), body.center, levelAsset.FogColor));
                written.Add(file);
            }
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(setup);
            Object.DestroyImmediate(floorMaterial);
        }

        return string.Join("\n", written);
    }

    private static T LoadAsset<T>(string name) where T : Object
    {
        return AssetDatabase.FindAssets($"t:{typeof(T).Name} {name}")
            .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
            .FirstOrDefault(asset => asset && asset.name == name);
    }

    // The level's own ambient colour and fog, as EnvironmentDirector sets them outside any room override while the
    // player's flashlight is on (off, the ambient drifts to AmbientColorAdaptation), and the game scene's sky: none,
    // so reflections are black.
    private static void LightLikeLevel(Level level)
    {
        RenderSettings.skybox = null;
        RenderSettings.reflectionIntensity = 0f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = level.AmbientColor;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = level.FogColor;
        RenderSettings.fogStartDistance = level.FogStartDistance;
        RenderSettings.fogEndDistance = level.FogEndDistance;
    }

    // HallucinationVisualsClone's graft, from the player prefab instead of a live player. It strips the clones'
    // scripts, which would throw in game; they do not run in edit mode, so they are left on.
    private static Transform Graft(Transform hallucination, Transform player)
    {
        var cube = Find(hallucination, "Cube");
        // The prefab leaves the Cube, whose origin is at the feet, some 30 m from its root.
        hallucination.position -= cube.position;
        Object.DestroyImmediate(cube.Find("[RIG]").gameObject);
        var rig = Attach(player.Find("Player Visuals/[RIG]"), cube, "[RIG]");

        var flashlight = Attach(player.Find("Flashlight"), Find(rig, "Flashlight Target Client"), "Flashlight");
        foreach (var mesh in flashlight.GetComponentsInChildren<MeshRenderer>(true)) mesh.enabled = true;
        // The spotlight and its Halo, a Behaviour Unity does not expose as a type.
        foreach (var glow in flashlight.GetComponentsInChildren<Behaviour>(true).Where(b => b is Light || b.GetType().Name == "Halo"))
        {
            glow.enabled = false;
        }

        var mapTool = Attach(player.Find("Map Tool"), Find(rig, "Map Tool Target Client"), "Map Tool");
        foreach (var r in mapTool.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        Find(mapTool, "Visuals").gameObject.SetActive(true);
        var hide = Find(mapTool, "Hide");
        hide.localRotation = Quaternion.identity;
        hide.localScale = Vector3.one;
        return rig;
    }

    private static Transform Attach(Transform source, Transform parent, string name)
    {
        var clone = Object.Instantiate(source.gameObject, parent).transform;
        clone.name = name;
        clone.localPosition = Vector3.zero;
        clone.localRotation = Quaternion.identity;
        clone.localScale = Vector3.one;
        clone.gameObject.SetActive(true);
        return clone;
    }

    private static Transform Find(Transform root, string name)
    {
        return root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
    }

    // LensStare.AlteredBody's swap. Particles would turn into solid quads under the look.
    private static void Alter(Transform rig, Material look)
    {
        var eyes = new[] { Find(rig, "code_eye_left"), Find(rig, "code_eye_right") };
        var mapTool = Find(rig, "Map Tool");
        var body = rig.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer or SkinnedMeshRenderer &&
            !eyes.Any(r.transform.IsChildOf) && !r.transform.IsChildOf(mapTool));
        foreach (var renderer in body)
        {
            var own = renderer.sharedMaterials.FirstOrDefault(m => m);
            var block = new MaterialPropertyBlock();
            if (own && own.HasProperty(AlbedoTexture) && own.GetTexture(AlbedoTexture))
            {
                block.SetTexture(AlbedoTexture, own.GetTexture(AlbedoTexture));
            }

            if (own && own.HasProperty(AlbedoColor)) block.SetColor(AlbedoColor, own.GetColor(AlbedoColor));
            foreach (var id in AlbedoPlacement.Where(id => own && own.HasProperty(id))) block.SetFloat(id, own.GetFloat(id));
            renderer.sharedMaterials = Enumerable.Repeat(look, renderer.sharedMaterials.Length).ToArray();
            renderer.SetPropertyBlock(block);
        }
    }

    private static byte[] Shoot(Vector3 position, Vector3 aim, Color background)
    {
        var lens = new GameObject("Lens");
        var target = RenderTexture.GetTemporary(Width, Height, 24);
        var previous = RenderTexture.active;
        try
        {
            lens.transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim - position));
            var light = lens.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = LightRange;
            light.intensity = LightIntensity;
            light.renderMode = LightRenderMode.ForcePixel;

            var camera = lens.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = FieldOfView;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.targetTexture = target;
            camera.Render();

            RenderTexture.active = target;
            var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            pixels.Apply();
            var png = pixels.EncodeToPNG();
            Object.DestroyImmediate(pixels);
            return png;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(lens);
        }
    }
}
