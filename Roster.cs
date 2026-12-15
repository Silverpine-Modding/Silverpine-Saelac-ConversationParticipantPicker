using System.Collections.Generic;
using UnityEngine;

namespace ConversationParticipantPicker;

// One snapshot per chooser. Entries keep their original slots even if a custom NPC is replaced.
internal sealed class Roster
{
    internal sealed class Member
    {
        internal readonly NeuralNPC Npc;
        internal readonly NPCName Slot;
        internal readonly string Name;
        internal readonly int Order;
        internal bool Selected;

        internal Member(NeuralNPC npc, string name, int order, bool selected)
        {
            Npc = npc;
            Slot = npc.npcName;
            Name = name;
            Order = order;
            Selected = selected;
        }
    }

    internal readonly Member Speaker;
    internal readonly List<Member> Guests;
    private readonly int speakerIndex;

    private Roster(Member speaker, List<Member> guests)
    {
        Speaker = speaker;
        Guests = guests;
        // The game visits the player's square first, then unseen tiles around the speaker.
        // Within a tile preserve the original dictionary enumeration order.
        guests.Sort((a, b) => a.Order.CompareTo(b.Order));
        while (speakerIndex < guests.Count && guests[speakerIndex].Order < speaker.Order) speakerIndex++;
    }

    internal static bool Ready(NeuralNPC npc, out string name)
    {
        name = null;
        if (npc == null || !npc.isActiveAndEnabled || npc.npcName == NPCName.None ||
            !NeuralNPC.neuralNPCs.TryGetValue(npc.npcName, out var registered) || registered != npc ||
            npc.GetComponent<NPCRoutineExecutor>()?.currentRoutine?.routineArguments == null ||
            npc.GetComponent<EntityMover>() == null ||
            (npc.IsCustomNPC() && npc.GetComponent<CustomNPCHandler>() == null)) return false;
        // Death animations can leave a registered, active object until the fade ends.
        var health = npc.GetComponent<Damagable>();
        if (health != null && health.HP <= 0) return false;
        name = npc.GetFinalName();
        // Silverpine indexes custom descriptions by name when building a prompt.
        return !string.IsNullOrWhiteSpace(name) && (!npc.IsCustomNPC() ||
            (CustomContentDefinition_NPC.loaded.TryGetValue(name, out var definition) && definition?.enabled == true));
    }

    // A tile has a unique x-major index in each 5 by 5 square. Prefer the first on overlap.
    private static int Tile(Vector2Int at, Vector2Int center)
    {
        long x = (long)at.x - center.x + 2;
        long y = (long)at.y - center.y + 2;
        return x < 0 || x > 4 || y < 0 || y > 4 ? -1 : (int)(5 * x + y);
    }

    private static int PositionOrder(Vector2Int at, Vector2Int player, Vector2Int speaker)
    {
        int tile = Tile(at, player);
        if (tile >= 0) return tile;
        tile = Tile(at, speaker);
        return tile < 0 ? -1 : 25 + tile;
    }

    internal static Roster Find(NeuralNPC speaker, string speakerName, bool acaciaUnlocked)
    {
        var playerAt = Player.Instance.transform.GetVector2IntPosition();
        var speakerAt = speaker.transform.GetVector2IntPosition();
        var registered = NeuralNPC.neuralNPCs;
        int index = 0, speakerOrder = 0;
        List<Member> guests = null;
        foreach (var pair in registered)
        {
            int ordinal = index++;
            var npc = pair.Value;
            if (npc == null || npc.npcName != pair.Key) continue;
            if (npc == speaker)
            {
                speakerOrder = PositionOrder(speakerAt, playerAt, speakerAt) * registered.Count + ordinal;
                continue;
            }
            if (!acaciaUnlocked && npc.npcName == NPCName.Acacia) continue;
            var transform = npc.transform;
            int tile = PositionOrder(transform.GetVector2IntPosition(), playerAt, speakerAt);
            if (tile < 0 || !Ready(npc, out var name) || !DialogBox.Instance.IsEndDialogAllowed(npc) ||
                !speaker.CanSeeTransform(transform)) continue;
            guests ??= new List<Member>();
            guests.Add(new Member(npc, name, tile * registered.Count + ordinal, false));
        }

        return guests == null ? null : new Roster(new Member(speaker, speakerName, speakerOrder, true), guests);
    }

    internal List<Member> Members(bool everyone)
    {
        var result = new List<Member>(Guests.Count + 1);
        for (int i = 0; i <= Guests.Count; i++)
        {
            if (i == speakerIndex) result.Add(Speaker);
            if (i < Guests.Count && (everyone || Guests[i].Selected)) result.Add(Guests[i]);
        }
        return result;
    }

    internal bool StillAvailable(List<Member> members)
    {
        var speaker = Speaker.Npc;
        if (!Current(Speaker)) return false;
        var playerAt = Player.Instance.transform.GetVector2IntPosition();
        var speakerAt = speaker.transform.GetVector2IntPosition();
        // Even Say, the longer-range interaction, only reaches two tiles away.
        if (Tile(speakerAt, playerAt) < 0) return false;
        if (members == null) return true;
        foreach (var member in members)
        {
            if (member == Speaker) continue;
            if (!Current(member)) return false;
            var transform = member.Npc.transform;
            if (PositionOrder(transform.GetVector2IntPosition(), playerAt, speakerAt) < 0 ||
                !speaker.CanSeeTransform(transform)) return false;
        }
        return true;
    }

    private static bool Current(Member member) =>
        Ready(member.Npc, out var name) && member.Slot == member.Npc.npcName &&
        member.Name == name && DialogBox.Instance.IsEndDialogAllowed(member.Npc);
}
