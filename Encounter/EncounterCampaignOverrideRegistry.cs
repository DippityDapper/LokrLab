using System;
using LokrModAPI;

namespace LokrLab.Encounter
{
	/// <summary>Looks up which Lab Encounter project, if any, has locked itself onto a vanilla template name for a real campaign fight.</summary>
	/// <remarks>
	/// docs/roadmaps/started/vanilla-encounter-edit.md Phase 5. Deliberately uncached -- every
	/// lookup rescans EncounterLabPaths.Category fresh from disk. InitializeEncounter only fires
	/// once per room load (not per frame), so the cost is a handful of small JSON reads, not a
	/// hot-path concern. This sidesteps the stale-in-memory-registry class of bug the Character
	/// track hit on delete (see
	/// docs/issues/resolved/character-close-lab-crash-after-deleting-open-project.md) without
	/// needing ProjectTypeRegistration.OnDeleted wiring: deleting or unlocking a Lab folder takes
	/// effect on the very next fight load, no extra hook required.
	/// </remarks>
	internal static class EncounterCampaignOverrideRegistry
	{
		/// <summary>True and populates <paramref name="file"/>/<paramref name="folder"/> when a locked project claims <paramref name="templateName"/>. Case-insensitive; last-scanned wins on a collision (logged).</summary>
		internal static bool TryGetClaim(string templateName, out EncounterFileModel file, out string folder)
		{
			file = null;
			folder = null;
			if (string.IsNullOrEmpty(templateName))
			{
				return false;
			}

			string wanted = templateName.Trim().ToLowerInvariant();
			foreach ((string _, string itemFolder) in ModAPI.Files.EnumerateCategorySubfolders(EncounterLabPaths.Category))
			{
				EncounterFileModel candidate = EncounterFileModel.LoadOrEmpty(itemFolder);
				if (candidate == null || !candidate.Locked)
				{
					continue;
				}

				string candidateTemplate = (candidate.Template ?? string.Empty).Trim().ToLowerInvariant();
				if (!string.Equals(candidateTemplate, wanted, StringComparison.Ordinal))
				{
					continue;
				}

				if (folder != null)
				{
					LokrLabPlugin.Log.LogWarning("EncounterCampaignOverrideRegistry: '" + wanted
						+ "' is locked by more than one Lab project ('" + folder + "' and '" + itemFolder
						+ "'); the last one scanned wins.");
				}

				folder = itemFolder;
				file = candidate;
			}

			return file != null;
		}
	}
}
