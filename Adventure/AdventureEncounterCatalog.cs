using System;
using System.Collections.Generic;
using LokrLab.Encounter;
using LokrModAPI;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Curated vanilla combat room names for a Phase 7 quest's <see cref="AdventureQuestModel.Encounter"/> picker.
	/// </summary>
	/// <remarks>
	/// adventure-creator.md Phase 7, 7a schema lock, corrected same day after a real in-game crash.
	/// <c>encounters</c> entries are resolved by <c>LevelRoom.CreateEncounterTemplateDef</c> via
	/// <c>AssetBundleManager.LoadAsset&lt;GameObject&gt;("templates", templateTypeName)</c> -- an
	/// exact-name lookup into the real <c>templates</c> asset bundle, confirmed by reading
	/// <c>LevelRoom.cs</c> directly. A Lab Encounter project's own folder id is not an asset in that
	/// bundle, so offering one here as a valid <c>encounters</c> value produces a guaranteed
	/// <c>NullReferenceException</c> (<c>templateType.GetComponent&lt;TiledMap&gt;()</c> on a null
	/// load) and an infinite loading screen -- confirmed in-game 2026-08-19. Only real vanilla room
	/// names belong in this list.
	///
	/// Putting a Lab Encounter project's own content into a quest's fight still works today, just
	/// not through this field: lock the Encounter project onto an existing vanilla room name
	/// (<c>Template</c> + <c>Locked</c>, the same mechanism vanilla-encounter-edit.md's campaign
	/// override already uses) and point the quest's <see cref="AdventureQuestModel.Encounter"/> at
	/// that same vanilla name -- the quest loads the vanilla room, and the locked Lab project
	/// substitutes its own combatants/decorations once <c>EncounterCampaignOverridePatch</c> fires.
	/// A from-scratch room addressable by a brand-new name (no vanilla room "host") is not
	/// supported by any existing mechanism and is out of scope for 7a.
	/// </remarks>
	internal static class AdventureEncounterCatalog
	{
		/// <summary>The one confirmed vanilla combat room this track has verified end to end (<c>WolfRoad</c>'s own).</summary>
		internal const string WolfRoad = "combat_wolfRoad";

		private static readonly string[] CuratedRooms = { WolfRoad };

		/// <summary>Curated vanilla room names, for tests / diagnostics.</summary>
		internal static IReadOnlyList<string> Curated => CuratedRooms;

		/// <summary>Curated vanilla room names, plus <paramref name="current"/> when set and not already present -- no duplicates.</summary>
		internal static string[] Options(string current)
		{
			List<string> ids = new List<string> { string.Empty };
			AddIfMissing(ids, CuratedRooms);
			if (!string.IsNullOrWhiteSpace(current))
			{
				AddIfMissing(ids, current);
			}

			return ids.ToArray();
		}

		/// <summary>
		/// Every currently-saved Lab Encounter project's folder id -- for
		/// <see cref="AdventureQuestModel.LabEncounterId"/>'s picker only (Phase 7b). Not used for
		/// <see cref="AdventureQuestModel.Encounter"/>/<see cref="Options"/>: that field is resolved
		/// as a real asset-bundle name, and a Lab project's own folder id is never one (confirmed
		/// in-game 2026-08-19 -- see this class's own remarks above).
		/// </summary>
		internal static List<string> LiveLabEncounterIds()
		{
			List<string> ids = new List<string>();
			try
			{
				foreach ((string _, string folder) in ModAPI.Files.EnumerateCategorySubfolders(EncounterLabPaths.Category))
				{
					string id = System.IO.Path.GetFileName(folder.TrimEnd(
						System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
					if (!string.IsNullOrEmpty(id))
					{
						ids.Add(id);
					}
				}
			}
			catch (Exception)
			{
			}

			return ids;
		}

		/// <summary>Live Lab Encounter project ids, plus a leading empty ("none") and <paramref name="current"/> when set and not already present.</summary>
		internal static string[] LabEncounterOptions(string current)
		{
			List<string> ids = new List<string> { string.Empty };
			AddIfMissing(ids, LiveLabEncounterIds());
			if (!string.IsNullOrWhiteSpace(current))
			{
				AddIfMissing(ids, current);
			}

			return ids.ToArray();
		}

		private static void AddIfMissing(List<string> dest, IReadOnlyList<string> source)
		{
			if (source == null)
			{
				return;
			}

			for (int i = 0; i < source.Count; i++)
			{
				AddIfMissing(dest, source[i]);
			}
		}

		private static void AddIfMissing(List<string> dest, string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return;
			}

			for (int i = 0; i < dest.Count; i++)
			{
				if (string.Equals(dest[i], id, StringComparison.Ordinal))
				{
					return;
				}
			}

			dest.Add(id);
		}
	}
}
