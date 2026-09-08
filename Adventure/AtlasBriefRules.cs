using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Unity-free loc-key helpers for an atlas node's adventure-brief title and description
	/// (<c>ADVENTURE_BRIEF_&lt;id&gt;_TITLE</c>/<c>_DESCRIPTION</c>, the keys <c>UIAdventureBrief.Show</c> already reads).
	/// </summary>
	/// <remarks>
	/// English lives on <see cref="AtlasAdventureNodeModel.BriefTitle"/>/
	/// <see cref="AtlasAdventureNodeModel.BriefDescription"/>; every other locale lives in
	/// <see cref="AtlasFileModel.Localizations"/>. The loc key is the linked
	/// <see cref="AtlasAdventureNodeModel.AdventureId"/> when set, otherwise the node's own id so
	/// translations typed before an adventure is assigned are not orphaned. An empty English
	/// field does not write a loc line, so a linked adventure's own brief (or vanilla) stays.
	/// </remarks>
	internal static class AtlasBriefRules
	{
		/// <summary>Loc-key stem: adventure id when set, otherwise the node id.</summary>
		internal static string Stem(string adventureId, string nodeId)
		{
			if (!string.IsNullOrEmpty(adventureId))
			{
				return adventureId;
			}

			return nodeId ?? string.Empty;
		}

		/// <summary>Loc key <c>UIAdventureBrief.Show</c> reads for this node's brief title.</summary>
		internal static string TitleLocKey(string adventureId, string nodeId)
		{
			string stem = Stem(adventureId, nodeId);
			return string.IsNullOrEmpty(stem)
				? string.Empty
				: LabCatalogRules.AdventureBriefTitleLocKey(stem);
		}

		/// <summary>Loc key for <paramref name="node"/>'s current title stem.</summary>
		internal static string TitleLocKey(AtlasAdventureNodeModel node)
		{
			return node == null ? string.Empty : TitleLocKey(node.AdventureId, node.NodeId);
		}

		/// <summary>Loc key <c>UIAdventureBrief.Show</c> reads for this node's brief description.</summary>
		internal static string DescriptionLocKey(string adventureId, string nodeId)
		{
			string stem = Stem(adventureId, nodeId);
			return string.IsNullOrEmpty(stem)
				? string.Empty
				: LabCatalogRules.AdventureBriefDescriptionLocKey(stem);
		}

		/// <summary>Loc key for <paramref name="node"/>'s current description stem.</summary>
		internal static string DescriptionLocKey(AtlasAdventureNodeModel node)
		{
			return node == null ? string.Empty : DescriptionLocKey(node.AdventureId, node.NodeId);
		}

		/// <summary>Moves title and description translations from the old stem onto the new one.</summary>
		internal static void RekeyBriefs(
			Dictionary<string, Dictionary<string, string>> localizations,
			string oldAdventureId,
			string oldNodeId,
			string newAdventureId,
			string newNodeId)
		{
			RekeyKey(localizations, TitleLocKey(oldAdventureId, oldNodeId), TitleLocKey(newAdventureId, newNodeId));
			RekeyKey(localizations, DescriptionLocKey(oldAdventureId, oldNodeId), DescriptionLocKey(newAdventureId, newNodeId));
		}

		/// <summary>
		/// Moves every locale's value from the old stem's description key onto the new one.
		/// A no-op when the key did not change.
		/// </summary>
		internal static void RekeyDescription(
			Dictionary<string, Dictionary<string, string>> localizations,
			string oldAdventureId,
			string oldNodeId,
			string newAdventureId,
			string newNodeId)
		{
			RekeyKey(localizations, DescriptionLocKey(oldAdventureId, oldNodeId), DescriptionLocKey(newAdventureId, newNodeId));
		}

		/// <summary>Drops this node's title and description loc lines when no sibling still uses those keys.</summary>
		internal static void ClearBriefsIfUnused(AtlasFileModel file, AtlasAdventureNodeModel node)
		{
			ClearKeyIfUnused(file, node, TitleLocKey(node), TitleLocKey);
			ClearKeyIfUnused(file, node, DescriptionLocKey(node), DescriptionLocKey);
		}

		/// <summary>Drops every locale's description line for <paramref name="node"/> when no remaining sibling still uses that loc key.</summary>
		internal static void ClearDescriptionIfUnused(AtlasFileModel file, AtlasAdventureNodeModel node)
		{
			ClearKeyIfUnused(file, node, DescriptionLocKey(node), DescriptionLocKey);
		}

		/// <summary>
		/// Writes each node's English title and description into
		/// <see cref="AtlasFileModel.Localizations"/> under <see cref="LabLocFiles.English"/> so
		/// <c>AtlasLabContentLoader</c> can merge them. Last non-empty node wins when two share a key;
		/// an all-empty key is pruned so this atlas does not blank a linked adventure's own brief.
		/// </summary>
		internal static void SyncEnglishBriefs(AtlasFileModel file)
		{
			SyncEnglishField(file, TitleLocKey, node => node.BriefTitle);
			SyncEnglishField(file, DescriptionLocKey, node => node.BriefDescription);
		}

		/// <summary>English description only -- kept for existing tests; <see cref="SyncEnglishBriefs"/> is the save path.</summary>
		internal static void SyncEnglishDescriptions(AtlasFileModel file)
		{
			SyncEnglishField(file, DescriptionLocKey, node => node.BriefDescription);
		}

		private static void RekeyKey(
			Dictionary<string, Dictionary<string, string>> localizations,
			string oldKey,
			string newKey)
		{
			if (string.IsNullOrEmpty(oldKey) || string.Equals(oldKey, newKey, StringComparison.Ordinal))
			{
				return;
			}

			IReadOnlyList<string> suffixes = LabLocFiles.AllSuffixes;
			for (int i = 0; i < suffixes.Count; i++)
			{
				string suffix = suffixes[i];
				string value = LabLocFiles.GetLocalizedValue(localizations, suffix, oldKey);
				LabLocFiles.SetLocalizedValue(localizations, suffix, oldKey, string.Empty);
				if (!string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(newKey))
				{
					LabLocFiles.SetLocalizedValue(localizations, suffix, newKey, value);
				}
			}
		}

		private static void ClearKeyIfUnused(
			AtlasFileModel file,
			AtlasAdventureNodeModel node,
			string key,
			Func<AtlasAdventureNodeModel, string> keyOf)
		{
			if (file?.Localizations == null || string.IsNullOrEmpty(key) || keyOf == null)
			{
				return;
			}

			if (file.Nodes != null)
			{
				for (int i = 0; i < file.Nodes.Count; i++)
				{
					AtlasAdventureNodeModel other = file.Nodes[i];
					if (other != null && other != node
						&& string.Equals(keyOf(other), key, StringComparison.Ordinal))
					{
						return;
					}
				}
			}

			IReadOnlyList<string> suffixes = LabLocFiles.AllSuffixes;
			for (int i = 0; i < suffixes.Count; i++)
			{
				LabLocFiles.SetLocalizedValue(file.Localizations, suffixes[i], key, string.Empty);
			}
		}

		private static void SyncEnglishField(
			AtlasFileModel file,
			Func<AtlasAdventureNodeModel, string> keyOf,
			Func<AtlasAdventureNodeModel, string> englishOf)
		{
			if (file?.Nodes == null || keyOf == null || englishOf == null)
			{
				return;
			}

			file.Localizations ??= new Dictionary<string, Dictionary<string, string>>();
			Dictionary<string, string> lastNonEmpty = new Dictionary<string, string>(StringComparer.Ordinal);
			HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < file.Nodes.Count; i++)
			{
				AtlasAdventureNodeModel node = file.Nodes[i];
				if (node == null)
				{
					continue;
				}

				string key = keyOf(node);
				if (string.IsNullOrEmpty(key))
				{
					continue;
				}

				keys.Add(key);
				string english = englishOf(node);
				if (!string.IsNullOrEmpty(english))
				{
					lastNonEmpty[key] = english;
				}
			}

			foreach (string key in keys)
			{
				string value = lastNonEmpty.TryGetValue(key, out string found) ? found : string.Empty;
				LabLocFiles.SetLocalizedValue(file.Localizations, LabLocFiles.English, key, value);
			}
		}
	}
}
