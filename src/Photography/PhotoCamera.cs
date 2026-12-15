using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using VepMod.VepFramework;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

namespace VepMod.Photography;

/// <summary>
///     On every object that carries the game's <see cref="ValuableCamera" />, on every client. The Interact key of the
///     player holding it asks the Master for a Photo, and so does a shock that damages it; the Master holds its Film and
///     broadcasts the Photos it accepts.
/// </summary>
public sealed class PhotoCamera : MonoBehaviour
{
    // Its dry fire is the game's own "you are out" click.
    private const string Revolver = "Items/Item Gun Revolver";

    // The game's own value, a literal in PhysGrabObject: how long lastPlayerGrabbing outlives the last hand.
    private const float LastHolderMemory = 3f; // s

    private static readonly VepLogger LOG = VepLogger.Create<PhotoCamera>();

    private Film _film = new();
    private PhotonView _photonView;
    private PhysGrabObject _physGrabObject;

    // Every client's, as the Master's last Photo left it: the Film itself counts on the Master alone.
    private int _photosLeft = Film.Capacity;

    private void Awake()
    {
        _photonView = GetComponent<PhotonView>();
        _physGrabObject = GetComponent<PhysGrabObject>();
    }

    private void Update()
    {
        if (!IsAskedForAPhoto()) return;

        LOG.Debug($"Photo requested: {name} ({_photonView.ViewID})");
        if (SemiFunc.IsMultiplayer())
        {
            _photonView.RPC(nameof(RequestPhotoRPC), RpcTarget.MasterClient);
        }
        else
        {
            AcceptOrRefuse(PlayerAvatar.instance);
        }
    }

    // The game's ItemToggle conditions, which no valuable carries. SemiFunc.InputDown is false while typing in the chat.
    private bool IsAskedForAPhoto()
    {
        return _physGrabObject.heldByLocalPlayer && PlayerController.instance.InputDisableTimer <= 0f &&
               SemiFunc.InputDown(InputKey.Interact);
    }

    [PunRPC]
    private void RequestPhotoRPC(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        AcceptOrRefuse(SemiFunc.PlayerAvatarGetFromPhotonPlayer(info.Sender));
    }

    private void AcceptOrRefuse(PlayerAvatar? player)
    {
        if (!player || !_physGrabObject.playerGrabbing.Any(grabber => grabber && grabber.playerAvatar == player))
        {
            LOG.Debug($"Photo refused: {(player ? player!.playerName : "an unknown player")} does not hold {name} " +
                      $"({_photonView.ViewID})");
            return;
        }

        switch (AskFilm($"asked for by {player!.playerName}, who holds {name} ({_photonView.ViewID})"))
        {
            case Film.Answer.Taken:
                Broadcast(player, false);
                break;
            case Film.Answer.Empty:
                AnswerEmptyFilm(player);
                break;
        }
    }

    /// <summary>
    ///     Call it on every client once the game has set off its own flash there. The Photo Camera may already be dead,
    ///     and gone before the end of the frame.
    /// </summary>
    public void TakeShock()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

        var shock = FormattableString.Invariant(
            $"{(_physGrabObject.dead ? "destroying shock" : "shock")} on {name} ({_photonView.ViewID}) at {transform.position:F2}");
        var photographer = _physGrabObject.lastPlayerGrabbing;
        if (!photographer)
        {
            LOG.Debug($"Photo refused: no Photographer, {_film.PhotosLeft}/{Film.Capacity} left, {shock}");
            return;
        }

        var hold = _physGrabObject.playerGrabbing.Count > 0
            ? "holds it"
            : FormattableString.Invariant($"let go {LastHolderMemory - _physGrabObject.grabbedTimer:F1} s ago");
        if (AskFilm($"{shock}, Photographer {photographer.playerName}, who {hold}") == Film.Answer.Taken)
        {
            Broadcast(photographer, true);
        }
    }

    private Film.Answer AskFilm(string request)
    {
        var answer = _film.Ask(Time.time);
        switch (answer)
        {
            case Film.Answer.Taken:
                LOG.Debug($"Photo accepted: {_film.PhotosLeft}/{Film.Capacity} left, {request}");
                break;
            case Film.Answer.TooSoon:
                LOG.Debug($"Photo refused: too soon, {_film.TimeLeft(Time.time):F1} s left, {request}");
                break;
            case Film.Answer.Empty:
                LOG.Debug($"Photo refused: empty Film, {request}");
                break;
        }

        return answer;
    }

    private void Broadcast(PlayerAvatar photographer, bool shock)
    {
        if (SemiFunc.IsMultiplayer())
        {
            // Photon keeps the order: the Photo finds the Photos left already up to date, and a Photo Camera the shock
            // destroys not yet removed.
            _photonView.RPC(nameof(PhotosLeftRPC), RpcTarget.All, _film.PhotosLeft);
            _photonView.RPC(shock ? nameof(TakeShockPhotoRPC) : nameof(TakePhotoRPC), RpcTarget.All,
                photographer.photonView.ViewID);
        }
        else
        {
            _photosLeft = _film.PhotosLeft;
            TakePhoto(photographer, shock);
        }
    }

    private void AnswerEmptyFilm(PlayerAvatar player)
    {
        if (SemiFunc.IsMultiplayer())
        {
            _photonView.RPC(nameof(EmptyFilmRPC), player.photonView.Owner);
        }
        else
        {
            PlayEmptyFilmClick();
        }
    }

    [PunRPC]
    private void EmptyFilmRPC(PhotonMessageInfo info)
    {
        if (SemiFunc.MasterOnlyRPC(info)) PlayEmptyFilmClick();
    }

    private void PlayEmptyFilmClick()
    {
        var revolver = Resources.Load<GameObject>(Revolver);
        var click = revolver && revolver.TryGetComponent<ItemGun>(out var gun)
            ? gun.soundNoAmmoClick.Play(transform.position)
            : null;
        if (click)
        {
            LOG.Debug($"Empty Film click played: {click!.clip.name}, {name} ({_photonView.ViewID})");
        }
        else
        {
            LOG.Warning($"Empty Film click not played: {Revolver} gives no sound");
        }
    }

    [PunRPC]
    private void PhotosLeftRPC(int photosLeft, PhotonMessageInfo info)
    {
        if (SemiFunc.MasterOnlyRPC(info)) _photosLeft = photosLeft;
    }

    [PunRPC]
    private void TakePhotoRPC(int photographerViewID, PhotonMessageInfo info)
    {
        if (!SemiFunc.MasterOnlyRPC(info)) return;

        var photographer = SemiFunc.PlayerAvatarGetFromPhotonID(photographerViewID);
        if (photographer) TakePhoto(photographer, false);
    }

    [PunRPC]
    private void TakeShockPhotoRPC(int photographerViewID, PhotonMessageInfo info)
    {
        if (!SemiFunc.MasterOnlyRPC(info)) return;

        var photographer = SemiFunc.PlayerAvatarGetFromPhotonID(photographerViewID);
        if (photographer) TakePhoto(photographer, true);
    }

    private void TakePhoto(PlayerAvatar photographer, bool shock)
    {
        if (photographer.isLocal) Photo.Take(PhotoLens.Of(_physGrabObject), RenderersAtTheLens(), _photosLeft);
        // The game has already set off its own flash for a shock.
        if (!shock) PhotoFlash.GoOff(GetComponent<ValuableCamera>());
    }

    // The grab beams end on the Photo Camera in a ball wider than the lens, often right in front of it.
    private List<Renderer> RenderersAtTheLens()
    {
        var renderers = GetComponentsInChildren<Renderer>().ToList();
        // The shock that destroys the Photo Camera detaches its debris and smoke, which burst out around the lens.
        var debris = _physGrabObject.impactDetector.particles;
        if (debris && _physGrabObject.dead) renderers.AddRange(debris.GetComponentsInChildren<Renderer>());
        foreach (var grabber in _physGrabObject.playerGrabbing.Where(grabber => grabber))
        {
            renderers.AddRange(grabber.physGrabBeam.GetComponentsInChildren<Renderer>());
            renderers.AddRange(grabber.physGrabPoint.GetComponentsInChildren<Renderer>());
            renderers.AddRange(grabber.physGrabPointVisualGrid.GetComponentsInChildren<Renderer>());
        }

        return renderers;
    }

#if DEBUG
    /// <summary>On the Master, which alone holds the Film.</summary>
    public string DebugFilm => $"{_film.PhotosLeft}/{Film.Capacity} Photos left, next one in " +
                               $"{_film.TimeLeft(Time.time):F1} s";

    public string DebugPhotographer => _physGrabObject.lastPlayerGrabbing
        ? _physGrabObject.lastPlayerGrabbing.playerName
        : "none";

    public string DebugName => $"{name} ({_photonView.ViewID})";

    /// <summary>The next Photo of a replaced Film has no delay to wait for.</summary>
    public void DebugReplaceFilm(int photosLeft)
    {
        _film = new Film(photosLeft);
    }
#endif
}
