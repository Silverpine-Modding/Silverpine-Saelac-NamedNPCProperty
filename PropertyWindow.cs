using Silverpine.ModdingTools;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NamedNPCProperty;

public sealed class PropertyWindow : ModToolBehaviour
{
    private Vector2 scroll;
    private GUIStyle? panel, title, label, toggle, button, textField;
    private string summary = "";
    private float nextSummary;
    private int repairableDoorCount;
    private string repairMessage = "";
    private bool editing;
    private bool playerOwner;
    private string propertyName = "", search = "", message = "";
    private string propertySearch = "";
    private string? previousName;
    private readonly HashSet<string> selectedOwners = new(StringComparer.OrdinalIgnoreCase);
    private Vector2 ruleScroll, ownerScroll;

    internal static void Open(ModToolSession session)
    {
        GameObject? root = null;
        try
        {
            root = new GameObject("Named NPC Property Settings");
            var window = root.AddComponent<PropertyWindow>();
            window.AttachSession(session);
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
        if (Time.unscaledTime < nextSummary) return;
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
        GUILayout.BeginArea(new Rect(380, 90, 1160, 900), panel!);
        GUILayout.Label("Named NPC Property", title!);
        GUILayout.Space(18);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Overview", button!, GUILayout.Height(48))) editing = false;
        if (GUILayout.Button("Property names and owners", button!, GUILayout.Height(48))) editing = true;
        GUILayout.EndHorizontal();
        GUILayout.Space(14);
        if (editing) DrawEditor();
        else DrawOverview();
        GUILayout.Space(16);
        if (GUILayout.Button("Close", button!, GUILayout.Height(54))) Close();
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
        GUILayout.Label("Select a property and its owners. Transfer + rename tiles gives it to one recipient and replaces the owner name on its tiles, including named subareas. Apply owners saves shared ownership.", label!);
        GUILayout.Space(12);
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical(GUILayout.Width(350));
        GUILayout.Label("Detected properties", label!);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Search", label!, GUILayout.Width(84), GUILayout.Height(40));
        string nextPropertySearch = GUILayout.TextField(propertySearch, 200, textField!, GUILayout.Height(40));
        if (GUILayout.Button("Clear", button!, GUILayout.Width(80), GUILayout.Height(40))) nextPropertySearch = "";
        if (nextPropertySearch != propertySearch)
        {
            propertySearch = nextPropertySearch;
            ruleScroll = Vector2.zero;
        }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("New mapping", button!, GUILayout.Height(44))) ClearEditor();
        ruleScroll = GUILayout.BeginScrollView(ruleScroll, GUILayout.ExpandHeight(true));
        string propertyQuery = propertySearch.Trim();
        var visibleProperties = PropertyController.KnownProperties()
            .Where(r => propertyQuery.Length == 0 || r.Name.IndexOf(propertyQuery, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        if (visibleProperties.Length == 0) GUILayout.Label("No properties match this search.", label!);
        foreach (var rule in visibleProperties)
            if (GUILayout.Button(rule.Name, button!, GUILayout.MinHeight(48)))
            {
                previousName = propertyName = rule.Name;
                selectedOwners.Clear();
                selectedOwners.UnionWith(rule.Owners);
                playerOwner = rule.PlayerOwned;
                message = PropertyController.PropertyStatus(rule.Name);
            }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
        GUILayout.Space(22);
        GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        GUILayout.Label("Property tile name", label!);
        propertyName = GUILayout.TextField(propertyName, 200, textField!, GUILayout.Height(44));
        if (GUILayout.Button("Use current property", button!, GUILayout.Height(44)))
        {
            previousName = propertyName = PropertyController.PropertyNameAt(Player.Instance.transform.GetVector2IntPosition());
            var current = PropertyController.KnownProperties().FirstOrDefault(r => r.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase));
            selectedOwners.Clear();
            if (current != null) selectedOwners.UnionWith(current.Owners);
            playerOwner = current?.PlayerOwned ?? false;
            message = PropertyController.PropertyStatus(propertyName);
        }
        GUILayout.Space(10);
        GUILayout.Label($"Owners ({selectedOwners.Count + (playerOwner ? 1 : 0)} selected)", label!);
        playerOwner = GUILayout.Toggle(playerOwner, "Player (" + Player.Instance.playerName + ")", toggle!, GUILayout.MinHeight(40));
        search = GUILayout.TextField(search, 100, textField!, GUILayout.Height(40));
        ownerScroll = GUILayout.BeginScrollView(ownerScroll, GUILayout.ExpandHeight(true));
        var npcs = NeuralNPC.neuralNPCs.Values.Where(n => n != null && n.npcName != NPCName.None &&
            (!n.IsCustomNPC() || n.GetComponent<CustomNPCHandler>() != null)).Select(n => n.GetFinalName())
            .Where(n => !string.IsNullOrWhiteSpace(n)).GroupBy(PropertyNames.Normalize, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key).ToArray();
        foreach (var npc in npcs)
        {
            string name = npc.Key;
            if (search.Length > 0 && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (npc.Count() > 1) { GUILayout.Label(name + " (duplicate name; rename NPC first)", label!); continue; }
            bool selected = GUILayout.Toggle(selectedOwners.Contains(name), name, toggle!, GUILayout.MinHeight(40));
            if (selected) selectedOwners.Add(name); else selectedOwners.Remove(name);
        }
        foreach (string missing in selectedOwners.Where(n => !npcs.Any(g => string.Equals(g.Key, n, StringComparison.OrdinalIgnoreCase))).ToArray())
            if (!GUILayout.Toggle(true, missing + " (not loaded)", toggle!, GUILayout.MinHeight(40))) selectedOwners.Remove(missing);
        GUILayout.EndScrollView();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Apply owners", button!, GUILayout.Height(48)))
        {
            try
            {
                if (selectedOwners.Any(n => npcs.Any(g => string.Equals(g.Key, n, StringComparison.OrdinalIgnoreCase) && g.Count() > 1)))
                    throw new InvalidOperationException("An owner has a duplicate NPC name. Give those NPCs distinct names first.");
                PropertyStore.SaveRule(propertyName, selectedOwners, previousName, playerOwned: playerOwner);
                previousName = propertyName = PropertyNames.Normalize(propertyName);
                message = "Owners applied. Save your game to keep this mapping.";
                summary = PropertyController.Summary();
            }
            catch (Exception ex) { message = ex.Message; }
        }
        if (GUILayout.Button("Transfer + rename tiles", button!, GUILayout.Height(48)))
        {
            try
            {
                if (selectedOwners.Count + (playerOwner ? 1 : 0) != 1)
                    throw new InvalidOperationException("Select just the player or one NPC as the transfer recipient.");
                previousName = propertyName = PropertyController.TransferProperty(propertyName,
                    playerOwner ? Player.Instance.playerName : selectedOwners.Single(), playerOwner);
                message = "Transferred ownership and renamed the tiles. Save your game to keep the transfer.";
                summary = PropertyController.Summary();
            }
            catch (Exception ex) { message = ex.Message; }
        }
        GUILayout.EndHorizontal();
        if (previousName != null && PropertyStore.Rules.Any(r => r.Name.Equals(previousName, StringComparison.OrdinalIgnoreCase)) &&
            GUILayout.Button("Remove mapping", button!, GUILayout.Height(44)))
        {
            PropertyStore.DeleteRule(previousName);
            ClearEditor();
            message = "Mapping removed. Automatic NPC-name matching applies again. Save your game to keep the change.";
        }
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
        GUILayout.Space(10);
        GUILayout.Label(message.Length > 0 ? message : "These owner mappings are stored in this world's save. Existing NPC Name - Property labels also work automatically.", label!);
    }

    private void ClearEditor()
    {
        previousName = null;
        propertyName = search = message = "";
        selectedOwners.Clear();
        playerOwner = false;
    }

    private void EnsureStyles()
    {
        if (panel != null) return;
        panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(32, 32, 28, 28) };
        title = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        label = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, richText = false };
        toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 24, wordWrap = true };
        button = new GUIStyle(GUI.skin.button) { fontSize = 24 };
        button.wordWrap = true;
        textField = new GUIStyle(GUI.skin.textField) { fontSize = 24 };
        title.normal.textColor = label.normal.textColor = toggle.normal.textColor = Color.white;
    }
    // ModToolBehaviour owns disable/destroy/framework-close cleanup for this temporary window.
}
