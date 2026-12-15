using Silverpine.ModdingTools;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NamedNPCProperty;

public sealed class PropertyWindow : ModToolBehaviour
{
    private Vector2 scroll;
    private GUIStyle? panel, section, title, heading, label, toggle, button, selectedButton, textField;
    private string summary = "";
    private float nextSummary;
    private int repairableDoorCount;
    private string repairMessage = "";
    private bool editing;
    private bool editingGlobal;
    private bool playerOwner;
    private bool publicAccess;
    private string propertyName = "", search = "", message = "";
    private string propertySearch = "";
    private string? previousName;
    private readonly HashSet<string> selectedOwners = new(StringComparer.OrdinalIgnoreCase);
    private Vector2 ruleScroll, ownerScroll, detailsScroll;
    private WorldInfoManager? editorWorld;
    private int rosterRevision = -1;
    private string[] npcNames = Array.Empty<string>();
    private readonly Dictionary<string, int> npcCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> removedOwners = new();
    private IReadOnlyList<PropertyRule>? displayedRules;
    private string filter = "";
    private (string name, string caption)[] visibleProperties = Array.Empty<(string, string)>();

    internal static void Open(ModToolSession session)
    {
        GameObject? root = null;
        try
        {
            root = new GameObject("Named NPC Property Settings");
            var window = root.AddComponent<PropertyWindow>();
            window.AttachSession(session);
            window.nextSummary = Time.unscaledTime + 2f;
            window.summary = PropertyController.Summary();
            window.repairableDoorCount = PropertyDoors.RepairableVanillaDoors().Length;
        }
        catch (Exception ex)
        {
            session.Close();
            if (root != null) Destroy(root);
            Plugin.Log.LogError("Could not open Named NPC Property: " + ex);
        }
    }

    private void Close()
    {
        ReleaseSession();
        Destroy(gameObject);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (editing || Time.unscaledTime < nextSummary) return;
        nextSummary = Time.unscaledTime + 2f;
        summary = PropertyController.Summary();
        repairableDoorCount = PropertyDoors.RepairableVanillaDoors().Length;
    }

    private void OnGUI()
    {
        if (FrameworkSession == null || FrameworkSession.IsClosed || Screen.width <= 0 || Screen.height <= 0) return;
        using var scope = ModGui.BeginScaled();
        GUI.depth = -1000;
        GUI.enabled = true;
        GUI.contentColor = Color.white;
        Matrix4x4 scaled = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        GUI.color = new Color(0.025f, 0.035f, 0.05f, 0.98f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.matrix = scaled;
        GUI.color = Color.white;
        GUI.backgroundColor = Color.white;
        EnsureStyles();
        GUILayout.BeginArea(new Rect(40, 32, 1840, 1016), panel!);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Named NPC Property", title!);
        if (GUILayout.Button("Close", button!, GUILayout.Width(160), GUILayout.Height(48))) Close();
        GUILayout.EndHorizontal();
        GUILayout.Space(12);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Overview", !editing ? selectedButton! : button!, GUILayout.Height(48))) editing = false;
        if (GUILayout.Button("Property names and owners", editing ? selectedButton! : button!, GUILayout.Height(48))) editing = true;
        GUILayout.EndHorizontal();
        GUILayout.Space(14);
        if (editing) DrawEditor();
        else DrawOverview();
        GUILayout.EndArea();
    }

    private void DrawOverview()
    {
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
        GUILayout.Label("Name property tiles using the NPC's full name, followed by a label:\nHayden - Garage    •    Mara Vell - House    •    Mara Vell - Garden", label!);
        GUILayout.Space(18);
        bool enabled = GUILayout.Toggle(Plugin.EnabledSetting.Value, "Enable named NPC property", toggle!, GUILayout.MinHeight(50));
        if (enabled != Plugin.EnabledSetting.Value)
        {
            Plugin.EnabledSetting.Value = enabled;
            summary = PropertyController.Summary();
        }
        Plugin.CustomKeyOffers.Value = GUILayout.Toggle(Plugin.CustomKeyOffers.Value,
            "Let custom NPCs offer keys at relationship 80", toggle!, GUILayout.MinHeight(50));
        GUILayout.Space(14);
        GUILayout.Label("Key offers are checked at the start of each in-game day. A shared key covers every property assigned to that NPC. Label the tiles underneath doors, beds, and walls too.", label!);
        GUILayout.Space(18);
        if (GUILayout.Button("Rescan named tiles", button!, GUILayout.Height(52)))
        {
            summary = PropertyController.Rescan();
            repairableDoorCount = PropertyDoors.RepairableVanillaDoors().Length;
        }
        GUILayout.Space(14);
        GUILayout.Label("Vanilla properties retain their existing ownership. Earlier mod versions could cause public doors to become locked. The repair below unlocks only ownerless, keyless doors in preserved vanilla zones; use it if those doors were affected.", label!);
        if (GUILayout.Button($"Unlock unowned vanilla doors ({repairableDoorCount})", button!, GUILayout.Height(52)))
        {
            int count = PropertyDoors.RepairVanillaDoors();
            repairableDoorCount = PropertyDoors.RepairableVanillaDoors().Length;
            repairMessage = $"Unlocked {count} doors. Save your game to keep the repair.";
        }
        if (repairMessage.Length > 0) GUILayout.Label(repairMessage, label!);
        GUILayout.Space(18);
        if (GUILayout.Button("Reload global mappings from JSON", button!, GUILayout.Height(52)))
        {
            GlobalProperties.ReloadSafely();
            if (previousName != null) SelectProperty(previousName);
            summary = PropertyController.Summary();
        }
        GUILayout.Label(GlobalProperties.Status, label!);
        GUILayout.Space(18);
        GUILayout.Label(summary, label!);
        GUILayout.EndScrollView();
    }

    private void DrawEditor()
    {
        if (WorldInfoManager.Instance == null || Player.Instance == null || SerializationManager.loadingSave)
        {
            GUILayout.Label("Load a world to assign property names and owners.", label!);
            GUILayout.FlexibleSpace();
            return;
        }
        if (!ReferenceEquals(editorWorld, WorldInfoManager.Instance))
        {
            ClearEditor();
            editorWorld = WorldInfoManager.Instance;
            propertySearch = "";
            ruleScroll = Vector2.zero;
            rosterRevision = -1;
        }
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(editingGlobal ? "This save" : "This save (selected)", !editingGlobal ? selectedButton! : button!, GUILayout.Height(48))) SetScope(false);
        if (GUILayout.Button(editingGlobal ? "Global: all saves (selected)" : "Global: all saves", editingGlobal ? selectedButton! : button!, GUILayout.Height(48))) SetScope(true);
        GUILayout.EndHorizontal();
        GUILayout.Label(editingGlobal
            ? "Global settings apply across saves. Save-specific mappings take priority, including over global subareas."
            : "Settings apply to this world. Save your game to keep changes. Select a property, its owners, and its door access.", label!);
        GUILayout.Space(12);
        var rules = PropertyController.KnownProperties(editingGlobal);
        if (rosterRevision != PropertyController.Revision)
        {
            npcCounts.Clear();
            foreach (var npc in NeuralNPC.neuralNPCs.Values)
            {
                if (npc == null || npc.npcName == NPCName.None || (npc.IsCustomNPC() && npc.GetComponent<CustomNPCHandler>() == null)) continue;
                string name = PropertyNames.Normalize(npc.GetFinalName());
                if (name.Length == 0) continue;
                npcCounts.TryGetValue(name, out int count);
                npcCounts[name] = count + 1;
            }
            npcNames = npcCounts.Keys.OrderBy(n => n).ToArray();
            rosterRevision = PropertyController.Revision;
        }

        GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
        GUILayout.BeginVertical(section!, GUILayout.Width(520), GUILayout.ExpandHeight(true));
        GUILayout.Label("Detected properties", heading!);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Search", label!, GUILayout.Width(84), GUILayout.Height(40));
        string nextPropertySearch = GUILayout.TextField(propertySearch, 200, textField!, GUILayout.MinWidth(0), GUILayout.Height(40));
        if (GUILayout.Button("Clear", button!, GUILayout.Width(80), GUILayout.Height(40))) nextPropertySearch = "";
        if (nextPropertySearch != propertySearch)
        {
            propertySearch = nextPropertySearch;
            ruleScroll = Vector2.zero;
        }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("New mapping", button!, GUILayout.Height(44))) ClearEditor();
        ruleScroll = GUILayout.BeginScrollView(ruleScroll, GUILayout.ExpandHeight(true));
        if (!ReferenceEquals(displayedRules, rules) || filter != propertySearch)
        {
            filter = propertySearch;
            displayedRules = rules;
            string query = PropertyNames.Normalize(filter);
            visibleProperties = rules.Where(r => query.Length == 0 || r.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(r => (r.Name, r.PublicAccess ? r.Name + "\nPublic doors" : r.Name)).ToArray();
        }
        if (visibleProperties.Length == 0) GUILayout.Label("No properties match this search.", label!);
        foreach (var rule in visibleProperties)
            if (GUILayout.Button(rule.caption,
                string.Equals(previousName, rule.name, StringComparison.OrdinalIgnoreCase) ? selectedButton! : button!,
                GUILayout.MinHeight(56))) SelectProperty(rule.name);
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
        GUILayout.Space(20);

        GUILayout.BeginVertical(section!, GUILayout.Width(600), GUILayout.ExpandHeight(true));
        GUILayout.Label("Property settings", heading!);
        detailsScroll = GUILayout.BeginScrollView(detailsScroll, GUILayout.ExpandHeight(true));
        GUILayout.Label("Property tile name", label!);
        propertyName = GUILayout.TextField(propertyName, 200, textField!, GUILayout.MinWidth(0), GUILayout.Height(46));
        if (GUILayout.Button("Use current property", button!, GUILayout.Height(44)))
            SelectProperty(PropertyController.PropertyNameAt(Player.Instance.transform.GetVector2IntPosition()));
        GUILayout.Space(20);
        GUILayout.Label("Door access", heading!);
        publicAccess = GUILayout.Toggle(publicAccess, "Public property: keep doors unlocked", toggle!, GUILayout.MinHeight(54));
        GUILayout.Label("Visitors can enter public areas. NPC ownership, building permission, bed use, and furniture protection still apply.", label!);
        GUILayout.Space(10);
        GUILayout.Label("For a private room, create a more specific mapping such as Family House - Bedroom and leave public access off.", label!);
        GUILayout.Space(22);
        if (GUILayout.Button(editingGlobal ? "Save global settings" : "Apply property settings", button!, GUILayout.Height(54)))
        {
            try
            {
                if (selectedOwners.Any(n => npcCounts.TryGetValue(n, out int count) && count > 1))
                    throw new InvalidOperationException("An owner has a duplicate NPC name. Give those NPCs distinct names first.");
                if (editingGlobal) GlobalProperties.SaveRule(propertyName, selectedOwners, previousName, playerOwned: playerOwner, publicAccess: publicAccess);
                else PropertyStore.SaveRule(propertyName, selectedOwners, previousName, playerOwned: playerOwner, publicAccess: publicAccess);
                previousName = propertyName = PropertyNames.Normalize(propertyName);
                message = editingGlobal ? "Global settings saved. Save-specific mappings still take priority." : "Property settings applied. Save your game to keep this mapping.";
                summary = PropertyController.Summary();
            }
            catch (Exception ex) { message = ex.Message; }
        }
        GUILayout.Space(10);
        if (!editingGlobal && GUILayout.Button("Transfer + rename tiles", button!, GUILayout.Height(48)))
        {
            try
            {
                if (selectedOwners.Count + (playerOwner ? 1 : 0) != 1)
                    throw new InvalidOperationException("Select just the player or one NPC as the transfer recipient.");
                previousName = propertyName = PropertyController.TransferProperty(propertyName,
                    playerOwner ? Player.Instance.playerName : selectedOwners.Single(), playerOwner);
                publicAccess = PropertyStore.Match(propertyName)?.PublicAccess ?? false;
                message = "Transferred ownership and renamed the tiles. Save your game to keep the transfer.";
                summary = PropertyController.Summary();
            }
            catch (Exception ex) { message = ex.Message; }
        }
        if (!editingGlobal) GUILayout.Label("Transfer selects one recipient and renames the tiles. Existing public/private room settings are retained; apply access changes separately.", label!);
        GUILayout.Space(12);
        var scopeRules = editingGlobal ? GlobalProperties.Index : PropertyStore.Index;
        if (previousName != null && scopeRules.Contains(previousName) &&
            GUILayout.Button(editingGlobal ? "Remove global mapping" : "Remove save mapping", button!, GUILayout.Height(44)))
        {
            try
            {
                if (editingGlobal) GlobalProperties.DeleteRule(previousName);
                else PropertyStore.DeleteRule(previousName);
                SelectProperty(previousName);
                message = editingGlobal
                    ? "Global mapping removed from JSON. Save-specific mappings are retained."
                    : "Save mapping removed. Matching global defaults apply again. Save your game to keep the change.";
                summary = PropertyController.Summary();
            }
            catch (Exception ex) { message = ex.Message; }
        }
        GUILayout.Space(18);
        GUILayout.Label(message.Length > 0 ? message : editingGlobal
            ? "Global settings are saved immediately for all worlds."
            : "Select owners in the right column, then apply your settings.", label!);
        GUILayout.EndScrollView();
        GUILayout.EndVertical();

        GUILayout.Space(20);
        GUILayout.BeginVertical(section!, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        GUILayout.Label($"Owners ({selectedOwners.Count + (playerOwner ? 1 : 0)} selected)", heading!);
        playerOwner = GUILayout.Toggle(playerOwner, editingGlobal ? "Player (each save's character)" : "Player (" + Player.Instance.playerName + ")", toggle!, GUILayout.MinHeight(48));
        GUILayout.BeginHorizontal();
        GUILayout.Label("Search", label!, GUILayout.Width(84), GUILayout.Height(40));
        string nextSearch = GUILayout.TextField(search, 100, textField!, GUILayout.MinWidth(0), GUILayout.Height(40));
        if (GUILayout.Button("Clear", button!, GUILayout.Width(80), GUILayout.Height(40))) nextSearch = "";
        if (search != nextSearch) { search = nextSearch; ownerScroll = Vector2.zero; }
        GUILayout.EndHorizontal();
        ownerScroll = GUILayout.BeginScrollView(ownerScroll, GUILayout.ExpandHeight(true));
        foreach (string name in npcNames)
        {
            if (search.Length > 0 && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
            bool wasSelected = selectedOwners.Contains(name);
            if (npcCounts[name] > 1 && !wasSelected) { GUILayout.Label(name + " (duplicate name)", label!); continue; }
            bool selected = GUILayout.Toggle(wasSelected, npcCounts[name] > 1 ? name + " (duplicate, deselect to remove)" : name, toggle!, GUILayout.MinHeight(46));
            if (selected == wasSelected) continue;
            if (selected) selectedOwners.Add(name); else selectedOwners.Remove(name);
        }
        removedOwners.Clear();
        foreach (string missing in selectedOwners)
            if (!npcCounts.ContainsKey(missing) && (search.Length == 0 || missing.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) &&
                !GUILayout.Toggle(true, missing + " (not loaded)", toggle!, GUILayout.MinHeight(46))) removedOwners.Add(missing);
        foreach (string removed in removedOwners) selectedOwners.Remove(removed);
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
    }

    private void SetScope(bool global)
    {
        if (editingGlobal == global) return;
        editingGlobal = global;
        ruleScroll = Vector2.zero;
        if (previousName != null) SelectProperty(previousName);
        else ClearEditor();
    }

    private void SelectProperty(string name)
    {
        previousName = propertyName = PropertyNames.Normalize(name);
        // Show the actual global rule even when a save-specific override hides it.
        var local = PropertyStore.Index.Match(propertyName);
        var global = GlobalProperties.Index.Match(propertyName);
        var current = editingGlobal ? global : local ?? global;
        current ??= PropertyController.KnownProperties(editingGlobal).FirstOrDefault(r => r.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase));
        selectedOwners.Clear();
        if (current != null) selectedOwners.UnionWith(current.Owners);
        playerOwner = current?.PlayerOwned ?? false;
        publicAccess = current?.PublicAccess ?? false;
        message = PropertyController.PropertyStatus(propertyName);
        detailsScroll = ownerScroll = Vector2.zero;
        if (editingGlobal && local != null) message = "This save overrides global owners through: " + local.Name;
        else if (editingGlobal && global != null) message = "Global owners from: " + global.Name;
        else if (!editingGlobal && local != null) message = "Save-specific owners from: " + local.Name;
        else if (!editingGlobal && global != null) message = "Global owners from: " + global.Name + ". Applying settings creates a save-specific override.";
    }

    private void ClearEditor()
    {
        previousName = null;
        propertyName = search = message = "";
        detailsScroll = ownerScroll = Vector2.zero;
        selectedOwners.Clear();
        playerOwner = false;
        publicAccess = false;
    }

    private void EnsureStyles()
    {
        if (panel != null) return;
        panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(24, 24, 22, 22) };
        section = new GUIStyle(GUI.skin.box) { padding = new RectOffset(16, 16, 16, 16) };
        title = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        heading = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true };
        label = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, richText = false };
        toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 24, wordWrap = true };
        button = new GUIStyle(GUI.skin.button) { fontSize = 24 };
        button.wordWrap = true;
        selectedButton = new GUIStyle(button) { fontStyle = FontStyle.Bold };
        selectedButton.normal.textColor = new Color(0.65f, 0.9f, 1f);
        textField = new GUIStyle(GUI.skin.textField) { fontSize = 24 };
        title.normal.textColor = heading.normal.textColor = label.normal.textColor = toggle.normal.textColor = Color.white;
    }
    // ModToolBehaviour owns disable/destroy/framework-close cleanup for this temporary window.
}
