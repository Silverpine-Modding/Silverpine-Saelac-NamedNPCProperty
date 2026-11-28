using Silverpine.ModdingTools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace NamedNPCProperty;

// Invisible per-world save data, registered and restored by Modding Tools.
// Its TurfRegistrar is deliberately disabled so it cannot become a pathing/routine target.
public sealed class PropertyStore : MonoBehaviour, ISerializableMonoBehavior
{
    private const string PrefabName = "namednpcproperty_prefab_worlddata";
    private static GameObject template = null!;
    private static PropertyStore? instance;
    private List<PropertyRule> rules = new();
    internal static IReadOnlyList<PropertyRule> Rules => instance != null ? instance.rules : Array.Empty<PropertyRule>();
    internal static IEnumerable<PropertyRule> AllRules => GlobalProperties.Rules.Concat(Rules);
    // A save-specific parent also overrides more specific global room rules.
    internal static PropertyRule? Match(string label) => PropertyRule.Match(Rules, label) ?? PropertyRule.Match(GlobalProperties.Rules, label);

    internal static void Register()
    {
        template = new GameObject(PrefabName);
        template.SetActive(false);
        template.AddComponent<TurfRegistrar>().preventRegistration = true;
        template.AddComponent<PersistentEntity>();
        template.AddComponent<PropertyStore>();
        SerializablePrefabs.Register(Plugin.PluginGuid, PrefabName, template, new SerializablePrefabOptions
        {
            ExcludeTemplateFromSaves = true,
            ClearLoadedHideFlags = true,
            ActivateLoadedInstances = true,
            OnInstanceRestored = go =>
            {
                instance = go.GetComponent<PropertyStore>();
                if (WorldInfoManager.Instance != null) go.transform.SetParent(WorldInfoManager.Instance.transform, false);
                PropertyController.Dirty = true;
            }
        });
    }

    internal static void ForgetWorld() => instance = null;

    internal static void SaveRule(string label, IEnumerable<string> owners, string? previousName = null,
        bool playerOwned = false, bool transferSubareas = false, bool publicAccess = false, bool refresh = true)
    {
        if (WorldInfoManager.Instance == null || Player.Instance == null || SerializationManager.loadingSave)
            throw new InvalidOperationException("Load a world before editing property owners.");
        string name = PropertyNames.Normalize(label);
        var selected = owners.Select(PropertyNames.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (name.Length == 0 || name.Length > 200) throw new ArgumentException("Enter a property name (up to 200 characters).");
        if (selected.Count == 0 && !playerOwned) throw new ArgumentException("Select the player or at least one NPC owner.");
        if (instance == null)
        {
            var go = Instantiate(template);
            go.name = PrefabName;
            go.hideFlags = HideFlags.None;
            go.GetComponent<TurfRegistrar>()!.preventRegistration = true;
            go.transform.SetParent(WorldInfoManager.Instance.transform, false);
            instance = go.GetComponent<PropertyStore>();
            go.SetActive(true);
        }
        instance!.rules.RemoveAll(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase) ||
            (transferSubareas && PropertyNames.Normalize(r.Name).StartsWith(name + " - ", StringComparison.OrdinalIgnoreCase)) ||
            (transferSubareas && previousName != null && PropertyNames.Normalize(r.Name).StartsWith(PropertyNames.Normalize(previousName) + " - ", StringComparison.OrdinalIgnoreCase)) ||
            (previousName != null && string.Equals(r.Name, previousName, StringComparison.OrdinalIgnoreCase)));
        instance.rules.Add(new PropertyRule { Name = name, Owners = selected, PlayerOwned = playerOwned, PublicAccess = publicAccess });
        PropertyController.Dirty = true;
        if (refresh) PropertyController.Refresh();
    }

    internal static void DeleteRule(string label)
    {
        if (instance == null) return;
        instance.rules.RemoveAll(r => string.Equals(r.Name, label, StringComparison.OrdinalIgnoreCase));
        PropertyController.Dirty = true;
        PropertyController.Refresh();
    }

    internal static void RestoreRules(IEnumerable<PropertyRule> rules)
    {
        if (instance != null) instance.rules = rules.ToList();
        PropertyController.Dirty = true;
    }

    public void Serialize(BinaryWriter writer) => PropertyRule.Write(writer, rules);
    public void Deserialize(BinaryReader reader)
    {
        var registrar = GetComponent<TurfRegistrar>()!;
        registrar.OnObjectPoolDestroy();
        registrar.preventRegistration = true;
        rules = PropertyRule.Read(reader);
        instance = this;
        PropertyController.Dirty = true;
    }
    private void OnDestroy()
    {
        if (ReferenceEquals(instance, this)) instance = null;
    }
}
