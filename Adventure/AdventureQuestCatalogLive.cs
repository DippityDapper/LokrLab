using System;
using System.Collections.Generic;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Quests;

namespace LokrLab.Adventure
{
	/// <summary>Live vanilla quest ids from <c>MapManager.GetAllQuestDefinitions</c>.</summary>
	/// <remarks>
	/// Setup pickers union this with <see cref="AdventureQuestCatalog"/> so authors are not
	/// limited to the curated handful. Failures are ignored -- title-screen Lab still has the
	/// curated list when MapManager has not booted.
	/// </remarks>
	internal static class AdventureQuestCatalogLive
	{
		/// <summary>Loaded quest ids whose <c>kindFlag</c> matches <paramref name="kind"/>, or every loaded id when Kind is None.</summary>
		internal static List<string> IdsForKind(string kind)
		{
			List<string> ids = new List<string>();
			string normalized = AdventureNodeKindRules.Normalize(kind);
			try
			{
				IMapManager map = null;
				if (MetagameManager.IsInstanceValid)
				{
					map = MetagameManager.instanceNoLoad.MapManager;
				}

				if (map == null && MetagameManager.instance != null)
				{
					map = MetagameManager.instance.MapManager;
				}

				if (map == null)
				{
					return ids;
				}

				foreach (MapQuestDefinition definition in map.GetAllQuestDefinitions())
				{
					if (definition == null || string.IsNullOrEmpty(definition.id))
					{
						continue;
					}

					if (!string.IsNullOrEmpty(normalized)
						&& !string.Equals(definition.kindFlag, normalized, StringComparison.Ordinal))
					{
						continue;
					}

					Add(ids, definition.id);
				}
			}
			catch (Exception)
			{
			}

			return ids;
		}

		private static void Add(List<string> dest, string id)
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
