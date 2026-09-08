using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using LokrCharacterLab;
using UnityEngine;

namespace LokrLab.Encounter.Patches
{
	/// <summary>Substitutes a locked Lab project's combatants/decorations for a real campaign fight's shipped room composition.</summary>
	/// <remarks>
	/// docs/roadmaps/started/vanilla-encounter-edit.md Phase 5. Separate from
	/// <see cref="EncounterHostSpawnSuppressPatch"/>, which only gates on
	/// <see cref="EmbeddedFightHost.EncounterOwnsEmbed"/> (Setup/Sandbox) and stays untouched. This
	/// patch gates independently on <see cref="EncounterCampaignOverrideRegistry"/> so a real
	/// campaign fight can pick up a locked override even though no Lab embed is running. Multiple
	/// Harmony prefixes on the same method compose by OR (either returning false skips the
	/// original), so this coexists safely with the embed patch.
	///
	/// InitializeEncounter(List&lt;Unit&gt; heroes, bool isFirstEncounter) is the one vanilla method
	/// that places the party AND spawns enemies/cinematic units -- there is no seam to replace only
	/// part of it, so a claimed room replaces all three together.
	///
	/// Corrected 2026-08-17 (Encounter Creator Phase 18, second pass): enemies and decorations are
	/// now spawned HERE too, synchronously, alongside heroes -- not deferred to
	/// <see cref="EncounterCampaignSpawnPatch"/> at Stage.StartFight time as Phase 5 originally did.
	/// Decompiled source (lokr-modding/ih-original/Ironhide.Legends/LevelManager.cs,
	/// CreateLevelFromFile) proves the real load order: InitializeEncounter runs, then
	/// Stage.instance.CreateBoard(...) runs afterward, then (much later, inside the
	/// StartEncounterFight coroutine) the OnStart cinematic runs, and only after THAT does
	/// Stage.StartFight() fire. Deferring spawn to StartFight was too late by two whole steps --
	/// confirmed in-game 2026-08-17: cinematicId tagging (this file's own PlaceHeroes/BuildConfig,
	/// plus EncounterCinematicTags.Apply for enemies/decorations) was landing dozens of log lines
	/// *after* the cinematic had already logged "Could not find cinematicEntity" for every one of
	/// them. Vanilla's own EncounterDefinition.InstantiateEnemyTeam/InstantiateCinematicUnits (both
	/// called from InitializeEncounter, both before CreateBoard) prove stage.board is not actually
	/// needed to spawn a unit at all -- CreateUnit builds each Unit from raw world position
	/// (`data.spawnPos + this.gridPos`) and calls Stage.instance.AddUnit(unit) directly, no hex
	/// lookup. Per-unit HexBoard association happens later and automatically, for every unit in the
	/// scene regardless of when it was created, via LevelManager.SetUnitsObstacleStatus (called from
	/// Start() after CreateBoard) -- so spawning here, before the board exists, is not a hack; it is
	/// exactly what vanilla itself already does. SpawnEnemiesAndDecorations below mirrors CreateUnit's
	/// world-position approach instead of reusing SandboxRoster.SpawnAt's board/hex-based one.
	///
	/// InitializeMetaGameUnit internally calls ConfigureCinematicIds(unit.gameObject,
	/// spawnUnitData.config, true), which dereferences config with no null check -- a SpawnUnitData
	/// built without an explicit config NREs there and hangs the fight on the loading screen
	/// (confirmed in-game 2026-08-17 against a real WoodsCrossroads campaign fight). Every
	/// SpawnUnitData built here must set config to a fresh, empty LevelPieceConfig().
	///
	/// A locked room's opening/end-turn/victory/defeat cinematics are vanilla Lua scripts that look
	/// up units by a cinematicId string (e.g. "villager01") tagged via vanilla's own
	/// ConfigureCinematicIds when it spawns spawnDataCinematicUnits -- a tag this track's import
	/// never captured and this override never re-applies (see docs/roadmaps/started/vanilla-encounter-edit.md
	/// Phase 5's "no EncounterLogic Lua equivalent" note and the new encounter-fidelity-gaps.md
	/// roadmap). A missing cinematic entity NREs inside CinematicHelper.OverrideAnimationI --
	/// LokrPatch.Patches.CinematicOverrideAnimationNullUnitPatch null-guards that specific call
	/// (a base-game bug independent of this track) so the rest of the cinematic sequence still runs
	/// and completes normally. First attempt here disabled LevelManager.runCinematics entirely
	/// instead -- confirmed in-game to make things worse: it also skipped whatever normally dismisses
	/// the campaign fight loading screen, producing the same infinite-loading symptom
	/// docs/issues/resolved/campaign-fight-loading-stuck.md already tracked. Do not set
	/// runCinematics here again; the narrower CinematicHelper guard is the fix.
	/// </remarks>
	[HarmonyPatch(typeof(EncounterDefinition), nameof(EncounterDefinition.InitializeEncounter))]
	internal static class EncounterCampaignOverridePatch
	{
		/// <summary>Set by the prefix when a claim fires; consumed once by <see cref="EncounterCampaignSpawnPatch"/>.</summary>
		internal static EncounterFileModel PendingFile { get; private set; }

		/// <summary>Clears any pending claim. Call after consuming it, or when a fight ends without ever reaching StartFight.</summary>
		internal static void ClearPending()
		{
			PendingFile = null;
		}

		/// <summary>
		/// Signals the same "a Lab project just supplied this fight's content" state
		/// <see cref="EncounterCampaignSpawnPatch"/> reads, for a caller other than this class's own
		/// prefix -- adventure-creator.md Phase 7b's direct Lab-Encounter-reference path needs the
		/// same InitiativeBar-portrait fix this field triggers, since it spawns combatants the same
		/// SandboxRoster.SpawnAt-style way.
		/// </summary>
		internal static void MarkPending(EncounterFileModel file)
		{
			PendingFile = file;
		}

		private static bool Prefix(EncounterDefinition __instance, List<Unit> heroes, bool isFirstEncounter)
		{
			// Every InitializeEncounter call starts a fresh claim check, clearing whatever the
			// previous room left behind -- guards against a stale PendingFile leaking into an
			// unrelated later fight if some earlier load sequence never reached StartFight to
			// consume it (e.g. an aborted/restarted load).
			ClearPending();
			if (EmbeddedFightHost.IsActive || __instance == null)
			{
				return true;
			}

			EncounterMusic.Reset();
			EncounterCinematicActors.Clear();
			string templateName = ResolveTemplateName(__instance);
			EncounterFileModel file;
			string folder;
			if (string.IsNullOrEmpty(templateName)
				|| !EncounterCampaignOverrideRegistry.TryGetClaim(templateName, out file, out folder))
			{
				return true;
			}

			LokrLabPlugin.Log.LogInfo("EncounterCampaignOverridePatch: '" + templateName
				+ "' is locked by '" + folder + "' -- overriding this fight.");
			EncounterCampaignSubstitution.PlaceHeroes(__instance, file, heroes, templateName);
			EncounterCampaignSubstitution.SpawnEnemiesAndDecorations(__instance, file, EncounterSpawnContext.Campaign());
			PendingFile = file;
			EncounterMusic.Arm(file, folder);
			EncounterCinematic.Arm(file);
			return false;
		}

		/// <summary>The templates-bundle asset name this instance was loaded from -- the Unity clone suffix stripped off the EncounterTemplate root's GameObject name.</summary>
		private static string ResolveTemplateName(EncounterDefinition definition)
		{
			EncounterTemplate template = definition.GetComponentInParent<EncounterTemplate>();
			if (template == null)
			{
				return null;
			}

			string name = template.gameObject.name;
			const string cloneSuffix = "(Clone)";
			if (name.EndsWith(cloneSuffix, StringComparison.Ordinal))
			{
				name = name.Substring(0, name.Length - cloneSuffix.Length);
			}

			return name.Trim().ToLowerInvariant();
		}
	}
}
