using ConversationParticipantPicker;
using UnityEngine;

int checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    checks++;
}
NeuralNPC Add(int slot, int x = 0, int y = 0)
{
    var npc = new NeuralNPC { npcName = (NPCName)slot, Name = $"NPC{slot:D3}" };
    npc.transform.Position = new(x, y);
    NeuralNPC.neuralNPCs[npc.npcName] = npc;
    if (npc.IsCustomNPC()) CustomContentDefinition_NPC.loaded[npc.Name] = new();
    return npc;
}
NeuralNPC Reset(int guests = 0, int speakerId = 1)
{
    Player.Instance = new();
    DialogBox.Instance = new();
    SaveUI.Instance = new();
    InferenceServerSetupHandler.Instance = new();
    UpperNotificationUI.Instance = new();
    NeuralNPC.neuralNPCs.Clear();
    CustomContentDefinition_NPC.loaded.Clear();
    NeuralNPC.Calls.Clear();
    var npc = Add(speakerId, 1);
    for (int i = 0; i < guests; i++) Add(i + 11);
    return npc;
}

DialogBox Box() => DialogBox.Instance;
DialogOption Find(string label) => Box().Options.Single(o => o.label == label);
void Click(string label) => Find(label).callback();
void Open(NeuralNPC speaker, bool unlocked = false) =>
    Check(!ConversationInteraction.RunNative(speaker, "Say something", unlocked), "Interaction handled");

var speaker = Reset();
InferenceServerSetupHandler.Instance.modelLoaded = false;
Check(ConversationInteraction.RunNative(speaker, null, false), "Native missing-model warning");
InferenceServerSetupHandler.Instance.modelLoaded = true;
SaveUI.Instance.Blocked = true;
Check(ConversationInteraction.RunNative(speaker, null, false), "Native save block");
SaveUI.Instance.Blocked = false;
Player.Instance.inCombat = true;
Check(ConversationInteraction.RunNative(speaker, null, false), "Native combat block");
Check(!Box().isOpen && NeuralNPC.Calls.Count == 0, "Blocked interactions do not trigger dialogue");

speaker = Reset();
Add(2, 4, 0);
Add(3, -3, 0);
Add(4).transform.Visible = false;
Add(5).Locked = true;
Add(6).Routine.currentRoutine = null;
Add(7).isActiveAndEnabled = false;
Add(8).Mover = null;
Add(9);
Add(11).Handler = null;
Add(12).Name = "";
NeuralNPC.neuralNPCs[(NPCName)13] = null;
Add(14).Health = new Damagable { HP = 0 };
Add(15).Routine.currentRoutine.routineArguments = null;
CustomContentDefinition_NPC.loaded.Remove(Add(16).Name);
CustomContentDefinition_NPC.loaded[Add(17).Name].enabled = false;
Add(0);
Open(speaker);
Check(!Box().isOpen && NeuralNPC.Calls.Single() == (speaker, "Say something", null), "All invalid guests leave a solo conversation");

speaker = Reset(3);
speaker.Locked = true;
Open(speaker);
Check(NeuralNPC.Calls.Single() == (speaker, null, null), "Forced encounter remains solo");
speaker = Reset(1, 9);
Open(speaker);
Check(NeuralNPC.Calls.Single() == (speaker, null, null), "Locked Acacia remains solo");
speaker = Reset(1, 9);
Open(speaker, true);
Click(speaker.Name);
Check(NeuralNPC.Calls.Single() == (speaker, "Say something", null), "Unlocked Acacia keeps Say text");
speaker = Reset();
var acacia = Add(9);
Open(speaker, true);
Box().Options[0].callback();
Check(NeuralNPC.Calls.Single().Members.SequenceEqual(new[] { acacia, speaker }), "Unlocked Acacia as guest");
speaker = Reset(1);
NeuralNPC.neuralNPCs.Remove(speaker.npcName);
Open(speaker);
Check(!Box().isOpen && NeuralNPC.Calls.Count == 0 && UpperNotificationUI.Instance.Text != null, "Unregistered speaker");

foreach (var stage in new[] { "main", "picker", "empty review", "review" })
{
    Open(Reset(5));
    if (stage != "main") Click("Choose participants...");
    if (stage == "review") { Click("[ ] NPC011"); Click("Review (1)"); }
    if (stage == "empty review")
    {
        Click("Review (0)");
        Check(!Box().Options.Any(o => o.label == "Start conversation"), "Empty review cannot start");
    }
    Click("Cancel");
    Check(!Box().isOpen && Box().Closes == 1 && NeuralNPC.Calls.Count == 0, $"Cancel from {stage}");
}

speaker = Reset(1);
Open(speaker);
var replaced = Box().Options[0];
Box().EndDialog();
Open(speaker);
replaced.callback();
Check(Box().isOpen && Box().Closes == 1 && NeuralNPC.Calls.Count == 0, "Ignore an old chooser after an external close and reopen");
Click("Cancel");

speaker = Reset(13);
Open(speaker);
Check(NeuralNPC.neuralNPCs.Values.All(n => n.NameReads == 1), "Read each nearby name once during discovery");
Check(Box().Options[0].label == "Everyone (14)", "Compact label for large group");
var obsolete = Find("Cancel");
Click("Choose participants...");
obsolete.callback();
Check(Box().Closes == 0, "Ignore stale Cancel");
for (int i = 0; i < 5; i++)
{
    Check(Box().Text.Contains($"Page {i + 1} of 5"), "Page indicator");
    Click($"[ ] NPC{11 + 3 * i:D3}");
    Click("Next page");
}
Check(Box().Text.Contains("Page 1 of 5"), "Page wraps");
int draws = Box().Draws;
for (int i = 0; i < 100; i++)
{
    Click("[x] NPC011");
    Click("[ ] NPC011");
}
Check(Box().Draws == draws && Box().Closes == 0 && Box().Rows[0].Label.text == "[x] NPC011" &&
    Box().Rows[4].Label.text == "Review (5)", "No redraw or close for 200 toggles");
Box().Rows.Clear();
Click("[x] NPC011");
Check(Box().Draws == draws + 1 && Box().Rows[0].Label.text == "[ ] NPC011", "Changed layout uses native redraw");
Click("[ ] NPC011");
Click("Next page");
Click("Review (5)");
Check(Box().Text.Contains("NPC011") && Box().Text.Contains("NPC020"), "First review page");
Click("Next page");
Check(Box().Text.Contains("NPC023") && Box().Text.Contains(speaker.Name), "Last review page includes the speaker");
Click("Continue selecting");
Check(Box().Text.Contains("Page 2 of 5") && Box().Options[0].label == "[x] NPC014", "Return to selection page");
Click("Review (5)");
Click("Back");
Click("Choose participants...");
Click("Review (5)");
Click("Next page");
var start = Find("Start conversation");
start.callback();
Box().isOpen = true;
start.callback();
var call = NeuralNPC.Calls.Single();
Check(call.Speaker == speaker && call.Text == "Say something" && Box().Closes == 1 &&
    call.Members.Select(n => (int)n.npcName).SequenceEqual(new[] { 11, 14, 17, 20, 23, 1 }),
    "Start from final review page includes the full selection exactly once");

foreach (var change in new Action<NeuralNPC>[] {
    n => n.transform.Position = new(20,20), n => n.transform.Visible = false, n => n.Locked = true,
    n => n.Routine.currentRoutine = null, n => n.isActiveAndEnabled = false, n => Add((int)n.npcName),
    n => n.Health = new Damagable { HP = 0 }, n => n.Handler = null, n => n.Routine.currentRoutine.routineArguments = null,
    n => CustomContentDefinition_NPC.loaded.Remove(n.Name), n => CustomContentDefinition_NPC.loaded[n.Name].enabled = false,
    n => n.Name += " changed", n => SaveUI.Instance.Blocked = true, n => InferenceServerSetupHandler.Instance.modelLoaded = false,
    n => NeuralNPC.neuralNPCs.Remove(NPCName.Hayden), n => Player.Instance.inCombat = true,
    n => NeuralNPC.neuralNPCs[NPCName.Hayden].transform.Position = new(20, 20)
})
{
    speaker = Reset(1);
    Open(speaker);
    Click("Choose participants...");
    Click("[ ] NPC011");
    Click("Review (1)");
    change(NeuralNPC.neuralNPCs[(NPCName)11]);
    Click("Start conversation");
    Check(!Box().isOpen && NeuralNPC.Calls.Count == 0 && UpperNotificationUI.Instance.Text != null,
        "Stale membership or blocked dialogue does not start");
}

speaker = Reset(1);
Open(speaker);
Player.Instance.inCombat = true;
var debug = new BepInEx.PluginInfo();
debug.Instance.Config.Value = true;
BepInEx.Bootstrap.Chainloader.PluginInfos.Add("salt.silverpine.extradebug", debug);
Click(speaker.Name);
Check(NeuralNPC.Calls.Single().Speaker == speaker && Player.Instance.inCombat, "Debug combat permission survives the menu");
BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();

// Differential check against Silverpine's original two 5x5 walks. Include overlapping
// squares, shared tiles, different registration orders and both Acacia settings.
var random = new Random(17);
for (int trial = 0; trial < 150; trial++)
{
    speaker = Reset();
    speaker.transform.Position = new(random.Next(-2, 3), random.Next(-2, 3));
    bool unlocked = (trial & 1) == 0;
    foreach (int slot in Enumerable.Range(2, 199).OrderBy(_ => random.Next()))
    {
        var guest = Add(slot, random.Next(-6, 7), random.Next(-6, 7));
        guest.Locked = random.Next(6) == 0;
        guest.transform.Visible = random.Next(5) > 0;
    }
    var expected = new List<NeuralNPC>();
    foreach (var center in new[] { Player.Instance.transform.Position, speaker.transform.Position })
    for (int x = center.x - 2; x <= center.x + 2; x++)
    for (int y = center.y - 2; y <= center.y + 2; y++)
    foreach (var npc in NeuralNPC.neuralNPCs.Values)
        if (npc.transform.Position == new Vector2Int(x, y) && !expected.Contains(npc) && !npc.Locked &&
            npc.transform.Visible && (unlocked || npc.npcName != NPCName.Acacia)) expected.Add(npc);
    Open(speaker, unlocked);
    Check(NeuralNPC.neuralNPCs.Values.Sum(n => n.transform.Reads) <= 200, "At most one position read per NPC for the tile search");
    Box().Options[0].callback();
    Check(NeuralNPC.Calls.Single().Members.SequenceEqual(expected), $"Native roster and order, trial {trial}");
}

Console.WriteLine($"Passed {checks} checks including 150 randomized rosters of 200 NPCs and 200 consecutive toggles.");
