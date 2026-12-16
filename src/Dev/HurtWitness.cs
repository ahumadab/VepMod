#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VepMod.VepFramework;

namespace VepMod.Dev;

/// <summary>
///     Logs each player who starts tumbling or loses health and each enemy stunned, with the game's flash closest to
///     them. A harmless flash is proved by the absence of these lines, a game's flash by their presence.
///     Enemies are stunned on the Master alone.
/// </summary>
public sealed class HurtWitness : MonoBehaviour
{
    private static readonly VepLogger LOG = VepLogger.Create<HurtWitness>();

    private readonly Dictionary<PlayerAvatar, int> _health = new();
    private readonly HashSet<Enemy> _stunned = new();
    private readonly HashSet<PlayerAvatar> _tumbling = new();

    private void Update()
    {
        if (GameDirector.instance)
        {
            foreach (var player in GameDirector.instance.PlayerList) Watch(player);
        }

        if (EnemyDirector.instance)
        {
            foreach (var parent in EnemyDirector.instance.enemiesSpawned) Watch(parent);
        }
    }

    private void Watch(PlayerAvatar player)
    {
        if (!player) return;

        if (!player.isTumbling)
        {
            _tumbling.Remove(player);
        }
        else if (_tumbling.Add(player))
        {
            LOG.Debug($"{player.playerName} starts tumbling: {ClosestGameFlash(player.transform.position)}");
        }

        var health = player.playerHealth.health;
        if (_health.TryGetValue(player, out var before) && health < before)
        {
            LOG.Debug($"{player.playerName} loses {before - health} health, {health} left: " +
                      $"{ClosestGameFlash(player.transform.position)}");
        }

        _health[player] = health;
    }

    private void Watch(EnemyParent parent)
    {
        if (!parent || !parent.Enemy) return;

        if (!parent.Enemy.IsStunned())
        {
            _stunned.Remove(parent.Enemy);
        }
        else if (_stunned.Add(parent.Enemy))
        {
            LOG.Debug($"{parent.enemyName} is stunned: {ClosestGameFlash(parent.Enemy.CenterTransform.position)}");
        }
    }

    private static string ClosestGameFlash(Vector3 position)
    {
        var flash = FindObjectsOfType<StunExplosion>()
            .OrderBy(flash => (flash.transform.position - position).sqrMagnitude)
            .FirstOrDefault();
        if (flash == null) return "no flash of the game's in the level";

        return FormattableString.Invariant(
            $"closest flash of the game's {Vector3.Distance(flash.transform.position, position):F1} m away, {flash.removeTimer:F1} s ago");
    }
}
#endif
