using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        public static T[] FindObjectsOfType<T>() where T : class => GameObject.All.Where(g => g.activeInHierarchy).SelectMany(g => g.components.OfType<T>()).ToArray();
        public static void Destroy(Object value) { }
        public static GameObject Instantiate(GameObject template)
        {
            var result = new GameObject(template.name);
            result.activeInHierarchy = template.activeInHierarchy;
            foreach (var component in template.components)
            {
                var clone = (MonoBehaviour)Activator.CreateInstance(component.GetType())!;
                clone.gameObject = result;
                result.components.Add(clone);
            }
            return result;
        }
    }
    public class MonoBehaviour : Object
    {
        public GameObject gameObject = null!;
        public Transform transform => gameObject.transform;
        public T? GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    }
    public enum HideFlags { None, DontSave }
    public class GameObject : Object
    {
        public static readonly List<GameObject> All = new();
        public readonly Transform transform = new();
        public readonly List<object> components = new();
        public string name;
        public bool activeInHierarchy = true;
        public HideFlags hideFlags;
        public GameObject(string name = "") { this.name = name; All.Add(this); }
        public void SetActive(bool active) => activeInHierarchy = active;
        public T AddComponent<T>() where T : MonoBehaviour, new()
        {
            var result = new T { gameObject = this };
            components.Add(result);
            if (result is Plot plot) Plot.allPlots.Add(plot);
            return result;
        }
        public T? GetComponent<T>() where T : class => components.OfType<T>().FirstOrDefault();
        public bool TryGetComponent<T>(out T result) where T : class { result = GetComponent<T>()!; return result != null; }
        public T[] GetComponents<T>() => components.OfType<T>().ToArray();
    }
    public class Transform
    {
        public Vector2Int position;
        public void SetParent(Transform transform, bool worldPositionStays) { }
        public Vector2Int GetVector2IntPosition() => position;
    }
    public readonly record struct Vector2Int(int x, int y);
    public readonly record struct Vector3Int(int x, int y, int z);
    public struct BoundsInt
    {
        public int xMin, xMax, yMin, yMax;
        public BoundsInt(int x, int y, int z, int width, int height, int depth) { xMin = x; xMax = x + width; yMin = y; yMax = y + height; }
        public bool Contains(Vector3Int p) => p.x >= xMin && p.x < xMax && p.y >= yMin && p.y < yMax && p.z == 0;
    }
    public static class Time { public static float unscaledTime; }
    public static class Random { public static int Range(int start, int end) => start; }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static FieldInfo Field(Type type, string name) => type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)!;
    }
}
namespace NamedNPCProperty
{
    internal static class Plugin
    {
        public const string PluginGuid = "Saelac.Silverpine.NamedNPCProperty";
        public static readonly Setting EnabledSetting = new(), CustomKeyOffers = new();
        public static readonly LogStub Log = new();
    }
    internal class Setting { public bool Value = true; }
    internal class LogStub
    {
        public void LogWarning(string text) { }
        public void LogInfo(string text) { }
        public void LogError(string text) => throw new Exception(text);
    }
}
public enum NPCName { None, Hayden, Orson, Gareth, Custom1, Custom2, Custom3 }
public class NeuralNPC : UnityEngine.MonoBehaviour
{
    public static readonly Dictionary<NPCName, NeuralNPC> neuralNPCs = new();
    public NPCName npcName;
    public string finalName = "";
    public bool givenKeys;
    public bool sleeping;
    public readonly PronounSet Pronouns = new();
    public readonly List<string> Memories = new();
    public int Dialogs;
    public void TryTriggerDialog() => Dialogs++;
    public void AddThingThatHappened(string text) => Memories.Add(text);
    public int relationshipLevel;
    public string GetFinalName() => finalName;
    public bool IsCustomNPC() => npcName > NPCName.Orson;
}
public class CustomNPCHandler : UnityEngine.MonoBehaviour { }
public class PronounSet { public string Possessive = "their"; public string His() => Possessive; }
public class Plot : UnityEngine.MonoBehaviour
{
    public static readonly List<Plot> allPlots = new();
    public List<NPCName> owners = new();
    public UnityEngine.BoundsInt bounds;
}
public class Door : UnityEngine.MonoBehaviour
{
    public static readonly List<Door> allDoors = new();
    public List<NPCName> owners = new();
    public bool isLocked;
    public bool IsOpen;
    #pragma warning disable CS0414 // Native-style field is read by PropertyDoors through reflection.
    private string keyItem = "";
    #pragma warning restore CS0414
    public void SetSpecialKey(string name) => keyItem = name;
    public bool TryLock(UnityEngine.GameObject caller)
    {
        if (!NamedNPCProperty.PropertyDoors.AllowLock(this)) return false;
        if (!caller.TryGetComponent<NeuralNPC>(out var npc) || !owners.Contains(npc.npcName)) return false;
        isLocked = true;
        return true;
    }
    public void OnInteract(UnityEngine.GameObject caller)
    {
        if (IsOpen) { IsOpen = false; return; }
        bool temporary = NamedNPCProperty.PropertyDoors.BeforeOpen(this, caller);
        try { if (!isLocked) IsOpen = true; }
        finally { NamedNPCProperty.PropertyDoors.AfterOpen(this, temporary); }
    }
}
public enum Direction { Up, Down, Left, Right }
public static class PositionExtensions
{
    public static bool IsAdjacent(this UnityEngine.Vector2Int first, UnityEngine.Vector2Int second) =>
        Math.Abs(first.x - second.x) + Math.Abs(first.y - second.y) == 1;
    public static UnityEngine.Vector2Int GetDirectionPosition(this UnityEngine.Vector2Int p, Direction direction) => direction switch
    {
        Direction.Left => new(p.x - 1, p.y), Direction.Right => new(p.x + 1, p.y),
        Direction.Up => new(p.x, p.y + 1), _ => new(p.x, p.y - 1)
    };
}
public class PathfindingEntity : UnityEngine.MonoBehaviour
{
    private readonly Queue<Direction> path = new();
    public UnityEngine.Vector2Int target;
    public UnityEngine.Vector2Int GetTargetPosition() => target;
    public void Next(Direction direction) { path.Clear(); path.Enqueue(direction); }
}
public class Bed : UnityEngine.MonoBehaviour
{
    public static readonly List<Bed> beds = new();
    public NPCName owner;
    public int remainingFreeForUseHours;
}
public abstract class NPCFunction
{
    public NeuralNPC owner = null!;
    public abstract string Name { get; }
    public abstract string APIName { get; }
    public virtual bool IsActive(string result) => true;
    public virtual bool IsAPIActive() => true;
    public virtual bool IsOncePerDialogOnly() => false;
    public virtual System.Threading.Tasks.Task Invoke() => System.Threading.Tasks.Task.CompletedTask;
}
public static class StringExtensions
{
    public static bool ContainsAnyWordIgnoreCase(this string text, params string[] words) =>
        words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
}
public class UpperNotificationUI
{
    public static readonly UpperNotificationUI Instance = new();
    public readonly List<string> Notifications = new();
    public void OneOff(string text)
    {
        Notifications.Add(text);
        NamedNPCProperty.PropertySleepovers.OnNativeNotification(text);
    }
}
public interface IPlotUnlockable { void PlotUnlock(); }
public class Pickupable : UnityEngine.MonoBehaviour, IPlotUnlockable
{
    public static readonly List<Pickupable> allPickupables = new();
    public bool owned;
    public void PlotUnlock() => owned = false;
}
public class WorldItem : UnityEngine.MonoBehaviour, IPlotUnlockable
{
    public bool owned;
    public void PlotUnlock() => owned = false;
}
public class ItemComponent_Key { public NPCName target; }
public class Item
{
    public string name = "";
    public ItemComponent_Key? key;
    public static int Probes;
    public bool TryGetItemComponent<T>(out T result) where T : class { Probes++; result = (key as T)!; return result != null; }
}
public class Inventory
{
    public List<Item> items = new();
    public Item? GetItemWithPredicate(Predicate<Item> predicate) => items.Find(predicate);
}
public class WorldInventory { public Inventory inventory = new(); }
public class StatusEffect_Interacting { }
public class StatusEffectsTarget { public void RemoveStatusEffectsOfType<T>() { } }
public class Player : UnityEngine.MonoBehaviour
{
    public static Player Instance = null!;
    public WorldInventory worldInventory = new();
    public StatusEffectsTarget statusEffectsTarget = new();
    public string playerName = "Player";
}
public class WorldInfoManager : UnityEngine.MonoBehaviour
{
    public static WorldInfoManager Instance = null!;
    public HashSet<NPCName> ownedPlots = new();
}
public class MapZone : UnityEngine.MonoBehaviour
{
    private static readonly Dictionary<UnityEngine.Vector2Int, MapZone> registered = new();
    public string zoneName = "";
    public Action<string>? BeforeRename;
    public void SetZoneName(string name) { BeforeRename?.Invoke(name); zoneName = name; registered[transform.position] = this; }
    public static string GetPositionZoneName(UnityEngine.Vector2Int p) => registered.TryGetValue(p, out var zone) ? zone.zoneName : "Outside";
    public static void Clear() => registered.Clear();
    public static MapZone Set(int x, int y, string name)
    {
        var zone = new UnityEngine.GameObject().AddComponent<MapZone>();
        zone.zoneName = name;
        zone.transform.position = new(x, y);
        registered[new(x, y)] = zone;
        return zone;
    }
}
public class GrassTileHandler : UnityEngine.MonoBehaviour
{
    public string SubmittedName = "";
    public void SubmitName(string value) => SubmittedName = value;
}
public static class Turfs
{
    public static readonly Dictionary<UnityEngine.Vector2Int, List<UnityEngine.GameObject>> Objects = new();
    public static readonly HashSet<UnityEngine.Vector2Int> Occupied = new();
    public static int Lookups;
    public static bool TryGetTurfGameObjects(UnityEngine.Vector2Int position, out List<UnityEngine.GameObject> result)
    {
        Lookups++;
        return Objects.TryGetValue(position, out result!);
    }
    public static List<UnityEngine.GameObject> GetTurfGameObjects(UnityEngine.Vector2Int position) => Objects.TryGetValue(position, out var result) ? result : new();
    public static IEnumerable<T> GetTurfComponents<T>(UnityEngine.Vector2Int position) => GetTurfGameObjects(position).SelectMany(g => g.GetComponents<T>());
    public static bool IsValidTurf(UnityEngine.Vector2Int position) => Objects.ContainsKey(position);
    public static bool IsOccupiedByCharacter(UnityEngine.Vector2Int position) => Occupied.Contains(position);
}
public static class TurfCollider
{
    public static readonly HashSet<UnityEngine.Vector2Int> Blocked = new();
    public static bool HasImpassableCollider(UnityEngine.Vector2Int p) => Blocked.Contains(p);
}
public static class SerializationManager { public static bool loadingSave; }
public interface ISerializableMonoBehavior
{
    void Serialize(BinaryWriter writer);
    void Deserialize(BinaryReader reader);
}
public class PersistentEntity : UnityEngine.MonoBehaviour { }
public class TurfRegistrar : UnityEngine.MonoBehaviour
{
    public bool preventRegistration;
    public int Unregisters;
    public void OnObjectPoolDestroy()
    {
        Unregisters++;
        if (Turfs.Objects.TryGetValue(transform.position, out var list)) list.Remove(gameObject);
        preventRegistration = false;
    }
}
namespace Silverpine.ModdingTools
{
    public sealed class SerializablePrefabOptions
    {
        public bool ExcludeTemplateFromSaves, ClearLoadedHideFlags, ActivateLoadedInstances;
        public Action<UnityEngine.GameObject>? OnInstanceRestored;
    }
    public static class SerializablePrefabs
    {
        public static UnityEngine.GameObject Template = null!;
        public static SerializablePrefabOptions Options = null!;
        public static void Register(string owner, string name, UnityEngine.GameObject template, SerializablePrefabOptions options)
        { Template = template; Options = options; }
    }
}
public class Confrontation_GiveKeys { }
public class RoutineArgument_SeekPlayerAndTalk
{
    private object confrontation;
    public RoutineArgument_SeekPlayerAndTalk(object value) { confrontation = value; }
}
public class NPCRoutine
{
    public NPCRoutineExecutor executor = null!;
    public string id = "new_routine";
    public object? argument;
    public UnityEngine.Vector2Int targetPosition;
    public NPCRoutine() { }
    public NPCRoutine(string a, string b, string c, UnityEngine.Vector2Int target, params object[] arguments)
    { targetPosition = target; argument = arguments.FirstOrDefault(); }
    public T? GetRoutineArgument<T>() where T : class => argument as T;
}
public class NPCRoutineExecutor : UnityEngine.MonoBehaviour
{
    public NeuralNPC neuralNPC => GetComponent<NeuralNPC>()!;
    public List<NPCRoutine> routines = new();
    public NPCRoutine? currentRoutine = new();
    public int Starts;
    public void StartOverrideRoutine(NPCRoutine routine)
    {
        currentRoutine = routine;
        routine.executor = this;
        if (routine.argument is RoutineArgument argument) argument.routine = routine;
        Starts++;
    }
    public void StopOverrideRoutine(NPCRoutine routine) { if (routine == currentRoutine) currentRoutine = new(); }
    public List<NPCRoutine> GetCurrentAndPreOverrideRoutines() => (currentRoutine != null ? new[] { currentRoutine } : Array.Empty<NPCRoutine>()).Concat(routines).ToList();
}
public interface IHappeningRoutineArgument { bool TryGetHappeningString(out string happeningString); }
public class RoutineArgument
{
    public NPCRoutine routine = null!;
    public virtual void OnArrivedAtInitialRoutineTargetPosition() { }
    public virtual void OnPostProcessTurn() { }
    public virtual void OnAfterEndOfDialogCleanup() { }
}
public class CustomContentDefinition_NPC
{
    public interface ICustomNPCRoutineArgument { }
    public enum RoutineArgumentGroup { Doors }
}
public class ListUIItem { }
public class DialogOption
{
    public string Label;
    public Action? Callback;
    public DialogOption(string label, Action? callback) { Label = label; Callback = callback; }
}
public class DialogBox
{
    public static DialogBox Instance = new();
    public string Text = "";
    public DialogOption[] Options = Array.Empty<DialogOption>();
    public void DisplayTextNoDialog(string text, params DialogOption[] options) { Text = text; Options = options; }
}
public class AudioPlayer
{
    public static AudioPlayer Instance = new();
    public List<string> Sounds = new();
    public void PlayAudioAtPosition(string sound, float volume, UnityEngine.Vector2Int position) => Sounds.Add(sound);
}
public class WalkUpManager
{
    public static WalkUpManager Instance = new();
    public readonly Dictionary<NPCName, object> Queued = new();
    public bool HasConfrontation(NPCName id) => Queued.ContainsKey(id);
    public void AddConfrontation(NPCName id, object confrontation) => Queued[id] = confrontation;
}
