using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using VepMod.Enemies.Whispral;
using VepMod.VepFramework;
using Object = UnityEngine.Object;

namespace VepMod.Photography;

/// <summary>
///     Renders what a lens faces. Each change the render makes to the level is a disposable: leaving
///     <see cref="Render" />, even by an exception, undoes them all before the frame ends.
/// </summary>
internal static class PhotoRender
{
    // Chosen in game: some three times the pixels of the game's own render at its base setting, 752 x 423.
    private const int Width = 1280; // px
    private const int Height = 720; // px

    private const float LightIntensity = 2f;
    private const float LightRange = 20f; // m, the light of the game's own flash

    // Around the eyes of the Hallucinations, in heights of the Photo: how far the Photo stays clear, then how far
    // the darkening takes to reach its full strength; and the size of its dirt. The same at any distance from the lens.
    private const float ClearAroundEyes = 0.12f;
    private const float DarkeningReach = 0.6f;
    private const float DirtScale = 8.5f; // per height of the Photo

    // The share of the look's strength that darkens where the dirt is thinnest, and what the thickest dirt adds to it.
    private const float CleanDarkening = 0.6f;
    private const float DirtDarkening = 0.8f;

    // What black and white turn into on a yellowed Photo.
    private static readonly Color32 Ink = new(26, 21, 15, 255);
    private static readonly Color32 Paper = new(250, 234, 192, 255);

    // The HUD and the nameplates sit on UI; the local player's first-person tools on the other two.
    private static readonly string[] LeftOutLayers = { "UI", "TopLayer", "TopLayerOnly" };

    private static readonly VepLogger LOG = VepLogger.Create(nameof(PhotoRender));

    /// <summary>Call it once the frame's animations have run. The caller owns the texture.</summary>
    public static Texture2D Render(PhotoLens lens, IReadOnlyList<Renderer> hidden)
    {
        using var flashes = new GameFlashesPutOut();
        var imitations = Imitations.Local;
        using var stare = imitations ? imitations!.StareInto(new Pose(lens.Position, lens.Rotation)) : null;
        using var hiding = new HiddenRenderers(hidden);
        using var body = new ShownBody(PlayerAvatar.instance);
        using var rig = new LensRig();

        var pixels = rig.Shoot(lens);
        // Before the Photo Camera's own look, or the manor's Photos get colours back.
        if (stare != null) DarkenAround(pixels, stare, rig.ToPixel);
        if (lens.BlackAndWhite) TurnBlackAndWhite(pixels);
        if (LOG.DebugEnabled)
        {
            var flashlight = FlashlightController.Instance;
            LOG.Debug($"Photo rendered: lens at {lens.Position:F2}, direction {lens.Rotation * Vector3.forward:F2}, " +
                      $"field of view {lens.FieldOfView:F0}°, " +
                      $"{(lens.BlackAndWhite ? "yellowed black and white" : "colour")}, " +
                      $"altered look {HallucinationPrefabLoader.AlteredLookName}, " +
                      $"{hiding.Count} renderers of the Photo Camera and its grab beams hidden, {body.Framing(lens)}, " +
                      $"layers {string.Join(", ", LeftOutLayers)} left out, flashlight " +
                      $"{(!flashlight ? "missing" : flashlight.LightActive ? "on" : "off")}, " +
                      $"mean brightness {MeanBrightness(pixels):F2}");
        }

        return pixels;
    }

    private static void DarkenAround(Texture2D pixels, LensStare stare, Func<Vector3, Vector3> toPixel)
    {
        var strength = stare.Darkening;
        if (strength <= 0f) return;

        var eyes = stare.EyesOnPhoto(toPixel, new Rect(0, 0, pixels.width, pixels.height));
        if (eyes.Count == 0) return;

        var colours = pixels.GetPixels32();
        var dirtOffset = UnityEngine.Random.value * 100f;
        var dirtPerPixel = DirtScale / pixels.height;
        for (var y = 0; y < pixels.height; y++)
        {
            for (var x = 0; x < pixels.width; x++)
            {
                var away = float.MaxValue;
                foreach (var eye in eyes) away = Mathf.Min(away, Vector2.Distance(eye, new Vector2(x, y)));
                var darkness = Mathf.SmoothStep(0f, 1f,
                    (away / pixels.height - ClearAroundEyes) / DarkeningReach);
                var dirt = Mathf.PerlinNoise(x * dirtPerPixel + dirtOffset, y * dirtPerPixel);
                var kept = Mathf.Clamp01(1f - strength * darkness * (CleanDarkening + DirtDarkening * dirt));
                var i = y * pixels.width + x;
                colours[i] = Color32.Lerp(new Color32(0, 0, 0, 255), colours[i], kept);
            }
        }

        pixels.SetPixels32(colours);
        pixels.Apply();
        if (LOG.DebugEnabled)
        {
            LOG.Debug($"Photo darkened around {eyes.Count} Hallucinations, strength " +
                      $"{strength:F2}: eyes at {string.Join(", ", eyes.Select(eye => $"{eye:F0} px"))}");
        }
    }

    // The level renders in linear colours, but the pixels read back are gamma-encoded, as Color.grayscale expects them.
    private static void TurnBlackAndWhite(Texture2D pixels)
    {
        pixels.SetPixels32(Array.ConvertAll(pixels.GetPixels32(),
            pixel => Color32.Lerp(Ink, Paper, ((Color)pixel).grayscale)));
        pixels.Apply();
    }

    private static float MeanBrightness(Texture2D pixels)
    {
        return pixels.GetPixels32().Average(pixel => (pixel.r + pixel.g + pixel.b) / (3f * 255f));
    }

    // A shock's flash is already at full intensity. StunExplosion rewrites that intensity every frame, so the light
    // itself is switched off.
    private sealed class GameFlashesPutOut : IDisposable
    {
        private readonly List<Light> _lights;
        private readonly HiddenRenderers _particles;

        public GameFlashesPutOut()
        {
            var flashes = Object.FindObjectsOfType<StunExplosion>();
            _particles = new HiddenRenderers(flashes.SelectMany(flash => flash.GetComponentsInChildren<Renderer>()));
            _lights = flashes.Select(flash => flash.light).Where(light => light && light.enabled).ToList();
            foreach (var light in _lights)
            {
                light.enabled = false;
                LOG.Debug($"Flash of the game's put out for the render, intensity {light.intensity:F1}");
            }
        }

        public void Dispose()
        {
            foreach (var light in _lights) light.enabled = true;
            _particles.Dispose();
        }
    }

    private sealed class HiddenRenderers : IDisposable
    {
        private readonly List<Renderer> _hidden;

        public HiddenRenderers(IEnumerable<Renderer> renderers)
        {
            // The Photo Camera may have been destroyed since its Photo was taken.
            _hidden = renderers.Where(renderer => renderer && !renderer.forceRenderingOff).ToList();
            foreach (var renderer in _hidden) renderer.forceRenderingOff = true;
        }

        public int Count => _hidden.Count;

        public void Dispose()
        {
            foreach (var renderer in _hidden) renderer.forceRenderingOff = false;
        }
    }

    // The local player's body, which the game leaves out of their own view by its shadow mode alone: the lens already
    // draws its layer. Found by the rule of the game's MirrorReflection.
    private sealed class ShownBody : IDisposable
    {
        private readonly Transform _head;
        private readonly List<(Renderer Renderer, ShadowCastingMode Mode, int Layer)> _shown;

        public ShownBody(PlayerAvatar player)
        {
            _head = player.playerAvatarVisuals.headSideTransform;
            var bodyLayer = LayerMask.NameToLayer("PlayerVisualsLocal");
            _shown = player.transform.root.GetComponentsInChildren<Renderer>()
                .Where(renderer => (renderer.gameObject.layer == bodyLayer ||
                                    renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly) &&
                                   !renderer.GetComponentInParent<FlashlightController>())
                .Select(renderer => (renderer, renderer.shadowCastingMode, renderer.gameObject.layer))
                .ToList();
            foreach (var (renderer, _, _) in _shown) renderer.shadowCastingMode = ShadowCastingMode.On;
        }

        public string Framing(PhotoLens lens)
        {
            var toHead = _head.position - lens.Position;
            return $"Photographer's head {toHead.magnitude:F1} m away and " +
                   $"{Vector3.Angle(lens.Rotation * Vector3.forward, toHead):F0}° off the lens axis";
        }

        public void Dispose()
        {
            foreach (var (renderer, mode, _) in _shown) renderer.shadowCastingMode = mode;
            if (!LOG.DebugEnabled) return;

            // A mirror on the Photo moves these renderers to its own layer and back in the middle of the render.
            var givenBack = _shown.Count(shown => shown.Renderer.shadowCastingMode == shown.Mode &&
                                                  shown.Renderer.gameObject.layer == shown.Layer);
            LOG.Debug($"Photographer's body: {_shown.Count} renderers shown, " +
                      $"{_shown.Count(shown => shown.Renderer.GetComponentInParent<Cosmetic>())} of them cosmetics; " +
                      $"{givenBack} got their recorded layer and shadow mode back, " +
                      $"{_shown.Count(shown => shown.Renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)} " +
                      "are out of the player's own view");
        }
    }

    // A camera and a light of our own, which exist for the render alone.
    private sealed class LensRig : IDisposable
    {
        private readonly GameObject _rig = new("Photo lens");
        private Camera? _camera;
        private readonly RenderTexture _previousTarget = RenderTexture.active;
        private readonly RenderTexture _target = RenderTexture.GetTemporary(Width, Height, 24);

        public Texture2D Shoot(PhotoLens lens)
        {
            var camera = _camera = _rig.AddComponent<Camera>();
            camera.enabled = false;
            camera.CopyFrom(Camera.main);
            camera.targetTexture = _target;
            camera.ResetAspect();
            camera.fieldOfView = lens.FieldOfView;
            camera.cullingMask &= ~LayerMask.GetMask(LeftOutLayers);

            var light = _rig.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = LightRange;
            light.intensity = LightIntensity;
            // The lowest quality settings give no other light a per-pixel pass.
            light.renderMode = LightRenderMode.ForcePixel;

            // CopyFrom also copies the pose: the lens pose comes after it.
            _rig.transform.SetPositionAndRotation(lens.Position, lens.Rotation);
            camera.Render();

            RenderTexture.active = _target;
            var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            pixels.Apply();
            return pixels;
        }

        /// <summary>A point of the level to its pixel on the last Photo shot, and its depth in front of the lens (m).</summary>
        public Vector3 ToPixel(Vector3 point)
        {
            return _camera!.WorldToScreenPoint(point);
        }

        public void Dispose()
        {
            RenderTexture.active = _previousTarget;
            // Destroy would leave the light in the level until the frame's clean-up.
            Object.DestroyImmediate(_rig);
            RenderTexture.ReleaseTemporary(_target);
        }
    }
}
