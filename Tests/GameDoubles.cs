// Offline fixtures for the three production files. The UI records actual callbacks and redraws.
using System.Reflection;
using UnityEngine;

namespace BepInEx
{
    public class BepInPlugin(string id, string name, string version) : Attribute
    {
        public string Description => id + name + version;
    }
    public class BepInDependency(string id, BepInDependency.DependencyFlags flags) : Attribute
    {
        public enum DependencyFlags { SoftDependency }
        public string Description => id + flags;
    }
    public class BaseUnityPlugin
    {
        public TestConfig Config = new();
        protected BaseUnityPlugin Logger => this;
        public void LogError(string problem) => throw new Exception(problem);
    }
    public class TestConfig
    {
        public bool Value;
        public bool TryGetEntry<T>(string section, string key, out TestConfig setting)
        {
            setting = this;
            return section == "Cheats" && key == "AllowNpcTalkInCombat" && typeof(T) == typeof(bool);
        }
    }
    public class PluginInfo { public BaseUnityPlugin Instance = new(); }
    namespace Bootstrap
    {
        public static class Chainloader
        {
            public static Dictionary<string, PluginInfo> PluginInfos = new();
        }
    }
}

namespace HarmonyLib
{
    public static class AccessTools
    {
        const BindingFlags All = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        public static FieldInfo Field(Type t, string field) => t.GetField(field, All);
        public static MethodInfo DeclaredMethod(Type t, string method, Type[] types) => t.GetMethod(method, All, types);
    }
    public static class Priority { public const int First = 800; }
    public class HarmonyMethod(Type type, string method)
    {
        public int priority;
        public string Name => type.Name + method;
    }
    public class Harmony(string id)
    {
        public string owner => id;
        public MethodInfo PatchMethod => throw new NotSupportedException();
        public Harmony[] Prefixes => throw new NotSupportedException();
        public static Harmony GetPatchInfo(MethodInfo method) => throw new NotSupportedException();
        public void Patch(MethodInfo method, HarmonyMethod prefix) => throw new NotSupportedException();
    }
}

namespace TMPro { public class TextMeshProUGUI { public string text; } }
namespace UnityEngine
{
    public record struct Vector2Int(int x, int y);
    public class Transform
    {
        public Vector2Int Position;
        public int Reads;
        public bool Visible = true;
        public Vector2Int GetVector2IntPosition() { Reads++; return Position; }
        public readonly List<Transform> Children = new();
        public int childCount => Children.Count;
        public Transform GetChild(int i) => Children[i];
        public readonly TMPro.TextMeshProUGUI Label = new();
        public T GetComponentInChildren<T>() where T : class => Label as T;
    }
    public class GameObject { public readonly Transform transform = new(); }
}

public enum NPCName { None, Hayden, Rosalyn, Aldric, Gareth, Celandine, Oriana, Darian, Mirel, Acacia, Orson }
public class NPCRoutine { public List<object> routineArguments = new(); }
public class NPCRoutineExecutor { public NPCRoutine currentRoutine = new(); }
public class Damagable { public int HP = 100; }
public class EntityMover { }
public class CustomNPCHandler { }
public class CustomContentDefinition_NPC
{
    public static readonly Dictionary<string, CustomContentDefinition_NPC> loaded = new();
    public bool enabled = true;
}
public class NeuralNPC
{
    public static readonly Dictionary<NPCName, NeuralNPC> neuralNPCs = new();
    public NPCName npcName;
    public string Name;
    public bool isActiveAndEnabled = true, Locked;
    public readonly Transform transform = new();
    public readonly NPCRoutineExecutor Routine = new();
    public Damagable Health;
    public int NameReads;
    public EntityMover Mover = new();
    public CustomNPCHandler Handler = new();
    public T GetComponent<T>() where T : class => Routine as T ?? Mover as T ?? Handler as T ?? Health as T;
    public bool IsCustomNPC() => npcName > NPCName.Orson;
    public string GetFinalName()
    {
        NameReads++;
        return IsCustomNPC() && Handler == null ? throw new Exception("Invalid name lookup") : Name;
    }
    public bool CanSeeTransform(Transform other) => other.Visible;
    public void OnInteractInnerInvoke(string message) => throw new NotSupportedException();
    public static readonly List<(NeuralNPC Speaker, string Text, List<NeuralNPC> Members)> Calls = new();
    private void TriggerDialog(string message) => Calls.Add((this, message, null));
    private static void TriggerMultiDialog(string message, NeuralNPC speaker, List<NeuralNPC> group) =>
        Calls.Add((speaker, message, group));
}
public class InferenceServerSetupHandler { public static InferenceServerSetupHandler Instance = new(); public bool modelLoaded = true; }
public class SaveUI { public static SaveUI Instance = new(); public bool Blocked; public bool IsSavingBlocked() => Blocked; }
public class Player { public static Player Instance; public bool inCombat; public readonly Transform transform = new(); }
public class UpperNotificationUI { public static UpperNotificationUI Instance = new(); public string Text; public void OneOff(string text) => Text = text; }
public class DialogOption
{
    public string label;
    public Action callback;
    public DialogOption(string label, Action action, bool endDialog = true)
    {
        this.label = label;
        if (endDialog) callback = DialogBox.Instance.EndDialog;
        callback += action;
    }
}
public class DialogBox
{
    public static DialogBox Instance;
    private readonly GameObject optionsRoot = new();
    public List<Transform> Rows => optionsRoot.transform.Children;
    public int Draws, Closes;
    public bool isOpen;
    public string Text;
    public DialogOption[] Options;
    public void EndDialog() { Closes++; isOpen = false; }
    public bool IsEndDialogAllowed(NeuralNPC npc) =>
        npc.Routine.currentRoutine != null ? !npc.Locked : throw new Exception("Missing routine");
    public void DisplayTextNoDialog(string text, params DialogOption[] options)
    {
        if (options.Length > 6) throw new Exception("Exceeded the native row budget");
        Draws++;
        isOpen = true;
        Text = text;
        Options = options;
        Rows.Clear();
        foreach (var option in options) Rows.Add(new Transform { Label = { text = option.label } });
    }
}
