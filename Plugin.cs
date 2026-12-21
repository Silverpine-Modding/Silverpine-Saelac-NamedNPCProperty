using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Silverpine.ModdingTools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace NamedNPCProperty;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(Silverpine.ModdingTools.Plugin.PluginGuid, "1.10.0")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "Saelac.Silverpine.NamedNPCProperty";
    public const string PluginName = "Named NPC Property";
    public const string PluginVersion = "1.4.0";
    internal static ManualLogSource Log = null!;
    internal static ConfigEntry<bool> EnabledSetting = null!, CustomKeyOffers = null!;

    private void Awake()
    {
        Log = Logger;
        EnabledSetting = Config.Bind("General", "Enabled", true, "Assign tiles named NPC Name - Property to that NPC. Existing plots remain intact.");
        CustomKeyOffers = Config.Bind("General", "CustomNPCKeyOffers", true, "At the start of a new day, custom NPCs with named property and relationship 80+ can offer their key through the game's existing key-giving event.");
        EnabledSetting.SettingChanged += (_, _) => PropertyController.Reset();
        GlobalProperties.Initialize(Path.Combine(Paths.ConfigPath, "NamedNPCProperty", "global-properties.json"));
        SerializationManager.On2FramesAfterFinishedLoading += PropertyController.AfterLoad;
        PropertyStore.Register();
        ModdingToolsMenu.RegisterSession(PluginGuid + ".settings", PluginName,
            (_, session) => PropertyWindow.Open(session), order: 330);
        InventoryModTools.RegisterSession(PluginGuid + ".settings-ingame", PluginName,
            (_, session) => PropertyWindow.Open(session), order: 330);
        new Harmony(PluginGuid).PatchAll(typeof(Plugin).Assembly);
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded. Name tiles 'NPC Name - House', 'NPC Name - Garage', or another property label.");
        // Static hooks survive the game's destruction of the BepInEx bootstrap host.
    }

    private void OnDestroy() => Log.LogInfo("Named NPC Property bootstrap host destroyed; persistent patches, menu registrations, and save hooks remain active.");
}

[HarmonyPatch(typeof(ActionQueue), "Update")]
internal static class TickPatch
{
    private static void Postfix() => PropertyController.Refresh();
}

[HarmonyPatch(typeof(WorldInfoManager), "Start")]
internal static class WorldStartPatch
{
    private static void Postfix(WorldInfoManager __instance)
    {
        __instance.OnNewDay += PropertyController.OnNewDay;
        PropertyController.Dirty = true;
    }
}

[HarmonyPatch(typeof(SerializationManager), nameof(SerializationManager.Load))]
internal static class LoadPatch
{
    private static void Prefix()
    {
        PropertyController.Reset();
        PropertyStore.ForgetWorld();
    }
}

[HarmonyPatch]
internal static class ZoneChangedPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (string name in new[] { "SetZoneName", "RenameZone", "Deserialize" })
            yield return AccessTools.Method(typeof(MapZone), name);
    }
    private static void Postfix() => PropertyController.Dirty = true;
}

[HarmonyPatch]
internal static class ZoneLifetimePatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(MapZone), "Start");
        yield return AccessTools.Method(typeof(MapZone), "OnDestroy");
    }

    private static void Postfix(MapZone __instance)
    {
        if (!string.IsNullOrEmpty(__instance.zoneName)) PropertyController.Dirty = true;
    }
}

[HarmonyPatch(typeof(WorldItem), "Awake")]
internal static class WorldItemSpawnPatch
{
    private static void Postfix(WorldItem __instance) => PropertyController.TrackItem(__instance);
}

[HarmonyPatch(typeof(TextInputUI), nameof(TextInputUI.Open))]
internal static class FloorNameInputPatch
{
    private static void Prefix(string labelText, ref Predicate<string> validateCallback, Action<string> submitCallback) =>
        PropertyNameInput.ExtendFloorValidation(labelText, ref validateCallback, submitCallback);
}

[HarmonyPatch(typeof(WorldInfoManager), nameof(WorldInfoManager.IsOnPlayerOwnedPlot))]
internal static class PlayerPropertyPatch
{
    private static bool Prefix(Vector2Int position, ref bool __result)
    {
        bool access = PropertyController.CanPlayerAccess(position, out bool managed);
        if (!managed) return true;
        __result = access;
        return false;
    }
}

[HarmonyPatch(typeof(WorldInfoManager), nameof(WorldInfoManager.IsOnPlot))]
internal static class NPCPropertyPatch
{
    private static bool Prefix(Vector2Int position, NPCName plotOwner, ref bool __result)
    {
        if (!PropertyController.TryOwners(position, out var owners)) return true;
        __result = System.Array.IndexOf(owners, plotOwner) >= 0;
        return false;
    }
}

[HarmonyPatch(typeof(WorldInfoManager), nameof(WorldInfoManager.UnlockPlot))]
internal static class UnlockPropertyPatch
{
    private static bool Prefix(WorldInfoManager __instance, NPCName owner)
    {
        if (!PropertyController.HasPropertyOverrides(owner)) return true;
        __instance.ownedPlots.Add(owner);
        PropertyController.UnlockObjects(owner);
        return false;
    }
}

[HarmonyPatch(typeof(WorldInfoManager), nameof(WorldInfoManager.GetPlotPredicateGameObjects))]
internal static class PropertyObjectsPatch
{
    private static bool Prefix(Predicate<GameObject> predicate, NPCName plotOwner, ref List<GameObject> __result)
    {
        if (!PropertyController.HasPropertyOverrides(plotOwner)) return true;
        __result = PropertyController.FindObjects(plotOwner, predicate);
        return false;
    }
}

[HarmonyPatch(typeof(WorldInfoManager), nameof(WorldInfoManager.GetPlotPredicatePosition))]
internal static class PropertyPositionPatch
{
    private static bool Prefix(NPCName plotOwner, Predicate<GameObject> predicate, ref Vector2Int __result)
    {
        if (!PropertyController.HasPropertyOverrides(plotOwner)) return true;
        __result = PropertyController.FindPosition(plotOwner, predicate);
        return false;
    }
}

// Door.Open, TryLock and TryUnlock each synchronize the current tile once.
[HarmonyPatch(typeof(Door), "Open")]
internal static class OwnedDoorOpenPatch
{
    private static void Prefix(Door __instance, GameObject caller, out bool __state) => __state = PropertyDoors.BeforeOpen(__instance, caller);
    private static void Finalizer(Door __instance, bool __state) => PropertyDoors.AfterOpen(__instance, __state);
}

[HarmonyPatch(typeof(Door), nameof(Door.TryLock))]
internal static class PublicDoorLockPatch
{
    private static bool Prefix(Door __instance, ref bool __result)
    {
        if (PropertyDoors.AllowLock(__instance)) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(Door), nameof(Door.TryUnlock))]
internal static class TransferredDoorUnlockPatch
{
    private static bool Prefix(Door __instance, GameObject caller, ref bool __result)
    {
        bool allowed = PropertyDoors.MayUnlock(__instance, caller, out bool managed);
        if (!managed) return true;
        __result = allowed;
        if (__result) __instance.isLocked = false;
        return false;
    }
}

[HarmonyPatch(typeof(Door), "DisplayKnockDialog")]
internal static class LocalKnockPatch
{
    private static bool Prefix(Door __instance)
    {
        if (!PropertyController.TryOwners(__instance.transform.GetVector2IntPosition(), out _)) return true;
        PropertyDoors.ShowKnockDialog(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(Door), nameof(Door.OnSteppedOn))]
internal static class OwnedDoorEntryPatch
{
    private static bool Prefix(Door __instance, GameObject caller) => !__instance.isLocked || Player.Instance == null || caller != Player.Instance.gameObject ||
        (!PropertyController.IsPublic(__instance.transform.GetVector2IntPosition()) &&
         !PropertyController.CanPlayerAccess(__instance.transform.GetVector2IntPosition()));
}

[HarmonyPatch(typeof(Bed), nameof(Bed.OnInteract))]
internal static class BedPermissionPatch
{
    private static void Prefix(Bed __instance, out int? __state)
    {
        __state = null;
        PropertyController.SyncObject(__instance);
        if (__instance.remainingFreeForUseHours > 0 || !PropertyController.CanPlayerAccess(__instance.transform.GetVector2IntPosition())) return;
        __state = __instance.remainingFreeForUseHours;
        // Reuse the native invitation permission for this call. Roof/cold/tiredness checks still run.
        __instance.remainingFreeForUseHours = 1;
    }
    private static void Finalizer(Bed __instance, int? __state)
    {
        if (__state.HasValue && __instance != null) __instance.remainingFreeForUseHours = __state.Value;
    }
}

[HarmonyPatch(typeof(UpperNotificationUI), nameof(UpperNotificationUI.OneOff))]
internal static class SharedSleepoverPatch
{
    private static void Postfix(string text)
    {
        try { PropertySleepovers.OnNativeNotification(text); }
        catch (Exception ex) { Plugin.Log.LogError("Could not extend shared-property sleep permission: " + ex); }
    }
}

// Derived ownership is rebuilt from tile names, never baked into beds/furniture saves or exports.
[HarmonyPatch]
internal static class SaveOwnershipPatch
{
    internal static readonly Type[] Types = { typeof(Door), typeof(Bed), typeof(Pickupable), typeof(WorldItem) };
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (Type type in Types) yield return AccessTools.Method(type, "Serialize");
    }
    private static void Prefix(MonoBehaviour __instance, out PropertyController.OwnershipSnapshot __state) => __state = PropertyController.BeforeSerialize(__instance);
    private static void Finalizer(PropertyController.OwnershipSnapshot __state) => __state.Restore();
}

[HarmonyPatch]
internal static class ReadOwnershipPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (Type type in SaveOwnershipPatch.Types) yield return AccessTools.Method(type, "Deserialize");
    }
    private static void Prefix(MonoBehaviour __instance) => PropertyController.Forget(__instance);
    private static void Postfix(MonoBehaviour __instance)
    {
        if (__instance is WorldItem item) PropertyController.TrackItem(item);
        // Object data never changes zone ownership. Loading already schedules
        // a world refresh, and live imports can synchronize just this object.
        if (!SerializationManager.loadingSave) PropertyController.SyncObject(__instance);
    }
}
