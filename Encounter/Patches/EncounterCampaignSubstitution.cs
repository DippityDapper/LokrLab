using System.Collections.Generic;
using System.Globalization;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Utils;
using LokrCharacterLab;
using UnityEngine;

namespace LokrLab.Encounter.Patches
{
	/// <summary>
	/// Places heroes and spawns combatants/decorations from an <see cref="EncounterFileModel"/> into
	/// a real, already-loading <see cref="EncounterDefinition"/> -- the substitution logic
	/// <see cref="EncounterCampaignOverridePatch"/> uses for its name-claimed vanilla-room override,
	/// extracted unchanged so <c>adventure-creator.md</c> Phase 7b's direct Lab-Encounter-reference
	/// path (a Lab-authored quest naming a project explicitly, not by matching a vanilla room name)
	/// can reuse the exact same proven logic instead of duplicating it.
	/// </summary>
	/// <remarks>
	/// Pure mechanical extraction from <see cref="EncounterCampaignOverridePatch"/> (2026-08-19) --
	/// no logic changed. See that class's own remarks for the full history/citations behind this
	/// spawn order and shape; this file only relocates <c>PlaceHeroes</c>/<c>SpawnEnemiesAndDecorations</c>/
	/// <c>BuildConfig</c>/<c>WorldPosition</c> so a second caller can use them.
	/// </remarks>
	internal static class EncounterCampaignSubstitution
	{
		/// <summary>
		/// Positions each real party Unit onto the claimed file's hero-spawn slots, in list order.
		/// Overflow heroes (more party members than slots) are skipped entirely, matching vanilla's
		/// own <c>EncounterDefinition.InitializeMetaGameUnits</c> overflow case exactly (`Debug.LogError`,
		/// no `InitializeMetaGameUnit` call at all). Fixed 2026-08-19: an earlier version here called
		/// `InitializeMetaGameUnit(unit, ..., setSpawnPos: false)` for the overflow case instead of
		/// skipping -- that still runs `Stage.instance.AddUnit(unit)` (confirmed by reading
		/// `InitializeMetaGameUnit`'s body directly), adding a hero to the board with no valid
		/// position at all. Never reached in-game before Phase 7b, since no prior Lab Encounter
		/// project supplied fewer hero-spawn slots than the live party size; a real in-game infinite
		/// loading screen on hitting that exact case confirmed the bug and the fix.
		/// </summary>
		internal static void PlaceHeroes(EncounterDefinition definition, EncounterFileModel file, List<Unit> heroes, string sourceLabel)
		{
			PlaceHeroes(definition, file, heroes, sourceLabel, null);
		}

		/// <summary>
		/// Same as <see cref="PlaceHeroes(EncounterDefinition, EncounterFileModel, List{Unit}, string)"/>,
		/// additionally recording each placed hero's authored hex so a caller can directly reassign
		/// <see cref="Unit.HexGridItem"/> once a live board exists -- see
		/// <see cref="ResyncHexGridItems"/> for why this is needed for a resized board.
		/// </summary>
		/// <remarks>
		/// Mirrors vanilla's own <c>InitializeMetaGameUnits</c> (<c>EncounterDefinition.cs</c>)
		/// reordering the real <c>Unit</c> list so the Legend hero lands on the party's
		/// already-established Legend slot (<c>unit.cinematicIds.Contains("Legend")</c>) -- here the
		/// reorder happens on the slot side instead, moving whichever combatant carries
		/// <c>IsLegendSpawn</c> to index 0 so it zips with <c>heroes[0]</c>. Scope decision: does not
		/// replicate vanilla's random-shuffle-for-non-Legend-heroes behavior, only the
		/// Legend-goes-first guarantee.
		/// </remarks>
		internal static void PlaceHeroes(
			EncounterDefinition definition,
			EncounterFileModel file,
			List<Unit> heroes,
			string sourceLabel,
			List<(Unit Unit, int Col, int Row)> placed)
		{
			if (heroes == null)
			{
				return;
			}

			List<EncounterCombatantModel> slots = new List<EncounterCombatantModel>();
			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant != null
						&& string.Equals(combatant.Source, EncounterFileModel.SourceSpawn, System.StringComparison.Ordinal))
					{
						slots.Add(combatant);
					}
				}
			}

			int legendIndex = slots.FindIndex(slot => slot != null && slot.IsLegendSpawn);
			if (legendIndex > 0)
			{
				EncounterCombatantModel legendSlot = slots[legendIndex];
				slots.RemoveAt(legendIndex);
				slots.Insert(0, legendSlot);
			}

			int width;
			int height;
			EncounterGrowRules.EffectiveLiveSize(file, out width, out height);
			for (int i = 0; i < heroes.Count; i++)
			{
				Unit unit = heroes[i];
				if (unit == null)
				{
					continue;
				}

				EncounterCombatantModel slot = i < slots.Count ? slots[i] : null;
				if (slot != null && EncounterPlacementRules.HasPlacement(slot)
					&& slot.Col.Value >= 0 && slot.Col.Value < width
					&& slot.Row.Value >= 0 && slot.Row.Value < height)
				{
					HexCoord cube = OffsetCoord.RoffsetToCube(OffsetCoord.ODD, new OffsetCoord(slot.Col.Value, slot.Row.Value));
					Point p = Layout.HexToPixel(VanillaEncounterImporter.LiveLayout, cube);
					SpawnUnitData spawnData = new SpawnUnitData
					{
						spawnPos = new Vector2((float)p.x, (float)p.y),
						flipped = slot.Flipped,
						config = BuildConfig(slot),
					};
					definition.InitializeMetaGameUnit(unit, spawnData, true);
					placed?.Add((unit, slot.Col.Value, slot.Row.Value));
					if (!string.IsNullOrEmpty(slot.Id))
					{
						EncounterCinematicActors.Publish(slot.Id, unit);
					}

					continue;
				}

				LokrLabPlugin.Log.LogWarning("EncounterCampaignSubstitution: could not find spawn position for hero "
					+ i + " in '" + sourceLabel + "' -- skipping, matching vanilla's own overflow behavior.");
			}
		}

		/// <summary>
		/// Empty LevelPieceConfig, or one carrying the slot's cinematicId/cinematicIds so vanilla's
		/// own InitializeMetaGameUnit -&gt; ConfigureCinematicIds call (already dereferences config)
		/// tags the hero the same way EncounterCinematicTags.Apply does for combatants/decorations/
		/// props spawned elsewhere in this track. See docs/roadmaps/started/encounter-creator.md Phase 18.
		/// </summary>
		/// <remarks>
		/// Vanilla's own <c>InitializeMetaGameUnit</c> already reads <c>initiativeModifierCircumstance</c>
		/// back out of this config (<c>GetFloat("initiativeModifierCircumstance", ...)</c>) after
		/// <c>ConfigureCinematicIds</c> runs -- no separate <c>stats.SetStatValue</c> call needed
		/// here, unlike the enemy/decoration path below which bypasses <c>InitializeMetaGameUnit</c>
		/// entirely.
		/// </remarks>
		private static LevelPieceConfig BuildConfig(EncounterCombatantModel slot)
		{
			LevelPieceConfig config = new LevelPieceConfig();
			if (!string.IsNullOrEmpty(slot.CinematicId))
			{
				config.SetConfig("cinematicId", slot.CinematicId);
			}

			if (!string.IsNullOrEmpty(slot.CinematicIds))
			{
				config.SetConfig("cinematicIds", slot.CinematicIds);
			}

			if (slot.InitiativeModifierCircumstance.HasValue)
			{
				config.SetConfig("initiativeModifierCircumstance",
					slot.InitiativeModifierCircumstance.Value.ToString(CultureInfo.InvariantCulture));
			}

			return config;
		}

		/// <summary>
		/// Spawns every non-hero combatant plus decoration directly, mirroring vanilla's own
		/// EncounterDefinition.CreateUnit (world position, no board/hex lookup) instead of reusing
		/// SandboxRoster.SpawnAt/EncounterDecorations.Spawn, both of which need a live stage.board
		/// that does not exist yet at this point in the load sequence. See
		/// EncounterCampaignOverridePatch's class remarks for why spawning here (not deferred to
		/// Stage.StartFight) is both necessary and safe.
		/// </summary>
		internal static void SpawnEnemiesAndDecorations(EncounterDefinition definition, EncounterFileModel file, EncounterSpawnEval eval)
		{
			SpawnEnemiesAndDecorations(definition, file, eval, null, null);
		}

		/// <summary>
		/// Same as <see cref="SpawnEnemiesAndDecorations(EncounterDefinition, EncounterFileModel, EncounterSpawnEval)"/>,
		/// additionally recording each spawned unit's authored hex -- see
		/// <see cref="ResyncHexGridItems"/> for why a caller needs this -- and, in
		/// <paramref name="spawnedById"/>, each spawned combatant keyed by its authored id, for
		/// <see cref="EncounterRoster.BeginExploration"/>.
		/// </summary>
		internal static void SpawnEnemiesAndDecorations(
			EncounterDefinition definition,
			EncounterFileModel file,
			EncounterSpawnEval eval,
			List<(Unit Unit, int Col, int Row)> placed,
			Dictionary<string, Unit> spawnedById)
		{
			Stage stage = Stage.instance;
			if (stage == null || file.Combatants == null)
			{
				return;
			}

			HashSet<string> allowedIds = EncounterVariantRules.ResolveCombatantIds(file, eval);
			HashSet<string> allowedDecorations = EncounterVariantRules.ResolveDecorationIds(file, eval);
			LokrLabPlugin.Log.LogInfo("EncounterCampaignSubstitution: variant rules kept "
				+ allowedIds.Count + " combatant(s) and " + allowedDecorations.Count
				+ " decoration(s).");
			if (allowedIds.Count == 0)
			{
				LokrLabPlugin.Log.LogWarning(
					"EncounterCampaignSubstitution: zero combatants passed variant rules -- this fight will have no enemies.");
			}

			for (int i = 0; i < file.Combatants.Count; i++)
			{
				EncounterCombatantModel combatant = file.Combatants[i];
				if (combatant == null
					|| string.Equals(combatant.Source, EncounterFileModel.SourceSpawn, System.StringComparison.Ordinal)
					|| !EncounterPlacementRules.HasPlacement(combatant)
					|| (allowedIds != null && !allowedIds.Contains(combatant.Id)))
				{
					continue;
				}

				string unitId = EncounterPlayRules.UnitId(combatant);
				UnitDefinition unitDefinition = SandboxRoster.ResolveDefinitionAtLevel(unitId, combatant.Level);
				if (unitDefinition == null && UnityDefinitionsParser.instance != null)
				{
					unitDefinition = UnityDefinitionsParser.instance.GetDefinition(unitId);
				}

				if (unitDefinition == null)
				{
					LokrLabPlugin.Log.LogWarning(
						"EncounterCampaignSubstitution: no unit definition for '" + unitId + "' (" + combatant.Id + ").");
					continue;
				}

				Vector2 worldPos = WorldPosition(definition, combatant.Col.Value, combatant.Row.Value);
				bool good = string.Equals(combatant.Side, EncounterFileModel.GoodSide, System.StringComparison.Ordinal);
				Unit unit = new Unit(worldPos, combatant.Flipped, string.Empty, UnitClass.Generic,
					good ? UnitGroup.GoodSide : UnitGroup.BadSide, unitDefinition)
				{
					isAI = !good,
				};
				stage.AddUnit(unit);
				placed?.Add((unit, combatant.Col.Value, combatant.Row.Value));
				if (!string.IsNullOrEmpty(combatant.Id))
				{
					EncounterCinematicActors.Publish(combatant.Id, unit);
				}

				if (spawnedById != null && !string.IsNullOrEmpty(combatant.Id))
				{
					spawnedById[combatant.Id] = unit;
				}

				EncounterSpawnConfig.Apply(unit, combatant.ForcedStates, combatant.InitiativeModifierCircumstance);
				if (unit.unitView != null)
				{
					EncounterCinematicTags.Apply(unit.unitView.gameObject, combatant.CinematicId, combatant.CinematicIds, isUnit: true);
				}
			}

			if (file.Decorations == null)
			{
				return;
			}

			for (int i = 0; i < file.Decorations.Count; i++)
			{
				EncounterDecorationModel decoration = file.Decorations[i];
				if (decoration == null || string.IsNullOrEmpty(decoration.UnitId) || !EncounterDecorationRules.HasPlacement(decoration)
					|| (allowedDecorations != null && !allowedDecorations.Contains(decoration.Id)))
				{
					continue;
				}

				UnitDefinition unitDefinition = SandboxRoster.ResolveDefinitionAtLevel(decoration.UnitId, 1);
				if (unitDefinition == null && UnityDefinitionsParser.instance != null)
				{
					unitDefinition = UnityDefinitionsParser.instance.GetDefinition(decoration.UnitId);
				}

				if (unitDefinition == null)
				{
					LokrLabPlugin.Log.LogWarning(
						"EncounterCampaignSubstitution: no unit definition for '" + decoration.UnitId + "' (" + decoration.Id + ").");
					continue;
				}

				Vector2 worldPos = WorldPosition(definition, decoration.Col.Value, decoration.Row.Value);
				Unit unit = new Unit(worldPos, decoration.Flipped, string.Empty, UnitClass.Generic, UnitGroup.CinematicSide, unitDefinition)
				{
					isAI = false,
					isCinematic = true,
				};
				stage.AddUnit(unit);
				unit.states.Enable("NON_TARGETABLE");
				unit.states.Enable("NOT_IN_INITIATIVE_BAR");
				unit.states.Enable("IS_CINEMATIC");
				EncounterSpawnConfig.Apply(unit, decoration.ForcedStates, decoration.InitiativeModifierCircumstance);
				if (unit.unitView != null)
				{
					EncounterCinematicTags.Apply(unit.unitView.gameObject, decoration.CinematicId, decoration.CinematicIds, isUnit: true);
				}
			}
		}

		/// <summary>Room-local hex-to-world, plus the live EncounterDefinition's own gridPos -- matches vanilla CreateUnit's `data.spawnPos + this.gridPos`.</summary>
		private static Vector2 WorldPosition(EncounterDefinition definition, int col, int row)
		{
			HexCoord cube = OffsetCoord.RoffsetToCube(OffsetCoord.ODD, new OffsetCoord(col, row));
			Point p = Layout.HexToPixel(VanillaEncounterImporter.LiveLayout, cube);
			return new Vector2((float)p.x, (float)p.y) + definition.gridPos;
		}

		/// <summary>
		/// Directly assigns each unit's <see cref="Unit.HexGridItem"/> from its authored col/row,
		/// once <paramref name="stage"/>.board is final (after any <c>EncounterEdit.ApplyAuthoredBoard</c>
		/// resize), and re-blocks its hex for pathing.
		/// </summary>
		/// <remarks>
		/// <see cref="SandboxRoster.SpawnAt"/> -- Sandbox's own combatant spawn -- always assigns
		/// <c>HexGridItem = hex</c> directly at construction time, using an already-final board, so it
		/// never depends on anything else to associate a unit with its hex. This substitution path
		/// spawns via raw world position before any board exists (vanilla's own hero-onboarding API,
		/// <c>InitializeMetaGameUnit</c>, only runs from inside <c>EncounterDefinition.InitializeEncounter</c>,
		/// which is itself called before <c>Stage.CreateBoard</c>) and previously relied entirely on
		/// vanilla's own <c>LevelManager.SetUnitsObstacleStatus</c> to backfill <c>HexGridItem</c> via
		/// <c>Stage.instance.board.PointToHexItem(unit.position)</c> afterward -- a working substitute
		/// only as long as no board resize happens in between. When a Lab Encounter authors walkable
		/// hexes past the template's natural size (confirmed 2026-08-19: a single far walkable
		/// override forces <c>EncounterGrowRules</c> to grow the live board to 64x64), <c>ApplyAuthoredBoard</c>
		/// calls <c>Stage.CreateBoard</c> again, which allocates an entirely new <c>HexBoard</c> --
		/// any <c>HexGridItem</c> already assigned by <c>SetUnitsObstacleStatus</c> against the old,
		/// discarded board is now a stale reference into a destroyed grid. Call this once, right after
		/// <c>ApplyAuthoredBoard</c> runs, so every substituted unit gets the same kind of direct,
		/// authoritative assignment Sandbox has always had -- removing the dependency on
		/// <c>PointToHexItem</c> round-tripping through a board that may have just been recreated.
		///
		/// Also re-blocks each unit's hex via <c>DynamicGridObstacle2D.UpdateUnitObstacleStatus</c>.
		/// Confirmed 2026-08-19 in-game: units could be walked straight through by other units --
		/// targeting worked fine (that only needs a correct <c>HexGridItem</c>, fixed above), but
		/// pathing ignored them entirely, and moving the affected unit once fixed it. Root cause:
		/// <c>EncounterEdit.ApplyAuthoredBoard</c> -&gt; <c>ApplyWalkability</c> -&gt;
		/// <c>StampOccupiedWalkable</c> unconditionally stamps every authored/occupied hex as
		/// <c>isPassable = true, hasObstacle = false</c> -- correct for Setup/Sandbox's own frozen,
		/// non-interactive preview (a unit standing on a cell should not render as an error), wrong
		/// for a live fight where a real vanilla combat handles this itself, once, via
		/// <c>LevelManager.SetUnitsObstacleStatus</c> -- which runs *before* this method (and before
		/// any board resize), so `StampOccupiedWalkable`'s later stamp silently overwrites it. Real
		/// vanilla combat never calls `ApplyAuthoredBoard` at all, so it never hits this; Sandbox's
		/// own live fight (`EncounterRoster.Spawn`) has the identical structural gap for the same
		/// reason -- see the fix alongside its own combatant-spawn loop.
		/// </remarks>
		internal static void ResyncHexGridItems(Stage stage, List<(Unit Unit, int Col, int Row)> placed)
		{
			if (stage == null || stage.board == null || placed == null)
			{
				return;
			}

			for (int i = 0; i < placed.Count; i++)
			{
				(Unit unit, int col, int row) = placed[i];
				if (unit == null || col < 0 || col >= stage.board.width || row < 0 || row >= stage.board.height)
				{
					continue;
				}

				HexGridItem<GameHexGridItemData> hex = stage.board.GetHexItem(new OffsetCoord(col, row));
				if (hex == null || hex.data == null)
				{
					continue;
				}

				unit.HexGridItem = hex;
				unit.position = hex.data.position;
				if (MonoSingleton<DynamicGridObstacle2D>.IsInstanceValid)
				{
					MonoSingleton<DynamicGridObstacle2D>.Instance.UpdateUnitObstacleStatus(unit, false);
				}

				if (unit.unitView != null)
				{
					unit.unitView.UpdatePositionAndFlip();
				}
			}
		}
	}
}
