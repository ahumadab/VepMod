using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using VepMod.VepFramework;

namespace VepMod.Photography;

/// <summary>
///     The harmless flash of a Photo a player asked for: what <see cref="ValuableCamera.Explosion" /> shows and plays,
///     without the <see cref="HurtCollider" /> that tumbles and stuns. The game's <see cref="StunExplosion" /> reads its
///     collider every frame and throws without one, so this one copies its light and its particles alone.
/// </summary>
internal sealed class PhotoFlash : MonoBehaviour
{
    // The game's own values, literals in ValuableCamera and StunExplosion.
    private const float BulbDuration = 0.2f; // s
    private const float LightIntensity = 10f;
    private const float CurveSpeed = 0.2f; // of the curve, per second

    private const float NearRadius = 3f; // m, the width of the game's HurtCollider

    private static readonly VepLogger LOG = VepLogger.Create<PhotoFlash>();

    /// <summary>On this client only.</summary>
    public static void GoOff(ValuableCamera valuable)
    {
        var sound = valuable.soundFlash.Play(valuable.transform.position);
        foreach (var bulb in valuable.meshRenderers) bulb.material.EnableKeyword("_EMISSION");
        valuable.emmissionTimer = BulbDuration;
        LOG.Debug($"Photo flash: {valuable.name} ({valuable.GetComponent<PhysGrabObject>().photonView.ViewID}) plays " +
                  $"{(sound ? sound.clip.name : "no sound")}, {valuable.meshRenderers.Count} meshes lit");

        var flash = new GameObject("Photo flash").AddComponent<PhotoFlash>();
        // The pose the game gives its own flash: under it, the copies keep the place the prefab draws them at.
        flash.transform.SetPositionAndRotation(valuable.transform.position, valuable.transform.rotation);
        flash.StartCoroutine(flash.Fade(valuable.stunExplosion.GetComponent<StunExplosion>()));
    }

    private IEnumerator Fade(StunExplosion model)
    {
        var photosensitive = SemiFunc.Photosensitivity();
        var curve = photosensitive ? model.lightCurvePhotosensitive : model.lightCurve;
        var light = Instantiate(model.light, transform);
        light.intensity = 0f;
        var particles = Instantiate(model.stunParticles, transform);
        particles.SetActive(false);

        // The Photo, lit by its own light alone, is rendered at the end of this frame: the flash starts on the next one.
        yield return new WaitForEndOfFrame();
        yield return null;

        particles.SetActive(!photosensitive);
        if (LOG.DebugEnabled)
        {
            LOG.Debug($"Photo flash lights up: {(photosensitive ? "photosensitive" : "normal")} curve, particles " +
                      $"{(particles.activeSelf ? "on" : "off")}, within {NearRadius:F0} m: {WhoIsNear()}");
        }

        var peak = 0f;
        var litFor = 0f;
        for (var time = 0f; time * CurveSpeed < 1f; time += Time.deltaTime)
        {
            light.intensity = LightIntensity * curve.Evaluate(time * CurveSpeed);
            peak = Mathf.Max(peak, light.intensity);
            if (light.intensity > 0f) litFor = time;
            yield return null;
        }

        LOG.Debug($"Photo flash over: peak intensity {peak:F1}, dark after {litFor:F2} s");
        Destroy(gameObject);
    }

    private string WhoIsNear()
    {
        var players = SemiFunc.PlayerGetAll().Where(player => player)
            .Select(player => (Name: player.playerName, player.transform.position));
        var enemies = EnemyDirector.instance.enemiesSpawned.Where(parent => parent && parent.Spawned && parent.Enemy)
            .Select(parent => (Name: parent.enemyName, parent.Enemy.CenterTransform.position));
        var near = players.Concat(enemies)
            .Select(one => (one.Name, Distance: Vector3.Distance(one.position, transform.position)))
            .Where(one => one.Distance <= NearRadius)
            .Select(one => FormattableString.Invariant($"{one.Name} at {one.Distance:F1} m"))
            .ToList();
        return near.Count > 0 ? string.Join(", ", near) : "nobody";
    }
}
