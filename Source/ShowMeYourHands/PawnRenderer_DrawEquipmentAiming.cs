using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ShowMeYourHands;

public static class PawnRenderer_DrawEquipmentAiming
{
    private static readonly Dictionary<Thing, float> drawnWeapons = new();
    private static readonly HashSet<Thing> locatedWeapons = [];
    private static int drawnFrame = -1;
    private static int locationFrame = -1;

    public static void RecordWeaponDraw(Thing weapon)
    {
        RecordScaledWeaponDraw(weapon, 1f);
    }

    public static void RecordScaledWeaponDraw(Thing weapon, float scale)
    {
        var frame = Time.frameCount;
        if (drawnFrame != frame)
        {
            drawnWeapons.Clear();
            drawnFrame = frame;
        }

        drawnWeapons[weapon] = scale;
    }

    public static bool WasWeaponDrawn(Thing weapon)
    {
        return drawnFrame == Time.frameCount && drawnWeapons.ContainsKey(weapon);
    }

    public static float WeaponDrawScale(Thing weapon)
    {
        return drawnFrame == Time.frameCount && drawnWeapons.TryGetValue(weapon, out var scale) ? scale : 1f;
    }

    public static void ConfirmWeaponDraw(Thing eq, bool __runOriginal)
    {
        if (__runOriginal || ShowMeYourHandsMod.instance.Settings.AssumeReplacementWeaponDrawn &&
            locationFrame == Time.frameCount && locatedWeapons.Contains(eq))
        {
            if (!WasWeaponDrawn(eq))
            {
                RecordWeaponDraw(eq);
            }
        }
    }

    public static void SaveWeaponLocation(ref Thing eq, ref Vector3 drawLoc, ref float aimAngle)
    {
        TrySaveWeaponLocation(eq, drawLoc, aimAngle);
    }

    internal static bool TrySaveWeaponLocation(Thing eq, Vector3 drawLoc, float aimAngle)
    {
        var owner = ShowMeYourHandsMain.TryGetWeaponOwner(eq);
        if (owner != null)
        {
            var cachedLocation = drawLoc - owner.DrawPos;
            if (cachedLocation.MagnitudeHorizontalSquared() > 0.81f)
            {
                return false;
            }

            ShowMeYourHandsMain.weaponLocations[eq] = new Tuple<Vector3, float>(cachedLocation, aimAngle);
        }
        else
        {
            ShowMeYourHandsMain.weaponLocations[eq] = new Tuple<Vector3, float>(drawLoc, aimAngle);
        }

        if (locationFrame != Time.frameCount)
        {
            locatedWeapons.Clear();
            locationFrame = Time.frameCount;
        }

        locatedWeapons.Add(eq);
        return true;
    }
}