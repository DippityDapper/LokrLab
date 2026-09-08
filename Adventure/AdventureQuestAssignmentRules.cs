using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>Unity-free assignment-picker options and Play-fallback copy for a node.</summary>
	/// <remarks>
	/// Mirrors <c>RoadQuestAssigner.Assign</c>: a non-empty <see cref="AdventureNodeModel.ForcedQuest"/>
	/// wins; otherwise the named pool (or <see cref="AdventureFileModel.DefaultQuestGroup"/>) is
	/// drawn from; an empty/missing pool falls through to <see cref="AdventureFileModel.DefaultQuest"/>.
	/// </remarks>
	internal static class AdventureQuestAssignmentRules
	{
		/// <summary>Dropdown caption for an empty quest-group / forced-quest value.</summary>
		internal const string NoneLabel = "(none)";

		/// <summary>Dropdown caption for a node that uses the adventure's default quest group.</summary>
		internal const string DefaultGroupLabel = "(default)";

		/// <summary>Quest-group values for a node picker: empty first, then each named pool, plus <paramref name="current"/> when unknown.</summary>
		internal static string[] QuestGroupIds(AdventureFileModel file, string current)
		{
			List<string> ids = new List<string> { string.Empty };
			if (file != null && file.QuestGroups != null)
			{
				for (int i = 0; i < file.QuestGroups.Count; i++)
				{
					AdventureQuestGroupModel group = file.QuestGroups[i];
					if (group == null || string.IsNullOrEmpty(group.Name) || IndexOf(ids, group.Name) >= 0)
					{
						continue;
					}

					ids.Add(group.Name);
				}
			}

			AddIfMissing(ids, current);
			return ids.ToArray();
		}

		/// <summary>Forced-quest values: empty first, curated ids for <paramref name="kind"/>, then <paramref name="extra"/>, then <paramref name="current"/>.</summary>
		internal static string[] ForcedQuestIds(string kind, string current, IReadOnlyList<string> extra)
		{
			List<string> ids = new List<string> { string.Empty };
			AddRange(ids, AdventureQuestCatalog.ForKind(kind));
			if (extra != null)
			{
				for (int i = 0; i < extra.Count; i++)
				{
					AddIfMissing(ids, extra[i]);
				}
			}

			AddIfMissing(ids, current);
			return ids.ToArray();
		}

		/// <summary>Picker captions matching <see cref="QuestGroupIds"/> (empty becomes <see cref="DefaultGroupLabel"/>).</summary>
		internal static string[] QuestGroupLabels(IReadOnlyList<string> ids)
		{
			return Labels(ids, DefaultGroupLabel);
		}

		/// <summary>Picker captions matching <see cref="ForcedQuestIds"/> (empty becomes <see cref="NoneLabel"/>).</summary>
		internal static string[] ForcedQuestLabels(IReadOnlyList<string> ids)
		{
			return Labels(ids, NoneLabel);
		}

		/// <summary>Named pool that matches <paramref name="kind"/> when that group already exists on <paramref name="file"/>; otherwise null.</summary>
		internal static string MatchingGroupName(AdventureFileModel file, string kind)
		{
			string normalized = AdventureNodeKindRules.Normalize(kind);
			if (string.IsNullOrEmpty(normalized) || file == null || file.QuestGroups == null)
			{
				return null;
			}

			for (int i = 0; i < file.QuestGroups.Count; i++)
			{
				AdventureQuestGroupModel group = file.QuestGroups[i];
				if (group != null && string.Equals(group.Name, normalized, StringComparison.Ordinal))
				{
					return group.Name;
				}
			}

			return null;
		}

		/// <summary>Sets <see cref="AdventureNodeModel.QuestGroup"/> to the matching named pool when the field is still blank.</summary>
		internal static bool TryApplyKindGroup(AdventureFileModel file, AdventureNodeModel node, string kind)
		{
			if (node == null || !string.IsNullOrEmpty(node.QuestGroup))
			{
				return false;
			}

			string match = MatchingGroupName(file, kind);
			if (match == null)
			{
				return false;
			}

			node.QuestGroup = match;
			return true;
		}

		/// <summary>One-line Play fallback for the node inspector.</summary>
		internal static string Describe(AdventureFileModel file, AdventureNodeModel node)
		{
			if (node == null)
			{
				return "No node.";
			}

			string defaultQuest = file != null && !string.IsNullOrEmpty(file.DefaultQuest)
				? file.DefaultQuest
				: AdventureQuestCatalog.RlDefault;
			if (!string.IsNullOrEmpty(node.ForcedQuest))
			{
				return "Plays " + node.ForcedQuest + " (forced, skips the pool).";
			}

			string group = node.QuestGroup;
			if (string.IsNullOrEmpty(group))
			{
				group = file != null ? file.DefaultQuestGroup : string.Empty;
			}

			int extra = node.Quests != null ? node.Quests.Count : 0;
			string extraNote = extra > 0
				? " Plus " + extra + " extra quest" + (extra == 1 ? "" : "s") + " on this node."
				: string.Empty;
			if (string.IsNullOrEmpty(group))
			{
				return "No quest group. Play uses default quest " + defaultQuest + "." + extraNote;
			}

			AdventureQuestGroupModel pool = FindGroup(file, group);
			if (pool == null)
			{
				return "Quest group '" + group + "' is missing. Play uses default quest " + defaultQuest + "." + extraNote;
			}

			int count = pool.Quests != null ? pool.Quests.Count : 0;
			if (count == 0 && extra == 0)
			{
				return "Pool '" + group + "' is empty. Play uses default quest " + defaultQuest + ".";
			}

			return "Draws from pool '" + group + "' (" + count + " quest" + (count == 1 ? "" : "s")
				+ "). Empty after filters uses " + defaultQuest + "." + extraNote;
		}

		private static AdventureQuestGroupModel FindGroup(AdventureFileModel file, string name)
		{
			if (file == null || file.QuestGroups == null || string.IsNullOrEmpty(name))
			{
				return null;
			}

			for (int i = 0; i < file.QuestGroups.Count; i++)
			{
				AdventureQuestGroupModel group = file.QuestGroups[i];
				if (group != null && string.Equals(group.Name, name, StringComparison.Ordinal))
				{
					return group;
				}
			}

			return null;
		}

		private static string[] Labels(IReadOnlyList<string> ids, string emptyLabel)
		{
			if (ids == null || ids.Count == 0)
			{
				return new[] { emptyLabel };
			}

			string[] labels = new string[ids.Count];
			for (int i = 0; i < ids.Count; i++)
			{
				labels[i] = string.IsNullOrEmpty(ids[i]) ? emptyLabel : ids[i];
			}

			return labels;
		}

		private static void AddRange(List<string> dest, string[] source)
		{
			if (source == null)
			{
				return;
			}

			for (int i = 0; i < source.Length; i++)
			{
				AddIfMissing(dest, source[i]);
			}
		}

		private static void AddIfMissing(List<string> dest, string id)
		{
			if (string.IsNullOrEmpty(id) || IndexOf(dest, id) >= 0)
			{
				return;
			}

			dest.Add(id);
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
