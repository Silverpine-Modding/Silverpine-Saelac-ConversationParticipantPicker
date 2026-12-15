# Conversation Participant Picker

Silverpine BepInEx mod that lets the player choose nearby visible NPCs when beginning a conversation, including multi-participant dialogue.

Created by **Saelac and ChatGPT**.

**Current version:** 1.1.2

When other eligible NPCs are nearby, choose everyone, the NPC you interacted with, **Choose participants...**, or **Cancel**. Long group labels appear as **Everyone (N)**, including the speaker. If nobody else qualifies, Silverpine starts the usual solo conversation.

The picker keeps the original speaker and shows up to three guests per page. Toggle names to select guests. **Review (N)** counts the selected guests, while the review lists the entire group, including the speaker, four names per page. **Next page** wraps around. **Start conversation** uses the full selection from any review page.

**Continue selecting** returns to the same page. **Back** returns to the initial choices and keeps the selection if you reopen the picker. **Cancel** on any screen exits without starting dialogue.

## Changes in 1.1.2

- Nearby NPCs are found in one pass over the registry, preserving Silverpine's tile order and visibility rules. Toggling guests updates the existing buttons without restarting the input delay.
- The picker ignores stale clicks and rechecks the chosen group before starting. If an NPC becomes unavailable, it asks you to try again instead of silently changing participants.
- Acacia Unlocked is optional. With version 2.3.2 installed, the picker coordinates with its existing interaction handler to avoid duplicate prompts and preserve typed **Say** messages. No changes to Acacia Unlocked are required.

## Installation

Close Silverpine and place only `ConversationParticipantPicker.dll` under `BepInEx/plugins/`, replacing any previous copy. The plugin requires BepInEx 5.

## Building

The plugin targets `netstandard2.1` and references Silverpine's managed assemblies. From the project directory, run `dotnet build ConversationParticipantPicker.csproj -c Release`. By default the game is two directories above the project. For another location, pass `-p:SilverpineGameDir="path to Silverpine"`. The DLL is written to `bin/Release/netstandard2.1/`.

Run `dotnet run --project Tests/PickerChecks.csproj -c Release` with the .NET 9 SDK for offline checks. They exercise the production menu and roster code against simulated game objects and do not access a game profile or AI model.
