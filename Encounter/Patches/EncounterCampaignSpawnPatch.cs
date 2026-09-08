using HarmonyLib;
using Ironhide.Legends.Controller.Game;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Utils;
using LokrCharacterLab;

namespace LokrLab.Encounter.Patches
{
	/// <summary>Fixes up InitiativeBar portraits for a locked campaign-override fight once StartFight runs.</summary>
	/// <remarks>
	/// Enemies/decorations themselves are now spawned earlier, in
	/// <see cref="EncounterCampaignOverridePatch"/>'s own <c>InitializeEncounter</c> prefix, alongside
	/// heroes -- corrected 2026-08-17 (Encounter Creator Phase 18, second pass) after discovering the
	/// real load order in decompiled source: the room's OnStart cinematic runs well before
	/// <c>Stage.StartFight</c> (inside <c>LevelManager.StartEncounterFight</c>'s coroutine, before it
	/// gets to the <c>StartFight</c> call), so spawning enemies/decorations here was always too late
	/// for anything referencing them by <c>cinematicId</c> to find them -- confirmed in-game via log
	/// line ordering (the cinematic's "Could not find cinematicEntity" warnings landed dozens of lines
	/// before this patch's own tagging even ran). See <see cref="EncounterCampaignOverridePatch"/>'s
	/// class remarks for the full decompiled-source citation.
	///
	/// What's left here is purely the InitiativeBar portrait fix, which is unrelated to spawn timing
	/// and was already confirmed working at this point: <c>SandboxRoster.SpawnAt</c>-style spawns
	/// (used by <see cref="EncounterCampaignOverridePatch"/>'s new enemy/decoration path, same as the
	/// Setup/Sandbox embed) never register an InitiativeBar portrait the way vanilla's own spawn paths
	/// do -- confirmed in-game as a per-frame <c>Stage.Update</c> crash loop the first time this track
	/// hit a locked room with more than one enemy. First attempt reused
	/// <c>LokrLab.SandboxFightControls.EnsureFightHud</c> (the embed's own fix) and did not resolve
	/// it -- that helper is gated on <c>SkillsBar.skillPerUnits</c> (player-controlled units only),
	/// which a real fight never populates for genuine AI enemies. Fixed with a new
	/// <c>SandboxFightControls.EnsureInitiativePortraits</c> instead -- same <c>AddPortrait</c> loop,
	/// no <c>SkillsBar</c> gate. Heroes never needed this -- <c>InitializeMetaGameUnit</c> is vanilla's
	/// own method and already does whatever real spawn paths do.
	///
	/// Always returns true -- <c>StartFight</c> itself must still run to actually begin the fight.
	/// </remarks>
	[HarmonyPatch(typeof(Stage), nameof(Stage.StartFight))]
	[HarmonyPriority(600)]
	internal static class EncounterCampaignSpawnPatch
	{
		private static bool Prefix(Stage __instance)
		{
			bool claimed = EncounterCampaignOverridePatch.PendingFile != null;
			EncounterCampaignOverridePatch.ClearPending();
			if (!claimed || EmbeddedFightHost.IsActive)
			{
				return true;
			}

			LokrLab.SandboxFightControls.EnsureInitiativePortraits(__instance);
			if (MonoSingleton<StageControllerComponent>.IsInstanceValid)
			{
				MonoSingleton<StageControllerComponent>.Instance.StartCoroutine(
					LokrLab.SandboxFightControls.EnsureInitiativePortraitsLater(__instance));
			}

			return true;
		}
	}
}
