using System;
using System.Collections.Generic;

namespace LokrLab.Encounter
{
	/// <summary>Unity-free pocket catalog: first-class wake groups with music / cinematic start cues.</summary>
	/// <remarks>
	/// Encounter Creator Phase 28. Combatants and triggers hook onto a pocket id. Waking the
	/// pocket (aggro, trigger hex, or a hit on a parked member) plays the pocket's own cues.
	/// v24 trigger music/cinematic is copied onto the pocket by EnsureFromLegacy, then stripped.
	/// See docs/issues/resolved/encounter-pocket-aggro-skips-trigger-music.md.
	/// </remarks>
	internal static class EncounterPocketRules
	{
		private static readonly System.Text.RegularExpressions.Regex LegalIdPattern =
			new System.Text.RegularExpressions.Regex("^[a-z][a-z0-9_]*$");

		/// <summary>Catalog row for this id, or null.</summary>
		internal static EncounterPocketModel Find(EncounterFileModel file, string id)
		{
			if (file == null || file.Pockets == null || string.IsNullOrEmpty(id))
			{
				return null;
			}

			for (int i = 0; i < file.Pockets.Count; i++)
			{
				EncounterPocketModel pocket = file.Pockets[i];
				if (pocket != null && string.Equals(pocket.Id, id, StringComparison.Ordinal))
				{
					return pocket;
				}
			}

			return null;
		}

		/// <summary>Adds a catalog row. False when the id is illegal or already used.</summary>
		internal static bool Add(EncounterFileModel file, string id)
		{
			if (file == null || string.IsNullOrEmpty(id) || !LegalIdPattern.IsMatch(id) || Find(file, id) != null)
			{
				return false;
			}

			if (file.Pockets == null)
			{
				file.Pockets = new List<EncounterPocketModel>();
			}

			file.Pockets.Add(new EncounterPocketModel { Id = id });
			return true;
		}

		/// <summary>
		/// Renames a pocket id and cascades the change onto every combatant's <c>Pocket</c> and
		/// every trigger's <c>PocketKey</c>. False when the row is missing or the new id is illegal / already used.
		/// </summary>
		internal static bool Rename(EncounterFileModel file, string oldId, string newId)
		{
			EncounterPocketModel pocket = Find(file, oldId);
			if (pocket == null || string.IsNullOrEmpty(newId) || !LegalIdPattern.IsMatch(newId)
				|| (!string.Equals(oldId, newId, StringComparison.Ordinal) && Find(file, newId) != null))
			{
				return false;
			}

			pocket.Id = newId;
			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant != null && string.Equals(combatant.Pocket, oldId, StringComparison.Ordinal))
					{
						combatant.Pocket = newId;
					}
				}
			}

			if (file.Triggers != null)
			{
				for (int i = 0; i < file.Triggers.Count; i++)
				{
					EncounterTriggerModel trigger = file.Triggers[i];
					if (trigger != null && string.Equals(trigger.PocketKey, oldId, StringComparison.Ordinal))
					{
						trigger.PocketKey = newId;
					}
				}
			}

			return true;
		}

		/// <summary>Removes the catalog row and clears every combatant / trigger reference to it. False when the id is missing.</summary>
		internal static bool Remove(EncounterFileModel file, string id)
		{
			EncounterPocketModel pocket = Find(file, id);
			if (pocket == null)
			{
				return false;
			}

			file.Pockets.Remove(pocket);
			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant != null && string.Equals(combatant.Pocket, id, StringComparison.Ordinal))
					{
						combatant.Pocket = string.Empty;
					}
				}
			}

			if (file.Triggers != null)
			{
				for (int i = 0; i < file.Triggers.Count; i++)
				{
					EncounterTriggerModel trigger = file.Triggers[i];
					if (trigger != null && string.Equals(trigger.PocketKey, id, StringComparison.Ordinal))
					{
						trigger.PocketKey = string.Empty;
					}
				}
			}

			return true;
		}

		/// <summary>Every catalog id, in authored order.</summary>
		internal static List<string> CatalogIds(EncounterFileModel file)
		{
			List<string> ids = new List<string>();
			if (file == null || file.Pockets == null)
			{
				return ids;
			}

			for (int i = 0; i < file.Pockets.Count; i++)
			{
				EncounterPocketModel pocket = file.Pockets[i];
				if (pocket != null && !string.IsNullOrEmpty(pocket.Id))
				{
					ids.Add(pocket.Id);
				}
			}

			return ids;
		}

		/// <summary>Mints <c>pocket_1</c>, <c>pocket_2</c>, … that is unused in the catalog.</summary>
		internal static string MintId(EncounterFileModel file)
		{
			HashSet<string> used = new HashSet<string>(CatalogIds(file), StringComparer.Ordinal);
			int n = 1;
			string id;
			do
			{
				id = "pocket_" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
				n++;
			}
			while (used.Contains(id));

			return id;
		}

		/// <summary>
		/// Music to play when this pocket wakes. Null when the pocket has no cue. Trigger fields
		/// are not read; v24 trigger music is copied onto the pocket by <see cref="EnsureFromLegacy"/>.
		/// </summary>
		internal static string MusicCue(EncounterFileModel file, string pocketKey)
		{
			if (string.IsNullOrEmpty(pocketKey))
			{
				return null;
			}

			EncounterPocketModel pocket = Find(file, pocketKey);
			if (pocket != null && EncounterMusicRules.HasCue(pocket.Music))
			{
				return pocket.Music;
			}

			return null;
		}

		/// <summary>
		/// Cinematic to play when this pocket wakes. Null when the pocket has no cue. Trigger fields
		/// are not read; v24 trigger cinematics are copied onto the pocket by <see cref="EnsureFromLegacy"/>.
		/// </summary>
		internal static string CinematicCue(EncounterFileModel file, string pocketKey)
		{
			if (string.IsNullOrEmpty(pocketKey))
			{
				return null;
			}

			EncounterPocketModel pocket = Find(file, pocketKey);
			if (pocket != null && EncounterCinematicRules.HasCue(pocket.Cinematic))
			{
				return pocket.Cinematic;
			}

			return null;
		}

		/// <summary>Marks every trigger that names <paramref name="pocketKey"/> as fired so hex-walk Consume cannot play the same cue twice.</summary>
		internal static void MarkTriggersFired(
			IReadOnlyList<EncounterTriggerModel> catalog,
			string pocketKey,
			HashSet<string> alreadyFired)
		{
			if (catalog == null || string.IsNullOrEmpty(pocketKey) || alreadyFired == null)
			{
				return;
			}

			for (int i = 0; i < catalog.Count; i++)
			{
				EncounterTriggerModel trigger = catalog[i];
				if (trigger != null && !string.IsNullOrEmpty(trigger.Id)
					&& string.Equals(trigger.PocketKey, pocketKey, StringComparison.Ordinal))
				{
					alreadyFired.Add(trigger.Id);
				}
			}
		}

		/// <summary>
		/// True when hex-walk Consume should ignore this trigger because a pocket owns its start
		/// cues. Pocket-key triggers fire through <see cref="EncounterExploration"/> wake, not
		/// through a second music/cinematic Consume.
		/// </summary>
		internal static bool PocketOwnsTrigger(EncounterTriggerModel trigger)
		{
			return trigger != null && !string.IsNullOrEmpty(trigger.PocketKey);
		}

		/// <summary>
		/// Ensures a pocket catalog row exists for every combatant <c>Pocket</c> and trigger
		/// <c>PocketKey</c>, copies leftover trigger music/cinematic onto empty pocket fields,
		/// then clears those trigger fields. Music and cinematic live on the pocket.
		/// </summary>
		internal static void EnsureFromLegacy(EncounterFileModel file)
		{
			if (file == null)
			{
				return;
			}

			if (file.Pockets == null)
			{
				file.Pockets = new List<EncounterPocketModel>();
			}

			HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant != null && !string.IsNullOrEmpty(combatant.Pocket))
					{
						keys.Add(combatant.Pocket);
					}
				}
			}

			if (file.Triggers != null)
			{
				for (int i = 0; i < file.Triggers.Count; i++)
				{
					EncounterTriggerModel trigger = file.Triggers[i];
					if (trigger != null && !string.IsNullOrEmpty(trigger.PocketKey))
					{
						keys.Add(trigger.PocketKey);
					}
				}
			}

			foreach (string key in keys)
			{
				if (!LegalIdPattern.IsMatch(key))
				{
					continue;
				}

				EncounterPocketModel pocket = Find(file, key);
				if (pocket == null)
				{
					pocket = new EncounterPocketModel { Id = key };
					file.Pockets.Add(pocket);
				}

				if (!EncounterMusicRules.HasCue(pocket.Music))
				{
					string music = FirstTriggerField(file, key, music: true);
					if (music != null)
					{
						pocket.Music = music;
					}
				}

				if (!EncounterCinematicRules.HasCue(pocket.Cinematic))
				{
					string cinematic = FirstTriggerField(file, key, music: false);
					if (cinematic != null)
					{
						pocket.Cinematic = cinematic;
					}
				}
			}

			if (file.Triggers == null)
			{
				return;
			}

			for (int i = 0; i < file.Triggers.Count; i++)
			{
				EncounterTriggerModel trigger = file.Triggers[i];
				if (trigger == null)
				{
					continue;
				}

				trigger.Music = string.Empty;
				trigger.Cinematic = string.Empty;
			}
		}

		private static string FirstTriggerField(EncounterFileModel file, string pocketKey, bool music)
		{
			if (file == null || file.Triggers == null)
			{
				return null;
			}

			for (int i = 0; i < file.Triggers.Count; i++)
			{
				EncounterTriggerModel trigger = file.Triggers[i];
				if (trigger == null || !string.Equals(trigger.PocketKey, pocketKey, StringComparison.Ordinal))
				{
					continue;
				}

				if (music)
				{
					if (EncounterMusicRules.HasCue(trigger.Music))
					{
						return trigger.Music;
					}
				}
				else if (EncounterCinematicRules.HasCue(trigger.Cinematic))
				{
					return trigger.Cinematic;
				}
			}

			return null;
		}
	}
}
