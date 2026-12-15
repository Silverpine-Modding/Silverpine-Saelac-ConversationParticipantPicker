using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace ConversationParticipantPicker;

internal sealed class PickerMenu
{
    private const int PageSize = 3; // Leave room for navigation, review and cancellation.
    private const int ReviewPageSize = 4;
    private static readonly FieldInfo OptionsRoot = AccessTools.Field(typeof(DialogBox), "optionsRoot");
    // All choosers share Silverpine's one dialog box, even after an external close.
    private static int screen;

    private readonly DialogBox box;
    private readonly Roster roster;
    private readonly string message;
    private readonly Player player;
    private int selectedCount;
    private int page;

    internal PickerMenu(DialogBox box, Roster roster, string message)
    {
        this.box = box;
        this.roster = roster;
        this.message = message;
        player = Player.Instance;
    }

    // Unity destroys old buttons at the end of the frame. An obsolete click must
    // neither launch another conversation nor close a newer dialogue.
    private DialogOption Option(string label, Action action, bool close = false)
    {
        int expected = screen;
        return new DialogOption(label, () =>
        {
            if (expected != screen || box == null || box != DialogBox.Instance || !box.isOpen) return;
            if (close)
            {
                screen++;
                box.EndDialog();
                if (box.isOpen) return;
            }
            action?.Invoke();
        }, endDialog: false);
    }

    private DialogOption Cancel() => Option("Cancel", null, close: true);

    internal void ShowChoices()
    {
        screen++;
        var everyone = roster.Members(true);
        string label = EveryoneLabel(everyone);
        box.DisplayTextNoDialog("Who would you like to talk to?",
            Option(label, () => Start(everyone), close: true),
            Option(roster.Speaker.Name, () => Start(null), close: true),
            Option("Choose participants...", ShowPicker),
            Cancel());
    }

    private static string EveryoneLabel(List<Roster.Member> members)
    {
        int length = (members.Count - 1) * 2;
        foreach (var member in members)
        {
            length += member.Name.Length;
            if (length > 24) return $"Everyone ({members.Count})";
        }
        return string.Join(", ", members.ConvertAll(m => m.Name));
    }

    private string ReviewLabel => $"Review ({selectedCount})";
    private static string Label(Roster.Member member) => (member.Selected ? "[x] " : "[ ] ") + member.Name;

    private void ShowPicker()
    {
        screen++;
        int count = roster.Guests.Count;
        int pages = (count + PageSize - 1) / PageSize;
        int offset = page * PageSize;
        int visible = Math.Min(PageSize, count - offset);
        int reviewIndex = visible + (pages > 1 ? 1 : 0);
        var options = new DialogOption[reviewIndex + 2];
        for (int i = 0; i < visible; i++)
        {
            int row = i;
            var guest = roster.Guests[offset + row];
            options[row] = Option(Label(guest), () =>
            {
                guest.Selected = !guest.Selected;
                selectedCount += guest.Selected ? 1 : -1;
                if (!UpdateLabels(options, row, reviewIndex, Label(guest))) ShowPicker();
            });
        }
        if (pages > 1)
        {
            options[visible] = Option("Next page", () =>
            {
                page = (page + 1) % pages;
                ShowPicker();
            });
        }
        options[reviewIndex] = Option(ReviewLabel, () => ShowReview(roster.Members(false), 0));
        options[reviewIndex + 1] = Cancel();
        string prompt = $"Choose who joins {roster.Speaker.Name}. Select names to toggle them.";
        if (pages > 1) prompt += $"\nPage {page + 1} of {pages}.";
        box.DisplayTextNoDialog(prompt, options);
    }

    // Reopening the dialog on each toggle recreates every button and adds a
    // half-second input lock. Fall back to a native redraw for a different layout.
    private bool UpdateLabels(DialogOption[] options, int row, int reviewIndex, string name)
    {
        var root = OptionsRoot?.GetValue(box) as GameObject;
        if (root == null || root.transform.childCount != options.Length) return false;
        var toggle = root.transform.GetChild(row).GetComponentInChildren<TextMeshProUGUI>();
        var review = root.transform.GetChild(reviewIndex).GetComponentInChildren<TextMeshProUGUI>();
        if (toggle == null || review == null || toggle.text != options[row].label ||
            review.text != options[reviewIndex].label) return false;
        toggle.text = options[row].label = name;
        review.text = options[reviewIndex].label = ReviewLabel;
        return true;
    }

    private void ShowReview(List<Roster.Member> members, int reviewPage)
    {
        screen++;
        var options = new List<DialogOption>(5);
        string prompt;
        if (members.Count > 1)
        {
            int pages = (members.Count + ReviewPageSize - 1) / ReviewPageSize;
            int start = reviewPage * ReviewPageSize;
            int length = Math.Min(ReviewPageSize, members.Count - start);
            var names = new string[length];
            for (int i = 0; i < length; i++) names[i] = members[start + i].Name;
            string position = pages > 1 ? $" (page {reviewPage + 1} of {pages})" : "";
            prompt = $"Participants{position}\n" + string.Join(", ", names);
            options.Add(Option("Start conversation", () => Start(members), close: true));
            if (pages > 1) options.Add(Option("Next page", () => ShowReview(members, (reviewPage + 1) % pages)));
        }
        else prompt = $"Select at least one NPC to join {roster.Speaker.Name}.";
        options.Add(Option("Continue selecting", ShowPicker));
        options.Add(Option("Back", ShowChoices));
        options.Add(Cancel());
        box.DisplayTextNoDialog(prompt, options.ToArray());
    }

    private void Start(List<Roster.Member> members)
    {
        if (player == null || player != Player.Instance) return;
        if (!InferenceServerSetupHandler.Instance.modelLoaded || SaveUI.Instance.IsSavingBlocked() ||
            (player.inCombat && !CombatTalkAllowed()) ||
            !roster.StillAvailable(members))
        {
            UpperNotificationUI.Instance.OneOff("Conversation unavailable. Please try again.");
            return;
        }
        if (members == null) ConversationInteraction.Single(roster.Speaker.Npc, message);
        else ConversationInteraction.Group(message, roster.Speaker.Npc, members.ConvertAll(m => m.Npc));
    }

    // Salt Extra Debug restores inCombat before the player clicks a menu button.
    private static bool CombatTalkAllowed() =>
        BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("salt.silverpine.extradebug", out var debug) &&
        debug.Instance?.Config.TryGetEntry<bool>("Cheats", "AllowNpcTalkInCombat", out var setting) == true &&
        setting.Value;
}
