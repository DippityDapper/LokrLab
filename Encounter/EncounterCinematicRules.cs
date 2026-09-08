using System;
using System.Collections.Generic;

namespace LokrLab.Encounter
{
	/// <summary>Unity-free cinematic-cue pick and step-tree legality helpers for Encounter Lab.</summary>
	/// <remarks>
	/// Encounter Creator Phase 27. Mirrors <see cref="EncounterMusicRules"/> exactly for trigger-fire
	/// semantics: same-hex overlap uses catalog order (the first still-unfired trigger whose region
	/// contains a GoodSide hex supplies the cinematic id), and every overlapping unfired trigger is
	/// consumed so a second cinematic cannot start on the next tick. This tracking is independent of
	/// <see cref="EncounterMusicRules"/>'s own <c>fired</c> set -- a trigger firing its music cue does
	/// not consume its cinematic cue, and vice versa. Empty cinematic is a no-op (no change).
	/// </remarks>
	internal static class EncounterCinematicRules
	{
		private static readonly System.Text.RegularExpressions.Regex LegalIdPattern =
			new System.Text.RegularExpressions.Regex("^[a-z][a-z0-9_]*$");

		/// <summary>True when <paramref name="cinematicId"/> names a sequence to play (non-empty).</summary>
		internal static bool HasCue(string cinematicId)
		{
			return !string.IsNullOrEmpty(cinematicId);
		}

		/// <summary>Mints <c>cinematic_1</c>, <c>cinematic_2</c>, … that is unused in <paramref name="file"/>.</summary>
		internal static string MintCinematicId(EncounterFileModel file)
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			if (file != null && file.Cinematics != null)
			{
				for (int i = 0; i < file.Cinematics.Count; i++)
				{
					if (file.Cinematics[i] != null && !string.IsNullOrEmpty(file.Cinematics[i].Id))
					{
						used.Add(file.Cinematics[i].Id);
					}
				}
			}

			int n = 1;
			string id;
			do
			{
				id = "cinematic_" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
				n++;
			}
			while (used.Contains(id));

			return id;
		}

		/// <summary>Adds an empty-step sequence with a legal, unused <paramref name="id"/>. False when the id is illegal or already used.</summary>
		internal static bool Add(EncounterFileModel file, string id)
		{
			if (file == null || string.IsNullOrEmpty(id) || !LegalIdPattern.IsMatch(id) || Find(file.Cinematics, id) != null)
			{
				return false;
			}

			if (file.Cinematics == null)
			{
				file.Cinematics = new List<EncounterCinematicModel>();
			}

			file.Cinematics.Add(new EncounterCinematicModel { Id = id });
			return true;
		}

		/// <summary>
		/// Renames a cinematic id and cascades the change onto <see cref="EncounterFileModel.OnStartCinematic"/>,
		/// every pocket's <see cref="EncounterPocketModel.Cinematic"/>, and every trigger's
		/// <see cref="EncounterTriggerModel.Cinematic"/>. False when the row is missing or the new id is illegal / already used.
		/// </summary>
		internal static bool Rename(EncounterFileModel file, string oldId, string newId)
		{
			EncounterCinematicModel model = file != null ? Find(file.Cinematics, oldId) : null;
			if (model == null || string.IsNullOrEmpty(newId) || !LegalIdPattern.IsMatch(newId)
				|| (!string.Equals(oldId, newId, StringComparison.Ordinal) && Find(file.Cinematics, newId) != null))
			{
				return false;
			}

			model.Id = newId;
			if (string.Equals(file.OnStartCinematic, oldId, StringComparison.Ordinal))
			{
				file.OnStartCinematic = newId;
			}

			if (file.Pockets != null)
			{
				for (int i = 0; i < file.Pockets.Count; i++)
				{
					EncounterPocketModel pocket = file.Pockets[i];
					if (pocket != null && string.Equals(pocket.Cinematic, oldId, StringComparison.Ordinal))
					{
						pocket.Cinematic = newId;
					}
				}
			}

			if (file.Triggers != null)
			{
				for (int i = 0; i < file.Triggers.Count; i++)
				{
					EncounterTriggerModel trigger = file.Triggers[i];
					if (trigger != null && string.Equals(trigger.Cinematic, oldId, StringComparison.Ordinal))
					{
						trigger.Cinematic = newId;
					}
				}
			}

			return true;
		}

		/// <summary>Removes a cinematic and clears every reference to it (encounter <c>OnStartCinematic</c>, pocket <c>Cinematic</c>, trigger <c>Cinematic</c>). False when the id is missing.</summary>
		internal static bool Remove(EncounterFileModel file, string id)
		{
			EncounterCinematicModel model = file != null ? Find(file.Cinematics, id) : null;
			if (model == null)
			{
				return false;
			}

			file.Cinematics.Remove(model);
			if (string.Equals(file.OnStartCinematic, id, StringComparison.Ordinal))
			{
				file.OnStartCinematic = string.Empty;
			}

			if (file.Pockets != null)
			{
				for (int i = 0; i < file.Pockets.Count; i++)
				{
					EncounterPocketModel pocket = file.Pockets[i];
					if (pocket != null && string.Equals(pocket.Cinematic, id, StringComparison.Ordinal))
					{
						pocket.Cinematic = string.Empty;
					}
				}
			}

			if (file.Triggers != null)
			{
				for (int i = 0; i < file.Triggers.Count; i++)
				{
					EncounterTriggerModel trigger = file.Triggers[i];
					if (trigger != null && string.Equals(trigger.Cinematic, id, StringComparison.Ordinal))
					{
						trigger.Cinematic = string.Empty;
					}
				}
			}

			return true;
		}

		/// <summary>
		/// First catalog trigger that currently contains a GoodSide hex and still names a cinematic, in
		/// catalog order. Marks every overlapping unfired trigger as fired so a later overlapping
		/// cinematic cannot start on the next tick. Null when nothing new should play.
		/// </summary>
		internal static string Consume(
			IReadOnlyList<EncounterTriggerModel> catalog,
			IReadOnlyDictionary<string, HashSet<EncounterExplorationRules.HexPos>> regions,
			IReadOnlyList<EncounterExplorationRules.HexPos> goodHexes,
			HashSet<string> alreadyFired)
		{
			if (catalog == null || catalog.Count == 0 || regions == null || goodHexes == null
				|| goodHexes.Count == 0 || alreadyFired == null)
			{
				return null;
			}

			string cinematic = null;
			for (int i = 0; i < catalog.Count; i++)
			{
				EncounterTriggerModel trigger = catalog[i];
				if (trigger == null || string.IsNullOrEmpty(trigger.Id) || alreadyFired.Contains(trigger.Id)
					|| EncounterPocketRules.PocketOwnsTrigger(trigger))
				{
					continue;
				}

				HashSet<EncounterExplorationRules.HexPos> region;
				if (!regions.TryGetValue(trigger.Id, out region) || region == null || region.Count == 0)
				{
					continue;
				}

				if (!ContainsAny(region, goodHexes))
				{
					continue;
				}

				alreadyFired.Add(trigger.Id);
				if (cinematic == null && HasCue(trigger.Cinematic))
				{
					cinematic = trigger.Cinematic;
				}
			}

			return cinematic;
		}

		/// <summary>
		/// Looks up <paramref name="id"/> in <paramref name="catalog"/>. Null when missing or the
		/// catalog is empty -- callers must no-op rather than throw on a bad/renamed reference.
		/// </summary>
		internal static EncounterCinematicModel Find(IReadOnlyList<EncounterCinematicModel> catalog, string id)
		{
			if (catalog == null || string.IsNullOrEmpty(id))
			{
				return null;
			}

			for (int i = 0; i < catalog.Count; i++)
			{
				EncounterCinematicModel model = catalog[i];
				if (model != null && string.Equals(model.Id, id, StringComparison.Ordinal))
				{
					return model;
				}
			}

			return null;
		}

		/// <summary>
		/// True when any step in <paramref name="steps"/> (or nested <c>sequence</c>/<c>parallel</c>
		/// children, at any depth) is <see cref="EncounterCinematicStep.KindStartFight"/>.
		/// </summary>
		internal static bool ContainsStartFight(IReadOnlyList<EncounterCinematicStep> steps)
		{
			if (steps == null)
			{
				return false;
			}

			for (int i = 0; i < steps.Count; i++)
			{
				EncounterCinematicStep step = steps[i];
				if (step == null)
				{
					continue;
				}

				if (string.Equals(step.Kind, EncounterCinematicStep.KindStartFight, StringComparison.Ordinal))
				{
					return true;
				}

				if (EncounterCinematicStep.IsGroupKind(step.Kind) && ContainsStartFight(step.Children))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Validates one cinematic for the context it is about to play in. <paramref name="isOnStart"/>
		/// true means it is armed as <see cref="EncounterFileModel.OnStartCinematic"/>; false means a
		/// trigger fired it (or it is being edited outside the OnStart slot). Returns an error, or null
		/// when the sequence is legal for that context. <see cref="EncounterCinematicStep.KindStartFight"/>
		/// is only legal when <paramref name="isOnStart"/> is true -- a trigger cinematic must never
		/// unblock the fight.
		/// </summary>
		internal static string ValidateForContext(EncounterCinematicModel model, bool isOnStart)
		{
			if (model == null)
			{
				return "Cinematic is missing.";
			}

			if (string.IsNullOrEmpty(model.Id))
			{
				return "Cinematic id must be set.";
			}

			if (!isOnStart && ContainsStartFight(model.Steps))
			{
				return "startFight is only legal in the OnStart cinematic.";
			}

			return null;
		}

		private static bool ContainsAny(
			HashSet<EncounterExplorationRules.HexPos> region,
			IReadOnlyList<EncounterExplorationRules.HexPos> goodHexes)
		{
			for (int i = 0; i < goodHexes.Count; i++)
			{
				if (region.Contains(goodHexes[i]))
				{
					return true;
				}
			}

			return false;
		}
	}
}
