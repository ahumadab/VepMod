#if DEBUG
using UnityEngine;
using VepMod.VepFramework;
using static VepMod.Dev.DevTools;

namespace VepMod.Dev;

/// <summary>Hurts, heals and kills the local player, and revives the dead.</summary>
internal sealed class PlayerDevPage : IDevPage
{
    private const int HealthStep = 10;

    private static readonly VepLogger LOG = VepLogger.Create<PlayerDevPage>();

    public string Title => "Player";

    public void ReadKeys()
    {
        if (Pressed(KeyCode.KeypadPlus)) HurtLocalPlayer();
        if (Pressed(KeyCode.KeypadPlus, true)) HealLocalPlayer();
        if (Pressed(KeyCode.KeypadPeriod)) KillLocalPlayer();
        if (Pressed(KeyCode.KeypadPeriod, true)) ReviveDeadPlayers();
    }

    public void WriteHud(DevHud hud)
    {
        hud.Key("Num+", "hurt yourself", "heal yourself");
        hud.Key("Num.", "kill yourself", "revive the dead (Master)");
    }

    private static void KillLocalPlayer()
    {
        var player = PlayerAvatar.instance;
        if (player == null) return;

        LOG.Info("DevTools: killing the local player.");
        player.playerHealth.Hurt(int.MaxValue / 2, false);
    }

    private static void HurtLocalPlayer()
    {
        var player = PlayerAvatar.instance;
        if (player == null) return;

        LOG.Info($"DevTools: hurting the local player by {HealthStep}.");
        player.playerHealth.Hurt(HealthStep, false);
    }

    private static void HealLocalPlayer()
    {
        var player = PlayerAvatar.instance;
        if (player == null) return;

        LOG.Info($"DevTools: healing the local player by {HealthStep}.");
        player.playerHealth.Heal(HealthStep);
    }

    private static void ReviveDeadPlayers()
    {
        // The game accepts a revive from the Master alone.
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        foreach (var player in GameDirector.instance.PlayerList)
        {
            if (!player || !player.isDisabled) continue;

            LOG.Info($"DevTools: reviving {player.playerName}.");
            player.Revive();
        }
    }
}
#endif
