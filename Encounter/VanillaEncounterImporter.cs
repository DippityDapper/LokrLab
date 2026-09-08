using System;
using System.Collections.Generic;
using System.Globalization;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Game.Units;
using LokrLab.Shell;
using LokrLabApi;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>Imports a shipped combat-room prefab into a new Lab Encounter project -- Phase 1 of the Vanilla Encounter Edit track.</summary>
	/// <remarks>
	/// docs/roadmaps/started/vanilla-encounter-edit.md Phase 1. Read-only against the templates
	/// bundle prefab -- never instantiates it, never starts a fight embed, so this works from the
	/// Project Browser with nothing else open. Reuses EncounterTerrainCatalog.LoadPrefab (its
	/// EnsureTemplatesBundle guard against AssetBundleManager.LoadAsset's cache-clobbering bug
	/// applies here too) rather than loading the templates bundle a second, independent way.
	///
	/// The prefab's own EncounterDefinition/EncounterBkgDefinition selection fields
	/// (EncounterTemplate.selectedEncounterDef / selectedEncounterBkg) are never populated on a cold
	/// prefab -- both are only assigned by EncounterTemplate.InitializeEncounterTemplate, which
	/// requires a live LevelManager.CurrentRoom and randomly indexes both lists. This reads index 0
	/// of each list directly instead, logging a warning when either list has more than one entry.
	/// Encounter Creator Phase 23 re-dumped every EncounterTemplate in the templates bundle:
	/// 610/610 rooms have exactly one EncounterDefinition and exactly one EncounterBkgDefinition
	/// (and an empty wall list). Index 0 is therefore the whole room, not a roll. See
	/// docs/character-reference/_extracted/base-game/templates/catalog/variant-counts.csv.
	///
	/// Hex conversion does not depend on a live Stage/HexBoard (none exists during a cold inspect) --
	/// it constructs the same Layout LevelManager.CreateLevelFromFile uses, with the same hardcoded
	/// hex-size constant, and applies the confirmed +4 col / +2 row live-board pad shortcut (exact
	/// only because the row shift is even, preserving odd-r parity -- does not generalize to an odd
	/// shift). Out-of-bounds results are dropped and counted, not silently clamped -- vanilla's own
	/// PointToHexItem convenience method clamps, which is exactly the failure mode Phase 1 wants to
	/// avoid (a spawn that lands off-board should be a loss-list entry).
	///
	/// CheckCanSpawn's four gating axes (quest-vs-editor, variant-chance, darkness band,
	/// quest-context) all read live MetagameManager state that isn't meaningful during a cold
	/// inspect, so the raw prefab read is a strict superset of what any one playthrough sees. This
	/// imports everything and flags gated entries in the result (GatedFlagged) rather than trying to
	/// filter.
	///
	/// A same-day attempt (2026-08-17) to instead skip gated entries by default was tried and
	/// reverted: combat_woodscrossroads has every one of its 16 enemy entries carrying some gating
	/// key (confirmed in-game -- 16 imported, 16 gated), so "skip anything gated" imported zero
	/// enemies for that room, not the hoped-for "just the always-spawn ones." A gating key's mere
	/// presence does not mean an entry never spawns -- CheckCanSpawn evaluates the key's *value*
	/// against live state (a present-but-currently-passing variant-chance roll, or a
	/// variant-quest-context that matches the live quest, still spawns). This room most likely
	/// randomizes its enemy composition per fight via variant-chance on every slot, which has no
	/// single "correct" import-time answer at all -- there may be no one fixed composition to
	/// reconstruct, filtering or not. Encounter Creator Phase 25 maps distinct CheckCanSpawn
	/// key-sets onto named Variants so spawn-time evaluation (Sandbox / campaign) can roll chance
	/// and match live quest / darkness instead of pruning at import.
	/// </remarks>
	internal static class VanillaEncounterImporter
	{
		/// <summary>The exact Layout LevelManager.CreateLevelFromFile builds for a live single-room board -- same hex size, same origin (the negated pad displacement, offset back by one hex size; see LevelManager.cs:266-291). World positions (spawnPos) convert straight through this, with no further pad math -- the pad is already baked into the origin. Do not reuse this for boardMetadata's room-local CUBE coords (see LivePadCol/LivePadRow below); those are a separate, origin-independent conversion. Internal (not private) so the campaign-override hook can run the same conversion in reverse -- hex to world -- to reposition a real hero Unit; see EncounterCampaignOverridePatch.</summary>
		internal static readonly Layout LiveLayout = new Layout(Layout.pointy, new Point(0.55, -0.33275), new Point(-3.85, 0.6655));

		/// <summary>Half-extent of one hex in world X (Layout.size.x = 0.55 / cos(30 deg)), for padding a hex center out to its bounding box.</summary>
		private const float HexHalfExtentX = 0.635085f;

		/// <summary>Half-extent of one hex in world Y.</summary>
		private const float HexHalfExtentY = 0.33275f;

		/// <summary>boardMetadata's room-local cube-coord pad, added directly to the OffsetCoord (not the Layout origin) -- exact only because the row shift (2) is even, preserving odd-r parity. See the roadmap doc's Phase 1 notes for why this does not generalize.</summary>
		private const int LivePadCol = 4;
		private const int LivePadRow = 2;

		/// <summary>What Phase 1's import actually produced, for a loss-list report.</summary>
		internal sealed class ImportResult
		{
			internal string Folder;
			internal int HeroesImported;
			internal int EnemiesImported;
			internal int CinematicImported;
			internal int GatedFlagged;
			internal int OutOfBounds;
			internal int EncounterDefinitionVariantCount;
			internal int BkgDefinitionVariantCount;
			internal int PropsImported;
			internal int PropsWithChildrenFlattened;
			internal int PropsUnresolved;
			internal int ChildPropsImported;
			internal int ChildPropsUnresolved;
			internal int VariantGroupsDetected;
			internal readonly List<string> Warnings = new List<string>();
		}

		/// <summary>Imports templateName into a newly minted Encounter Lab project. Returns null and sets error on failure.</summary>
		internal static ImportResult TryImport(string templateName, out string error)
		{
			error = null;
			string name = (templateName ?? string.Empty).Trim().ToLowerInvariant();
			if (string.IsNullOrEmpty(name))
			{
				error = "No template name given.";
				return null;
			}

			GameObject prefab = EncounterTerrainCatalog.LoadPrefab(name);
			if (prefab == null)
			{
				error = "'" + name + "' was not found in the templates bundle.";
				return null;
			}

			EncounterTemplate template = prefab.GetComponent<EncounterTemplate>();
			if (template == null || template.encounterDefinitions == null || template.encounterDefinitions.Count == 0)
			{
				error = "'" + name + "' has no EncounterTemplate / EncounterDefinition.";
				return null;
			}

			EncounterDefinition definition = template.encounterDefinitions[0];
			EncounterBkgDefinition bkg = template.encounterBkgDefinitions != null && template.encounterBkgDefinitions.Count > 0
				? template.encounterBkgDefinitions[0]
				: null;

			if (definition == null || definition.encounterData == null)
			{
				error = "'" + name + "' has no encounter data on its first EncounterDefinition.";
				return null;
			}

			ImportResult result = new ImportResult
			{
				EncounterDefinitionVariantCount = template.encounterDefinitions.Count,
				BkgDefinitionVariantCount = template.encounterBkgDefinitions != null ? template.encounterBkgDefinitions.Count : 0,
			};

			if (result.EncounterDefinitionVariantCount > 1)
			{
				result.Warnings.Add(name + " has " + result.EncounterDefinitionVariantCount
					+ " EncounterDefinition variants; imported variant 0 only.");
			}

			if (result.BkgDefinitionVariantCount > 1)
			{
				result.Warnings.Add(name + " has " + result.BkgDefinitionVariantCount
					+ " EncounterBkgDefinition (board) variants; imported variant 0 only.");
			}

			int authoredWidth = EncounterPlacementRules.DefaultAuthoredWidth;
			int authoredHeight = EncounterPlacementRules.DefaultAuthoredHeight;
			List<LevelEditorSave.LevelBoardSaveItem> boardState = null;
			if (bkg != null && bkg.boardMetadata != null)
			{
				authoredWidth = bkg.boardMetadata.hexWidth;
				authoredHeight = bkg.boardMetadata.hexHeight;
				boardState = bkg.boardMetadata.boardState;
			}
			else
			{
				result.Warnings.Add(name + " has no boardMetadata; board size defaults to "
					+ authoredWidth + "x" + authoredHeight + " and no impassable overrides were imported.");
			}

			EncounterPlacementRules.RegisterAuthoredSize(name, authoredWidth, authoredHeight);
			int liveWidth = authoredWidth + EncounterPlacementRules.PadWidth;
			int liveHeight = authoredHeight + EncounterPlacementRules.PadHeight;

			EncounterFileModel file = EncounterFileModel.CreateEmpty();
			file.Template = name;
			file.WalkableDefault = true;
			file.TilesDefault = true;
			file.Width = liveWidth;
			file.Height = liveHeight;

			HashSet<string> usedIds = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> gatedIds = new HashSet<string>(StringComparer.Ordinal);
			Dictionary<string, EncounterVariantModel> variantsByGate =
				new Dictionary<string, EncounterVariantModel>(StringComparer.Ordinal);
			ImportSpawns(definition.encounterData.spawnDataHeroes, true, liveWidth, liveHeight, file, usedIds, gatedIds, variantsByGate, result);
			ImportSpawns(definition.encounterData.spawnDataEnemies, false, liveWidth, liveHeight, file, usedIds, gatedIds, variantsByGate, result);
			ImportDecorations(definition.encounterData.spawnDataCinematicUnits, liveWidth, liveHeight, file, usedIds, gatedIds, variantsByGate, result);
			ImportProps(definition.encounterData.encounterObjs, file, usedIds, result);

			result.VariantGroupsDetected = file.Variants != null ? file.Variants.Count : 0;
			if (result.VariantGroupsDetected > 0)
			{
				result.Warnings.Add(result.VariantGroupsDetected
					+ " named variant(s) mapped from CheckCanSpawn gates -- select one in Setup to preview; Sandbox rolls chance.");
			}

			if (boardState != null)
			{
				foreach (LevelEditorSave.LevelBoardSaveItem item in boardState)
				{
					if (item == null || item.walkable)
					{
						continue;
					}

					OffsetCoord roomLocal = OffsetCoord.RoffsetFromCube(OffsetCoord.ODD, item.coord);
					int col = roomLocal.col + LivePadCol;
					int row = roomLocal.row + LivePadRow;
					if (col < 0 || col >= liveWidth || row < 0 || row >= liveHeight)
					{
						continue;
					}

					file.Overrides.Add(new EncounterHexOverride { Col = col, Row = row, Walkable = false });
				}
			}

			ComputeCamera(bkg, liveWidth, liveHeight, file, result);

			EncounterTerrainCatalog.EnsureHostTerrains(file);

			string slug = LokrLab.LabSlugIds.LegalizeSlug(name, "encounter");
			string id = EncounterLabPaths.GenerateNewId(slug);
			string folder = EncounterLabPaths.EncounterFolder(id);
			ProjectMarker.Write(folder, LokrLabApi.LokrLabApi.EncounterTypeId, name);
			if (!file.TryWrite(folder))
			{
				error = "Could not write the imported encounter to disk.";
				return null;
			}

			result.Folder = folder;
			return result;
		}

		private static void ImportSpawns(
			List<SpawnUnitData> spawns,
			bool isHeroList,
			int liveWidth,
			int liveHeight,
			EncounterFileModel file,
			HashSet<string> usedIds,
			HashSet<string> gatedIds,
			Dictionary<string, EncounterVariantModel> variantsByGate,
			ImportResult result)
		{
			if (spawns == null)
			{
				return;
			}

			foreach (SpawnUnitData data in spawns)
			{
				if (data == null)
				{
					continue;
				}

				bool gated = data.config != null
					&& (!string.IsNullOrEmpty(data.config.GetConfig("notInQuest", null))
						|| !string.IsNullOrEmpty(data.config.GetConfig("variant-chance", null))
						|| !string.IsNullOrEmpty(data.config.GetConfig("variant-quest-context", null)));
				if (gated)
				{
					result.GatedFlagged++;
				}

				HexCoord cube = FractionalHexCoord.HexRound(Layout.PixelToHex(LiveLayout, data.spawnPos));
				OffsetCoord live = OffsetCoord.RoffsetFromCube(OffsetCoord.ODD, cube);
				int col = live.col;
				int row = live.row;
				if (col < 0 || col >= liveWidth || row < 0 || row >= liveHeight)
				{
					result.OutOfBounds++;
					continue;
				}

				bool cinematic = data.config != null && data.config.GetBool("isCinematic", null, false);
				if (cinematic)
				{
					AddDecoration(data, col, row, file, usedIds, gated, gatedIds, variantsByGate, result);
					continue;
				}

				string idStem = isHeroList ? "hero" : (!string.IsNullOrEmpty(data.unitId) ? data.unitId : "unit");
				string combatantId = EncounterFileModel.MintCombatantId(idStem, usedIds);
				usedIds.Add(combatantId);
				EncounterCombatantModel combatant = new EncounterCombatantModel
				{
					Id = combatantId,
					Col = col,
					Row = row,
					Flipped = data.flipped,
				};

				if (isHeroList)
				{
					combatant.Side = EncounterFileModel.GoodSide;
					combatant.Source = EncounterFileModel.SourceSpawn;
					result.HeroesImported++;
				}
				else
				{
					UnitGroup group = data.config != null
						? data.config.GetEnum<UnitGroup>("unitGroup", null, UnitGroup.BadSide)
						: UnitGroup.BadSide;
					combatant.Side = group == UnitGroup.GoodSide ? EncounterFileModel.GoodSide : EncounterFileModel.BadSide;
					combatant.Source = EncounterFileModel.SourceUnit;
					combatant.UnitId = data.unitId ?? string.Empty;
					result.EnemiesImported++;
				}

				combatant.CinematicId = data.config != null ? data.config.GetConfig("cinematicId", null) ?? string.Empty : string.Empty;
				combatant.CinematicIds = data.config != null ? data.config.GetConfig("cinematicIds", null) ?? string.Empty : string.Empty;
				combatant.ForcedStates = data.config != null ? data.config.GetConfig("forcedStates", null) ?? string.Empty : string.Empty;
				if (data.config != null)
				{
					string initiativeModifierText = data.config.GetConfig("initiativeModifierCircumstance", null);
					float initiativeModifierValue;
					if (!string.IsNullOrEmpty(initiativeModifierText)
						&& float.TryParse(initiativeModifierText, NumberStyles.Float, CultureInfo.InvariantCulture, out initiativeModifierValue))
					{
						combatant.InitiativeModifierCircumstance = initiativeModifierValue;
					}
				}

				if (isHeroList && data.config != null)
				{
					bool isLegendSpawn;
					if (bool.TryParse(data.config.GetConfig("isLegendSpawn", null), out isLegendSpawn))
					{
						combatant.IsLegendSpawn = isLegendSpawn;
					}
				}

				if (!isHeroList)
				{
					combatant.VariantId = EnsureImportedVariant(file, usedIds, variantsByGate, data.config);
					if (!string.IsNullOrEmpty(combatant.VariantId))
					{
						gatedIds.Add(combatantId);
					}
				}

				file.Combatants.Add(combatant);
			}
		}

		/// <summary>Imports EncounterData.spawnDataCinematicUnits -- a separate list from the hero/enemy spawn lists, used by vanilla for ambient NPCs (villagers, farmers) that stand on the board but never fight. Same hex conversion and gating-flag treatment as ImportSpawns; routes through AddDecoration, the same helper an isCinematic-flagged entry inside the hero/enemy lists uses (see ImportSpawns) so both paths land in the same place.</summary>
		private static void ImportDecorations(
			List<SpawnUnitData> spawns,
			int liveWidth,
			int liveHeight,
			EncounterFileModel file,
			HashSet<string> usedIds,
			HashSet<string> gatedIds,
			Dictionary<string, EncounterVariantModel> variantsByGate,
			ImportResult result)
		{
			if (spawns == null)
			{
				return;
			}

			foreach (SpawnUnitData data in spawns)
			{
				if (data == null)
				{
					continue;
				}

				bool gated = data.config != null
					&& (!string.IsNullOrEmpty(data.config.GetConfig("notInQuest", null))
						|| !string.IsNullOrEmpty(data.config.GetConfig("variant-chance", null))
						|| !string.IsNullOrEmpty(data.config.GetConfig("variant-quest-context", null)));
				if (gated)
				{
					result.GatedFlagged++;
				}

				HexCoord cube = FractionalHexCoord.HexRound(Layout.PixelToHex(LiveLayout, data.spawnPos));
				OffsetCoord live = OffsetCoord.RoffsetFromCube(OffsetCoord.ODD, cube);
				int col = live.col;
				int row = live.row;
				if (col < 0 || col >= liveWidth || row < 0 || row >= liveHeight)
				{
					result.OutOfBounds++;
					continue;
				}

				AddDecoration(data, col, row, file, usedIds, gated, gatedIds, variantsByGate, result);
			}
		}

		/// <summary>Appends one decoration row from an already-converted hex position. Shared by ImportDecorations and the isCinematic branch inside ImportSpawns.</summary>
		private static void AddDecoration(
			SpawnUnitData data,
			int col,
			int row,
			EncounterFileModel file,
			HashSet<string> usedIds,
			bool gated,
			HashSet<string> gatedIds,
			Dictionary<string, EncounterVariantModel> variantsByGate,
			ImportResult result)
		{
			string idStem = !string.IsNullOrEmpty(data.unitId) ? data.unitId : "decoration";
			string decorationId = EncounterFileModel.MintCombatantId(idStem, usedIds);
			usedIds.Add(decorationId);
			if (gated)
			{
				gatedIds.Add(decorationId);
			}

			EncounterDecorationModel decoration = new EncounterDecorationModel
			{
				Id = decorationId,
				UnitId = data.unitId ?? string.Empty,
				Col = col,
				Row = row,
				Flipped = data.flipped,
				CinematicId = data.config != null ? data.config.GetConfig("cinematicId", null) ?? string.Empty : string.Empty,
				CinematicIds = data.config != null ? data.config.GetConfig("cinematicIds", null) ?? string.Empty : string.Empty,
				ForcedStates = data.config != null ? data.config.GetConfig("forcedStates", null) ?? string.Empty : string.Empty,
			};

			if (data.config != null)
			{
				string initiativeModifierText = data.config.GetConfig("initiativeModifierCircumstance", null);
				float initiativeModifierValue;
				if (!string.IsNullOrEmpty(initiativeModifierText)
					&& float.TryParse(initiativeModifierText, NumberStyles.Float, CultureInfo.InvariantCulture, out initiativeModifierValue))
				{
					decoration.InitiativeModifierCircumstance = initiativeModifierValue;
				}
			}

			file.Decorations.Add(decoration);
			decoration.VariantId = EnsureImportedVariant(file, usedIds, variantsByGate, data.config);
			result.CinematicImported++;
		}

		/// <summary>Imports EncounterData.encounterObjs (scenery -- barrels, statues, etc; a separate list from the spawn lists) as free-placed, unsnapped props. xPos/yPos are raw local-position data on TemplateObjectData, in the same room-local frame data.spawnPos uses for combatants, so they carry over directly with no hex conversion and no pad adjustment (a continuous world position doesn't need the pad's cell-index shift the way a hex hex Col/Row does). Nested TemplateObjectDataChild entries (a prop's own attached sub-decorations, e.g. a second barrel stacked on the first) are flattened into their own independent EncounterPropModel rows -- see ImportChild below.</summary>
		/// <remarks>
		/// TemplateObjectData.prefabName is not read anywhere in vanilla's own runtime
		/// (grepped -- only EncounterEntitiesGenerator.InstantiateObject uses
		/// prefabReference to spawn) so it is likely an editor-only, possibly-blank
		/// convenience field, not a reliable load key. prefabReference.name (the actual
		/// Unity object the game itself instantiates) is preferred whenever the reference
		/// resolved; the string field is only a fallback. Ensures the scenario bundle is
		/// loaded first so a cross-bundle prefabReference has a chance to resolve rather
		/// than reading null off a templates-only load.
		///
		/// TemplateObjectData.spawnChance and TemplateObjectDataChild.spawnChance are both dead at
		/// runtime -- grepped the full decompiled Ironhide.Legends source (lokr-modding/ih-original)
		/// and EncounterEntitiesGenerator.InstantiateObject, the only place either struct is
		/// consumed, never reads the field; every child is unconditionally instantiated. Same shape
		/// as Phase 19's wall-definition finding: serialized data vanilla itself never rerolls at
		/// load time, so there is nothing for this importer to reproduce faithfully by rolling it --
		/// doing so would add randomization vanilla doesn't have, not remove a fidelity gap.
		/// </remarks>
		private static void ImportProps(List<TemplateObjectData> objs, EncounterFileModel file, HashSet<string> usedIds, ImportResult result)
		{
			if (objs == null)
			{
				return;
			}

			EncounterPropCatalog.GetBundle();

			foreach (TemplateObjectData data in objs)
			{
				string prefabName = ResolvePropPrefabName(data);
				if (string.IsNullOrEmpty(prefabName))
				{
					result.PropsUnresolved++;
					continue;
				}

				string idStem = !string.IsNullOrEmpty(data.propId) ? data.propId : prefabName;
				string propId = EncounterFileModel.MintCombatantId(idStem, usedIds);
				usedIds.Add(propId);

				file.Props.Add(new EncounterPropModel
				{
					Id = propId,
					PrefabName = prefabName,
					Snap = false,
					X = data.xPos,
					Y = data.yPos,
					Flipped = data.flipX,
					CinematicId = data.config != null ? data.config.GetConfig("cinematicId", null) ?? string.Empty : string.Empty,
					CinematicIds = data.config != null ? data.config.GetConfig("cinematicIds", null) ?? string.Empty : string.Empty,
				});
				result.PropsImported++;

				if (data.children != null && data.children.Count > 0)
				{
					result.PropsWithChildrenFlattened++;
					for (int i = 0; i < data.children.Count; i++)
					{
						ImportChild(data, data.children[i], idStem, file, usedIds, result);
					}
				}
			}

			if (result.PropsWithChildrenFlattened > 0)
			{
				result.Warnings.Add(result.PropsWithChildrenFlattened
					+ " prop(s) have attached sub-decorations (TemplateObjectDataChild), imported as their own independent prop rows -- "
					+ result.ChildPropsImported + " imported, " + result.ChildPropsUnresolved + " unresolved.");
			}

			if (result.PropsUnresolved > 0)
			{
				result.Warnings.Add(result.PropsUnresolved
					+ " prop(s) had neither a resolved prefabReference nor a prefabName and were skipped.");
			}
		}

		/// <summary>
		/// Flattens one TemplateObjectDataChild into its own EncounterPropModel row. child.pos is
		/// local to the PARENT GameObject (EncounterEntitiesGenerator.InstantiateObject parents it
		/// under `gameObject.transform`, itself already positioned at data.xPos/data.yPos), so the
		/// child's room-local position is the parent's plus its own local offset -- no separate hex
		/// or pad conversion needed, same reasoning as the parent's own xPos/yPos. child.pos.z is
		/// dropped: vanilla itself overwrites it with a pieceOrder-derived draw-order value rather
		/// than using the authored one, so it carries no positional meaning to reproduce. Unlike the
		/// parent (which falls back to prefabName when prefabReference is unresolved),
		/// TemplateObjectDataChild has no string fallback -- an unresolved reference here is skipped
		/// outright, counted, and folded into ImportProps' summary warning rather than its own.
		/// </summary>
		private static void ImportChild(
			TemplateObjectData parent,
			TemplateObjectDataChild child,
			string parentIdStem,
			EncounterFileModel file,
			HashSet<string> usedIds,
			ImportResult result)
		{
			if (child.prefabReference == null || string.IsNullOrEmpty(child.prefabReference.name))
			{
				result.ChildPropsUnresolved++;
				return;
			}

			string prefabName = child.prefabReference.name.Trim().ToLowerInvariant();
			string childId = EncounterFileModel.MintCombatantId(parentIdStem + "_child", usedIds);
			usedIds.Add(childId);

			file.Props.Add(new EncounterPropModel
			{
				Id = childId,
				PrefabName = prefabName,
				Snap = false,
				X = parent.xPos + child.pos.x,
				Y = parent.yPos + child.pos.y,
				Flipped = child.flipX,
				RotX = child.rotation.x,
				RotY = child.rotation.y,
				RotZ = child.rotation.z,
			});
			result.ChildPropsImported++;
		}

		/// <summary>The name the game itself would instantiate (prefabReference.name) when resolved, else the possibly-blank editor-only prefabName string.</summary>
		private static string ResolvePropPrefabName(TemplateObjectData data)
		{
			if (data.prefabReference != null && !string.IsNullOrEmpty(data.prefabReference.name))
			{
				return data.prefabReference.name.Trim().ToLowerInvariant();
			}

			return (data.prefabName ?? string.Empty).Trim().ToLowerInvariant();
		}

		/// <summary>Sets file.Camera from the board prefab's authored art bounds, or a hex-extent estimate when no board art is found.</summary>
		private static void ComputeCamera(EncounterBkgDefinition bkg, int liveWidth, int liveHeight, EncounterFileModel file, ImportResult result)
		{
			float x0, y0, x1, y1;
			if (TryComputeCameraFromTiles(bkg, out x0, out y0, out x1, out y1)
				|| TryComputeCameraFromMesh(bkg, out x0, out y0, out x1, out y1))
			{
				file.Camera = EncounterCameraRules.FromCorners(x0, y0, x1, y1);
				return;
			}

			ComputeCameraFromBoardCorners(liveWidth, liveHeight, out x0, out y0, out x1, out y1);
			file.Camera = EncounterCameraRules.FromCorners(x0, y0, x1, y1);
			result.Warnings.Add(bkg != null
				? "No TileTestController or MeshFilter found on the board prefab; camera bounds were estimated from the board's hex extents rather than the authored art bounds."
				: "No board prefab (boardMetadata) found; camera bounds were estimated from the board's hex extents rather than the authored art bounds.");
		}

		/// <summary>Replicates EncounterBkgDefinition.Initialize's backgroundLimits math (TileTestController width/height * Grid.cellSize, offset by the tile grid's local position) directly off the cold prefab, without instantiating it.</summary>
		/// <remarks>
		/// Same size/offset formula as vanilla's BoxCollider2D. Remaining gap vs a live fight is the
		/// prefab's world position (identity on a cold asset) versus the room's placed transform;
		/// Initialize's gridPos argument is unused, so this is not missing an offset from that call.
		/// </remarks>
		private static bool TryComputeCameraFromTiles(EncounterBkgDefinition bkg, out float x0, out float y0, out float x1, out float y1)
		{
			x0 = y0 = x1 = y1 = 0f;
			if (bkg == null)
			{
				return false;
			}

			TileTestController tiles = bkg.GetComponentInChildren<TileTestController>();
			if (tiles == null)
			{
				return false;
			}

			Grid grid = tiles.GetComponentInChildren<Grid>();
			if (grid == null)
			{
				return false;
			}

			Vector2 size = new Vector2(tiles.width * grid.cellSize.x, tiles.height * grid.cellSize.y);
			Vector2 offset = new Vector2(size.x / 2f, -size.y / 2f) + (Vector2)tiles.transform.localPosition;
			Vector2 center = (Vector2)bkg.transform.position + offset;
			x0 = center.x - size.x / 2f;
			x1 = center.x + size.x / 2f;
			y0 = center.y - size.y / 2f;
			y1 = center.y + size.y / 2f;
			return true;
		}

		/// <summary>Replicates EncounterBkgDefinition.Initialize's MeshFilter branch when the board has no TileTestController.</summary>
		/// <remarks>
		/// Vanilla reads MeshFilter.mesh after instantiate; this uses sharedMesh on the cold prefab
		/// so import does not clone the mesh. Offset/size are mesh.bounds, assigned onto the bkg
		/// GameObject the same way vanilla assigns BoxCollider2D.offset/size.
		/// </remarks>
		private static bool TryComputeCameraFromMesh(EncounterBkgDefinition bkg, out float x0, out float y0, out float x1, out float y1)
		{
			x0 = y0 = x1 = y1 = 0f;
			if (bkg == null)
			{
				return false;
			}

			MeshFilter filter = bkg.GetComponentInChildren<MeshFilter>();
			Mesh mesh = filter != null ? filter.sharedMesh : null;
			if (mesh == null)
			{
				return false;
			}

			Vector2 size = new Vector2(mesh.bounds.size.x, mesh.bounds.size.y);
			Vector2 offset = new Vector2(mesh.bounds.center.x, mesh.bounds.center.y);
			Vector2 center = (Vector2)bkg.transform.position + offset;
			x0 = center.x - size.x / 2f;
			x1 = center.x + size.x / 2f;
			y0 = center.y - size.y / 2f;
			y1 = center.y + size.y / 2f;
			return true;
		}

		/// <summary>Fallback camera estimate: the live board's four hex corners run through LiveLayout, padded by one hex's half-extent so the outer ring isn't clipped.</summary>
		private static void ComputeCameraFromBoardCorners(int liveWidth, int liveHeight, out float x0, out float y0, out float x1, out float y1)
		{
			x0 = float.MaxValue;
			y0 = float.MaxValue;
			x1 = float.MinValue;
			y1 = float.MinValue;

			int[] cols = { 0, liveWidth - 1 };
			int[] rows = { 0, liveHeight - 1 };
			foreach (int col in cols)
			{
				foreach (int row in rows)
				{
					HexCoord cube = OffsetCoord.RoffsetToCube(OffsetCoord.ODD, new OffsetCoord(col, row));
					Point p = Layout.HexToPixel(LiveLayout, cube);
					float px = (float)p.x;
					float py = (float)p.y;
					x0 = Math.Min(x0, px - HexHalfExtentX);
					x1 = Math.Max(x1, px + HexHalfExtentX);
					y0 = Math.Min(y0, py - HexHalfExtentY);
					y1 = Math.Max(y1, py + HexHalfExtentY);
				}
			}
		}

		/// <summary>Finds or creates a named variant for this spawn's CheckCanSpawn keys. Empty when ungated.</summary>
		private static string EnsureImportedVariant(
			EncounterFileModel file,
			HashSet<string> usedIds,
			Dictionary<string, EncounterVariantModel> variantsByGate,
			LevelPieceConfig config)
		{
			if (config == null || variantsByGate == null || file == null)
			{
				return string.Empty;
			}

			bool? notInQuest = null;
			bool parsedNotInQuest;
			if (bool.TryParse(config.GetConfig("notInQuest", null), out parsedNotInQuest))
			{
				notInQuest = parsedNotInQuest;
			}

			float? chance = null;
			float parsedChance;
			if (float.TryParse(config.GetConfig("variant-chance", null), NumberStyles.Float, CultureInfo.InvariantCulture, out parsedChance))
			{
				chance = parsedChance;
			}

			int? darknessMin = null;
			int parsedMin;
			if (int.TryParse(config.GetConfig("variant-darkness-min", null), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedMin))
			{
				darknessMin = parsedMin;
			}

			int? darknessMax = null;
			int parsedMax;
			if (int.TryParse(config.GetConfig("variant-darkness-max", null), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedMax))
			{
				darknessMax = parsedMax;
			}

			string questContext = config.GetConfig("variant-quest-context", null) ?? string.Empty;
			if (!EncounterVariantRules.IsGated(notInQuest, chance, darknessMin, darknessMax, questContext))
			{
				return string.Empty;
			}

			string key = EncounterVariantRules.GateKey(notInQuest, chance, darknessMin, darknessMax, questContext);
			EncounterVariantModel variant;
			if (variantsByGate.TryGetValue(key, out variant) && variant != null)
			{
				return variant.Id;
			}

			string id = EncounterFileModel.MintCombatantId("variant", usedIds);
			usedIds.Add(id);
			variant = new EncounterVariantModel
			{
				Id = id,
				Name = EncounterVariantRules.NameForGate(notInQuest, chance, darknessMin, darknessMax, questContext),
				Chance = chance,
				QuestContext = questContext,
				DarknessMin = darknessMin,
				DarknessMax = darknessMax,
				NotInQuest = notInQuest
			};
			if (file.Variants == null)
			{
				file.Variants = new List<EncounterVariantModel>();
			}

			file.Variants.Add(variant);
			variantsByGate[key] = variant;
			return id;
		}
	}
}
