using System;
using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using LokrCharacterLab;
using LokrLab.Encounter;
using LokrLab.Encounter.Patches;
using UnityEngine;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Substitutes a Lab Encounter project's content into a Lab-authored quest's fight, referenced directly by id.</summary>
	/// <remarks>
	/// adventure-creator.md Phase 7b (2026-08-19). Distinct from
	/// <see cref="EncounterCampaignOverridePatch"/> (Vanilla Encounter Edit's own "claim by exact
	/// vanilla room name" mechanism, 1:1 only): here the quest itself names the Lab Encounter
	/// project directly, on the generic empty <see cref="AdventureQuestBuilder.EmptyArenaTemplate"/>
	/// host, so many different Lab-authored quests can each reference a different Lab Encounter
	/// project without colliding on the same vanilla room name the way a name-claim would.
	///
	/// Reads <c>EncounterManager.QuestStatus.context</c> for the live quest's
	/// <see cref="AdventureQuestBuilder.LabEncounterContextKey"/> -- the same live-status read
	/// <c>EncounterSpawnContext.Campaign()</c> already proves works from inside this exact patch
	/// family (docs/issues/unresolved/campaign-override-quest-gated-enemies-missing.md).
	///
	/// <see cref="HarmonyPriority"/> below Normal (400) so <see cref="EncounterCampaignOverridePatch"/>'s
	/// own prefix -- which unconditionally clears <see cref="EncounterCampaignOverridePatch.PendingFile"/>
	/// at its own start -- runs first. Harmony does not short-circuit sibling prefixes on a false
	/// return, so without this ordering a name-claim's own <c>ClearPending()</c> could wipe out
	/// this patch's <see cref="EncounterCampaignOverridePatch.MarkPending"/> call if it ran second.
	/// Once ordering is guaranteed, checking <c>PendingFile != null</c> here is a cheap guard
	/// against the (currently unlikely, since <c>fighttesterempty</c> is not a real quest's own
	/// room) edge case of a Lab Encounter project also being locked onto the same empty template.
	/// </remarks>
	[HarmonyPatch(typeof(EncounterDefinition), nameof(EncounterDefinition.InitializeEncounter))]
	[HarmonyPriority(300)]
	internal static class AdventureQuestEncounterOverridePatch
	{
		/// <summary>
		/// Set by this patch's own prefix; consumed once by <see cref="ApplyTerrainAfterBoardExistsPatch"/>.
		/// Distinct from <see cref="EncounterCampaignOverridePatch.PendingFile"/> (shared with the
		/// name-claim path, where reusing the claimed vanilla room's own terrain/props is the
		/// correct, deliberate behavior -- see that class's remarks) since only the direct-reference
		/// Lab Encounter case, hosted on the bare <see cref="AdventureQuestBuilder.EmptyArenaTemplate"/>,
		/// actually needs its own terrain/props applied.
		/// </summary>
		private static EncounterFileModel pendingTerrainFile;

		/// <summary>Each spawned unit's authored col/row, for <see cref="ApplyTerrainAfterBoardExistsPatch"/>'s <c>ResyncHexGridItems</c> call once the board exists.</summary>
		private static List<(Unit Unit, int Col, int Row)> pendingPlacements = new List<(Unit, int, int)>();

		/// <summary>Each spawned combatant keyed by its authored id, for <see cref="ApplyTerrainAfterBoardExistsPatch"/>'s <c>EncounterRoster.BeginExploration</c> call.</summary>
		private static Dictionary<string, Unit> pendingSpawnedById = new Dictionary<string, Unit>(StringComparer.Ordinal);

		private static bool Prefix(EncounterDefinition __instance, List<Unit> heroes, bool isFirstEncounter)
		{
			if (EmbeddedFightHost.IsActive || __instance == null || EncounterCampaignOverridePatch.PendingFile != null)
			{
				return true;
			}

			string labEncounterId = ReadLabEncounterId();
			if (string.IsNullOrEmpty(labEncounterId))
			{
				return true;
			}

			string folder = EncounterLabPaths.EncounterFolder(labEncounterId);
			EncounterFileModel file = EncounterFileModel.LoadOrEmpty(folder);
			if (file == null)
			{
				LokrLabPlugin.Log.LogWarning("AdventureQuestEncounterOverridePatch: no Encounter project '"
					+ labEncounterId + "' -- fight loads the empty arena as-is.");
				return true;
			}

			LokrLabPlugin.Log.LogInfo("AdventureQuestEncounterOverridePatch: substituting Lab Encounter '"
				+ labEncounterId + "' into this quest's fight.");
			DisableTilemapHack();
			EncounterCinematicActors.Clear();
			pendingPlacements.Clear();
			pendingSpawnedById.Clear();
			EncounterCampaignSubstitution.PlaceHeroes(__instance, file, heroes, labEncounterId, pendingPlacements);
			EncounterCampaignSubstitution.SpawnEnemiesAndDecorations(
				__instance, file, EncounterSpawnContext.Campaign(), pendingPlacements, pendingSpawnedById);
			EncounterCampaignOverridePatch.MarkPending(file);
			pendingTerrainFile = file;
			EncounterMusic.Arm(file, folder);
			EncounterCinematic.Arm(file);
			return false;
		}

		/// <summary>
		/// Disables vanilla's own <c>TileTestController.Awake</c> mesh-bake-and-hide optimization
		/// before <c>fighttesterempty</c> (or any other Lab test arena carrying that component) gets
		/// instantiated for this fight. Idempotent -- safe to call from multiple points.
		/// </summary>
		/// <remarks>
		/// Confirmed 2026-08-19 via the decompiled source: <c>TileTestController.Awake</c> always
		/// calls <c>ConstrainMap(Application.isPlaying)</c>; when the arena is playing (always true
		/// here) and <c>SROptions.Current.DefaultContainer.TilemapHack</c> is true (its class default
		/// -- confirmed <c>= true</c> in <c>SROptionsDefaultContainer</c>, and nothing in this suite
		/// ever sets it), that method bakes the live Tilemap into a static "TileMesh" GameObject and
		/// then calls <c>base.gameObject.SetActive(false)</c> on its own GameObject -- the same
		/// GameObject <see cref="EncounterTiles.HasTilemap"/> depends on being active to find. Must
		/// run before <see cref="DisableTilemapHackEarlyPatch"/>'s own hook point (see its remarks):
		/// a first attempt disabling this from this class's own <c>InitializeEncounter</c> prefix ran
		/// too late, since <c>LevelManager.CreateLevelFromFile</c> instantiates the template several
		/// lines before it calls <c>InitializeEncounter</c>. Left disabled for the rest of the
		/// process deliberately: Sandbox and Setup use the exact same template and never set this
		/// either, so their own "confirmed working" status was resting on whatever this toggle's
		/// SRDebugger-persisted value happened to be, not on anything actually guaranteeing it --
		/// this makes the whole suite correct by construction instead of by accident.
		/// </remarks>
		private static void DisableTilemapHack()
		{
			try
			{
				if (SROptions.Current != null && SROptions.Current.DefaultContainer != null
					&& SROptions.Current.DefaultContainer.TilemapHack)
				{
					SROptions.Current.DefaultContainer.TilemapHack = false;
				}
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("AdventureQuestEncounterOverridePatch: could not read/disable TilemapHack: " + ex.Message);
			}
		}

		/// <summary>
		/// Runs <see cref="DisableTilemapHack"/> before <c>LevelManager.Start()</c>'s own body --
		/// specifically before its first statement, <c>CreateLevelFromFile()</c> -- calls
		/// <c>LoadLevelTemplates</c> and instantiates the fight's template prefab. Unconditional
		/// (not gated on a Lab Encounter substitution being active): real vanilla rooms never carry
		/// <c>TileTestController</c>, so this is a no-op for every other fight.
		/// </summary>
		[HarmonyPatch(typeof(LevelManager), "Start")]
		private static class DisableTilemapHackEarlyPatch
		{
			private static void Prefix()
			{
				DisableTilemapHack();
			}
		}

		private static string ReadLabEncounterId()
		{
			try
			{
				if (!MetagameManager.IsInstanceValid || MetagameManager.instance == null
					|| MetagameManager.instance.EncounterManager == null)
				{
					return null;
				}

				MapQuestStatus status = MetagameManager.instance.EncounterManager.QuestStatus;
				return status != null ? status.context.GetObject(AdventureQuestBuilder.LabEncounterContextKey) as string : null;
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>
		/// Stamps authored board/tiles/props as soon as vanilla <c>CreateBoard</c> has a HexBoard,
		/// which is before <c>StartEncounterFight</c> plays the template's own OnStart cinematic.
		/// </summary>
		/// <remarks>
		/// Polaroid campaign fights keep <c>LevelManager.runCinematics</c> true, so vanilla
		/// <c>StartEncounterFight</c> runs <c>GetCinematic("OnStart")</c> and only then calls
		/// <c>Stage.StartFight</c>. Lab tiles used to wait for that StartFight prefix, so the
		/// template floor was on screen for the whole intro (2–3s) before the authored tiles
		/// appeared. Setup/Sandbox never hit this: they set <c>runCinematics = false</c>.
		/// <see cref="EncounterEnvironment.Apply"/> may itself <c>CreateBoard</c> to grow the
		/// board; a reentrancy flag skips the nested postfix so this cannot recurse.
		/// StartFight still resyncs hex items and starts exploration — those need
		/// <c>SetUnitsObstacleStatus</c>, which runs after CreateBoard.
		/// </remarks>
		[HarmonyPatch(typeof(Stage), nameof(Stage.CreateBoard), typeof(Vector2), typeof(Vector2), typeof(int), typeof(int))]
		private static class ApplyTerrainAfterCreateBoardPatch
		{
			private static bool applyingTerrain;

			private static void Postfix(Stage __instance)
			{
				if (applyingTerrain || pendingTerrainFile == null)
				{
					return;
				}

				Stage stage = __instance ?? Stage.instance;
				if (stage == null || stage.board == null)
				{
					return;
				}

				applyingTerrain = true;
				try
				{
					LokrLabPlugin.Log.LogInfo(
						"AdventureQuestEncounterOverridePatch: applying authored floor at CreateBoard (before StartEncounterFight OnStart).");
					EncounterEnvironment.Apply(stage, pendingTerrainFile);
					EncounterForeground.Hide();
				}
				finally
				{
					applyingTerrain = false;
				}
			}
		}

		/// <summary>
		/// Applies the substituted Lab Encounter's board sizing, terrain tiles, and props at the
		/// same point Sandbox's own Encounter API applies them, re-associates every substituted
		/// unit with its authored hex on that final board, and starts exploration tracking if
		/// authored.
		/// </summary>
		/// <remarks>
		/// Confirmed 2026-08-19 in-game: without this, a Lab-Encounter-substituted fight loads with
		/// combatants only -- no authored tilemap/props, and unwalkable hexes (nothing could be
		/// clicked to move or act). Root cause: <c>EncounterCampaignSubstitution</c> deliberately
		/// runs before <c>Stage.instance.CreateBoard</c> exists (see its own remarks -- that's why
		/// it spawns via raw world position, not hex/board lookups), but <see cref="EncounterEnvironment.Apply"/>'s
		/// three steps were never called for this path at all. Hooked at the same method and
		/// priority Sandbox's own <c>EmbeddedFightStartFightSpawnPatch</c> uses for
		/// <c>EncounterRoster.Spawn</c>, so this applies board/terrain/props at the identical point
		/// in the lifecycle as the confirmed Sandbox reference; both callers now share
		/// <see cref="EncounterEnvironment.Apply"/> itself (`shared-encounter-runtime-api.md` Phase
		/// 2, 2026-08-19) instead of maintaining the same three-call sequence twice.
		///
		/// <c>ResyncHexGridItems</c> is required, not optional: this substitution path spawns
		/// combatants far earlier than Sandbox does (inside <c>EncounterDefinition.InitializeEncounter</c>,
		/// vanilla's own hero-onboarding API, which only runs before <c>Stage.CreateBoard</c> exists
		/// at all), relying on vanilla's own <c>LevelManager.SetUnitsObstacleStatus</c> to backfill
		/// each unit's <c>HexGridItem</c> from its world position. That backfill always runs before
		/// this patch's own board application. When <c>ApplyAuthoredBoard</c> then resizes the board
		/// (an authored walkable hex past the template's natural size grows it, confirmed 2026-08-19),
		/// <c>Stage.CreateBoard</c> allocates an entirely new <c>HexBoard</c>; every already-backfilled
		/// <c>HexGridItem</c> is left pointing at the discarded one. See
		/// <see cref="EncounterCampaignSubstitution.ResyncHexGridItems"/> for the direct fix -- the
		/// same kind of authoritative assignment Sandbox has always had. Runs after
		/// <see cref="EncounterEnvironment.Apply"/>, not between its board-resize and tile/prop
		/// steps -- neither of those two touches <c>stage.units</c>, so the ordering is safe.
		///
		/// <c>shared-encounter-runtime-api.md</c> Phase 4 (2026-08-19) attempted, then reverted same
		/// day: deferring the spawn calls themselves to this same <c>Stage.StartFight</c> hook
		/// (instead of just terrain/props) would remove <c>ResyncHexGridItems</c>'s whole bug class
		/// outright. Verified safe against the cinematic-timing risk that blocks doing this for the
		/// vanilla-room-name-claim path (a Lab-authored quest has no authored cinematic to reference
		/// a unit by id) -- but NOT verified against a second, independent risk that turned out to be
		/// real: confirmed in-game (LokrLab 0.12.187) that spawning heroes/enemies in the very same
		/// frame <c>Stage.StartFight</c> raises <c>FightStartedEvent</c> makes
		/// <c>InitiativeBar.FightStartedEventHandler</c> -&gt; <c>HighlightActiveUnit</c> NRE on
		/// <c>initiativePositions[0].portrait</c> being null -- the newly spawned unit's view/portrait
		/// isn't ready that same frame, unlike the early-spawn timing this class uses (which gives
		/// Unity at least one full frame before <c>StartFight</c> is ever reached).
		/// <c>Events.Raise</c> has no per-listener try/catch (see
		/// <c>LokrPatch.Patches.FightStartedActiveUnitPatch</c>'s own remarks), so that one listener
		/// throwing aborts <c>FightStartedActiveUnitPatch.StartFightPatch.Prefix</c> before it reaches
		/// its own <c>__instance.unitController = Object.FindObjectOfType&lt;UnitController&gt;();</c>
		/// line -- leaving <c>stage.unitController</c> permanently null and crashing vanilla's own
		/// unpatched <c>Stage.Update()</c> (<c>this.unitController.IsProcessingLogic</c>) every frame
		/// thereafter, an infinite loading screen. <c>EncounterCampaignSpawnPatch</c>'s own
		/// <c>EnsureInitiativePortraitsLater</c> retry coroutine does not help here -- it only covers
		/// portraits missed entirely, not this one synchronous, same-frame call inside
		/// <c>FightStartedEvent</c> itself. Do not re-attempt deferred spawn without first solving
		/// this timing gap (e.g. giving spawned units at least one frame before <c>StartFight</c>
		/// fires); early spawn, exactly as this class does today, is the confirmed-safe design.
		///
		/// Deliberately does NOT call <c>EncounterDecorations.Apply</c> -- that's Sandbox's own,
		/// board-aware decoration spawn path; this quest's decorations were already spawned by
		/// <c>EncounterCampaignSubstitution.SpawnEnemiesAndDecorations</c> above. Calling both would
		/// double-spawn.
		///
		/// Exploration: confirmed 2026-08-19 that without an explicit call here, a substituted
		/// Encounter authoring <c>exploration: true</c> with trigger-gated pockets still starts
		/// every enemy in initiative -- <c>EncounterCampaignSubstitution</c> has no exploration
		/// handling of its own (unlike Sandbox's <c>EncounterRoster.Spawn</c>, gated on
		/// <c>EncounterSandbox.IsArmed</c>, which never applies to Adventure Play).
		/// <c>EncounterRoster.BeginExploration</c> parks BadSide units into pockets;
		/// <see cref="AdventureExplorationTickPatch"/> below is what then wakes them.
		/// </remarks>
		[HarmonyPatch(typeof(Stage), nameof(Stage.StartFight))]
		[HarmonyPriority(600)]
		private static class ApplyTerrainAfterBoardExistsPatch
		{
			private static bool Prefix(Stage __instance)
			{
				EncounterFileModel file = pendingTerrainFile;
				List<(Unit Unit, int Col, int Row)> placements = new List<(Unit, int, int)>(pendingPlacements);
				Dictionary<string, Unit> spawnedById = new Dictionary<string, Unit>(pendingSpawnedById, StringComparer.Ordinal);
				pendingTerrainFile = null;
				pendingPlacements.Clear();
				pendingSpawnedById.Clear();
				if (file == null)
				{
					return true;
				}

				Stage stage = __instance ?? Stage.instance;
				if (stage == null || stage.board == null)
				{
					LokrLabPlugin.Log.LogWarning("AdventureQuestEncounterOverridePatch: stage/board not ready -- terrain/props not applied.");
					return true;
				}

				EncounterEnvironment.Apply(stage, file);
				EncounterCampaignSubstitution.ResyncHexGridItems(stage, placements);
				EncounterForeground.Hide();
				if (file.Exploration)
				{
					EncounterRoster.BeginExploration(file, spawnedById);
				}

				return true;
			}
		}

		/// <summary>
		/// Ticks parked exploration pockets during a live Lab-substituted fight (Adventure Play
		/// or a polaroid-started campaign), waking them when a GoodSide unit gets close enough.
		/// </summary>
		/// <remarks>
		/// Sandbox's own equivalent, <c>EmbeddedFightStagePatch.UpdatePatch</c>, fully replaces
		/// <c>Stage.Update</c> (a prefix returning <c>false</c>) with a hand-rolled reimplementation,
		/// needed because an ephemeral Lab embed can leave <c>MetagameManager.EncounterManager</c>/
		/// <c>unitController</c> unset. That workaround is specific to Sandbox's own embed context and
		/// gated on <c>EmbeddedFightHost.IsActive</c>, which is never true for a real campaign fight.
		/// A postfix here, not a prefix, deliberately leaves vanilla's own <c>Stage.Update</c> body
		/// completely untouched and just adds the one call those fights are missing.
		/// <see cref="EncounterExploration.Tick"/> already no-ops when nothing is tracked, so this
		/// is not gated on <see cref="AdventurePlay.IsActive"/> -- a polaroid-started campaign
		/// parks pockets the same way and still needs the wake scan.
		/// </remarks>
		[HarmonyPatch(typeof(Stage), nameof(Stage.Update))]
		private static class AdventureExplorationTickPatch
		{
			private static void Postfix(Stage __instance)
			{
				if (EmbeddedFightHost.IsActive)
				{
					return;
				}

				EncounterExploration.Tick(__instance);
			}
		}
	}
}
