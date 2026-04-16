using HarmonyLib;
using UnityEngine;

namespace ThrowableItems;

[HarmonyPatch(typeof(PhysGrabber), "StartGrabbingPhysObject")]
internal static class PhysGrabberStartGrabbingPhysObjectPatch
{
    [HarmonyPrefix]
    static bool Prefix(PhysGrabber __instance, PhysGrabObject _physGrabObject)
    {
        ThrowableItemsRuntime? runtime = ThrowableItems.Instance?.Runtime;

        if (runtime == null || _physGrabObject == null)
        {
            return true;
        }

        return runtime.CanStartGrabbingLocal(__instance, _physGrabObject);
    }
}

[HarmonyPatch(typeof(PhysGrabObject), "Throw")]
internal static class PhysGrabObjectThrowPatch
{
    [HarmonyPrefix]
    static bool Prefix(PhysGrabObject __instance, PhysGrabber player)
    {
        ThrowableItemsRuntime? runtime = ThrowableItems.Instance?.Runtime;

        if (runtime == null || !runtime.TryConsumePendingThrow(__instance, out var throwData))
        {
            return true;
        }

        Vector3 torqueAxis = Camera.main != null ? Camera.main.transform.right : Vector3.right;

        float mass = __instance.rb.mass;
        float heavyFactor = Mathf.Clamp01((mass - 1f) / 8f);

        // R.E.P.O splits upgrades into throwStrength and grabStrength.
        // Visible "Strength" upgrades affect grabStrength, so weight it for heavy throws.
        float throwBonus = Mathf.Max(0f, player.throwStrength);
        float strengthBonus = Mathf.Max(0f, player.grabStrength - 1f) * 0.25f;
        float combinedBonus = throwBonus + strengthBonus;
        float strengthMultiplier = 1f + combinedBonus * heavyFactor;

        __instance.rb.AddForce(throwData.direction * (throwData.force * strengthMultiplier), ForceMode.Impulse);
        __instance.rb.AddTorque(torqueAxis * 5f, ForceMode.Impulse);

        return false;
    }
}