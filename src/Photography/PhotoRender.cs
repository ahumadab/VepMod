using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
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
    // The game's own render size at its base setting.
    private const int Width = 752; // px
    private const int Height = 423; // px

    private const float LightIntensity = 2f;
    private const float LightRange = 20f; // m, the light of the game's own flash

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
        using var rig = new LensRig();

        var pixels = rig.Shoot(lens);
        if (LOG.DebugEnabled)
        {
            LOG.Debug($"Photo rendered: lens at {lens.Position:F2}, direction {lens.Rotation * Vector3.forward:F2}, " +
                      $"field of view {lens.FieldOfView:F0}°, {hiding.Count} renderers of the Photo Camera and its " +
                      $"grab beams hidden, layers {string.Join(", ", LeftOutLayers)} left out, flashlight " +
                      $"{(FlashlightController.Instance.LightActive ? "on" : "off")}, " +
                      $"mean brightness {MeanBrightness(pixels):F2}");
        }

        return pixels;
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

    // A camera and a light of our own, which exist for the render alone.
    private sealed class LensRig : IDisposable
    {
        private readonly GameObject _rig = new("Photo lens");
        private readonly RenderTexture _previousTarget = RenderTexture.active;
        private readonly RenderTexture _target = RenderTexture.GetTemporary(Width, Height, 24);

        public Texture2D Shoot(PhotoLens lens)
        {
            var camera = _rig.AddComponent<Camera>();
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

        public void Dispose()
        {
            RenderTexture.active = _previousTarget;
            // Destroy would leave the light in the level until the frame's clean-up.
            Object.DestroyImmediate(_rig);
            RenderTexture.ReleaseTemporary(_target);
        }
    }
}
