using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace ShowMeYourHands;

[HarmonyPatch]
internal static class NewRatkin_DrawEquipmentAimingScaled
{
    private static MethodBase target;

    public static bool Prepare()
    {
        if (!ModsConfig.IsActive("Solaris.RatkinRaceMod"))
        {
            return false;
        }

        target = AccessTools.Method("NewRatkin.GeneDrawScaleRenderPatches:DrawEquipmentAimingScaled",
            [typeof(Thing), typeof(Vector3), typeof(float), typeof(float)]);
        if (target == null)
        {
            Log.Warning("[ShowMeYourHands]: NewRatkinPlus scaled weapon renderer was not found; its weapon hands may require the replacement-renderer compatibility setting.");
            return false;
        }

        return true;
    }

    public static MethodBase TargetMethod() => target;

    public static void Postfix(Thing eq, Vector3 drawLoc, float aimAngle, float drawScale, bool __runOriginal)
    {
        if (!__runOriginal)
        {
            return;
        }

        if (PawnRenderer_DrawEquipmentAiming.TrySaveWeaponLocation(eq, drawLoc, aimAngle))
        {
            PawnRenderer_DrawEquipmentAiming.RecordScaledWeaponDraw(eq, drawScale);
        }
    }
}
