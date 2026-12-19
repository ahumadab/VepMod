#if DEBUG
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using VepMod.Enemies.Whispral;
using VepMod.VepFramework;
using static VepMod.Dev.DevTools;

namespace VepMod.Dev;

/// <summary>Tests a Hallucination's moves, gravity and fall without a Whispral or a second player.</summary>
internal sealed class HallucinationDevPage : IDevPage
{
    private const float DropHeight = 6f; // m, drop test lift under an open sky
    private const float HallucinationHeight = 2f; // m, the CharacterController's height
    private const float HallucinationRadius = 0.5f; // m, the CharacterController's radius
    private const float CeilingClearance = 0.2f; // m
    private const float SecondDropPressWindow = 3f; // s
    private const float ThroughCeilingStep = 0.1f; // m
    private const float NavSnapRadius = 5f; // m, NavMesh snap on spawn and teleport

    private static readonly VepLogger LOG = VepLogger.Create<HallucinationDevPage>();

    private readonly List<Hallucination> _spawned = new();
    private readonly DevTools _tools;
    private Hallucination? _lastDropped;
    private float _lastDropTime;
    private int _otherPlayerIndex = -1;

    public HallucinationDevPage(DevTools tools)
    {
        _tools = tools;
    }

    public string Title => "Hallucinations";

    public void ReadKeys()
    {
        if (Pressed(KeyCode.Keypad0)) SpawnAtAim(PlayerAvatar.instance);
        if (Pressed(KeyCode.Keypad0, true)) SpawnAtAim(NextOtherPlayer());
        if (Pressed(KeyCode.Keypad1)) TeleportNearestToAim();
        if (Pressed(KeyCode.Keypad1, true)) DropNearest();
        if (Pressed(KeyCode.Keypad2)) StalkWithNearest();
        if (Pressed(KeyCode.Keypad2, true)) MimicNextToStalker();
        if (Pressed(KeyCode.Keypad3)) MimicNearest();
        if (Pressed(KeyCode.Keypad3, true)) LogNearestRenderers();
        if (Pressed(KeyCode.Keypad4)) CheckMapWithNearest();
        if (Pressed(KeyCode.Keypad4, true)) TurnRoundWithNearest();
        if (Pressed(KeyCode.Keypad5)) GlanceToBoundWithNearest();
        if (Pressed(KeyCode.Keypad5, true)) ForceEveryNextStalkingRoll();
        if (Pressed(KeyCode.Keypad6)) CrossNearestTwo();
        if (Pressed(KeyCode.Keypad7)) ChainWithNearest();
        if (Pressed(KeyCode.Keypad8)) ChangeMindWithNearest();
        if (Pressed(KeyCode.Keypad9)) DespawnAll();
        if (Pressed(KeyCode.Keypad9, true)) WithholdNextLungeVoiceSample();
        if (Pressed(KeyCode.KeypadMinus, true)) SwitchLethalHallucinations();
    }

    public void WriteHud(DevHud hud)
    {
        hud.Key("Num0", "spawn yourself (no Haunting: a death leaves it)", "another player (the next each press)");
        hud.Key("Num1", "teleport the nearest to the aim", "drop it (press twice: through the ceiling)");
        hud.Key("Num2", "the nearest starts Stalking", "the one nearest to it performs a Mimic");
        hud.Key("Num3", "the nearest performs a Mimic", "log what it renders, eyes included");
        hud.Key("Num4", "the nearest checks its map", "it turns round at the start of its next wait");
        hud.Key("Num5", "the nearest's next Glance goes to 120°", "every next Stalking roll succeeds");
        hud.Key("Num6", "the two nearest walk to each other's place");
        hud.Key("Num7", "the nearest chains a Trip at its next arrival (press twice: cap)");
        hud.Key("Num8", "the nearest changes its mind on its Trip (press twice: cap)");
        hud.Key("Num9", "despawn the dev Hallucinations", "the next Lunge finds no Voice Sample");
        hud.Key("Ctrl+Num-", "switch Lethal Hallucinations (Master)");

        hud.Status($"Dev Hallucinations: {_spawned.Count}");
        var nearest = _tools.NearestHallucination;
        if (nearest != null && nearest.Movement != null)
        {
            hud.Status($"Nearest Hallucination: {nearest.DebugStateName}, Gaze " +
                       $"{(nearest.Gaze.IsOn ? "on" : "off")}, Lunge count {nearest.LungeCountdown}");
            hud.Status($"  grounded {nearest.Movement.IsGrounded}, vertical velocity " +
                       $"{nearest.Movement.VerticalVelocity:F2} m/s, gravity {Physics.gravity.y:F2} m/s²");
        }
        else
        {
            hud.Status("No Hallucination in scene.");
        }

        hud.Status($"Lethal Hallucinations: {LethalHallucinations.Summary}");
    }

    // Each press imitates the next player after the last one picked, so every other player gets their turn.
    private PlayerAvatar? NextOtherPlayer()
    {
        var others = GameDirector.instance.PlayerList.Where(player => player && !player.isLocal).ToList();
        if (others.Count == 0) return null;
        _otherPlayerIndex = (_otherPlayerIndex + 1) % others.Count;
        return others[_otherPlayerIndex];
    }

    private void SpawnAtAim(PlayerAvatar? source)
    {
        if (source == null)
        {
            LOG.Warning("DevTools: no PlayerAvatar to imitate, cannot spawn.");
            return;
        }

        if (!TryGetAimPoint(out var point))
        {
            LOG.Warning("DevTools: no aim point for spawn.");
            return;
        }

        // A Hallucination off the NavMesh cannot start navigating.
        var spawnPos = NavMesh.SamplePosition(point, out var hit, NavSnapRadius, NavMesh.AllAreas)
            ? hit.position
            : point;

        var hallucination = Hallucination.Create(source, spawnPos);
        if (hallucination != null)
        {
            // Two dev Hallucinations of one player would share a name in every log line.
            _spawned.Add(hallucination);
            hallucination.name += $"#{_spawned.Count}";
            LOG.Info($"DevTools: spawned {hallucination.name} at {spawnPos} (dev Hallucinations: {_spawned.Count}).");
        }
        else
        {
            LOG.Warning("DevTools: Hallucination.Create failed (prefab not loaded?).");
        }
    }

    private void TeleportNearestToAim()
    {
        var nearest = _tools.NearestHallucinationTo("teleport");
        if (nearest == null) return;

        if (!TryGetAimPoint(out var point))
        {
            LOG.Warning("DevTools: no aim point for teleport.");
            return;
        }

        var target = NavMesh.SamplePosition(point, out var hit, NavSnapRadius, NavMesh.AllAreas)
            ? hit.position
            : point;

        nearest.DebugTeleport(target);
        LOG.Info($"DevTools: teleported the Hallucination to {target}.");
    }

    private void StalkWithNearest()
    {
        var nearest = _tools.NearestHallucinationTo("start Stalking");
        if (nearest == null) return;

        var bypassed = nearest.DebugStartStalking();
        LOG.Info(bypassed
            ? $"DevTools: {nearest.name} starts Stalking, bypassing the rule of one Stalking at a time: " +
              $"{bypassed!.name} is Stalking."
            : $"DevTools: {nearest.name} starts Stalking.");
    }

    private void CheckMapWithNearest()
    {
        var nearest = _tools.NearestHallucinationTo("check its map");
        if (nearest == null) return;

        if (nearest.BodyPose.MapLookPoint == null)
        {
            LOG.Warning($"DevTools: {nearest.name} has no map (the local player's Hallucination has none): " +
                        "Ctrl+Num0 spawns another player's.");
            return;
        }

        nearest.DebugCheckMap();
        LOG.Info("DevTools: the nearest Hallucination checks its map.");
    }

    private void TurnRoundWithNearest()
    {
        var nearest = _tools.NearestHallucinationTo("turn round");
        if (nearest == null) return;

        nearest.DebugTurnRoundNextWait();
        LOG.Info($"DevTools: {nearest.name} turns round at the start of its next wait.");
    }

    private void ChainWithNearest()
    {
        var nearest = _tools.NearestHallucinationTo("chain a Trip");
        if (nearest == null) return;

        nearest.DebugChainNextArrival();
        LOG.Info($"DevTools: {nearest.name} chains a Trip at its next arrival, within two Trips in a row.");
    }

    private void ChangeMindWithNearest()
    {
        var nearest = _tools.NearestHallucinationTo("change its mind");
        if (nearest == null) return;

        nearest.DebugChangeMindNow();
        LOG.Info($"DevTools: {nearest.name} ({nearest.DebugStateName}) changes its mind now if on a Trip that has " +
                 "not yet, else on its next Trip.");
    }

    private static void ForceEveryNextStalkingRoll()
    {
        var hallucinations = Object.FindObjectsOfType<Hallucination>();
        foreach (var hallucination in hallucinations) hallucination.DebugForceNextStalkingRoll();
        LOG.Info($"DevTools: the next Stalking roll of {hallucinations.Length} Hallucinations succeeds.");
    }

    private void GlanceToBoundWithNearest()
    {
        var nearest = _tools.NearestHallucinationTo("glance");
        if (nearest == null) return;

        nearest.DebugGlanceToBoundNext();
        LOG.Info($"DevTools: {nearest.name}'s next Glance goes to 120°, away from its body.");
    }

    private void DropNearest()
    {
        var nearest = _tools.NearestHallucinationTo("drop");
        if (nearest == null) return;

        // Lifted into a ceiling, the controller lands on top of it, off the NavMesh: the lift stops below it. The
        // second press puts it there on purpose.
        var controller = nearest.ControllerTransform.position;
        var underCeiling = Physics.Raycast(controller + Vector3.up * HallucinationHeight, Vector3.up, out var ceiling,
            DropHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        var secondPress = nearest == _lastDropped && Time.time - _lastDropTime <= SecondDropPressWindow;
        _lastDropped = secondPress ? null : nearest;
        _lastDropTime = Time.time;

        if (underCeiling && secondPress)
        {
            LiftThroughCeiling(nearest, ceiling.point);
            return;
        }

        var height = underCeiling ? Mathf.Max(0f, ceiling.distance - CeilingClearance) : DropHeight;
        var lifted = controller + Vector3.up * height;
        nearest.DebugTeleport(lifted);
        LOG.Info($"DevTools: drop test — lifted the Hallucination by {height:F1}m to {lifted}.");
    }

    private static void LiftThroughCeiling(Hallucination hallucination, Vector3 ceilingUnderside)
    {
        // A ray down would miss a one-sided ceiling mesh (the game's queries skip backfaces) and RaycastAll keeps one
        // hit per collider: the first spot above the underside where the controller overlaps nothing is on top.
        for (var lift = ThroughCeilingStep; lift <= DropHeight; lift += ThroughCeilingStep)
        {
            var feet = ceilingUnderside + Vector3.up * lift;
            if (Physics.CheckCapsule(feet + Vector3.up * HallucinationRadius,
                    feet + Vector3.up * (HallucinationHeight - HallucinationRadius), HallucinationRadius,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            hallucination.DebugTeleport(feet);
            LOG.Info($"DevTools: drop test — lifted the Hallucination through the ceiling at {ceilingUnderside} " +
                     $"onto its top at {feet}.");
            return;
        }

        LOG.Warning($"DevTools: no room found within {DropHeight}m above the ceiling at {ceilingUnderside}.");
    }

    // Two Hallucinations crossing by chance is rare: each walks to the other's place, so they meet head-on.
    private static void CrossNearestTwo()
    {
        var cam = Camera.main;
        var origin = cam != null ? cam.transform.position : Vector3.zero;
        var nearest = Object.FindObjectsOfType<Hallucination>()
            .Where(h => h != null && h.ControllerTransform != null)
            .OrderBy(h => (h.ControllerTransform.position - origin).sqrMagnitude)
            .Take(2)
            .ToList();
        if (nearest.Count < 2)
        {
            LOG.Warning("DevTools: two Hallucinations are needed to cross them.");
            return;
        }

        var first = nearest[0].ControllerTransform.position;
        var second = nearest[1].ControllerTransform.position;
        nearest[0].DebugWalkTo(second);
        nearest[1].DebugWalkTo(first);
        LOG.Info($"DevTools: {nearest[0].name} and {nearest[1].name} walk to each other's place, " +
                 $"{Vector3.Distance(first, second):F1} m apart.");
    }

    private void MimicNearest()
    {
        var nearest = _tools.NearestHallucinationTo("perform a Mimic");
        if (nearest != null) nearest.PlayMimic(false);
    }

    // Num3 would pick the Hallucination Stalking the tester, the nearest one, rather than one beside it.
    private static void MimicNextToStalker()
    {
        var hallucinations = Object.FindObjectsOfType<Hallucination>()
            .Where(hallucination => hallucination.ControllerTransform != null)
            .ToList();
        var stalker = hallucinations.FirstOrDefault(hallucination => hallucination.IsStalkingBeforeFlee);
        if (stalker == null)
        {
            LOG.Warning("DevTools: no Hallucination is Stalking.");
            return;
        }

        var stalkerPosition = stalker.ControllerTransform.position;
        var talker = hallucinations
            .Where(hallucination => hallucination != stalker)
            .OrderBy(hallucination => Vector3.Distance(hallucination.ControllerTransform.position, stalkerPosition))
            .FirstOrDefault();
        if (talker == null)
        {
            LOG.Warning("DevTools: no other Hallucination to perform a Mimic beside the one Stalking.");
            return;
        }

        LOG.Info($"DevTools: {talker.name} performs a Mimic " +
                 $"{Vector3.Distance(talker.ControllerTransform.position, stalkerPosition):F1} m from {stalker.name}, " +
                 $"which is in {stalker.DebugStateName}.");
        talker.PlayMimic(false);
    }

    // What Unity draws, where the Debug lines only say what the code asked for: pressed twice, the two dumps diff.
    private void LogNearestRenderers()
    {
        var nearest = _tools.NearestHallucinationTo("inspect");
        if (nearest == null) return;

        var root = nearest.transform;
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        LOG.Info($"DevTools: {renderers.Length} renderers of {nearest.name} in {nearest.DebugStateName}:");
        foreach (var renderer in renderers)
        {
            var material = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "none";
            LOG.Info($"  {PathUnder(root, renderer.transform)}: active={renderer.gameObject.activeInHierarchy}, " +
                     $"enabled={renderer.enabled}, visible={renderer.isVisible}, scale={renderer.transform.lossyScale}, " +
                     $"layer={LayerMask.LayerToName(renderer.gameObject.layer)}, material={material}");
        }

        LOG.Info($"  Eyes: {nearest.BodyPose.DebugEyes}");
    }

    // From the nearest rig bone (code_eye_left/…/eyelid_upper_mesh): the full path through the rig's separator objects
    // runs to 300 characters a line.
    private static string PathUnder(Transform root, Transform transform)
    {
        for (var parent = transform.parent; parent != null && parent != root; parent = parent.parent)
        {
            if (parent.name.StartsWith("code_"))
            {
                return parent == transform.parent ? $"{parent.name}/{transform.name}" : $"{parent.name}/…/{transform.name}";
            }
        }

        return transform.name;
    }

    // Both instances on one PC share their Voice Banks on disk: neither can empty its own.
    private static void WithholdNextLungeVoiceSample()
    {
        Hallucination.DebugNextLungeFindsNoVoiceSample();
        LOG.Info("DevTools: the next Lunge finds no Voice Sample.");
    }

    private void DespawnAll()
    {
        var count = 0;
        foreach (var hallucination in _spawned)
        {
            if (hallucination == null) continue;
            hallucination.Remove();
            count++;
        }

        _spawned.Clear();
        LOG.Info($"DevTools: despawned {count} dev Hallucination(s).");
    }

    private static void SwitchLethalHallucinations()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        var option = VepMod.ConfigLethalHallucinations;
        option.Value = !option.Value;
        LOG.Info($"DevTools: Lethal Hallucinations switched {(option.Value ? "on" : "off")}.");
    }
}
#endif
