using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>Curated vanilla <c>MapQuestDefinition</c> ids for Setup assignment pickers.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 2 lock: v1 references vanilla quest
	/// ids only. The in-game inspector unions this list with
	/// <see cref="AdventureQuestCatalogLive"/> so a full boot sees every loaded definition,
	/// not just the documented handful here.
	/// </remarks>
	internal static class AdventureQuestCatalog
	{
		/// <summary>Vanilla no-op leftover quest. Create-sheet / fallback default.</summary>
		internal const string RlDefault = AdventureFileModel.RlDefaultQuest;

		/// <summary>Travel-path placeholder that cannot roll an emergent interrupt.</summary>
		internal const string RlDefaultNoInterrupt = "rlDefaultNoInterrupt";

		/// <summary>Forest start cinematic. Overrides guild / inventory when used as a start quest.</summary>
		internal const string IntroForest = "IntroForest";

		/// <summary>Forest boss. Vanilla forces this on the <c>boss</c> node.</summary>
		internal const string KrumThrone = "KrumThrone";

		/// <summary>Typical pooled combat quest (encounters + variant roll + rewards).</summary>
		internal const string WolfRoad = "WolfRoad";

		/// <summary>Travel / leftover ids shown under every Kind filter.</summary>
		internal static readonly string[] Travel =
		{
			RlDefault,
			RlDefaultNoInterrupt
		};

		/// <summary>Documented Combat-kind vanilla ids.</summary>
		internal static readonly string[] Combat =
		{
			WolfRoad
		};

		/// <summary>Documented Recruit-kind vanilla taverns.</summary>
		internal static readonly string[] Recruit =
		{
			"TavernNew",
			"SilveroakTavern",
			"WastelandTavern",
			"SecondWind"
		};

		/// <summary>Documented start-cinematic ids.</summary>
		internal static readonly string[] Intro =
		{
			IntroForest
		};

		/// <summary>Documented boss ids.</summary>
		internal static readonly string[] Boss =
		{
			KrumThrone
		};

		/// <summary>Documented blocker / hazard ids from forest's <c>subNodes</c> pool.</summary>
		internal static readonly string[] Blocker =
		{
			"BoulderBlock",
			"Pitfall"
		};

		/// <summary>Every curated id, Travel first, no duplicates.</summary>
		internal static string[] All()
		{
			List<string> ids = new List<string>();
			AddRange(ids, Travel);
			AddRange(ids, Intro);
			AddRange(ids, Combat);
			AddRange(ids, Recruit);
			AddRange(ids, Boss);
			AddRange(ids, Blocker);
			return ids.ToArray();
		}

		/// <summary>Curated ids that belong on a Forced-quest picker for <paramref name="kind"/> (Travel always included).</summary>
		internal static string[] ForKind(string kind)
		{
			string normalized = AdventureNodeKindRules.Normalize(kind);
			List<string> ids = new List<string>();
			AddRange(ids, Travel);
			if (string.IsNullOrEmpty(normalized))
			{
				AddRange(ids, Intro);
				AddRange(ids, Combat);
				AddRange(ids, Recruit);
				AddRange(ids, Boss);
				AddRange(ids, Blocker);
				return ids.ToArray();
			}

			if (string.Equals(normalized, AdventureNodeKindRules.Combat, StringComparison.Ordinal))
			{
				AddRange(ids, Combat);
				AddRange(ids, Boss);
			}
			else if (string.Equals(normalized, AdventureNodeKindRules.Recruit, StringComparison.Ordinal))
			{
				AddRange(ids, Recruit);
			}

			return ids.ToArray();
		}

		/// <summary>True when <paramref name="questId"/> is a known curated id.</summary>
		internal static bool Contains(string questId)
		{
			if (string.IsNullOrEmpty(questId))
			{
				return false;
			}

			string[] all = All();
			for (int i = 0; i < all.Length; i++)
			{
				if (string.Equals(all[i], questId, StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		private static void AddRange(List<string> dest, string[] source)
		{
			if (source == null)
			{
				return;
			}

			for (int i = 0; i < source.Length; i++)
			{
				string id = source[i];
				if (string.IsNullOrEmpty(id) || IndexOf(dest, id) >= 0)
				{
					continue;
				}

				dest.Add(id);
			}
		}

		private static int IndexOf(List<string> dest, string id)
		{
			for (int i = 0; i < dest.Count; i++)
			{
				if (string.Equals(dest[i], id, StringComparison.Ordinal))
				{
					return i;
				}
			}

			return -1;
		}
	}
}
