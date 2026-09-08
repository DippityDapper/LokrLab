using System;
using System.Collections.Generic;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.View.Game.Units;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>
	/// Resolves a Lab cinematic actor id to a live <see cref="Unit"/>, and computes move
	/// destinations for <see cref="EncounterCinematicStep.KindMove"/>.
	/// </summary>
	/// <remarks>
	/// Encounter Creator Phase 27–29. Actor-id shapes: <c>hero:N</c> (1-based index into vanilla's
	/// own live <c>CinematicHelper.GetHeroTeam()</c>); <c>cinematic:&lt;id&gt;</c> (vanilla's own
	/// <c>FindCinematicUnit</c>); <c>combatant:&lt;rowId&gt;</c> (Lab spawn registry via
	/// <see cref="Publish"/>); <c>trigger</c> (the GoodSide unit that woke the pocket — published
	/// at wake, cleared on <see cref="Clear"/>); and <c>nontrigger:N</c> (the Nth live party member
	/// that is not that trigger unit, so a parallel <c>hero:1-4</c> block can still send the
	/// unknown starter somewhere else). A missing or dead actor resolves to null; every
	/// caller must no-op on null rather than copy vanilla's own NRE-on-miss behavior.
	/// </remarks>
	internal static class EncounterCinematicActors
	{
		/// <summary>Actor id prefix for a 1-based index into <c>GetHeroTeam()</c>.</summary>
		internal const string HeroPrefix = EncounterCinematicMoveRules.HeroPrefix;

		/// <summary>Actor id prefix for a vanilla cinematic-id tag (<see cref="EncounterCinematicTags"/>).</summary>
		internal const string CinematicPrefix = EncounterCinematicMoveRules.CinematicPrefix;

		/// <summary>Actor id prefix for a Lab combatant row id.</summary>
		internal const string CombatantPrefix = EncounterCinematicMoveRules.CombatantPrefix;

		/// <summary>Actor id for the unit that started this fight (pocket wake).</summary>
		internal const string TriggerId = EncounterCinematicMoveRules.TriggerId;

		/// <summary>Actor id prefix for the Nth live party member that is not the trigger unit.</summary>
		internal const string NonTriggerPrefix = EncounterCinematicMoveRules.NonTriggerPrefix;

		private static readonly Dictionary<string, Unit> SpawnedById = new Dictionary<string, Unit>(StringComparer.Ordinal);
		private static Unit triggerUnit;

		/// <summary>
		/// Registers <paramref name="combatantId"/> against its live spawned <paramref name="unit"/> for
		/// this armed fight. Every spawn path (Sandbox/Setup <c>EncounterRoster.Spawn</c>, campaign
		/// <c>EncounterCampaignOverridePatch</c>, Adventure <c>AdventureQuestEncounterOverridePatch</c>)
		/// calls this so <c>combatant:&lt;rowId&gt;</c> resolves the same way regardless of caller.
		/// </summary>
		internal static void Publish(string combatantId, Unit unit)
		{
			if (string.IsNullOrEmpty(combatantId) || unit == null)
			{
				return;
			}

			SpawnedById[combatantId] = unit;
		}

		/// <summary>
		/// Records the GoodSide unit that woke the current pocket (aggro, trigger hex, or hit).
		/// Null clears it so a later OnStart / next fight cannot reuse a stale starter.
		/// </summary>
		internal static void PublishTrigger(Unit unit)
		{
			triggerUnit = unit;
		}

		/// <summary>Clears the shared registry. Call when disarming/resetting so a stale unit from a previous fight cannot leak into the next one.</summary>
		internal static void Clear()
		{
			SpawnedById.Clear();
			triggerUnit = null;
		}

		/// <summary>
		/// Resolves <paramref name="actorId"/> to a live, non-dead <see cref="Unit"/>, or null on any
		/// miss (unknown prefix, bad index, unknown tag/row id, or a dead unit).
		/// </summary>
		internal static Unit Resolve(string actorId)
		{
			if (string.IsNullOrEmpty(actorId))
			{
				return null;
			}

			Unit unit;
			if (actorId.StartsWith(HeroPrefix, StringComparison.Ordinal))
			{
				unit = ResolveHero(actorId.Substring(HeroPrefix.Length));
			}
			else if (actorId.StartsWith(CinematicPrefix, StringComparison.Ordinal))
			{
				unit = ResolveCinematicTag(actorId.Substring(CinematicPrefix.Length));
			}
			else if (actorId.StartsWith(CombatantPrefix, StringComparison.Ordinal))
			{
				unit = ResolveCombatant(actorId.Substring(CombatantPrefix.Length));
			}
			else if (actorId.StartsWith(NonTriggerPrefix, StringComparison.Ordinal))
			{
				unit = ResolveNonTrigger(actorId.Substring(NonTriggerPrefix.Length));
			}
			else if (EncounterCinematicMoveRules.IsTrigger(actorId))
			{
				unit = triggerUnit;
			}
			else
			{
				unit = null;
			}

			if (unit == null || unit.states == null || unit.states.IsOn("DEAD"))
			{
				return null;
			}

			return unit;
		}

		private static Unit ResolveHero(string indexText)
		{
			int index;
			if (!int.TryParse(indexText, out index) || index < 1)
			{
				return null;
			}

			List<Unit> team;
			try
			{
				team = new CinematicHelper().GetHeroTeam();
			}
			catch (Exception)
			{
				return null;
			}

			if (team == null || index > team.Count)
			{
				return null;
			}

			return team[index - 1];
		}

		private static Unit ResolveNonTrigger(string indexText)
		{
			int n;
			if (!int.TryParse(indexText, out n) || n < 1)
			{
				return null;
			}

			List<Unit> team;
			try
			{
				team = new CinematicHelper().GetHeroTeam();
			}
			catch (Exception)
			{
				return null;
			}

			if (team == null || team.Count == 0)
			{
				return null;
			}

			int triggerIndex1Based = 0;
			if (triggerUnit != null)
			{
				for (int i = 0; i < team.Count; i++)
				{
					if (team[i] == triggerUnit)
					{
						triggerIndex1Based = i + 1;
						break;
					}
				}
			}

			int heroIndex;
			if (!EncounterCinematicMoveRules.TryMapNonTrigger(team.Count, triggerIndex1Based, n, out heroIndex))
			{
				return null;
			}

			return team[heroIndex - 1];
		}

		private static Unit ResolveCinematicTag(string cinematicId)
		{
			if (string.IsNullOrEmpty(cinematicId))
			{
				return null;
			}

			UnitViewComponent view;
			try
			{
				view = new CinematicHelper().FindCinematicUnit(cinematicId);
			}
			catch (Exception)
			{
				return null;
			}

			return view != null ? view.GetUnit() : null;
		}

		private static Unit ResolveCombatant(string rowId)
		{
			Unit unit;
			return !string.IsNullOrEmpty(rowId) && SpawnedById.TryGetValue(rowId, out unit) ? unit : null;
		}

		/// <summary>
		/// World position <paramref name="dCol"/>/<paramref name="dRow"/> hexes from
		/// <paramref name="unit"/>'s own current hex (odd-R offset, matching the rest of Encounter
		/// Lab), or the unit's own current world position when the board/hex is unavailable.
		/// </summary>
		internal static Vector3 RelativeWorld(Stage stage, Unit unit, int dCol, int dRow)
		{
			if (unit == null || unit.unitView == null)
			{
				return Vector3.zero;
			}

			Vector3 fallback = unit.unitView.transform.position;
			if (dCol == 0 && dRow == 0)
			{
				return fallback;
			}

			if (stage == null || stage.board == null || unit.HexGridItem == null)
			{
				return fallback;
			}

			try
			{
				OffsetCoord current = OffsetCoord.RoffsetFromCube(OffsetCoord.ODD, unit.HexGridItem.coord);
				OffsetCoord target = new OffsetCoord(current.col + dCol, current.row + dRow);
				HexCoord targetCube = OffsetCoord.RoffsetToCube(OffsetCoord.ODD, target);
				Point center = stage.board.HexToCenter(targetCube);
				return new Vector3((float)center.x, (float)center.y, 0f);
			}
			catch (Exception)
			{
				return fallback;
			}
		}

		/// <summary>
		/// World position of live OffsetCoord (<paramref name="col"/>, <paramref name="row"/>), or
		/// <paramref name="fallback"/> when the board cannot convert that hex.
		/// </summary>
		internal static Vector3 OffsetWorld(Stage stage, int col, int row, Vector3 fallback)
		{
			if (stage == null || stage.board == null)
			{
				return fallback;
			}

			try
			{
				OffsetCoord target = new OffsetCoord(col, row);
				HexCoord targetCube = OffsetCoord.RoffsetToCube(OffsetCoord.ODD, target);
				Point center = stage.board.HexToCenter(targetCube);
				return new Vector3((float)center.x, (float)center.y, 0f);
			}
			catch (Exception)
			{
				return fallback;
			}
		}

		/// <summary>
		/// Live OffsetCoord of <paramref name="unit"/>'s current hex. False when
		/// <c>HexGridItem</c> is missing (do not skip an already-there move in that case).
		/// </summary>
		internal static bool TryCurrentOffset(Unit unit, out int col, out int row)
		{
			col = 0;
			row = 0;
			if (unit == null || unit.HexGridItem == null)
			{
				return false;
			}

			try
			{
				OffsetCoord current = OffsetCoord.RoffsetFromCube(OffsetCoord.ODD, unit.HexGridItem.coord);
				col = current.col;
				row = current.row;
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}
	}
}
