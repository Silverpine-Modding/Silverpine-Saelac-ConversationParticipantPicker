using BepInEx;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ConversationParticipantPicker;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(AcaciaGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "salt.silverpine.conversationparticipantpicker";
    public const string PluginName = "Conversation Participant Picker";
    public const string PluginVersion = "1.1.2";
    internal const string AcaciaGuid = "salt.silverpine.acaciaunlocked";

    private void Awake()
    {
        try
        {
            ConversationInteraction.Install(new Harmony(PluginGuid));
        }
        catch (Exception error)
        {
            Logger.LogError("Could not install the conversation picker. " + error);
        }
    }
}

internal static class ConversationInteraction
{
    // Bind before installing the patch so a changed game signature leaves native dialogue usable.
    internal static readonly Action<NeuralNPC, string> Single =
        Bind<Action<NeuralNPC, string>>("TriggerDialog", typeof(string));
    internal static readonly Action<string, NeuralNPC, List<NeuralNPC>> Group =
        Bind<Action<string, NeuralNPC, List<NeuralNPC>>>("TriggerMultiDialog",
            typeof(string), typeof(NeuralNPC), typeof(List<NeuralNPC>));

    private static T Bind<T>(string method, params Type[] arguments) where T : Delegate
    {
        MethodInfo target = AccessTools.DeclaredMethod(typeof(NeuralNPC), method, arguments)
            ?? throw new MissingMethodException(nameof(NeuralNPC), method);
        return (T)target.CreateDelegate(typeof(T));
    }

    internal static void Install(Harmony harmony)
    {
        _ = Single;
        _ = Group;
        var interaction = AccessTools.DeclaredMethod(typeof(NeuralNPC), nameof(NeuralNPC.OnInteractInnerInvoke),
            new[] { typeof(string) });
        // HarmonyX runs later prefixes even when an earlier prefix returns false. With
        // Acacia Unlocked 2.3.2, use its existing entry point so only one chooser runs.
        var legacy = Harmony.GetPatchInfo(interaction)?.Prefixes.FirstOrDefault(p =>
            p.owner == Plugin.AcaciaGuid &&
            p.PatchMethod.DeclaringType?.FullName == "AcaciaUnlocked.AllowAcaciaMultiDialogPatch" &&
            p.PatchMethod.Name == "Prefix")?.PatchMethod;
        if (legacy != null)
        {
            harmony.Patch(legacy, prefix: new HarmonyMethod(typeof(ConversationInteraction), nameof(AcaciaPrefix)));
            return;
        }

        harmony.Patch(interaction, prefix: new HarmonyMethod(typeof(ConversationInteraction), nameof(Prefix))
            { priority = Priority.First });
    }

    private static bool Prefix(NeuralNPC __instance, string initialPlayerMessage, bool __runOriginal) =>
        __runOriginal && RunNative(__instance, initialPlayerMessage,
            BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.AcaciaGuid));

    // The legacy method is static. Its return value tells Harmony whether to run Silverpine's method.
    private static bool AcaciaPrefix(NeuralNPC __0, string __1, ref bool __result)
    {
        __result = RunNative(__0, __1, acaciaUnlocked: true);
        return false;
    }

    internal static bool RunNative(NeuralNPC speaker, string message, bool acaciaUnlocked)
    {
        // Let Silverpine display its own failure messages.
        if (!InferenceServerSetupHandler.Instance.modelLoaded || SaveUI.Instance.IsSavingBlocked()
            || Player.Instance.inCombat) return true;

        var box = DialogBox.Instance;
        if (box.isOpen) return false;
        if (!Roster.Ready(speaker, out var speakerName))
        {
            UpperNotificationUI.Instance.OneOff("That NPC is unavailable.");
            return false;
        }

        if ((!acaciaUnlocked && speaker.npcName == NPCName.Acacia) || !box.IsEndDialogAllowed(speaker))
        {
            Single(speaker, null);
            return false;
        }

        var roster = Roster.Find(speaker, speakerName, acaciaUnlocked);
        if (roster == null) Single(speaker, message);
        else new PickerMenu(box, roster, message).ShowChoices();
        return false;
    }
}
