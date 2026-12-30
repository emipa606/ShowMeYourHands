using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ShowMeYourHands;

[StaticConstructorOnStartup]
public static class ShowMeYourHandsMain
{
    public static readonly bool CELoaded = ModLister.GetActiveModWithIdentifier("CETeam.CombatExtended", true) != null;

    public static readonly Dictionary<Thing, Tuple<Vector3, float>> weaponLocations = new();
    public static readonly Dictionary<ThingDef, Vector3> southOffsets = new();
    public static readonly Dictionary<ThingDef, Vector3> northOffsets = new();
    public static readonly Dictionary<ThingDef, Vector3> eastOffsets = new();
    public static readonly Dictionary<ThingDef, Vector3> westOffsets = new();
    public static Dictionary<Pawn, Graphic> mainHandGraphics = new();
    public static Dictionary<Pawn, Graphic> offHandGraphics = new();
    public static Dictionary<Pawn, float> pawnBodySizes = new();
    public static Dictionary<Pawn, bool> pawnsMissingAHand = new();
    public static Dictionary<Thing, Color> colorDictionary = new();
    public static readonly Dictionary<ThingDef, Color> raceDictionary = new();
    public static readonly List<ThingDef> allRaces;

    public static readonly MethodInfo CarryWeaponMethod =
        AccessTools.Method(typeof(PawnRenderUtility), nameof(PawnRenderUtility.CarryWeaponOpenly));

    public static readonly List<ThingDef> IsColorable;

    public static readonly Harmony harmony;

    public static readonly bool BabiesAndChildrenLoaded;

    public static readonly bool BigAndSmallLoaded;

    public static readonly bool MeleeAnimationsLoaded;

    // Null when Exosuit Framework is not loaded
    public static readonly Type ExosuitCoreType = AccessTools.TypeByName("Exosuit.Exosuit_Core");

    public static readonly MethodInfo GetBodySizeScaling;

    public static readonly bool OversizedWeaponLoaded;

    public static readonly bool EnableOversizedLoaded;

    private static readonly BodyPartDef HandDef;

    public static readonly Dictionary<HediffDef, Color> HediffColors;

    public static readonly List<string> knownPatches =
    [
        "Mlie.ShowMeYourHands",
        // Yayos Combat 3
        // Replaces weapon drawer
        "com.yayo.combat",
        "com.yayo.combat3",
        "Mlie.YayosCombat3",
        "com.yayo.yayoAni",
        "com.yayo.yayoAni.continued",
        // Dual Wield
        // Replaces weapon drawer if dual wielding
        "Roolo.DualWield",
        // Vanilla Expanded Framework
        "OskarPotocki.VFECore",
        "OskarPotocki.VEF",
        // Vanilla Weapons Expanded - Laser
        // Modifies weapon position for lasers
        "com.ogliss.rimworld.mod.VanillaWeaponsExpandedLaser",
        // JecsTools
        "jecstools.jecrell.comps.oversized",
        "rimworld.androitiers-jecrell.comps.oversized",
        "jecstools.jecrell.comps.installedpart",
        "rimworld.Ogliss.comps.oversized",
        "rimworld.jecrellpelador.comps.oversizedbigchoppa",
        // Adeptus Mechanicus, not sure what
        "com.ogliss.rimworld.mod.AdeptusMechanicus",
        // Faction Colors, not sure what
        "rimworld.ohu.factionColors.main",
        // Enable oversized weapons
        "rimworld.carnysenpai.enableoversizedweapons",
        // Modifies weapon position
        "com.github.automatic1111.gunplay",
        // Red Scare Framework
        // Modifies weapon position, not sure why
        "Chismar.RedScare",
        // [O21] Toolbox
        // Modifies weapon position for lasers
        "com.o21toolbox.rimworld.mod",
        // Rimlaser
        // Modifies weapon position for lasers
        "com.github.automatic1111.rimlaser",
        // Combat extended
        "CombatExtended.HarmonyCE",
        // Performance optimizer
        "PerformanceOptimizer.Main",
        // RIMMSqol
        "RIMMSqol",
        // Projectile position
        "Mlie.BetterProjectileOrigin",
        "Explorite.rimworld.mod.HarmonyPatches",
        "rimworld.Ogliss.comps.activator",
        // Customize Weapons
        "Vortex.CustomizeWeaponFramework",
        // RimDark 40k - Framework
        "Core40k.Mod",
        // Betrayal
        "mrk.betrayal.standalone",
        // SmartCombat
        "lordfelix.SmartCombat",
        // NewRatkinPlus
        "com.NewRatkin.rimworld.mod.genedrawscale",
        // combat motion and parry
        "choco.combatmotion.visuals",
        "choco.combatmotion.drawswap",
        // Kindred - Vampires & Werewolves of the Rim
        "local.kindred"
    ];

    static ShowMeYourHandsMain()
    {
        MeleeAnimationsLoaded =
            ModLister.GetActiveModWithIdentifier("co.uk.epicguru.meleeanimation", true) != null ||
            ModLister.GetActiveModWithIdentifier("tanyavonhart.kindred", true) != null;
        BabiesAndChildrenLoaded = ModLister.GetActiveModWithIdentifier("babies.and.children.continued", true) != null;
        BigAndSmallLoaded = ModLister.GetActiveModWithIdentifier("RedMattis.BetterPrerequisites", true) != null;

        if (BabiesAndChildrenLoaded)
        {
            var type = AccessTools.TypeByName("BabiesAndChildren.GraphicTools");
            if (type != null)
            {
                GetBodySizeScaling = type.GetMethod("GetBodySizeScaling");
            }

            LogMessage("BabiesAndChildren loaded, will compensate for children hand size");
        }

        OversizedWeaponLoaded = AccessTools.TypeByName("CompOversizedWeapon") != null;
        EnableOversizedLoaded =
            ModLister.GetActiveModWithIdentifier("CarnySenpai.EnableOversizedWeapons", true) != null;

        if (OversizedWeaponLoaded || EnableOversizedLoaded)
        {
            var allWeapons = DefDatabase<ThingDef>.AllDefsListForReading.Where(def => def.IsWeapon).ToList();
            foreach (var weapon in allWeapons)
            {
                saveWeaponOffsets(weapon);
            }

            LogMessage(
                $"OversizedWeapon loaded, will compensate positioning. Cached offsets for {allWeapons.Count} weapons");
        }

        var compProperties = new CompProperties { compClass = typeof(HandDrawer) };
        allRaces = DefDatabase<ThingDef>.AllDefsListForReading.Where(def => def.race != null && !def.IsCorpse)
            .OrderBy(def => def.label)
            .ToList();
        foreach (var thingDef in allRaces)
        {
            thingDef.comps?.Add(compProperties);
        }

        HandDef = DefDatabase<BodyPartDef>.GetNamedSilentFail("Hand");
        var partsHediffs =
            DefDatabase<HediffDef>.AllDefsListForReading.Where(def =>
                def.hediffClass == typeof(Hediff_AddedPart) && def.spawnThingOnRemoved != null);
        HediffColors = new Dictionary<HediffDef, Color>();
        foreach (var partsHediff in partsHediffs)
        {
            var techLevel = partsHediff.spawnThingOnRemoved.techLevel;
            HediffColors[partsHediff] = getColorFromTechLevel(techLevel);
        }

        LogMessage($"Cached {HediffColors.Count} hediffs colors");

        IsColorable = DefDatabase<ThingDef>.AllDefsListForReading.Where(def => def.HasComp(typeof(CompColorable)))
            .ToList();

        harmony = new Harmony("Mlie.ShowMeYourHands");

        harmony.PatchAll(Assembly.GetExecutingAssembly());

        if (ModLister.GetActiveModWithIdentifier("MalteSchulze.RIMMSqol", true) == null)
        {
            return;
        }

        LogMessage(
            "RIMMSqol loaded, will remove their destructive Prefixes for the rotation-methods", true);
        var original = typeof(Pawn_RotationTracker).GetMethod("FaceCell");
        if (original != null)
        {
            harmony.Unpatch(original, HarmonyPatchType.Prefix, "RIMMSqol");
        }

        original = typeof(Pawn_RotationTracker).GetMethod("Face");
        if (original != null)
        {
            harmony.Unpatch(original, HarmonyPatchType.Prefix, "RIMMSqol");
        }
    }

    public static void LogMessage(string message, bool forced = false, bool warning = false)
    {
        if (warning)
        {
            Log.Warning($"[ShowMeYourHands]: {message}");
            return;
        }

        if (!forced && !ShowMeYourHandsMod.instance.Settings.VerboseLogging)
        {
            return;
        }

        Log.Message($"[ShowMeYourHands]: {message}");
    }

    // Some races use their own hand BodyPartDef, so also accept the top part of the "Hands" group
    public static bool IsHandPart(BodyPartRecord part)
    {
        return part.def == HandDef || isInHandsGroup(part) && !isInHandsGroup(part.parent);
    }

    private static bool isInHandsGroup(BodyPartRecord part)
    {
        return part?.groups?.Any(group => group.defName == "Hands") == true;
    }

    public static bool ShowOnRaceByDefault(ThingDef race)
    {
        // Humanlike mechs from the Fortified framework are not flagged as Humanlike
        return race.race.Humanlike || race.thingClass?.GetInterface("Fortified.IHumanlikeMech") != null;
    }

    public static bool HediffContainsHand(BodyPartRecord addedPart)
    {
        if (IsHandPart(addedPart))
        {
            return true;
        }

        if (addedPart.parts == null || !addedPart.parts.Any())
        {
            return false;
        }

        return addedPart.parts.Any(HediffContainsHand);
    }


    public static Mesh GetMeshFromPawn(Pawn pawn, bool flipped = false)
    {
        var size = Vector2.one * (pawnBodySizes[pawn] * ShowMeYourHandsMod.instance.Settings.BaseHandSize);
        return MeshPool.GridPlane(size, flipped);
    }

    public static Pawn TryGetWeaponOwner(Thing weapon)
    {
        if (weapon?.ParentHolder is Pawn_EquipmentTracker equipmentTracker)
        {
            return equipmentTracker.pawn;
        }

        return weapon?.ParentHolder as Pawn;
    }

    private static Color getColorFromTechLevel(TechLevel techLevel)
    {
        switch (techLevel)
        {
            case TechLevel.Neolithic:
                return ThingDefOf.WoodLog.stuffProps.color;
            case TechLevel.Industrial:
                return ThingDefOf.Steel.stuffProps.color;
            case TechLevel.Spacer:
                return ThingDefOf.Silver.stuffProps.color;
            case TechLevel.Ultra:
                return ThingDefOf.Gold.stuffProps.color;
            case TechLevel.Archotech:
                return ThingDefOf.Plasteel.stuffProps.color;
            default:
                return ThingDefOf.Steel.stuffProps.color;
        }
    }


    private static void saveWeaponOffsets(ThingDef weapon)
    {
        if (OversizedWeaponLoaded)
        {
            saveOversizedWeaponOffsets(weapon);
            return;
        }

        if (!EnableOversizedLoaded || weapon.graphicData == null)
        {
            return;
        }

        saveGraphicWeaponOffsets(weapon, weapon.graphicData);
    }

    private static void saveOversizedWeaponOffsets(ThingDef weapon)
    {
        var thingComp = weapon.comps.FirstOrDefault(y => y.GetType().ToString().Contains("CompOversizedWeapon"));
        if (thingComp == null)
        {
            return;
        }

        var fields = thingComp.GetType().GetFields().Where(info => info.Name.Contains("Offset"));
        foreach (var fieldInfo in fields)
        {
            saveOversizedOffsetField(weapon, thingComp, fieldInfo);
        }
    }

    private static void saveOversizedOffsetField(ThingDef weapon, object thingComp, FieldInfo fieldInfo)
    {
        var value = fieldInfo.GetValue(thingComp) is Vector3 vector ? vector : Vector3.zero;
        switch (fieldInfo.Name)
        {
            case "northOffset":
                northOffsets[weapon] = value;
                break;
            case "southOffset":
                southOffsets[weapon] = value;
                break;
            case "westOffset":
                westOffsets[weapon] = value;
                break;
            case "eastOffset":
                eastOffsets[weapon] = value;
                break;
        }
    }

    private static void saveGraphicWeaponOffsets(ThingDef weapon, GraphicData graphicData)
    {
        var baseOffset = graphicData.drawOffset;

        northOffsets[weapon] = graphicData.drawOffsetNorth ?? baseOffset;
        southOffsets[weapon] = graphicData.drawOffsetSouth ?? baseOffset;
        eastOffsets[weapon] = graphicData.drawOffsetEast ?? baseOffset;
        westOffsets[weapon] = graphicData.drawOffsetWest ?? baseOffset;
    }
}