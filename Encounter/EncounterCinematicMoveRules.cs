using System;
using System.Collections.Generic;

namespace LokrLab.Encounter
{
	/// <summary>
	/// Unity-free cinematic <c>move</c> math: actor start hex, relative vs absolute destination,
	/// already-there skip, <c>nontrigger</c> mapping, and Setup actor pickers.
	/// </summary>
	/// <remarks>
	/// Encounter Creator Phase 29. Relative <c>dCol</c>/<c>dRow</c> stays the default (Phase 27).
	/// Absolute <c>col</c>/<c>row</c> is the Lab equivalent of vanilla
	/// <c>MoveCinematicUnit(cinematicId, posId)</c> — a board hex instead of a prefab Transform.
	/// <see cref="TriggerId"/> is the unit that woke the pocket (aggro, trigger hex, or hit);
	/// Setup cannot know that hex, so a relative trigger move has no preview.
	/// <see cref="NonTriggerPrefix"/> addresses the other live party members so a parallel block
	/// can park <c>hero:1-4</c> and still send the unknown starter somewhere else.
	/// Vanilla <c>MoveCinematicUnitF</c> snaps an occupied dest to a neighbor, so
	/// <see cref="DestIsCurrent"/> must skip the walk when the actor is already on the dest hex.
	/// </remarks>
	internal static class EncounterCinematicMoveRules
	{
		/// <summary>Actor id prefix for a 1-based index into the live party / authored spawn points.</summary>
		internal const string HeroPrefix = "hero:";

		/// <summary>Actor id prefix for a vanilla cinematic-id tag.</summary>
		internal const string CinematicPrefix = "cinematic:";

		/// <summary>Actor id prefix for a Lab combatant row id.</summary>
		internal const string CombatantPrefix = "combatant:";

		/// <summary>Actor id for the GoodSide unit that started this fight (pocket wake).</summary>
		internal const string TriggerId = "trigger";

		/// <summary>Actor id prefix for the Nth live party member that is not the trigger unit.</summary>
		internal const string NonTriggerPrefix = "nontrigger:";

		/// <summary>Hero picker slots (vanilla party size).</summary>
		internal const int HeroSlotCount = 4;

		/// <summary>Other-hero picker slots (party minus the trigger).</summary>
		internal const int NonTriggerSlotCount = 3;

		/// <summary>Actor kind with no id (empty Actor field).</summary>
		internal const string ActorKindNone = "";

		/// <summary>Actor kind for <see cref="HeroPrefix"/>.</summary>
		internal const string ActorKindHero = "hero";

		/// <summary>Actor kind for <see cref="CombatantPrefix"/>.</summary>
		internal const string ActorKindCombatant = "combatant";

		/// <summary>Actor kind for <see cref="CinematicPrefix"/>.</summary>
		internal const string ActorKindCinematic = "cinematic";

		/// <summary>Actor kind for <see cref="TriggerId"/>.</summary>
		internal const string ActorKindTrigger = "trigger";

		/// <summary>Actor kind for <see cref="NonTriggerPrefix"/>.</summary>
		internal const string ActorKindNonTrigger = "nontrigger";

		/// <summary>One Setup picker row: display label plus stored kind or value.</summary>
		internal readonly struct ActorChoice
		{
			/// <summary>Dropdown caption.</summary>
			internal readonly string Label;

			/// <summary>Stored kind token or value suffix.</summary>
			internal readonly string Value;

			/// <summary>Binds a dropdown row.</summary>
			internal ActorChoice(string label, string value)
			{
				Label = label ?? string.Empty;
				Value = value ?? string.Empty;
			}
		}

		/// <summary>One authored <c>move</c> step's Setup preview: optional start hex plus destination.</summary>
		internal readonly struct MovePreview
		{
			/// <summary>The step's actor id, for labels.</summary>
			internal readonly string Actor;

			/// <summary>True when the actor has an authored start hex (combatant / spawn / cinematic tag).</summary>
			internal readonly bool HasStart;

			/// <summary>Start column in live OffsetCoord space. Meaningful only when <see cref="HasStart"/> is true.</summary>
			internal readonly int StartCol;

			/// <summary>Start row in live OffsetCoord space. Meaningful only when <see cref="HasStart"/> is true.</summary>
			internal readonly int StartRow;

			/// <summary>Destination column in live OffsetCoord space.</summary>
			internal readonly int DestCol;

			/// <summary>Destination row in live OffsetCoord space.</summary>
			internal readonly int DestRow;

			/// <summary>True when this step uses an absolute board hex rather than a self-relative delta.</summary>
			internal readonly bool Absolute;

			/// <summary>Fills one preview row from already-resolved start/dest hexes.</summary>
			internal MovePreview(
				string actor,
				bool hasStart,
				int startCol,
				int startRow,
				int destCol,
				int destRow,
				bool absolute)
			{
				Actor = actor ?? string.Empty;
				HasStart = hasStart;
				StartCol = startCol;
				StartRow = startRow;
				DestCol = destCol;
				DestRow = destRow;
				Absolute = absolute;
			}
		}

		/// <summary>True when <paramref name="actorId"/> is the pocket-wake starter token.</summary>
		internal static bool IsTrigger(string actorId)
		{
			return string.Equals(actorId, TriggerId, StringComparison.Ordinal);
		}

		/// <summary>True when <paramref name="actorId"/> is <c>nontrigger:N</c>.</summary>
		internal static bool IsNonTrigger(string actorId)
		{
			return !string.IsNullOrEmpty(actorId)
				&& actorId.StartsWith(NonTriggerPrefix, StringComparison.Ordinal);
		}

		/// <summary>
		/// True when a <c>move</c> dest is the actor's current hex: relative <c>0,0</c>, or an
		/// absolute col/row that matches the live OffsetCoord. Vanilla
		/// <c>MoveCinematicUnitF</c> treats an occupied dest as impassable and snaps to a neighbor,
		/// so already-there must skip the walk entirely.
		/// </summary>
		internal static bool DestIsCurrent(
			bool absolute,
			int dCol,
			int dRow,
			int destCol,
			int destRow,
			int currentCol,
			int currentRow)
		{
			if (absolute)
			{
				return destCol == currentCol && destRow == currentRow;
			}

			return dCol == 0 && dRow == 0;
		}

		/// <summary>
		/// Maps <c>nontrigger:N</c> onto a 1-based <c>hero:</c> index by skipping
		/// <paramref name="triggerIndex1Based"/> in a party of <paramref name="teamCount"/>.
		/// False when N is past the remaining heroes.
		/// </summary>
		internal static bool TryMapNonTrigger(int teamCount, int triggerIndex1Based, int n, out int heroIndex1Based)
		{
			heroIndex1Based = 0;
			if (n < 1 || teamCount < 1)
			{
				return false;
			}

			int seen = 0;
			for (int i = 1; i <= teamCount; i++)
			{
				if (i == triggerIndex1Based)
				{
					continue;
				}

				seen++;
				if (seen == n)
				{
					heroIndex1Based = i;
					return true;
				}
			}

			return false;
		}

		/// <summary>Splits an actor id into Setup picker kind plus value suffix.</summary>
		internal static void SplitActor(string actorId, out string kind, out string value)
		{
			kind = ActorKindNone;
			value = string.Empty;
			if (string.IsNullOrEmpty(actorId))
			{
				return;
			}

			if (IsTrigger(actorId))
			{
				kind = ActorKindTrigger;
				return;
			}

			if (actorId.StartsWith(HeroPrefix, StringComparison.Ordinal))
			{
				kind = ActorKindHero;
				value = actorId.Substring(HeroPrefix.Length);
				return;
			}

			if (actorId.StartsWith(NonTriggerPrefix, StringComparison.Ordinal))
			{
				kind = ActorKindNonTrigger;
				value = actorId.Substring(NonTriggerPrefix.Length);
				return;
			}

			if (actorId.StartsWith(CombatantPrefix, StringComparison.Ordinal))
			{
				kind = ActorKindCombatant;
				value = actorId.Substring(CombatantPrefix.Length);
				return;
			}

			if (actorId.StartsWith(CinematicPrefix, StringComparison.Ordinal))
			{
				kind = ActorKindCinematic;
				value = actorId.Substring(CinematicPrefix.Length);
				return;
			}

			kind = ActorKindCinematic;
			value = actorId;
		}

		/// <summary>Builds an actor id from a Setup picker kind plus value suffix.</summary>
		internal static string JoinActor(string kind, string value)
		{
			if (string.Equals(kind, ActorKindTrigger, StringComparison.Ordinal))
			{
				return TriggerId;
			}

			if (string.Equals(kind, ActorKindHero, StringComparison.Ordinal))
			{
				return HeroPrefix + (value ?? string.Empty);
			}

			if (string.Equals(kind, ActorKindNonTrigger, StringComparison.Ordinal))
			{
				return NonTriggerPrefix + (value ?? string.Empty);
			}

			if (string.Equals(kind, ActorKindCombatant, StringComparison.Ordinal))
			{
				return CombatantPrefix + (value ?? string.Empty);
			}

			if (string.Equals(kind, ActorKindCinematic, StringComparison.Ordinal))
			{
				return CinematicPrefix + (value ?? string.Empty);
			}

			return string.Empty;
		}

		/// <summary>True when this kind needs a second dropdown (hero index, combatant id, tag, or other-hero index).</summary>
		internal static bool KindNeedsValue(string kind)
		{
			return string.Equals(kind, ActorKindHero, StringComparison.Ordinal)
				|| string.Equals(kind, ActorKindCombatant, StringComparison.Ordinal)
				|| string.Equals(kind, ActorKindCinematic, StringComparison.Ordinal)
				|| string.Equals(kind, ActorKindNonTrigger, StringComparison.Ordinal);
		}

		/// <summary>Kind dropdown rows in Setup order.</summary>
		internal static List<ActorChoice> KindChoices()
		{
			return new List<ActorChoice>
			{
				new ActorChoice("(none)", ActorKindNone),
				new ActorChoice("Hero", ActorKindHero),
				new ActorChoice("Combatant", ActorKindCombatant),
				new ActorChoice("Cinematic tag", ActorKindCinematic),
				new ActorChoice("Trigger", ActorKindTrigger),
				new ActorChoice("Other heroes", ActorKindNonTrigger)
			};
		}

		/// <summary>Value dropdown rows for <paramref name="kind"/>, always including <paramref name="currentValue"/> when set.</summary>
		internal static List<ActorChoice> ValueChoices(EncounterFileModel file, string kind, string currentValue)
		{
			List<ActorChoice> list = new List<ActorChoice>();
			if (string.Equals(kind, ActorKindHero, StringComparison.Ordinal))
			{
				for (int i = 1; i <= HeroSlotCount; i++)
				{
					string n = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
					list.Add(new ActorChoice("Hero " + n, n));
				}
			}
			else if (string.Equals(kind, ActorKindNonTrigger, StringComparison.Ordinal))
			{
				for (int i = 1; i <= NonTriggerSlotCount; i++)
				{
					string n = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
					list.Add(new ActorChoice("Other hero " + n, n));
				}
			}
			else if (string.Equals(kind, ActorKindCombatant, StringComparison.Ordinal))
			{
				AddCombatantChoices(file, list);
			}
			else if (string.Equals(kind, ActorKindCinematic, StringComparison.Ordinal))
			{
				AddCinematicTagChoices(file, list);
			}

			EnsureCurrentValue(list, currentValue);
			if (KindNeedsValue(kind) && list.Count == 0)
			{
				list.Add(new ActorChoice("(none)", string.Empty));
			}

			return list;
		}

		/// <summary>First value for a newly picked kind, or empty when the kind has none.</summary>
		internal static string DefaultValue(EncounterFileModel file, string kind)
		{
			List<ActorChoice> choices = ValueChoices(file, kind, string.Empty);
			return choices.Count > 0 ? choices[0].Value : string.Empty;
		}

		/// <summary>Index of <paramref name="value"/> in <paramref name="choices"/>, or 0 when missing.</summary>
		internal static int IndexOfChoice(List<ActorChoice> choices, string value)
		{
			if (choices == null)
			{
				return 0;
			}

			string match = value ?? string.Empty;
			for (int i = 0; i < choices.Count; i++)
			{
				if (string.Equals(choices[i].Value, match, StringComparison.Ordinal))
				{
					return i;
				}
			}

			return 0;
		}

		/// <summary>
		/// Destination hex for <paramref name="step"/> when it is a <c>move</c>. False when the step
		/// is not a move, or a relative move whose actor has no authored start hex.
		/// </summary>
		internal static bool TryPreview(EncounterFileModel file, EncounterCinematicStep step, out MovePreview preview)
		{
			preview = default;
			if (step == null || !string.Equals(step.Kind, EncounterCinematicStep.KindMove, StringComparison.Ordinal))
			{
				return false;
			}

			bool hasStart = TryStartHex(file, step.Actor, out int startCol, out int startRow);
			if (step.Absolute)
			{
				preview = new MovePreview(
					step.Actor, hasStart, startCol, startRow, step.Col, step.Row, absolute: true);
				return true;
			}

			if (!hasStart)
			{
				return false;
			}

			preview = new MovePreview(
				step.Actor,
				true,
				startCol,
				startRow,
				startCol + step.DCol,
				startRow + step.DRow,
				absolute: false);
			return true;
		}

		/// <summary>Every previewable <c>move</c> in <paramref name="cinematic"/>, walking nested groups.</summary>
		internal static List<MovePreview> CollectMoves(EncounterFileModel file, EncounterCinematicModel cinematic)
		{
			List<MovePreview> list = new List<MovePreview>();
			if (cinematic == null)
			{
				return list;
			}

			CollectMoves(file, cinematic.Steps, list);
			return list;
		}

		/// <summary>
		/// Authored start hex for <paramref name="actorId"/>: <c>combatant:&lt;id&gt;</c> row,
		/// <c>hero:N</c> as the Nth placed spawn point, or <c>cinematic:&lt;id&gt;</c> as the first
		/// combatant carrying that tag. False for <see cref="TriggerId"/>,
		/// <see cref="NonTriggerPrefix"/>, and any miss.
		/// </summary>
		internal static bool TryStartHex(EncounterFileModel file, string actorId, out int col, out int row)
		{
			col = 0;
			row = 0;
			if (file == null || file.Combatants == null || string.IsNullOrEmpty(actorId)
				|| IsTrigger(actorId) || IsNonTrigger(actorId))
			{
				return false;
			}

			if (actorId.StartsWith(CombatantPrefix, StringComparison.Ordinal))
			{
				return TryCombatantHex(file, actorId.Substring(CombatantPrefix.Length), out col, out row);
			}

			if (actorId.StartsWith(HeroPrefix, StringComparison.Ordinal))
			{
				int index;
				if (!int.TryParse(actorId.Substring(HeroPrefix.Length), out index) || index < 1)
				{
					return false;
				}

				int n = 0;
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant == null
						|| !string.Equals(combatant.Source, EncounterFileModel.SourceSpawn, StringComparison.Ordinal)
						|| !EncounterPlacementRules.HasPlacement(combatant))
					{
						continue;
					}

					n++;
					if (n == index)
					{
						col = combatant.Col.Value;
						row = combatant.Row.Value;
						return true;
					}
				}

				return false;
			}

			if (actorId.StartsWith(CinematicPrefix, StringComparison.Ordinal))
			{
				string tag = actorId.Substring(CinematicPrefix.Length);
				if (string.IsNullOrEmpty(tag))
				{
					return false;
				}

				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant == null || !CarriesCinematicTag(combatant, tag)
						|| !EncounterPlacementRules.HasPlacement(combatant))
					{
						continue;
					}

					col = combatant.Col.Value;
					row = combatant.Row.Value;
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Switches <paramref name="step"/> to absolute: destination becomes the current relative
		/// dest when the actor has a start hex, otherwise the existing <see cref="EncounterCinematicStep.Col"/>/
		/// <see cref="EncounterCinematicStep.Row"/>.
		/// </summary>
		internal static void ApplyAbsolute(EncounterFileModel file, EncounterCinematicStep step)
		{
			if (step == null)
			{
				return;
			}

			if (TryStartHex(file, step.Actor, out int startCol, out int startRow) && !step.Absolute)
			{
				step.Col = startCol + step.DCol;
				step.Row = startRow + step.DRow;
			}

			step.Absolute = true;
		}

		/// <summary>
		/// Switches <paramref name="step"/> to relative: delta becomes dest minus start when both
		/// are known, otherwise the existing <see cref="EncounterCinematicStep.DCol"/>/
		/// <see cref="EncounterCinematicStep.DRow"/>.
		/// </summary>
		internal static void ApplyRelative(EncounterFileModel file, EncounterCinematicStep step)
		{
			if (step == null)
			{
				return;
			}

			if (step.Absolute && TryStartHex(file, step.Actor, out int startCol, out int startRow))
			{
				step.DCol = step.Col - startCol;
				step.DRow = step.Row - startRow;
			}

			step.Absolute = false;
		}

		private static void CollectMoves(
			EncounterFileModel file,
			List<EncounterCinematicStep> steps,
			List<MovePreview> dest)
		{
			if (steps == null)
			{
				return;
			}

			for (int i = 0; i < steps.Count; i++)
			{
				EncounterCinematicStep step = steps[i];
				if (step == null)
				{
					continue;
				}

				MovePreview preview;
				if (TryPreview(file, step, out preview))
				{
					dest.Add(preview);
				}

				if (EncounterCinematicStep.IsGroupKind(step.Kind))
				{
					CollectMoves(file, step.Children, dest);
				}
			}
		}

		private static bool TryCombatantHex(EncounterFileModel file, string rowId, out int col, out int row)
		{
			col = 0;
			row = 0;
			if (string.IsNullOrEmpty(rowId))
			{
				return false;
			}

			for (int i = 0; i < file.Combatants.Count; i++)
			{
				EncounterCombatantModel combatant = file.Combatants[i];
				if (combatant == null || !string.Equals(combatant.Id, rowId, StringComparison.Ordinal)
					|| !EncounterPlacementRules.HasPlacement(combatant))
				{
					continue;
				}

				col = combatant.Col.Value;
				row = combatant.Row.Value;
				return true;
			}

			return false;
		}

		private static bool CarriesCinematicTag(EncounterCombatantModel combatant, string tag)
		{
			if (string.Equals(combatant.CinematicId, tag, StringComparison.Ordinal))
			{
				return true;
			}

			if (string.IsNullOrEmpty(combatant.CinematicIds))
			{
				return false;
			}

			string[] parts = combatant.CinematicIds.Split(new[] { '|', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < parts.Length; i++)
			{
				if (string.Equals(parts[i].Trim(), tag, StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		private static void AddCombatantChoices(EncounterFileModel file, List<ActorChoice> list)
		{
			if (file == null || file.Combatants == null)
			{
				return;
			}

			for (int i = 0; i < file.Combatants.Count; i++)
			{
				EncounterCombatantModel combatant = file.Combatants[i];
				if (combatant == null || string.IsNullOrEmpty(combatant.Id)
					|| string.Equals(combatant.Source, EncounterFileModel.SourceSpawn, StringComparison.Ordinal))
				{
					continue;
				}

				string extra = !string.IsNullOrEmpty(combatant.UnitId) ? combatant.UnitId : combatant.ProjectId;
				string label = string.IsNullOrEmpty(extra) || string.Equals(extra, combatant.Id, StringComparison.Ordinal)
					? combatant.Id
					: combatant.Id + " (" + extra + ")";
				list.Add(new ActorChoice(label, combatant.Id));
			}
		}

		private static void AddCinematicTagChoices(EncounterFileModel file, List<ActorChoice> list)
		{
			if (file == null)
			{
				return;
			}

			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant != null)
					{
						AddTags(combatant.CinematicId, combatant.CinematicIds, seen, list);
					}
				}
			}

			if (file.Decorations != null)
			{
				for (int i = 0; i < file.Decorations.Count; i++)
				{
					EncounterDecorationModel decoration = file.Decorations[i];
					if (decoration != null)
					{
						AddTags(decoration.CinematicId, decoration.CinematicIds, seen, list);
					}
				}
			}

			if (file.Props != null)
			{
				for (int i = 0; i < file.Props.Count; i++)
				{
					EncounterPropModel prop = file.Props[i];
					if (prop != null)
					{
						AddTags(prop.CinematicId, prop.CinematicIds, seen, list);
					}
				}
			}
		}

		private static void AddTags(string cinematicId, string cinematicIds, HashSet<string> seen, List<ActorChoice> list)
		{
			AddOneTag(cinematicId, seen, list);
			if (string.IsNullOrEmpty(cinematicIds))
			{
				return;
			}

			string[] parts = cinematicIds.Split(new[] { '|', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < parts.Length; i++)
			{
				AddOneTag(parts[i].Trim(), seen, list);
			}
		}

		private static void AddOneTag(string tag, HashSet<string> seen, List<ActorChoice> list)
		{
			if (string.IsNullOrEmpty(tag) || !seen.Add(tag))
			{
				return;
			}

			list.Add(new ActorChoice(tag, tag));
		}

		private static void EnsureCurrentValue(List<ActorChoice> list, string currentValue)
		{
			if (list == null || string.IsNullOrEmpty(currentValue))
			{
				return;
			}

			for (int i = 0; i < list.Count; i++)
			{
				if (string.Equals(list[i].Value, currentValue, StringComparison.Ordinal))
				{
					return;
				}
			}

			list.Insert(0, new ActorChoice(currentValue, currentValue));
		}
	}
}
