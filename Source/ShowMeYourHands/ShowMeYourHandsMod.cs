using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Mlie;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ShowMeYourHands;

[StaticConstructorOnStartup]
internal class ShowMeYourHandsMod : Mod
{
    private const int LeftClick = 0;

    private const int RightClick = 1;

    private const int ButtonSpacer = 200;

    private const float ColumnSpacer = 0.1f;

    private const string WeaponSearchControl = "SMYH.WeaponSearch";

    /// <summary>
    ///     The instance of the settings to be read by the mod
    /// </summary>
    public static ShowMeYourHandsMod instance;

    private static readonly Vector2 buttonSize = new(120f, 25f);
    private static readonly Vector2 iconButtonSize = new(25f, 25f);

    private static readonly Vector2 weaponSize = new(200f, 200f);

    private static readonly Vector2 iconSize = new(24f, 24f);

    private static readonly Vector2 handSize = new(43f, 43f);

    private static float leftSideWidth;

    private static Listing_Standard listingStandard;
    private static string searchText;

    private static Vector3 currentMainHand;

    private static Vector3 currentOffHand;

    private static bool currentHasOffHand;

    private static bool currentNoHands;

    private static bool currentMainBehind;

    private static bool currentOffBehind;

    private static Vector2 tabsScrollPosition;

    private static Vector2 summaryScrollPosition;

    private static Vector2 raceScrollPosition;

    private static List<string> selectedHasManualDefs;

    private static string currentVersion;

    private static Dictionary<string, int> totalWeaponsByMod = new();

    private static Dictionary<string, int> fixedWeaponsByMod = new();

    public static HashSet<string> definedByDef;

    private static string selectedSubDef;

    /// <summary>
    ///     The private settings
    /// </summary>
    public readonly ShowMeYourHandsModSettings Settings;

    private float currentMainRotation;

    private float currentOffRotation;

    private string searchString;
    private ThingStyleDef selectedWeaponStyle;
    private Rect weaponRect;

    /// <summary>
    ///     Constructor
    /// </summary>
    /// <param name="content"></param>
    public ShowMeYourHandsMod(ModContentPack content)
        : base(content)
    {
        ParseHelper.Parsers<SaveableVector3>.Register(SaveableVector3.FromString);
        instance = this;
        Settings = GetSettings<ShowMeYourHandsModSettings>();

        Settings.ManualMainHandPositions ??= new Dictionary<string, SaveableVector3>();

        Settings.ManualOffHandPositions ??= new Dictionary<string, SaveableVector3>();

        Settings.ManualMainHandRotations ??= new Dictionary<string, float>();

        Settings.ManualOffHandRotations ??= new Dictionary<string, float>();

        currentVersion =
            VersionFromManifest.GetVersionFromModMetaData(content.ModMetaData);
    }


    private static string SelectedDef
    {
        get;
        set
        {
            if (value == "Settings")
            {
                updateWeaponStatistics();
            }

            field = value;
        }
    } = "Settings";

    private static List<ThingDef> AllWeapons
    {
        get
        {
            if (field == null || field.Count == 0)
            {
                field = (from weapon in DefDatabase<ThingDef>.AllDefsListForReading
                    where weapon.IsWeapon && !IsShield(weapon)
                    orderby weapon.label
                    select weapon).ToList();
            }

            return field;
        }
    }

    private static Graphic HandTex
    {
        get
        {
            field ??= GraphicDatabase.Get<Graphic_Multi>("HandIcon", ShaderDatabase.CutoutSkin,
                new Vector2(1f, 1f),
                PawnSkinColors.GetSkinColor(0.5f), PawnSkinColors.GetSkinColor(0.5f));

            return field;
        }
    }

    /// <summary>
    ///     The settings-window
    /// </summary>
    /// <param name="inRect"></param>
    public override void DoSettingsWindowContents(Rect inRect)
    {
        base.DoSettingsWindowContents(inRect);

        var rect2 = inRect.ContractedBy(1);
        leftSideWidth = rect2.ContractedBy(10).width / 5 * 2;

        listingStandard = new Listing_Standard();

        drawOptions(rect2);
        drawTabsList(rect2);
        Settings.Write();
    }

    /// <summary>
    ///     The title for the mod-settings
    /// </summary>
    /// <returns></returns>
    public override string SettingsCategory()
    {
        return "Show Me Your Hands";
    }

    public override void WriteSettings()
    {
        base.WriteSettings();
        ShowMeYourHandsMain.pawnBodySizes.Clear();
        RimWorld_MainMenuDrawer_MainMenuOnGUI.UpdateHandDefinitions();
        searchString = string.Empty;
    }

    public static bool IsShield(ThingDef weapon)
    {
        var isShield = false;
        if (weapon.weaponTags == null)
        {
            return false;
        }

        foreach (var tag in weapon.weaponTags)
        {
            switch (tag)
            {
                case "Shield_Sidearm":
                case "Shield_NoSidearm":
                    continue;
            }

            if (tag.Contains("_ValidSidearm"))
            {
                continue;
            }

            if (tag.Contains("ShieldSafe"))
            {
                continue;
            }

            if (!tag.ToLower().Contains("shield"))
            {
                continue;
            }

            isShield = true;
        }

        return isShield;
    }

    private static void drawButton(Action action, string text, Vector2 pos)
    {
        var rect = new Rect(pos.x, pos.y, buttonSize.x, buttonSize.y);
        if (!Widgets.ButtonText(rect, text, true, false, Color.white))
        {
            return;
        }

        SoundDefOf.Designate_DragStandard_Changed.PlayOneShotOnCamera();
        action();
    }

    private static void updateWeaponStatistics()
    {
        totalWeaponsByMod = new Dictionary<string, int>();
        fixedWeaponsByMod = new Dictionary<string, int>();
        foreach (var currentWeapon in AllWeapons)
        {
            var weaponModName = currentWeapon.modContentPack?.Name;
            if (string.IsNullOrEmpty(weaponModName))
            {
                weaponModName = "SMYH.unknown".Translate();
            }

            if (!totalWeaponsByMod.TryAdd(weaponModName, 1))
            {
                totalWeaponsByMod[weaponModName]++;
            }

            if (definedByDef?.Contains(currentWeapon.defName) == false &&
                !instance.Settings.ManualMainHandPositions.ContainsKey(currentWeapon.defName))
            {
                continue;
            }

            if (!fixedWeaponsByMod.TryAdd(weaponModName, 1))
            {
                fixedWeaponsByMod[weaponModName]++;
            }
        }
    }

    private static bool drawIcon(ThingDef thingDef, ThingStyleDef style, Rect rect, Vector3 mainHandPosition,
        Vector3 offHandPosition, float mainHandRotation, float offHandRotation)
    {
        if (thingDef == null)
        {
            return false;
        }

        var texture = style?.Graphic?.MatSingle.mainTexture ?? Widgets.GetIconFor(thingDef, out _);

        if (texture == null)
        {
            return false;
        }

        var rectOuter = rect.ExpandedBy(5);
        var rectLine = rect.ExpandedBy(2);
        Widgets.DrawBoxSolid(rectOuter, Color.grey);
        Widgets.DrawBoxSolid(rectLine, new ColorInt(42, 43, 44).ToColor);
        const int handPositionFactor = 200;
        var weaponMiddle = weaponSize.x / 2;

        var mainHandCoords = new Vector2(
            weaponMiddle + (mainHandPosition.x * handPositionFactor) - (handSize.x / 2),
            weaponMiddle - (mainHandPosition.z * handPositionFactor) - (handSize.y / 2));
        var offHandCoords = new Vector2(
            weaponMiddle + (offHandPosition.x * handPositionFactor) - (handSize.x / 2),
            weaponMiddle - (offHandPosition.z * handPositionFactor) - (handSize.y / 2));

        var mainHandRect = new Rect(rect.x + mainHandCoords.x, rect.y + mainHandCoords.y,
            handSize.x,
            handSize.y);
        var offHandRect = new Rect(rect.x + offHandCoords.x, rect.y + offHandCoords.y,
            handSize.x,
            handSize.y);

        if (!currentNoHands)
        {
            if (currentMainBehind)
            {
                drawTextureRotatedLocal(mainHandRect, HandTex.MatEast.mainTexture, mainHandRotation);
            }

            if (currentHasOffHand && currentOffBehind)
            {
                drawTextureRotatedLocal(offHandRect, HandTex.MatEast.mainTexture, offHandRotation);
            }
        }

        if (thingDef.IsRangedWeapon)
        {
            drawTextureRotatedLocal(rect, texture,
                thingDef.equippedAngleOffset);
        }
        else
        {
            GUI.DrawTexture(rect, texture);
        }

        if (currentNoHands)
        {
            return true;
        }

        if (!currentMainBehind)
        {
            drawTextureRotatedLocal(mainHandRect, HandTex.MatSouth.mainTexture, mainHandRotation);
        }

        if (currentHasOffHand && !currentOffBehind)
        {
            drawTextureRotatedLocal(offHandRect, HandTex.MatSouth.mainTexture, offHandRotation);
        }

        return true;
    }

    private static void drawTextureRotatedLocal(Rect rect, Texture texture, float angle)
    {
        if (angle == 0f)
        {
            GUI.DrawTexture(rect, texture);
            return;
        }

        var matrix = GUI.matrix;
        try
        {
            UI.RotateAroundPivot(angle, rect.center);
            GUI.DrawTexture(rect, texture);
        }
        finally
        {
            GUI.matrix = matrix;
        }
    }

    private void drawOptions(Rect rect)
    {
        var frameRect = getOptionsFrameRect(rect);
        if (SelectedDef == null)
        {
            return;
        }

        switch (SelectedDef)
        {
            case "Settings":
                drawSettingsOptions(frameRect);
                return;
            case "ShowOnRaces":
                drawShowOnRacesOptions(frameRect);
                return;
            default:
                drawWeaponOptions(frameRect);
                return;
        }
    }

    private static Rect getOptionsFrameRect(Rect rect)
    {
        var optionsOuterContainer = rect.ContractedBy(10);
        optionsOuterContainer.x += leftSideWidth + ColumnSpacer;
        optionsOuterContainer.width -= leftSideWidth + ColumnSpacer;
        Widgets.DrawBoxSolid(optionsOuterContainer, Color.grey);
        var optionsInnerContainer = optionsOuterContainer.ContractedBy(1);
        Widgets.DrawBoxSolid(optionsInnerContainer, new ColorInt(42, 43, 44).ToColor);
        var frameRect = optionsInnerContainer.ContractedBy(10);
        frameRect.x = leftSideWidth + ColumnSpacer + 20;
        frameRect.y += 15;
        frameRect.height -= 15;
        return frameRect;
    }

    private void drawSettingsOptions(Rect frameRect)
    {
        listingStandard.Begin(frameRect);
        drawSettingsManualButtons();
        drawSettingsCheckboxes();
        listingStandard.GapLine();
        listingStandard.End();
        drawSettingsSummary(frameRect);
    }

    private static void drawSettingsManualButtons()
    {
        if (instance.Settings.ManualMainHandPositions.Count == 0 && instance.Settings.ManualStyleHands.Count == 0)
        {
            listingStandard.Gap((buttonSize.y * 2) + 12);
            return;
        }

        var copyPoint = listingStandard.Label("SMYH.copy.label".Translate(), -1F, "SMYH.copy.tooltip".Translate());
        drawButton(() => { copyChangedWeapons(); }, "SMYH.copy.button".Translate(),
            new Vector2(copyPoint.position.x + ButtonSpacer, copyPoint.position.y));
        listingStandard.Gap();
        var labelPoint =
            listingStandard.Label("SMYH.resetall.label".Translate(), -1F, "SMYH.resetall.tooltip".Translate());
        drawButton(resetAllWeaponsManualValues, "SMYH.resetall.button".Translate(),
            new Vector2(labelPoint.position.x + ButtonSpacer, labelPoint.position.y));

        if (string.IsNullOrEmpty(selectedSubDef) || selectedHasManualDefs.Count <= 0)
        {
            return;
        }

        drawButton(() => { copyChangedWeapons(true); }, "SMYH.copyselected.button".Translate(),
            new Vector2(copyPoint.position.x + ButtonSpacer + buttonSize.x + 10, copyPoint.position.y));
        drawButton(resetSelectedWeaponsManualValues, "SMYH.resetselected.button".Translate(),
            new Vector2(labelPoint.position.x + ButtonSpacer + buttonSize.x + 10, labelPoint.position.y));
    }

    private static void resetAllWeaponsManualValues()
    {
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("SMYH.resetall.confirm".Translate(),
            delegate
            {
                instance.Settings.ResetManualValues();
                updateWeaponStatistics();
            }));
    }

    private static void resetSelectedWeaponsManualValues()
    {
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            "SMYH.resetselected.confirm".Translate(selectedSubDef),
            delegate
            {
                foreach (var weaponDef in from ThingDef weapon in AllWeapons
                         where weapon.modContentPack == null && selectedSubDef == "SMYH.unknown".Translate() ||
                               weapon.modContentPack?.Name == selectedSubDef
                         select weapon)
                {
                    WhandCompProps whandCompProps = null;
                    ResetOneWeapon(weaponDef, ref whandCompProps);
                    WeaponStyleHands.ResetAll(weaponDef);
                }

                selectedHasManualDefs = [];
                updateWeaponStatistics();
            }));
    }

    private void drawSettingsCheckboxes()
    {
        Settings.BaseHandSize = listingStandard.SliderLabeled(
            "SMYH.basehandsize.label".Translate(Settings.BaseHandSize.ToStringPercent()),
            Settings.BaseHandSize, 0.1f, 2f,
            tooltip: "SMYH.basehandsize.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.logging.label".Translate(), ref Settings.VerboseLogging,
            "SMYH.logging.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.rotation.label".Translate(), ref Settings.Rotation,
            "SMYH.rotation.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.replacementrenderer.label".Translate(),
            ref Settings.AssumeReplacementWeaponDrawn, "SMYH.replacementrenderer.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.matcharmor.label".Translate(), ref Settings.MatchArmorColor,
            "SMYH.matcharmor.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.matchartificiallimb.label".Translate(),
            ref Settings.MatchArtificialLimbColor,
            "SMYH.matchartificiallimb.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.matchhandamounts.label".Translate(),
            ref Settings.MatchHandAmounts,
            "SMYH.matchhandamounts.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.resizehands.label".Translate(), ref Settings.ResizeHands,
            "SMYH.resizehands.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.repositionhands.label".Translate(),
            ref Settings.RepositionHands,
            "SMYH.repositionhands.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.showwhencarry.label".Translate(),
            ref Settings.ShowWhenCarry,
            "SMYH.showwhencarry.tooltip".Translate());
        listingStandard.CheckboxLabeled("SMYH.showothertimes.label".Translate(),
            ref Settings.ShowOtherTmes,
            "SMYH.showothertimes.tooltip".Translate());
        if (Settings.ShowOtherTmes)
        {
            Settings.ShowCrawling = false;
        }
        else
        {
            listingStandard.CheckboxLabeled("SMYH.showcrawling.label".Translate(),
                ref Settings.ShowCrawling,
                "SMYH.showcrawling.tooltip".Translate());
        }

        listingStandard.CheckboxLabeled("SMYH.showhandscolonistsonly.label".Translate(),
            ref Settings.ShowHandsOnlyOnColonists,
            "SMYH.showhandscolonistsonly.tooltip".Translate());

        if (currentVersion == null)
        {
            return;
        }

        listingStandard.Gap();
        GUI.contentColor = Color.gray;
        listingStandard.Label("SMYH.version.label".Translate(currentVersion));
        GUI.contentColor = Color.white;
    }

    private static void drawSettingsSummary(Rect frameRect)
    {
        var tabFrameRect = frameRect;
        tabFrameRect.y += listingStandard.CurHeight;
        tabFrameRect.height -= listingStandard.CurHeight;
        var tabContentRect = tabFrameRect;
        tabContentRect.x = 0;
        tabContentRect.y = 0;
        if (totalWeaponsByMod.Count == 0)
        {
            updateWeaponStatistics();
        }

        tabContentRect.height = (totalWeaponsByMod.Count * 25f) + 15;
        Widgets.BeginScrollView(tabFrameRect, ref summaryScrollPosition, tabContentRect);
        listingStandard.Begin(tabContentRect);
        foreach (var keyValuePair in totalWeaponsByMod)
        {
            var fixedWeapons = 0;
            if (fixedWeaponsByMod.TryGetValue(keyValuePair.Key, out var value))
            {
                fixedWeapons = value;
            }

            var percent = fixedWeapons / (decimal)keyValuePair.Value * 100;
            GUI.color = getColorFromPercent(percent);

            if (listingStandard.ListItemSelectable(
                    $"{keyValuePair.Key} {Math.Round(percent)}% ({fixedWeapons}/{keyValuePair.Value})",
                    Color.yellow,
                    out _,
                    selectedSubDef == keyValuePair.Key))
            {
                selectedSubDef = selectedSubDef == keyValuePair.Key ? null : keyValuePair.Key;
            }

            GUI.color = Color.white;
        }

        listingStandard.End();
        Widgets.EndScrollView();
    }

    private static void drawShowOnRacesOptions(Rect frameRect)
    {
        listingStandard.Begin(frameRect);
        var labelRect = listingStandard.GetRect(25);
        Widgets.Label(labelRect, "SMYH.showonraces.label".Translate());
        if (Widgets.ButtonText(labelRect.RightHalf(), "SMYH.showonraces.reset".Translate()))
        {
            instance.Settings.RaceSizeMultipliers.Clear();
            foreach (var raceDef in ShowMeYourHandsMain.allRaces)
            {
                instance.Settings.ShowOnRace[raceDef.defName] = ShowMeYourHandsMain.ShowOnRaceByDefault(raceDef);
            }
        }

        searchText = listingStandard.TextEntryLabeled("SMYH.showonraces.search".Translate(), searchText);
        var filteredRaces = ShowMeYourHandsMain.allRaces;
        if (!string.IsNullOrEmpty(searchText))
        {
            filteredRaces = ShowMeYourHandsMain.allRaces.Where(def =>
                def.label.ToLower().Contains(searchText.ToLower()) ||
                def.defName.ToLower().Contains(searchText.ToLower()) ||
                def.modContentPack?.Name.ToLower().Contains(searchText.ToLower()) == true).ToList();
        }

        listingStandard.End();

        var scrollViewHeight = (filteredRaces.Count * 25f) + 15;
        var scrollRect = new Rect(frameRect.x, frameRect.y + listingStandard.CurHeight, frameRect.width,
            frameRect.height - listingStandard.CurHeight);
        var scrollContentRect = new Rect(0, 0, scrollRect.width - 16, scrollViewHeight);
        Widgets.BeginScrollView(scrollRect, ref raceScrollPosition, scrollContentRect);
        var scrollListing = new Listing_Standard();
        scrollListing.Begin(scrollContentRect);

        foreach (var raceDef in filteredRaces)
        {
            instance.Settings.ShowOnRace.TryGetValue(raceDef.defName, out var show);
            var rowRect = scrollListing.GetRect(25f);
            Widgets.ThingIcon(new Rect(rowRect.x, rowRect.y, iconSize.x, iconSize.y), raceDef);
            var sliderRect = new Rect(rowRect.xMax - 184f, rowRect.y + 4f, 150f, rowRect.height - 4f);
            var valueRect = new Rect(sliderRect.x - 55f, rowRect.y, 50f, rowRect.height);
            var nameRect = new Rect(rowRect.x + iconSize.x + 4f, rowRect.y,
                valueRect.x - rowRect.x - iconSize.x - 8f, rowRect.height);
            Widgets.Label(nameRect, $"{raceDef.LabelCap} ({raceDef.defName})".Truncate(nameRect.width));
            Widgets.Checkbox(rowRect.xMax - 24f, rowRect.y, ref show);
            TooltipHandler.TipRegion(nameRect, $"{raceDef.LabelCap} ({raceDef.defName})\n\n{raceDef.description}");
            instance.Settings.ShowOnRace[raceDef.defName] = show;
            if (show)
            {
                drawRaceSizeSlider(raceDef, valueRect, sliderRect);
            }
        }

        scrollListing.End();
        Widgets.EndScrollView();
    }

    private static void drawRaceSizeSlider(ThingDef raceDef, Rect valueRect, Rect sliderRect)
    {
        var multiplier = instance.Settings.RaceSizeMultipliers.GetValueOrDefault(raceDef.defName, 1f);

        Widgets.Label(valueRect, multiplier.ToStringPercent());
        multiplier = Widgets.HorizontalSlider(sliderRect, multiplier, 0.1f, 3f, roundTo: 0.05f);
        TooltipHandler.TipRegion(sliderRect, "SMYH.showonraces.sizemultiplier.tooltip".Translate());

        if (Mathf.Approximately(multiplier, 1f))
        {
            instance.Settings.RaceSizeMultipliers.Remove(raceDef.defName);
        }
        else
        {
            instance.Settings.RaceSizeMultipliers[raceDef.defName] = multiplier;
        }
    }

    private void drawWeaponOptions(Rect frameRect)
    {
        listingStandard.Begin(frameRect);
        var currentDef = DefDatabase<ThingDef>.GetNamedSilentFail(SelectedDef);
        if (currentDef == null)
        {
            listingStandard.Label("SMYH.error.weapon".Translate(SelectedDef));
            listingStandard.End();
            return;
        }

        var compProperties = WeaponStyleHands.Get(currentDef, selectedWeaponStyle);
        if (compProperties == null)
        {
            listingStandard.Label("SMYH.error.hands".Translate(SelectedDef));
            listingStandard.End();
            return;
        }

        var labelPoint = drawWeaponDefinitionInfo(currentDef);
        drawStyleSelector(currentDef, labelPoint);
        initializeCurrentWeaponState(compProperties);
        if (!drawWeaponPreview(currentDef, labelPoint))
        {
            listingStandard.Label("SMYH.error.texture".Translate(SelectedDef));
            listingStandard.End();
            return;
        }

        var lastMainLabel = drawWeaponHandControls(compProperties);
        updateScrollWheelHandRotation();
        drawWeaponActionButtons(lastMainLabel, currentDef, compProperties);
        listingStandard.End();
    }

    private static Rect drawWeaponDefinitionInfo(ThingDef currentDef)
    {
        var labelPoint = listingStandard.Label((TaggedString)currentDef.label.CapitalizeFirst(), -1F,
            currentDef.defName);
        var modName = currentDef.modContentPack?.Name;
        var modId = currentDef.modContentPack?.PackageId;
        if (currentDef.modContentPack != null)
        {
            listingStandard.Label((TaggedString)$"{modName}", -1F, modId);
        }
        else
        {
            listingStandard.Gap();
        }

        var description = currentDef.description;
        if (!string.IsNullOrEmpty(description))
        {
            if (description.Length > 250)
            {
                description = $"{description[..250]}...";
            }

            var descriptionHeight = WeaponStyleHands.GetStyles(currentDef).Count > 0 ? 110 : 150;
            Widgets.Label(new Rect(labelPoint.x, labelPoint.y + 50, 250, descriptionHeight), description);
        }

        listingStandard.Gap(150);
        return labelPoint;
    }

    private void drawStyleSelector(ThingDef weapon, Rect labelPoint)
    {
        var styles = WeaponStyleHands.GetStyles(weapon);
        if (styles.Count == 0)
        {
            return;
        }

        var label = selectedWeaponStyle == null
            ? "SMYH.styledefault.label".Translate().ToString()
            : styleLabel(selectedWeaponStyle);
        var buttonRect = new Rect(labelPoint.x, labelPoint.y + 170, 250, 30);
        if (!Widgets.ButtonText(buttonRect, $"{"SMYH.style.label".Translate()} {label}"))
        {
            return;
        }

        var options = new List<FloatMenuOption>
        {
            new("SMYH.styledefault.label".Translate(), () => selectWeaponStyle(null))
        };
        foreach (var style in styles)
        {
            var selected = style;
            options.Add(new FloatMenuOption(styleLabel(style), () => selectWeaponStyle(selected)));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static string styleLabel(ThingStyleDef style)
    {
        if (!string.IsNullOrEmpty(style.label))
        {
            return style.LabelCap.ToString();
        }

        return !string.IsNullOrEmpty(style.Category?.label)
            ? $"{style.Category.LabelCap} ({style.defName})"
            : style.defName;
    }

    private void selectWeaponStyle(ThingStyleDef style)
    {
        selectedWeaponStyle = style;
        currentMainHand = Vector3.zero;
        currentOffHand = Vector3.zero;
        currentNoHands = false;
    }

    private void initializeCurrentWeaponState(WhandCompProps compProperties)
    {
        if (currentMainHand != Vector3.zero || currentNoHands)
        {
            return;
        }

        currentMainHand = compProperties.MainHand;
        currentOffHand = compProperties.SecHand;
        currentMainRotation = compProperties.MainRotation;
        currentOffRotation = compProperties.SecRotation;
        currentHasOffHand = currentOffHand != Vector3.zero;
        currentMainBehind = compProperties.MainHand.y < 0;
        currentOffBehind = compProperties.SecHand.y < 0 || currentOffHand == Vector3.zero;
        currentNoHands = currentMainHand == Vector3.zero;
    }

    private bool drawWeaponPreview(ThingDef currentDef, Rect labelPoint)
    {
        weaponRect = new Rect(labelPoint.x + 270, labelPoint.y + 5, weaponSize.x, weaponSize.y);
        return drawIcon(currentDef, selectedWeaponStyle, weaponRect, currentMainHand, currentOffHand,
            currentMainRotation, currentOffRotation);
    }

    private Rect drawWeaponHandControls(WhandCompProps compProperties)
    {
        listingStandard.GapLine(24);
        listingStandard.ColumnWidth = 230;

        var wasNoHands = currentNoHands;
        listingStandard.CheckboxLabeled("SMYH.nohands.label".Translate(), ref currentNoHands);
        if (currentNoHands)
        {
            currentHasOffHand = false;
            currentMainHand = Vector3.zero;
            currentOffHand = Vector3.zero;
        }
        else if (wasNoHands && currentMainHand == Vector3.zero)
        {
            currentMainHand = compProperties.MainHand == Vector3.zero
                ? new Vector3(0f, currentMainBehind ? -0.1f : 0.1f, 0f)
                : compProperties.MainHand;
        }

        Rect lastMainLabel;
        if (currentNoHands)
        {
            listingStandard.Gap(45);
            lastMainLabel = listingStandard.Label("");
        }
        else
        {
            lastMainLabel = drawMainHandControls();
        }

        drawOffHandControls();
        return lastMainLabel;
    }

    private Rect drawMainHandControls()
    {
        listingStandard.Label("SMYH.mainhandhorizontal.label".Translate());
        currentMainHand.x = Widgets.HorizontalSlider(listingStandard.GetRect(20),
            currentMainHand.x, -0.5f, 0.5f, false,
            currentMainHand.x.ToString(), null, null, 0.001f);
        var lastMainLabel = listingStandard.Label("SMYH.mainhandvertical.label".Translate());
        currentMainHand.z = Widgets.HorizontalSlider(listingStandard.GetRect(20),
            currentMainHand.z, -0.5f, 0.5f, false,
            currentMainHand.z.ToString(), null, null, 0.001f);
        if (Settings.Rotation)
        {
            lastMainLabel = listingStandard.Label("SMYH.mainhandrotation.label".Translate());
            currentMainRotation = Widgets.HorizontalSlider(listingStandard.GetRect(20),
                currentMainRotation, -179f, 179, false,
                "SMYH.degree".Translate(currentMainRotation), null, null, 1f);
        }

        listingStandard.Gap();
        listingStandard.CheckboxLabeled("SMYH.renderbehind.label".Translate(), ref currentMainBehind);

        if (Event.current.type is not (EventType.MouseDrag or EventType.MouseDown) ||
            Event.current.button != LeftClick ||
            !Mouse.IsOver(weaponRect))
        {
            return lastMainLabel;
        }

        var newPosition = getNewPosition(weaponRect);
        currentMainHand.x = newPosition.x;
        currentMainHand.z = newPosition.y;

        return lastMainLabel;
    }

    private void drawOffHandControls()
    {
        listingStandard.NewColumn();
        listingStandard.Gap(217);
        listingStandard.CheckboxLabeled("SMYH.twohands.label".Translate(), ref currentHasOffHand);
        switch (currentHasOffHand)
        {
            case true:
                currentNoHands = false;
                break;
            case false:
                return;
        }

        listingStandard.Label("SMYH.offhandhorizontal.label".Translate());
        currentOffHand.x = Widgets.HorizontalSlider(listingStandard.GetRect(20),
            currentOffHand.x, -0.5f, 0.5f, false,
            currentOffHand.x.ToString(), null, null, 0.001f);
        listingStandard.Label("SMYH.offhandvertical.label".Translate());
        currentOffHand.z = Widgets.HorizontalSlider(listingStandard.GetRect(20),
            currentOffHand.z, -0.5f, 0.5f, false,
            currentOffHand.z.ToString(), null, null, 0.001f);
        if (Settings.Rotation)
        {
            listingStandard.Label("SMYH.offhandrotation.label".Translate());
            currentOffRotation = Widgets.HorizontalSlider(listingStandard.GetRect(20),
                currentOffRotation, -179f, 179, false,
                "SMYH.degree".Translate(currentOffRotation), null, null, 1f);
        }

        listingStandard.Gap();
        listingStandard.CheckboxLabeled("SMYH.renderbehind.label".Translate(), ref currentOffBehind);
        if (Event.current.type is not (EventType.MouseDrag or EventType.MouseDown) ||
            Event.current.button != RightClick ||
            !Mouse.IsOver(weaponRect))
        {
            return;
        }

        var newPosition = getNewPosition(weaponRect);
        currentOffHand.x = newPosition.x;
        currentOffHand.z = newPosition.y;
    }

    private void updateScrollWheelHandRotation()
    {
        if (!Mouse.IsOver(weaponRect) || Event.current.type != EventType.ScrollWheel)
        {
            return;
        }

        var change = Mathf.Clamp(Event.current.delta.y, -2, 2);
        if (Event.current.shift)
        {
            change *= 5;
        }

        switch (getMouseOverHand())
        {
            case > 0:
                currentMainRotation = Mathf.Clamp(currentMainRotation + change, -179, 179);
                break;
            case < 0:
                currentOffRotation = Mathf.Clamp(currentOffRotation + change, -179, 179);
                break;
        }
    }

    private void drawWeaponActionButtons(Rect lastMainLabel, ThingDef currentDef, WhandCompProps compProperties)
    {
        var dragInfo = "SMYH.draginfo".Translate();
        if (Settings.Rotation)
        {
            dragInfo += $" {"SMYH.rotate".Translate()}";
        }

        Widgets.Label(new Rect(lastMainLabel.position + new Vector2(0, 100), new Vector2(500, 54)), dragInfo);

        var savePosition = lastMainLabel.position + new Vector2(0, 165);
        var undoPosition = savePosition + new Vector2(buttonSize.x + iconButtonSize.x, 0);
        var resetPosition = undoPosition + new Vector2(buttonSize.x + iconButtonSize.x, 0);
        var copyPosition = resetPosition + new Vector2(buttonSize.x + iconButtonSize.x, 0);
        var pastePosition = copyPosition + new Vector2(iconButtonSize.x, 0);

        var copyRect = new Rect(copyPosition, iconButtonSize);
        var pasteRect = new Rect(pastePosition, iconButtonSize);
        if (Widgets.ButtonImageFitted(copyRect, TexButton.Copy))
        {
            GUIUtility.systemCopyBuffer =
                $"|HandData|{new SaveableVector3(currentMainHand)}|{new SaveableVector3(currentOffHand)}|{currentHasOffHand}|{currentMainBehind}|{currentOffBehind}|{currentMainRotation}|{currentOffRotation}";
            SoundDefOf.Tick_High.PlayOneShotOnCamera();
            Messages.Message("SMYH.copy.info".Translate(), MessageTypeDefOf.SituationResolved, false);
        }

        TooltipHandler.TipRegionByKey(copyRect, "SMYH.copyone.button");

        if (GUIUtility.systemCopyBuffer?.StartsWith("|HandData|") == true)
        {
            TooltipHandler.TipRegionByKey(pasteRect, "SMYH.paste.button");
            if (Widgets.ButtonImageFitted(pasteRect, TexButton.Paste))
            {
                var data = GUIUtility.systemCopyBuffer.Split('|');
                if (data.Length == 9)
                {
                    currentMainHand = SaveableVector3.FromString(data[2]).ToVector3();
                    currentOffHand = SaveableVector3.FromString(data[3]).ToVector3();
                    currentHasOffHand = bool.Parse(data[4]);
                    currentMainBehind = bool.Parse(data[5]);
                    currentOffBehind = bool.Parse(data[6]);
                    currentMainRotation = float.Parse(data[7]);
                    currentOffRotation = float.Parse(data[8]);
                    Messages.Message("SMYH.paste.info".Translate(), MessageTypeDefOf.SituationResolved, false);
                }
            }
        }

        var hasManualSettings = selectedWeaponStyle == null
            ? instance.Settings.ManualMainHandPositions.ContainsKey(currentDef.defName)
            : instance.Settings.ManualStyleHands.ContainsKey(WeaponStyleHands.Key(currentDef, selectedWeaponStyle));
        if (hasManualSettings)
        {
            drawButton(() => resetCurrentWeaponHands(currentDef), "SMYH.reset.button".Translate(), resetPosition);
        }

        if (currentMainHand == compProperties.MainHand &&
            currentOffHand == compProperties.SecHand &&
            currentMainRotation.Equals(compProperties.MainRotation) &&
            currentOffRotation.Equals(compProperties.SecRotation) &&
            currentHasOffHand == (currentOffHand != Vector3.zero) &&
            currentMainBehind == compProperties.MainHand.y < 0 &&
            currentOffBehind == compProperties.SecHand.y < 0)
        {
            return;
        }

        drawButton(() => undoCurrentWeaponHands(compProperties), "SMYH.undo.button".Translate(), undoPosition);
        drawButton(() => saveCurrentWeaponHands(currentDef, compProperties), "SMYH.save.button".Translate(),
            savePosition);
    }

    private void saveCurrentWeaponHands(ThingDef currentDef, WhandCompProps compProperties)
    {
        currentMainHand.y = currentMainBehind ? -0.1f : 0.1f;
        currentOffHand.y = currentOffBehind ? -0.1f : 0.1f;
        if (!currentHasOffHand)
        {
            currentOffHand = Vector3.zero;
        }

        if (currentNoHands)
        {
            currentMainHand = Vector3.zero;
        }

        compProperties.MainHand = currentMainHand;
        compProperties.SecHand = currentOffHand;
        compProperties.MainRotation = currentMainRotation;
        compProperties.SecRotation = currentOffRotation;
        if (selectedWeaponStyle != null)
        {
            instance.Settings.ManualStyleHands[WeaponStyleHands.Key(currentDef, selectedWeaponStyle)] =
                new ManualStyleHandEntry(compProperties);
            return;
        }

        instance.Settings.ManualMainHandPositions[currentDef.defName] =
            new SaveableVector3(compProperties.MainHand);
        instance.Settings.ManualOffHandPositions[currentDef.defName] =
            new SaveableVector3(compProperties.SecHand);
        instance.Settings.ManualMainHandRotations[currentDef.defName] = compProperties.MainRotation;
        instance.Settings.ManualOffHandRotations[currentDef.defName] = compProperties.SecRotation;
    }

    private void undoCurrentWeaponHands(WhandCompProps compProperties)
    {
        currentMainHand = compProperties.MainHand;
        currentOffHand = compProperties.SecHand;
        currentMainRotation = compProperties.MainRotation;
        currentOffRotation = compProperties.SecRotation;
        currentHasOffHand = currentOffHand != Vector3.zero;
        currentMainBehind = compProperties.MainHand.y < 0;
        currentOffBehind = compProperties.SecHand.y < 0;
        currentNoHands = currentMainHand == Vector3.zero;
    }

    private void resetCurrentWeaponHands(ThingDef currentDef)
    {
        var style = selectedWeaponStyle;
        var compProperties = currentDef.GetCompProperties<WhandCompProps>();
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("SMYH.resetsingle.confirm".Translate(),
            delegate
            {
                if (style == null)
                {
                    ResetOneWeapon(currentDef, ref compProperties);
                }
                else
                {
                    WeaponStyleHands.Reset(currentDef, style);
                    compProperties = WeaponStyleHands.Get(currentDef, style);
                }

                undoCurrentWeaponHands(compProperties);
            }));
    }

    private int getMouseOverHand()
    {
        if (currentMainHand != Vector3.zero)
        {
            var mainHandCoords = new Vector2(
                (weaponSize.x / 2) + (currentMainHand.x * 200) - (handSize.x / 2),
                (weaponSize.x / 2) - (currentMainHand.z * 200) - (handSize.y / 2));
            var mainHandRect = new Rect(weaponRect.x + mainHandCoords.x, weaponRect.y + mainHandCoords.y,
                handSize.x,
                handSize.y);
            if (mainHandRect.Contains(Event.current.mousePosition))
            {
                return 1;
            }
        }

        if (!currentHasOffHand || currentOffHand == Vector3.zero)
        {
            return 0;
        }

        var offHandCoords = new Vector2(
            (weaponSize.x / 2) + (currentOffHand.x * 200) - (handSize.x / 2),
            (weaponSize.x / 2) - (currentOffHand.z * 200) - (handSize.y / 2));
        var offHandRect = new Rect(weaponRect.x + offHandCoords.x, weaponRect.y + offHandCoords.y,
            handSize.x,
            handSize.y);
        if (offHandRect.Contains(Event.current.mousePosition))
        {
            return -1;
        }

        return 0;
    }

    private static void copyChangedWeapons(bool onlySelected = false)
    {
        if (onlySelected && string.IsNullOrEmpty(selectedSubDef))
        {
            return;
        }

        var stringBuilder = new StringBuilder();
        appendExportHeader(stringBuilder, onlySelected);

        foreach (var handPosition in getHandPositionsToExport(onlySelected))
        {
            appendWeaponHandEntry(stringBuilder, handPosition);
        }

        foreach (var entry in instance.Settings.ManualStyleHands)
        {
            var names = entry.Key.Split('|');
            if (names.Length != 2)
            {
                continue;
            }

            var weapon = DefDatabase<ThingDef>.GetNamedSilentFail(names[0]);
            if (weapon == null || onlySelected &&
                (weapon.modContentPack?.Name ?? "SMYH.unknown".Translate().ToString()) != selectedSubDef)
            {
                continue;
            }

            appendStyleHandEntry(stringBuilder, weapon, names[1], entry.Value);
        }

        stringBuilder.AppendLine("      </WeaponCompLoader>");
        stringBuilder.AppendLine("  </WHands.ClutterHandsTDef>");
        stringBuilder.AppendLine("</Defs>");

        GUIUtility.systemCopyBuffer = stringBuilder.ToString();
        Messages.Message("SMYH.copied".Translate(), MessageTypeDefOf.SituationResolved, false);
    }

    private static void appendExportHeader(StringBuilder stringBuilder, bool onlySelected)
    {
        stringBuilder.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        stringBuilder.AppendLine("<Defs>");
        stringBuilder.AppendLine(getExportDefHeader(onlySelected));
        stringBuilder.AppendLine($"     <defName>{getExportDefName(onlySelected)}</defName>");
        stringBuilder.AppendLine("      <label>Weapon hand settings</label>");
        stringBuilder.AppendLine("      <thingClass>Thing</thingClass>");
        stringBuilder.AppendLine("      <WeaponCompLoader>");
    }

    private static string getExportDefHeader(bool onlySelected)
    {
        if (!onlySelected)
        {
            return "  <WHands.ClutterHandsTDef>";
        }

        var selectedMod = ModsConfig.ActiveModsInLoadOrder.FirstOrDefault(data => data?.Name == selectedSubDef);
        return selectedMod is { PackageIdNonUnique: not null }
            ? $"  <WHands.ClutterHandsTDef MayRequire=\"{selectedMod.PackageIdNonUnique}\">"
            : "  <WHands.ClutterHandsTDef>";
    }

    private static string getExportDefName(bool onlySelected)
    {
        return !onlySelected
            ? $"ClutterHandsSettings_{SystemInfo.deviceName.GetHashCode()}_All"
            : $"ClutterHandsSettings_{Regex.Replace(selectedSubDef, "[^a-zA-Z0-9_.]+", "", RegexOptions.Compiled, new TimeSpan(0, 0, 1))}";
    }

    private static IEnumerable<KeyValuePair<string, SaveableVector3>> getHandPositionsToExport(bool onlySelected)
    {
        if (!onlySelected)
        {
            return instance.Settings.ManualMainHandPositions;
        }

        var weaponsDefsToSelectFrom = new HashSet<string>(from ThingDef weapon in AllWeapons
            where weapon.modContentPack == null && selectedSubDef == "SMYH.unknown".Translate() ||
                  weapon.modContentPack?.Name == selectedSubDef
            select weapon.defName);

        return instance.Settings.ManualMainHandPositions.Where(position =>
            weaponsDefsToSelectFrom.Contains(position.Key));
    }

    private static void appendStyleHandEntry(StringBuilder builder, ThingDef weapon, string styleName,
        ManualStyleHandEntry entry)
    {
        builder.AppendLine("          <li>");
        builder.AppendLine(FormattableString.Invariant(
            $"              <MainHand>({entry.MainHand.x:F3}, {entry.MainHand.y:F3}, {entry.MainHand.z:F3})</MainHand>"));
        if (entry.SecHand != Vector3.zero)
        {
            builder.AppendLine(FormattableString.Invariant(
                $"              <SecHand>({entry.SecHand.x:F3}, {entry.SecHand.y:F3}, {entry.SecHand.z:F3})</SecHand>"));
        }

        if (entry.MainRotation != 0f)
        {
            builder.AppendLine(
                FormattableString.Invariant($"              <MainRotation>{entry.MainRotation}</MainRotation>"));
        }

        if (entry.SecRotation != 0f)
        {
            builder.AppendLine(
                FormattableString.Invariant($"              <SecRotation>{entry.SecRotation}</SecRotation>"));
        }

        builder.AppendLine($"              <ThingTargets><li>{weapon.defName}</li></ThingTargets>");
        builder.AppendLine($"              <StyleTargets><li>{styleName}</li></StyleTargets>");
        builder.AppendLine("          </li>");
    }

    private static void appendWeaponHandEntry(StringBuilder stringBuilder,
        KeyValuePair<string, SaveableVector3> handPosition)
    {
        stringBuilder.AppendLine("          <li>");
        stringBuilder.AppendLine($"              <MainHand>{handPosition.Value}</MainHand>");

        if (instance.Settings.ManualOffHandPositions.TryGetValue(handPosition.Key, out var position) &&
            position.ToVector3() != Vector3.zero)
        {
            stringBuilder.AppendLine($"              <SecHand>{position}</SecHand>");
        }

        if (instance.Settings.ManualMainHandRotations.TryGetValue(handPosition.Key, out var mainRotation) &&
            mainRotation != 0f)
        {
            stringBuilder.AppendLine($"              <MainRotation>{mainRotation}</MainRotation>");
        }

        if (instance.Settings.ManualOffHandRotations.TryGetValue(handPosition.Key, out var offRotation) &&
            offRotation != 0f)
        {
            stringBuilder.AppendLine($"              <SecRotation>{offRotation}</SecRotation>");
        }

        stringBuilder.AppendLine("              <ThingTargets>");
        stringBuilder.AppendLine(
            $"                 <li>{handPosition.Key}</li> <!-- {ThingDef.Named(handPosition.Key).label} -->");
        stringBuilder.AppendLine("              </ThingTargets>");
        stringBuilder.AppendLine("          </li>");
    }

    private void drawTabsList(Rect rect)
    {
        var scrollContainer = rect.ContractedBy(10);
        scrollContainer.width = leftSideWidth;
        Widgets.DrawBoxSolid(scrollContainer, Color.grey);
        var innerContainer = scrollContainer.ContractedBy(1);
        Widgets.DrawBoxSolid(innerContainer, new ColorInt(42, 43, 44).ToColor);
        var tabFrameRect = innerContainer.ContractedBy(5);
        tabFrameRect.y += 15;
        tabFrameRect.height -= 15;
        var tabContentRect = tabFrameRect;
        tabContentRect.x = 0;
        tabContentRect.y = 0;
        tabContentRect.width -= 20;
        var weaponsToShow = AllWeapons;
        var listAddition = 48;
        if (!string.IsNullOrEmpty(selectedSubDef))
        {
            weaponsToShow = (from ThingDef weapon in AllWeapons
                where weapon.modContentPack == null &&
                      selectedSubDef == "SMYH.unknown".Translate() ||
                      weapon.modContentPack?.Name == selectedSubDef
                select weapon).ToList();
            listAddition = 60;
        }

        tabContentRect.height = (weaponsToShow.Count * 25f) + listAddition;
        Widgets.BeginScrollView(tabFrameRect, ref tabsScrollPosition, tabContentRect);
        listingStandard.Begin(tabContentRect);
        if (listingStandard.ListItemSelectable("SMYH.settings".Translate(), Color.yellow,
                out _, SelectedDef == "Settings"))
        {
            SelectedDef = SelectedDef == "Settings" ? null : "Settings";
        }

        if (listingStandard.ListItemSelectable("SMYH.showonraces.label".Translate(), Color.yellow,
                out _, SelectedDef == "ShowOnRaces"))
        {
            SelectedDef = SelectedDef == "ShowOnRaces" ? null : "ShowOnRaces";
        }

        var searchRect = listingStandard.GetRect(30f);
        GUI.SetNextControlName(WeaponSearchControl);
        searchString = Widgets.TextField(searchRect, searchString);
        if (string.IsNullOrEmpty(searchString) && GUI.GetNameOfFocusedControl() != WeaponSearchControl)
        {
            var previousColor = GUI.color;
            var previousAnchor = Text.Anchor;
            GUI.color = Color.gray;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(searchRect.ContractedBy(4f), "SMYH.showonraces.search".Translate());
            Text.Anchor = previousAnchor;
            GUI.color = previousColor;
        }

        TooltipHandler.TipRegion(searchRect, "SMYH.search.tooltip".Translate());

        var filteredWeapons = weaponsToShow;
        if (!string.IsNullOrEmpty(searchString))
        {
            filteredWeapons = weaponsToShow
                .Where(weapon => weapon.label.Contains(searchString, StringComparison.OrdinalIgnoreCase) ||
                                 weapon.defName.Contains(searchString, StringComparison.OrdinalIgnoreCase) ||
                                 weapon.modContentPack?.Name.Contains(searchString,
                                     StringComparison.OrdinalIgnoreCase) == true)
                .ToList();
        }

        selectedHasManualDefs = weaponsToShow.Where(hasManualWeaponSettings).Select(def => def.defName).ToList();
        foreach (var thingDef in filteredWeapons)
        {
            var toolTip = "SMYH.weaponrow.red";
            var hasManual = hasManualWeaponSettings(thingDef);
            if (definedByDef?.Contains(thingDef.defName) == false && !hasManual)
            {
                GUI.color = Color.red;
            }
            else
            {
                if (hasManual)
                {
                    toolTip = "SMYH.weaponrow.green";
                    GUI.color = Color.green;
                }
                else
                {
                    toolTip = "SMYH.weaponrow.cyan";
                    GUI.color = Color.cyan;
                }
            }

            if (listingStandard.ListItemSelectable(thingDef.label.CapitalizeFirst(), Color.yellow,
                    out var position,
                    SelectedDef == thingDef.defName, false, toolTip.Translate()))
            {
                SelectedDef = SelectedDef == thingDef.defName ? null : thingDef.defName;
                selectWeaponStyle(null);
            }

            GUI.color = Color.white;
            position.x = position.x + tabContentRect.width - iconSize.x;
            Widgets.ThingIcon(new Rect(position, iconSize), thingDef);
        }

        if (!string.IsNullOrEmpty(selectedSubDef))
        {
            listingStandard.ListItemSelectable(null, Color.yellow, out _);
            if (listingStandard.ListItemSelectable(
                    "SMYH.showhidden".Translate(AllWeapons.Count - weaponsToShow.Count), Color.yellow,
                    out _))
            {
                selectedSubDef = string.Empty;
            }
        }

        listingStandard.End();
        Widgets.EndScrollView();
    }

    private static bool hasManualWeaponSettings(ThingDef weapon)
    {
        return instance.Settings.ManualMainHandPositions.ContainsKey(weapon.defName) ||
               WeaponStyleHands.GetStyles(weapon).Any(style =>
                   instance.Settings.ManualStyleHands.ContainsKey(WeaponStyleHands.Key(weapon, style)));
    }

    private static void ResetOneWeapon(ThingDef currentDef, ref WhandCompProps compProperties)
    {
        instance.Settings.ManualMainHandPositions.Remove(currentDef.defName);
        instance.Settings.ManualOffHandPositions.Remove(currentDef.defName);
        instance.Settings.ManualMainHandRotations.Remove(currentDef.defName);
        instance.Settings.ManualOffHandRotations.Remove(currentDef.defName);
        compProperties ??= currentDef.GetCompProperties<WhandCompProps>();

        compProperties.MainHand = Vector3.zero;
        compProperties.SecHand = Vector3.zero;
        compProperties.MainRotation = 0f;
        compProperties.SecRotation = 0f;
        RimWorld_MainMenuDrawer_MainMenuOnGUI.LoadFromDefs(currentDef);
        if (compProperties.MainHand == Vector3.zero)
        {
            RimWorld_MainMenuDrawer_MainMenuOnGUI.FigureOutSpecific(currentDef);
        }
    }

    private static Vector2 getNewPosition(Rect weaponRect)
    {
        var mousePosition = Event.current.mousePosition;
        var relativePosition = mousePosition - weaponRect.position;
        var center = new Vector2(weaponRect.width / 2, weaponRect.height / 2);
        var offset = relativePosition - center;
        var horizontalPercent = offset.x / (weaponRect.width / 2);
        var verticalPercent = -(offset.y / (weaponRect.height / 2));
        return new Vector2(Mathf.Clamp(horizontalPercent / 2, -0.5f, 0.5f),
            Mathf.Clamp(verticalPercent / 2, -0.5f, 0.5f));
    }

    private static Color getColorFromPercent(decimal percent)
    {
        switch (percent)
        {
            case < 25:
                return Color.red;
            case < 50:
                return Color.yellow;
            case < 75:
                return Color.white;
            case >= 75:
                return Color.green;
        }
    }
}