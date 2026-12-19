#if DEBUG
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using VepMod.Enemies.Whispral;
using VepMod.VepFramework;
using static VepMod.Dev.DevTools;

namespace VepMod.Dev;

/// <summary>Spawns, stuns and kills Whisprals, and runs their timers out. Every key acts on the Master only.</summary>
internal sealed class WhispralDevPage : IDevPage
{
    private const float StunDuration = 5f; // s
    private const float SpawnTimerRunOut = 0.01f; // s
    private const float EndOfLevelReplayDuration = 1f; // s

    private static readonly VepLogger LOG = VepLogger.Create<WhispralDevPage>();

    private readonly DevTools _tools;
    private Coroutine? _endOfLevelReplay;

    public WhispralDevPage(DevTools tools)
    {
        _tools = tools;
    }

    public string Title => "Whispral";

    public void ReadKeys()
    {
        if (Pressed(KeyCode.KeypadDivide)) SpawnWhispralAtAim();
        if (Pressed(KeyCode.KeypadDivide, true)) SendMimicCommands();
        if (Pressed(KeyCode.KeypadMultiply)) StunWhisprals(false);
        if (Pressed(KeyCode.KeypadMultiply, true)) StunWhisprals(true);
        if (Pressed(KeyCode.KeypadMinus)) KillWhisprals();
        if (Pressed(KeyCode.Keypad7, true)) RunOutSpawnTimers();
        if (Pressed(KeyCode.Keypad8, true)) StartEndOfLevelReplay();
    }

    public void WriteHud(DevHud hud)
    {
        hud.Key("Num/", "spawn a Whispral at the aim (Master)", "Mimic command to every attached Victim (Master)");
        hud.Key("Num*", "stun them all (Master)", "stun those preparing to attach (Master)");
        hud.Key("Num-", "kill them all (Master)");
        hud.Key("Ctrl+Num7", "run out every Whispral's spawn timer (Master)");
        hud.Key("Ctrl+Num8", "replay the end-of-level rule on every Whispral (Master)");

        hud.Status("Whisprals (timers on the Master):");
        var any = false;
        foreach (var (parent, whispral, viewID) in AllWhisprals())
        {
            any = true;
            hud.Status(parent.Spawned
                ? $"  {viewID}: {whispral.CurrentState}, spawn timer {parent.SpawnedTimer:F0} s, " +
                  $"nearest player {EnemyWhispral.NearestPlayerDistance(whispral.transform.position):F0} m"
                : $"  {viewID}: despawned, back in {parent.DespawnedTimer:F0} s");
        }

        if (!any) hud.Status("  none");
        hud.Status($"Local Whisper: {Whispers.Summary}");
    }

    private static void SpawnWhispralAtAim()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer() || !TryGetAimPoint(out var point)) return;

        var setup = REPOLib.Modules.Enemies.RegisteredEnemies
            .FirstOrDefault(s => s.spawnObjects.Any(p => p.PrefabName.Contains("Whispral")));
        if (setup == null)
        {
            LOG.Warning("DevTools: Whispral EnemySetup not registered.");
            return;
        }

        REPOLib.Modules.Enemies.SpawnEnemy(setup, point, Quaternion.identity, false);
        LOG.Info($"DevTools: spawned a Whispral at {point}.");
    }

    private static void StunWhisprals(bool preparingOnly)
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        foreach (var whispral in Object.FindObjectsOfType<EnemyWhispral>())
        {
            if (preparingOnly && whispral.CurrentState != EnemyWhispral.State.PrepareAttach) continue;

            LOG.Info($"DevTools: stunning Whispral {whispral.GetComponent<PhotonView>().ViewID} in state {whispral.CurrentState}.");
            whispral.enemy.StateStunned.Set(StunDuration);
        }
    }

    private static void KillWhisprals()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        foreach (var whispral in Object.FindObjectsOfType<EnemyWhispral>())
        {
            LOG.Info($"DevTools: killing Whispral {whispral.GetComponent<PhotonView>().ViewID} in state {whispral.CurrentState}.");
            whispral.enemy.Health.Hurt(int.MaxValue / 2, Vector3.up);
        }
    }

    // Dead Whisprals included: EnemyParent stays active while its Whispral is despawned.
    private static IEnumerable<(EnemyParent Parent, EnemyWhispral Whispral, int ViewID)> AllWhisprals()
    {
        if (!EnemyDirector.instance) yield break;

        foreach (var parent in EnemyDirector.instance.enemiesSpawned)
        {
            if (!parent) continue;
            var whispral = parent.GetComponentInChildren<EnemyWhispral>(true);
            if (whispral) yield return (parent, whispral, whispral.GetComponent<PhotonView>().ViewID);
        }
    }

    private static void RunOutSpawnTimers()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        foreach (var (parent, _, viewID) in AllWhisprals())
        {
            if (!parent.Spawned) continue;

            LOG.Info($"DevTools: running out the spawn timer of Whispral {viewID} " +
                     $"(was {parent.SpawnedTimer:F1} s).");
            parent.SpawnedTimerPause(0f);
            // Above zero: a timer at exactly zero is the game's despawn order, not one that ran out.
            parent.SpawnedTimer = SpawnTimerRunOut;
        }
    }

    // EnemyDirector.Update's rule once every extraction point is done: a present enemy with no player close despawns
    // once, and every frame after, a dead one with more than 30 s left comes back at once.
    private void StartEndOfLevelReplay()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        foreach (var (parent, _, viewID) in AllWhisprals())
        {
            if (!parent.Spawned) continue;

            if (parent.playerClose)
            {
                LOG.Info($"DevTools: end of level, Whispral {viewID} stays: a player is close.");
                continue;
            }

            LOG.Info($"DevTools: end of level, SpawnedTimerSet(0f) on Whispral {viewID}.");
            parent.SpawnedTimerPause(0f);
            parent.SpawnedTimerSet(0f);
        }

        // On the MonoBehaviour: the page is called only while shown, and the replay runs to its end on any page.
        if (_endOfLevelReplay != null) _tools.StopCoroutine(_endOfLevelReplay);
        _endOfLevelReplay = _tools.StartCoroutine(ReplayEndOfLevelReturns());
    }

    private static IEnumerator ReplayEndOfLevelReturns()
    {
        for (var left = EndOfLevelReplayDuration; left > 0f; left -= Time.deltaTime)
        {
            foreach (var (parent, _, viewID) in AllWhisprals())
            {
                if (parent.Spawned || parent.DespawnedTimer <= 30f) continue;

                LOG.Info($"DevTools: end of level, DespawnedTimerSet(0f) on Whispral {viewID} " +
                         $"({parent.DespawnedTimer:F0} s left).");
                parent.DespawnedTimerSet(0f);
            }

            yield return null;
        }
    }

    private static void SendMimicCommands()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        foreach (var whispral in Object.FindObjectsOfType<EnemyWhispral>())
        {
            var victim = whispral.playerTarget;
            if (whispral.CurrentState != EnemyWhispral.State.Attached || victim == null) continue;

            LOG.Info($"DevTools: Mimic command to {victim.playerName}.");
            whispral.SendMimicCommand(victim, false);
        }
    }
}
#endif
