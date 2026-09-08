using System.Collections.Generic;
using System.IO;
using LokrModAPI;

namespace LokrLab.Adventure
{
	/// <summary>Scans every saved Adventure Lab project for the two campaign-injection Harmony patches.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 1c / 3b. Deliberately uncached, same choice
	/// as <see cref="LokrLab.Encounter.EncounterCampaignOverrideRegistry"/> and for the same reason:
	/// both injection sites fire once per game session (<c>MapQuestAssignerPerNodeList</c>'s
	/// constructor, <c>AdventureManager.Init()</c>), not per frame, so a fresh disk scan is cheap and
	/// sidesteps a stale in-memory registry surviving a Lab delete.
	///
	/// A project with no <c>mapPrefab</c> is skipped -- Setup always sets one to a valid default
	/// (<see cref="AdventureMapPrefabRules.Forest"/>) so this only excludes a hand-edited or
	/// otherwise corrupt <c>adventure.json</c>, not a normal in-progress project.
	/// </remarks>
	internal static class AdventureCampaignRegistry
	{
		/// <summary>One scanned adventure: its Lab folder id (used as the vanilla adventure id), on-disk folder, and payload.</summary>
		internal readonly struct Entry
		{
			/// <summary>Lab folder name; also the vanilla adventure id.</summary>
			internal readonly string Id;

			/// <summary>Absolute project folder, used to resolve authored backdrop files.</summary>
			internal readonly string Folder;

			/// <summary>Parsed <c>adventure.json</c>.</summary>
			internal readonly AdventureFileModel File;

			/// <summary>Builds one scanned adventure entry.</summary>
			internal Entry(string id, string folder, AdventureFileModel file)
			{
				Id = id;
				Folder = folder;
				File = file;
			}
		}

		/// <summary>Every playable Adventure Lab project on disk right now.</summary>
		internal static List<Entry> ScanAll()
		{
			List<Entry> entries = new List<Entry>();
			foreach ((string _, string folder) in ModAPI.Files.EnumerateCategorySubfolders(AdventureLabPaths.Category))
			{
				AdventureFileModel file = AdventureFileModel.LoadOrEmpty(folder);
				if (file == null || string.IsNullOrEmpty(file.MapPrefab))
				{
					continue;
				}

				string id = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}

				entries.Add(new Entry(id, folder, file));
			}

			return entries;
		}

		/// <summary>Looks up one scanned adventure by id. False when no Lab project on disk has that id.</summary>
		internal static bool TryFind(string id, out Entry entry)
		{
			if (!string.IsNullOrEmpty(id))
			{
				foreach (Entry candidate in ScanAll())
				{
					if (string.Equals(candidate.Id, id, System.StringComparison.Ordinal))
					{
						entry = candidate;
						return true;
					}
				}
			}

			entry = default;
			return false;
		}
	}
}
