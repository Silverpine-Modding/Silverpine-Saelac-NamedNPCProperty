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
    private PropertyRuleIndex index = PropertyRuleIndex.Empty;
    private WorldInfoManager? owningWorld;
    internal static PropertyRuleIndex Index => instance != null &&
        (ReferenceEquals(instance.owningWorld, null) ||
         ReferenceEquals(instance.owningWorld, WorldInfoManager.Instance)) ? instance.index : PropertyRuleIndex.Empty;
    internal static IReadOnlyList<PropertyRule> Rules => Index.Rules;
    internal static IEnumerable<PropertyRule> AllRules => GlobalProperties.Rules.Concat(Rules);
    // A save-specific parent also overrides more specific global room rules.
    internal static PropertyRule? Match(string label) => Index.Match(label) ?? GlobalProperties.Index.Match(label);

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
                if (WorldInfoManager.Instance != null)
                {
                    instance!.owningWorld = WorldInfoManager.Instance;
                    go.transform.SetParent(WorldInfoManager.Instance.transform, false);
                }
                PropertyController.Dirty = true;
            }
        });
    }

    internal static void ForgetWorld()
    {
        instance = null;
        PropertyController.Dirty = true;
    }

    internal static void SaveRule(string label, IEnumerable<string> owners, string? previousName = null,
        bool playerOwned = false, bool publicAccess = false, bool refresh = true)
    {
        var next = Rules.ToList();
        PropertyRule.ApplyEdit(next, PropertyRule.Create(label, owners, playerOwned, publicAccess), previousName);
        Replace(new PropertyRuleIndex(next));
        if (refresh) PropertyController.Refresh();
    }

    internal static void Replace(PropertyRuleIndex next)
    {
        if (WorldInfoManager.Instance == null || Player.Instance == null || SerializationManager.loadingSave)
            throw new InvalidOperationException("Load a world before editing property owners.");
        if (instance == null || (!ReferenceEquals(instance.owningWorld, null) && !ReferenceEquals(instance.owningWorld, WorldInfoManager.Instance)))
        {
            var go = Instantiate(template);
            go.name = PrefabName;
            go.hideFlags = HideFlags.None;
            go.GetComponent<TurfRegistrar>()!.preventRegistration = true;
            go.transform.SetParent(WorldInfoManager.Instance.transform, false);
            instance = go.GetComponent<PropertyStore>();
            go.SetActive(true);
        }
        instance!.owningWorld = WorldInfoManager.Instance;
        instance.index = next;
        PropertyController.Dirty = true;
    }

    internal static void DeleteRule(string label)
    {
        string name = PropertyNames.Normalize(label);
        if (!Index.Contains(name)) return;
        Replace(new PropertyRuleIndex(Rules.Where(r => !r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList()));
        PropertyController.Refresh();
    }

    internal static void RestoreRules(IEnumerable<PropertyRule> rules) => Replace(new PropertyRuleIndex(rules.ToList()));

    public void Serialize(BinaryWriter writer) => PropertyRule.Write(writer, index.Rules);
    public void Deserialize(BinaryReader reader)
    {
        var registrar = GetComponent<TurfRegistrar>()!;
        // Native save loads register before Deserialize. Preview/import paths
        // can skip registration, so only unregister a real turf entry.
        if (Turfs.TryGetTurfGameObjects(transform.GetVector2IntPosition(), out var objects) && objects.Contains(gameObject))
            registrar.OnObjectPoolDestroy();
        registrar.preventRegistration = true;
        index = new PropertyRuleIndex(PropertyRule.Read(reader));
        owningWorld = WorldInfoManager.Instance;
        instance = this;
        PropertyController.Dirty = true;
    }
    private void OnDestroy()
    {
        if (ReferenceEquals(instance, this)) ForgetWorld();
    }
}
