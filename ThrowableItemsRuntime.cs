using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using REPOLib.Modules;
using UnityEngine;

namespace ThrowableItems;

internal class ThrowableItemsRuntime
{
    private const float RegrabDelaySeconds = 1f;
    private const float DirectionEpsilon = 0.0001f;

    private readonly Dictionary<PhysGrabObject, (Vector3 direction, float force)> _pendingThrows = new();
    private readonly Dictionary<PhysGrabObject, float> _localRegrabBlockUntil = new();

    private Vector3 _lastCameraForward = Vector3.forward;
    private bool _hasLastCameraForward;

    public void Tick()
    {
        Camera? camera = Camera.main;
        
        if (camera == null)
        {
            return;
        }

        Vector3 currentForward = camera.transform.forward;
        Vector3 previousForward = _hasLastCameraForward ? _lastCameraForward : currentForward;
        _lastCameraForward = Vector3.Slerp(_lastCameraForward, currentForward, 0.2f);
        _hasLastCameraForward = true;

        if (!Input.GetKeyDown(ThrowableItems.ThrowKey.Value))
        {
            return;
        }

        PhysGrabber? grabber = PhysGrabber.instance;

        if (grabber == null || !grabber.isLocal || !grabber.grabbed)
        {
            return;
        }

        PhysGrabObject? grabbedObject = grabber.grabbedPhysGrabObject;

        if (grabbedObject == null)
        {
            return;
        }

        if (grabbedObject.hasHinge && grabbedObject.hinge != null && !grabbedObject.hinge.dead && !grabbedObject.hinge.broken)
        {
            return;
        }

        Vector3 directionVector = currentForward - previousForward;

        if (directionVector.sqrMagnitude > DirectionEpsilon) directionVector.Normalize();
        else directionVector = currentForward;

        float dotClamped = Mathf.Clamp01(Vector3.Dot(currentForward, previousForward));
        float blendFactor = 1f - Mathf.Pow(dotClamped, 3f);
        Vector3 throwDirection = Vector3.Slerp(currentForward, directionVector, blendFactor).normalized;
        float force = ThrowableItems.ThrowForce.Value;

        _localRegrabBlockUntil[grabbedObject] = Time.time + RegrabDelaySeconds;
        _pendingThrows[grabbedObject] = (throwDirection, force);

        if (SemiFunc.IsMultiplayer() && !PhotonNetwork.IsMasterClient)
        {
            ThrowableItems.ThrowEvent?.RaiseEvent(
                new object[]
                {
                    grabbedObject.photonView.ViewID,
                    throwDirection.x,
                    throwDirection.y,
                    throwDirection.z,
                    force
                },
                NetworkingEvents.RaiseMasterClient,
                SendOptions.SendReliable
            );
        }

        grabber.ReleaseObject(-1, 0.1f);
    }

    public void OnThrowEvent(EventData eventData)
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer())
        {
            return;
        }

        if (eventData.CustomData is not object[] data || data.Length < 5)
        {
            return;
        }

        int viewID = (int)data[0];
        var direction = new Vector3((float)data[1], (float)data[2], (float)data[3]);
        float force = (float)data[4];

        PhotonView view = PhotonView.Find(viewID);

        if (view == null)
        {
            return;
        }

        PhysGrabObject? grabObject = view.GetComponent<PhysGrabObject>();
        
        if (grabObject == null)
        {
            return;
        }

        if (ThrowableItems.HostForce.Value)
        {
            force = ThrowableItems.ThrowForce.Value;
        }

        _pendingThrows[grabObject] = (direction, force);
    }

    public bool CanStartGrabbingLocal(PhysGrabber grabber, PhysGrabObject grabObject)
    {
        if (!grabber.isLocal)
        {
            return true;
        }

        if (!_localRegrabBlockUntil.TryGetValue(grabObject, out float blockUntil))
        {
            return true;
        }

        if (Time.time >= blockUntil)
        {
            _localRegrabBlockUntil.Remove(grabObject);

            return true;
        }

        return false;
    }

    public bool TryConsumePendingThrow(PhysGrabObject grabObject, out (Vector3 direction, float force) throwData)
    {
        if (!_pendingThrows.TryGetValue(grabObject, out throwData))
        {
            return false;
        }

        _pendingThrows.Remove(grabObject);

        return true;
    }
}