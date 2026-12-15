using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using VepMod.VepFramework;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

namespace VepMod.Photography;

/// <summary>
///     On every object that carries the game's <see cref="ValuableCamera" />, on every client. The Interact key of the
///     player holding it asks the Master for a Photo; the Master broadcasts the Photos it accepts.
/// </summary>
public sealed class PhotoCamera : MonoBehaviour
{
    private static readonly VepLogger LOG = VepLogger.Create<PhotoCamera>();

    private PhotonView _photonView;
    private PhysGrabObject _physGrabObject;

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

        LOG.Debug($"Photo accepted: asked for by {player!.playerName}, who holds {name} ({_photonView.ViewID})");
        if (SemiFunc.IsMultiplayer())
        {
            _photonView.RPC(nameof(TakePhotoRPC), RpcTarget.All, player.photonView.ViewID);
        }
        else
        {
            TakePhoto(player);
        }
    }

    [PunRPC]
    private void TakePhotoRPC(int photographerViewID, PhotonMessageInfo info)
    {
        if (!SemiFunc.MasterOnlyRPC(info)) return;

        var photographer = SemiFunc.PlayerAvatarGetFromPhotonID(photographerViewID);
        if (photographer) TakePhoto(photographer);
    }

    private void TakePhoto(PlayerAvatar photographer)
    {
        if (photographer.isLocal) Photo.Take(PhotoLens.Of(_physGrabObject), RenderersAtTheLens());
        PhotoFlash.GoOff(GetComponent<ValuableCamera>());
    }

    // The grab beams end on the Photo Camera in a ball wider than the lens, often right in front of it.
    private List<Renderer> RenderersAtTheLens()
    {
        var renderers = GetComponentsInChildren<Renderer>().ToList();
        foreach (var grabber in _physGrabObject.playerGrabbing.Where(grabber => grabber))
        {
            renderers.AddRange(grabber.physGrabBeam.GetComponentsInChildren<Renderer>());
            renderers.AddRange(grabber.physGrabPoint.GetComponentsInChildren<Renderer>());
            renderers.AddRange(grabber.physGrabPointVisualGrid.GetComponentsInChildren<Renderer>());
        }

        return renderers;
    }
}
