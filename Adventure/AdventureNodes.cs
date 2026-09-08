using System;
using System.Collections.Generic;
using System.Globalization;
using LokrLab.Shell;
using LokrLabApi;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Node kinds, tree contributor, and inspector drawers for an Adventure project.</summary>
	internal static class AdventureNodes
	{
		/// <summary>Root node for the open adventure.</summary>
		internal const string AdventureKind = "Adventure";

		/// <summary>Folder that holds one row per physical node id.</summary>
		internal const string NodesKind = "AdventureNodes";

		/// <summary>Folder that holds named quest-pool children.</summary>
		internal const string QuestGroupsKind = "AdventureQuestGroups";

		/// <summary>One row in the Nodes folder, backed by an <see cref="AdventureNodeModel"/>.</summary>
		internal const string NodeKind = "AdventureNode";

		/// <summary>One row in the Quest Groups folder, backed by an <see cref="AdventureQuestGroupModel"/>.</summary>
		internal const string QuestGroupKind = "AdventureQuestGroup";

		/// <summary>Folder that holds Lab-authored quest-definition children (Phase 7).</summary>
		internal const string QuestsKind = "AdventureQuests";

		/// <summary>One row in the Quests folder, backed by an <see cref="AdventureQuestModel"/>.</summary>
		internal const string QuestKind = "AdventureQuest";

		/// <summary>This adventure folder's aliases.json.</summary>
		internal const string AliasesKind = "AdventureAliases";

		/// <summary>Root, Nodes (one child per row), QuestGroups (one child per row), and Aliases.</summary>
		internal static IEnumerable<LabNode> Contribute(ProjectSession session)
		{
			AdventureSession adventure = session as AdventureSession;
			if (adventure == null || string.IsNullOrEmpty(adventure.FolderPath))
			{
				yield break;
			}

			LabNode root = new LabNode
			{
				Id = "adventure:" + adventure.Id,
				DisplayName = adventure.DisplayName ?? "Adventure",
				Kind = AdventureKind,
				IconKey = "Adv",
				Payload = adventure
			};
			root.Children.Add(ContributeNodes(adventure));
			root.Children.Add(ContributeQuestGroups(adventure));
			root.Children.Add(ContributeQuests(adventure));
			yield return root;
			yield return new LabNode
			{
				Id = "adventure-aliases:" + adventure.Id,
				DisplayName = "Aliases",
				Kind = AliasesKind,
				IconKey = "Abil",
				Payload = adventure.FolderPath
			};
		}

		private static LabNode ContributeNodes(AdventureSession adventure)
		{
			LabNode folder = new LabNode
			{
				Id = "adventure-nodes:" + adventure.Id,
				DisplayName = "Nodes",
				Kind = NodesKind,
				IconKey = "Adv",
				Payload = adventure
			};
			if (adventure.File == null || adventure.File.Nodes == null)
			{
				return folder;
			}

			foreach (AdventureNodeModel row in adventure.File.Nodes)
			{
				if (row == null || string.IsNullOrEmpty(row.NodeId))
				{
					continue;
				}

				folder.Children.Add(new LabNode
				{
					Id = "adventure-node:" + adventure.Id + ":" + row.NodeId,
					DisplayName = row.NodeId,
					Kind = NodeKind,
					IconKey = "Adv",
					Payload = row
				});
			}

			return folder;
		}

		private static LabNode ContributeQuestGroups(AdventureSession adventure)
		{
			LabNode folder = new LabNode
			{
				Id = "adventure-questgroups:" + adventure.Id,
				DisplayName = "Quest Groups",
				Kind = QuestGroupsKind,
				IconKey = "Adv",
				Payload = adventure
			};
			if (adventure.File == null || adventure.File.QuestGroups == null)
			{
				return folder;
			}

			foreach (AdventureQuestGroupModel row in adventure.File.QuestGroups)
			{
				if (row == null || string.IsNullOrEmpty(row.Name))
				{
					continue;
				}

				folder.Children.Add(new LabNode
				{
					Id = "adventure-questgroup:" + adventure.Id + ":" + row.Name,
					DisplayName = row.Name,
					Kind = QuestGroupKind,
					IconKey = "Adv",
					Payload = row
				});
			}

			return folder;
		}

		/// <summary>Focuses the Quest Groups folder in the Node Tree (File → Add Quest Group target).</summary>
		internal static void FocusQuestGroupsFolder(AdventureSession adventure)
		{
			if (adventure == null || LokrLabApi.LokrLabApi.Host == null
				|| LokrLabApi.LokrLabApi.Host.SelectNodeById == null)
			{
				return;
			}

			LokrLabApi.LokrLabApi.Host.SelectNodeById("adventure-questgroups:" + adventure.Id);
		}

		private static LabNode ContributeQuests(AdventureSession adventure)
		{
			LabNode folder = new LabNode
			{
				Id = "adventure-quests:" + adventure.Id,
				DisplayName = "Quests",
				Kind = QuestsKind,
				IconKey = "Adv",
				Payload = adventure
			};
			if (adventure.File == null || adventure.File.Quests == null)
			{
				return folder;
			}

			foreach (AdventureQuestModel row in adventure.File.Quests)
			{
				if (row == null || string.IsNullOrEmpty(row.Id))
				{
					continue;
				}

				folder.Children.Add(new LabNode
				{
					Id = "adventure-quest:" + adventure.Id + ":" + row.Id,
					DisplayName = row.Id,
					Kind = QuestKind,
					IconKey = "Adv",
					Payload = row
				});
			}

			return folder;
		}

		/// <summary>Focuses the Quests folder in the Node Tree (File → Add Quest target).</summary>
		internal static void FocusQuestsFolder(AdventureSession adventure)
		{
			if (adventure == null || LokrLabApi.LokrLabApi.Host == null
				|| LokrLabApi.LokrLabApi.Host.SelectNodeById == null)
			{
				return;
			}

			LokrLabApi.LokrLabApi.Host.SelectNodeById("adventure-quests:" + adventure.Id);
		}

		/// <summary>Mints <c>lab_quest_1</c>, <c>lab_quest_2</c>, … and appends a blank Combat quest.</summary>
		internal static LabNode CreateQuest(LabNode parent, ProjectSession session)
		{
			AdventureSession adventure = session as AdventureSession;
			if (adventure == null || adventure.File == null)
			{
				return null;
			}

			if (adventure.File.Quests == null)
			{
				adventure.File.Quests = new List<AdventureQuestModel>();
			}

			HashSet<string> used = new HashSet<string>(System.StringComparer.Ordinal);
			foreach (AdventureQuestModel existing in adventure.File.Quests)
			{
				if (existing != null && !string.IsNullOrEmpty(existing.Id))
				{
					used.Add(existing.Id);
				}
			}

			int n = 1;
			string id;
			do
			{
				id = "lab_quest_" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
				n++;
			}
			while (used.Contains(id));

			AdventureQuestModel quest = new AdventureQuestModel { Id = id };
			adventure.File.Quests.Add(quest);
			LabSaveUx.MarkDirty();
			return new LabNode
			{
				Id = "adventure-quest:" + adventure.Id + ":" + id,
				DisplayName = id,
				Kind = QuestKind,
				IconKey = "Adv",
				Payload = quest
			};
		}

		/// <summary>Mints <c>group_1</c>, <c>group_2</c>, … and appends a blank quest group.</summary>
		internal static LabNode CreateQuestGroup(LabNode parent, ProjectSession session)
		{
			AdventureSession adventure = session as AdventureSession;
			if (adventure == null || adventure.File == null)
			{
				return null;
			}

			if (adventure.File.QuestGroups == null)
			{
				adventure.File.QuestGroups = new List<AdventureQuestGroupModel>();
			}

			HashSet<string> used = new HashSet<string>(System.StringComparer.Ordinal);
			foreach (AdventureQuestGroupModel existing in adventure.File.QuestGroups)
			{
				if (existing != null && !string.IsNullOrEmpty(existing.Name))
				{
					used.Add(existing.Name);
				}
			}

			int n = 1;
			string name;
			do
			{
				name = "group_" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
				n++;
			}
			while (used.Contains(name));

			AdventureQuestGroupModel group = new AdventureQuestGroupModel { Name = name };
			adventure.File.QuestGroups.Add(group);
			LabSaveUx.MarkDirty();
			return new LabNode
			{
				Id = "adventure-questgroup:" + adventure.Id + ":" + name,
				DisplayName = name,
				Kind = QuestGroupKind,
				IconKey = "Adv",
				Payload = group
			};
		}

		/// <summary>Root inspector: display name, map prefab picker, node/quest-group summary counts.</summary>
		internal static void DrawAdventure(LabNode node, ProjectSession session, Transform contentParent)
		{
			AdventureSession adventure = session as AdventureSession;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, adventure != null ? adventure.DisplayName : "Adventure",
				theme, theme.TitleFontSize).FixedHeight(26f));
			if (adventure != null)
			{
				LokrLab.LabClipboard.AddIdRow(section, adventure.Id);
			}

			section.Add(UiLabel.Create(section.ContentTransform, "Display name", theme, 13).FixedHeight(20f));
			UiTextField nameField = UiTextField.Create(section.ContentTransform,
				adventure != null ? adventure.DisplayName : string.Empty, theme);
			section.Add(nameField.FixedHeight(28f));
			nameField.OnEndEdit(value =>
			{
				if (adventure == null)
				{
					return;
				}

				string name = (value ?? string.Empty).Trim();
				if (string.IsNullOrEmpty(name) || name == adventure.DisplayName)
				{
					return;
				}

				adventure.DisplayName = name;
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
			});

			AdventureFileModel file = adventure != null ? adventure.File : null;
			DrawBriefFields(section, adventure, file, theme);
			DrawMapPrefabField(section, file, theme);
			if (file != null && file.AuthoredMap)
			{
				DrawBackgroundField(section, adventure, file, theme);
				DrawBoundsFields(section, file, theme);
			}
			else if (file != null)
			{
				UiButton convert = UiButton.Create(section.ContentTransform, "Switch to authored map", () =>
				{
					AdventureMapRules.ConvertToAuthored(file);
					LabSaveUx.MarkDirty();
					LokrLabApi.LokrLabApi.RequestRefresh();
					AdventureSetupViewport.Refresh();
				}, theme, primary: true);
				section.Add(convert.FixedHeight(28f));
				LabHoverInfo.Bind(convert.GameObject, "adventure.convertAuthored");
			}

			if (file != null)
			{
				DrawDefaultQuestField(section, file, theme);
				DrawDefaultQuestGroupField(section, file, theme);
				DrawIntField(section, "Starting food", file.GuildFood, theme, "adventure.guild.Food", value =>
				{
					file.GuildFood = value < 0 ? 0 : value;
					LabSaveUx.MarkDirty();
				});
				DrawIntField(section, "Starting loot", file.GuildLoot, theme, "adventure.guild.Loot", value =>
				{
					file.GuildLoot = value < 0 ? 0 : value;
					LabSaveUx.MarkDirty();
				});
			}

			int nodeCount = file != null ? file.NodeCount : 0;
			int groupCount = file != null ? file.QuestGroupCount : 0;
			int roadCount = file != null && file.Roads != null ? file.Roads.Count : 0;
			int questCount = file != null ? file.QuestCount : 0;
			section.Add(UiLabel.Create(section.ContentTransform,
				nodeCount + " node" + (nodeCount == 1 ? "" : "s") + ", "
					+ roadCount + " road" + (roadCount == 1 ? "" : "s") + ", "
					+ groupCount + " quest group" + (groupCount == 1 ? "" : "s") + ", "
					+ questCount + " Lab quest" + (questCount == 1 ? "" : "s") + ".",
				theme, 13).FixedHeight(22f));
			section.Add(UiLabel.Create(section.ContentTransform,
				"Assign vanilla quest ids on each node. Empty nodes play the default quest.",
				theme, 11, TextAnchor.UpperLeft).FixedHeight(32f));
			LabHoverInfo.Bind(section.GameObject, "adventure.summary");
		}

		/// <summary>Nodes folder: count, a Rescan button (re-run node discovery without changing the map prefab), and one child row per node.</summary>
		internal static void DrawNodesFolder(LabNode node, ProjectSession session, Transform contentParent)
		{
			AdventureSession adventure = session as AdventureSession;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, "Nodes", theme, theme.TitleFontSize).FixedHeight(26f));
			int count = adventure != null && adventure.File != null ? adventure.File.NodeCount : 0;
			bool authored = adventure != null && adventure.File != null && adventure.File.AuthoredMap;
			section.Add(UiLabel.Create(section.ContentTransform,
				authored
					? (count == 0
						? "No nodes yet. Use Place Node on the Setup board."
						: count + " authored node" + (count == 1 ? "" : "s") + ". Place and connect them on the Setup board.")
					: (count == 0
						? "No nodes yet. Pick a map prefab on the Adventure root, or click Rescan below."
						: count + " node" + (count == 1 ? "" : "s") + " assigned. Expand this folder to edit one."),
				theme, 12, TextAnchor.UpperLeft).FixedHeight(40f));
			if (!authored)
			{
				section.Add(UiButton.Create(section.ContentTransform, "Rescan", () =>
				{
					if (adventure == null || adventure.File == null)
					{
						return;
					}

					ScaffoldNodes(adventure.File);
					LokrLabApi.LokrLabApi.RequestRefresh();
				}, theme, primary: false).FixedHeight(28f));
				LabHoverInfo.Bind(section.GameObject, "adventure.nodes.Rescan");
			}
		}

		/// <summary>One node row: id (read-only), assignment pickers, extra quests, and Kind.</summary>
		internal static void DrawNode(LabNode node, ProjectSession session, Transform contentParent)
		{
			AdventureNodeModel row = node != null ? node.Payload as AdventureNodeModel : null;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, row != null ? row.NodeId : "Node",
				theme, theme.TitleFontSize).FixedHeight(26f));
			if (row == null)
			{
				return;
			}

			AdventureSession adventure = session as AdventureSession;
			bool authored = adventure != null && adventure.File != null && adventure.File.AuthoredMap;
			section.Add(UiLabel.Create(section.ContentTransform,
				authored
					? "Authored node. Drag it on the Setup board, or type X/Y below."
					: "Physical node id from the map prefab. Not editable -- Rescan on the Nodes folder refreshes the id list.",
				theme, 11, TextAnchor.UpperLeft).FixedHeight(28f));
			if (authored)
			{
				DrawFloatField(section, "X", row.X, theme, "adventure.node.X", value =>
				{
					row.X = value;
					LabSaveUx.MarkDirty();
					AdventureSetupViewport.Refresh();
				});
				DrawFloatField(section, "Y", row.Y, theme, "adventure.node.Y", value =>
				{
					row.Y = value;
					LabSaveUx.MarkDirty();
					AdventureSetupViewport.Refresh();
				});
			}

			AdventureFileModel file = adventure != null ? adventure.File : null;
			section.Add(UiLabel.Create(section.ContentTransform,
				AdventureQuestAssignmentRules.Describe(file, row),
				theme, 11, TextAnchor.UpperLeft).FixedHeight(36f));

			string[] groupIds = AdventureQuestAssignmentRules.QuestGroupIds(file, row.QuestGroup);
			DrawIdDropdown(section, "Quest group", "adventure.node.QuestGroup", groupIds,
				AdventureQuestAssignmentRules.QuestGroupLabels(groupIds), row.QuestGroup ?? string.Empty, theme, value =>
				{
					row.QuestGroup = value ?? string.Empty;
					LabSaveUx.MarkDirty();
					LokrLabApi.LokrLabApi.RequestRefresh();
				});

			string[] forcedIds = AdventureQuestAssignmentRules.ForcedQuestIds(
				row.Kind, row.ForcedQuest, AdventureQuestCatalogLive.IdsForKind(row.Kind));
			DrawIdDropdown(section, "Forced quest (skips the pool)", "adventure.node.ForcedQuest", forcedIds,
				AdventureQuestAssignmentRules.ForcedQuestLabels(forcedIds), row.ForcedQuest ?? string.Empty, theme, value =>
				{
					row.ForcedQuest = value ?? string.Empty;
					LabSaveUx.MarkDirty();
					LokrLabApi.LokrLabApi.RequestRefresh();
				});

			section.Add(UiLabel.Create(section.ContentTransform, "Extra quests (comma-separated, unioned into the pool)", theme, 13, TextAnchor.UpperLeft).FixedHeight(28f));
			UiTextField questsField = UiTextField.Create(section.ContentTransform, JoinList(row.Quests), theme);
			section.Add(questsField.FixedHeight(28f));
			questsField.OnEndEdit(value =>
			{
				row.Quests = SplitList(value);
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
			});
			LabHoverInfo.Bind(questsField.GameObject, "adventure.node.Quests");

			if (authored)
			{
				DrawNodeKindField(section, file, row, theme);
			}

			if (authored && !AdventureMapRules.IsReservedNodeId(row.NodeId))
			{
				section.Add(UiButton.Create(section.ContentTransform, "Remove", () =>
				{
					if (adventure == null || adventure.File == null)
					{
						return;
					}

					AdventureMapRules.RemoveNode(adventure.File, row.NodeId);
					LabSaveUx.MarkDirty();
					LokrLabApi.LokrLabApi.RequestRefresh();
					AdventureSetupViewport.Refresh();
				}, theme, primary: false).FixedHeight(28f));
			}
		}

		/// <summary>Quest Groups folder: count, an Add Quest Group button, and one child row per group.</summary>
		internal static void DrawQuestGroupsFolder(LabNode node, ProjectSession session, Transform contentParent)
		{
			AdventureSession adventure = session as AdventureSession;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, "Quest Groups", theme, theme.TitleFontSize).FixedHeight(26f));
			int count = adventure != null && adventure.File != null ? adventure.File.QuestGroupCount : 0;
			section.Add(UiLabel.Create(section.ContentTransform,
				count + " named pool" + (count == 1 ? "" : "s") + ". Referenced by a node's Quest Group field.",
				theme, 12, TextAnchor.UpperLeft).FixedHeight(28f));
			section.Add(UiButton.Create(section.ContentTransform, "Add Quest Group", () =>
			{
				CreateQuestGroup(node, adventure);
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
			}, theme, primary: true).FixedHeight(28f));
			LabHoverInfo.Bind(section.GameObject, "adventure.questgroups.Add");
		}

		/// <summary>One quest-group row: name (renaming does not cascade to nodes referencing the old name) and its quest ids.</summary>
		internal static void DrawQuestGroup(LabNode node, ProjectSession session, Transform contentParent)
		{
			AdventureSession adventure = session as AdventureSession;
			AdventureQuestGroupModel row = node != null ? node.Payload as AdventureQuestGroupModel : null;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, row != null ? row.Name : "Quest Group",
				theme, theme.TitleFontSize).FixedHeight(26f));
			if (row == null)
			{
				return;
			}

			section.Add(UiLabel.Create(section.ContentTransform, "Name", theme, 13).FixedHeight(20f));
			UiTextField nameField = UiTextField.Create(section.ContentTransform, row.Name ?? string.Empty, theme);
			section.Add(nameField.FixedHeight(28f));
			nameField.OnEndEdit(value =>
			{
				string next = (value ?? string.Empty).Trim();
				if (string.IsNullOrEmpty(next) || next == row.Name)
				{
					return;
				}

				row.Name = next;
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
			});
			section.Add(UiLabel.Create(section.ContentTransform,
				"Renaming does not update nodes that already reference the old name -- fix those by hand.",
				theme, 11, TextAnchor.UpperLeft).FixedHeight(28f));
			LabHoverInfo.Bind(nameField.GameObject, "adventure.questgroup.Name");

			section.Add(UiLabel.Create(section.ContentTransform, "Quest ids (comma-separated)", theme, 13, TextAnchor.UpperLeft).FixedHeight(28f));
			UiTextField questsField = UiTextField.Create(section.ContentTransform, JoinList(row.Quests), theme);
			section.Add(questsField.FixedHeight(28f));
			questsField.OnEndEdit(value =>
			{
				row.Quests = SplitList(value);
				LabSaveUx.MarkDirty();
			});
			LabHoverInfo.Bind(questsField.GameObject, "adventure.questgroup.Quests");

			string[] addIds = AdventureQuestAssignmentRules.ForcedQuestIds(
				AdventureNodeKindRules.None, string.Empty, AdventureQuestCatalogLive.IdsForKind(AdventureNodeKindRules.None));
			DrawIdDropdown(section, "Add quest", "adventure.questgroup.AddQuest", addIds,
				AdventureQuestAssignmentRules.ForcedQuestLabels(addIds), string.Empty, theme, value =>
				{
					if (string.IsNullOrEmpty(value))
					{
						return;
					}

					if (row.Quests == null)
					{
						row.Quests = new List<string>();
					}

					if (!row.Quests.Contains(value))
					{
						row.Quests.Add(value);
						LabSaveUx.MarkDirty();
						LokrLabApi.LokrLabApi.RequestRefresh();
					}
				});

			section.Add(UiButton.Create(section.ContentTransform, "Remove", () =>
			{
				if (adventure == null || adventure.File == null || adventure.File.QuestGroups == null)
				{
					return;
				}

				adventure.File.QuestGroups.Remove(row);
				LabSaveUx.MarkDirty();
				FocusQuestGroupsFolder(adventure);
				LokrLabApi.LokrLabApi.RequestRefresh();
			}, theme, primary: false).FixedHeight(28f));
		}

		/// <summary>Quests folder: count, an Add Quest button, and one child row per Lab-authored quest.</summary>
		internal static void DrawQuestsFolder(LabNode node, ProjectSession session, Transform contentParent)
		{
			AdventureSession adventure = session as AdventureSession;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, "Quests", theme, theme.TitleFontSize).FixedHeight(26f));
			int count = adventure != null && adventure.File != null ? adventure.File.QuestCount : 0;
			section.Add(UiLabel.Create(section.ContentTransform,
				count + " Lab-authored quest" + (count == 1 ? "" : "s")
					+ ". Combat only (Phase 7a). Assign one on a node's Forced quest field.",
				theme, 12, TextAnchor.UpperLeft).FixedHeight(40f));
			section.Add(UiButton.Create(section.ContentTransform, "Add Quest", () =>
			{
				CreateQuest(node, adventure);
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
			}, theme, primary: true).FixedHeight(28f));
			LabHoverInfo.Bind(section.GameObject, "adventure.quests.Add");
		}

		/// <summary>One Lab quest row: id, tags, encounter room, reveal distance, and the two-tier reward.</summary>
		internal static void DrawQuest(LabNode node, ProjectSession session, Transform contentParent)
		{
			AdventureSession adventure = session as AdventureSession;
			AdventureQuestModel row = node != null ? node.Payload as AdventureQuestModel : null;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, row != null ? row.Id : "Quest",
				theme, theme.TitleFontSize).FixedHeight(26f));
			if (row == null)
			{
				return;
			}

			section.Add(UiLabel.Create(section.ContentTransform, "Id", theme, 13).FixedHeight(20f));
			UiTextField idField = UiTextField.Create(section.ContentTransform, row.Id ?? string.Empty, theme);
			section.Add(idField.FixedHeight(28f));
			idField.OnEndEdit(value =>
			{
				string next = (value ?? string.Empty).Trim();
				if (string.IsNullOrEmpty(next) || next == row.Id)
				{
					return;
				}

				row.Id = next;
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
			});
			section.Add(UiLabel.Create(section.ContentTransform,
				"Additive-only -- must not collide with a vanilla quest id or another Lab quest. Renaming does not update nodes that already reference the old id.",
				theme, 11, TextAnchor.UpperLeft).FixedHeight(40f));
			LabHoverInfo.Bind(idField.GameObject, "adventure.quest.Id");

			section.Add(UiLabel.Create(section.ContentTransform, "Kind", theme, 13).FixedHeight(20f));
			section.Add(UiLabel.Create(section.ContentTransform, "Combat (only kind 7a builds)", theme, 12).FixedHeight(20f));

			string[] encounterIds = AdventureEncounterCatalog.Options(row.Encounter);
			DrawIdDropdown(section, "Encounter (vanilla room name)", "adventure.quest.Encounter",
				encounterIds, encounterIds, row.Encounter ?? string.Empty, theme, value =>
				{
					row.Encounter = value ?? string.Empty;
					LabSaveUx.MarkDirty();
				});
			section.Add(UiLabel.Create(section.ContentTransform,
				"Must be a real vanilla room name. Ignored when Lab Encounter below is set.",
				theme, 11, TextAnchor.UpperLeft).FixedHeight(28f));

			string[] labEncounterIds = AdventureEncounterCatalog.LabEncounterOptions(row.LabEncounterId);
			DrawIdDropdown(section, "Lab Encounter (optional -- substitutes this project's content)", "adventure.quest.LabEncounterId",
				labEncounterIds, labEncounterIds, row.LabEncounterId ?? string.Empty, theme, value =>
				{
					row.LabEncounterId = value ?? string.Empty;
					LabSaveUx.MarkDirty();
				});
			section.Add(UiLabel.Create(section.ContentTransform,
				"When set, the fight hosts on a generic empty arena and this Encounter project's own combatants/decorations replace it -- Encounter above is then ignored.",
				theme, 11, TextAnchor.UpperLeft).FixedHeight(40f));

			section.Add(UiLabel.Create(section.ContentTransform, "Tags (comma-separated)", theme, 13, TextAnchor.UpperLeft).FixedHeight(28f));
			UiTextField tagsField = UiTextField.Create(section.ContentTransform, JoinList(row.Tags), theme);
			section.Add(tagsField.FixedHeight(28f));
			tagsField.OnEndEdit(value =>
			{
				row.Tags = SplitList(value);
				if (row.Tags.Count == 0)
				{
					row.Tags.Add("COMBAT");
				}

				LabSaveUx.MarkDirty();
			});
			LabHoverInfo.Bind(tagsField.GameObject, "adventure.quest.Tags");

			DrawFloatField(section, "Reveal distance", row.RevealDistance, theme, "adventure.quest.RevealDistance", value =>
			{
				row.RevealDistance = value;
				LabSaveUx.MarkDirty();
			});

			section.Add(UiLabel.Create(section.ContentTransform,
				"Reward -- simple (party under the star limit) vs. complex (party over it), same split WolfRoad itself uses.",
				theme, 11, TextAnchor.UpperLeft).FixedHeight(32f));

			DrawTierDropdown(section, "Simple loot tier", "adventure.quest.SimpleLootTier", row.SimpleLootTier, theme,
				value => { row.SimpleLootTier = value; LabSaveUx.MarkDirty(); });
			DrawTierDropdown(section, "Simple XP tier", "adventure.quest.SimpleXpTier", row.SimpleXpTier, theme,
				value => { row.SimpleXpTier = value; LabSaveUx.MarkDirty(); });
			DrawTextField(section, "Simple item loot table id (blank = no item)", row.SimpleItemLootTableId, theme,
				"adventure.quest.SimpleItemLootTableId", value => { row.SimpleItemLootTableId = value; LabSaveUx.MarkDirty(); });

			DrawTierDropdown(section, "Complex loot tier", "adventure.quest.ComplexLootTier", row.ComplexLootTier, theme,
				value => { row.ComplexLootTier = value; LabSaveUx.MarkDirty(); });
			DrawTierDropdown(section, "Complex XP tier", "adventure.quest.ComplexXpTier", row.ComplexXpTier, theme,
				value => { row.ComplexXpTier = value; LabSaveUx.MarkDirty(); });
			DrawTextField(section, "Complex item loot table id (blank = no item)", row.ComplexItemLootTableId, theme,
				"adventure.quest.ComplexItemLootTableId", value => { row.ComplexItemLootTableId = value; LabSaveUx.MarkDirty(); });

			DrawTextField(section, "Item chance Config key (0/1 gate)", row.ItemChanceKey, theme,
				"adventure.quest.ItemChanceKey", value => { row.ItemChanceKey = value; LabSaveUx.MarkDirty(); });
			DrawTextField(section, "Leave-combat darkness Config key", row.LeaveDarknessKey, theme,
				"adventure.quest.LeaveDarknessKey", value => { row.LeaveDarknessKey = value; LabSaveUx.MarkDirty(); });

			section.Add(UiButton.Create(section.ContentTransform, "Remove", () =>
			{
				if (adventure == null || adventure.File == null || adventure.File.Quests == null)
				{
					return;
				}

				adventure.File.Quests.Remove(row);
				LabSaveUx.MarkDirty();
				FocusQuestsFolder(adventure);
				LokrLabApi.LokrLabApi.RequestRefresh();
			}, theme, primary: false).FixedHeight(28f));
		}

		private static void DrawTierDropdown(
			UiStack section, string label, string hoverKey, string current, UiTheme theme, System.Action<string> apply)
		{
			string[] options = { "low", "mid" };
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiDropdown field = UiDropdown.Create(section.ContentTransform, options, theme);
			int index = string.Equals(current, "mid", System.StringComparison.OrdinalIgnoreCase) ? 1 : 0;
			field.SetValueSilently(index);
			field.OnValueChanged(i =>
			{
				if (i < 0 || i >= options.Length)
				{
					return;
				}

				apply(options[i]);
			});
			section.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}

		private static void DrawTextField(
			UiStack section, string label, string current, UiTheme theme, string hoverKey, System.Action<string> apply)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(section.ContentTransform, current ?? string.Empty, theme);
			section.Add(field.FixedHeight(28f));
			field.OnEndEdit(value => apply(value ?? string.Empty));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}

		/// <summary>Aliases inspector -- shared with every other project type.</summary>
		internal static void DrawAliases(LabNode node, ProjectSession session, Transform contentParent)
		{
			string folder = node != null ? node.Payload as string : null;
			if (string.IsNullOrEmpty(folder) && session != null)
			{
				folder = session.FolderPath;
			}

			LokrLab.LabAliasesInspector.Draw(folder, contentParent);
		}

		/// <summary>
		/// Atlas polaroid Title/Description (<c>ADVENTURE_BRIEF_&lt;id&gt;_TITLE</c>/<c>_DESCRIPTION</c>,
		/// read by <c>UIAdventureBrief.Show</c>) -- both fields have a locale chip. English is the
		/// field's own <see cref="AdventureFileModel.BriefTitle"/>/<see cref="AdventureFileModel.BriefDescription"/>;
		/// every other locale lives in this project's own <c>localizations/&lt;suffix&gt;.txt</c> via
		/// <see cref="AdventureFileModel.Localizations"/>.
		/// </summary>
		/// <remarks>
		/// Deliberately marks the session dirty directly (<see cref="LabSaveUx.MarkDirty"/>) rather
		/// than also calling <c>LokrLabApi.RequestRefresh()</c> the way <c>Display name</c> above
		/// does on every edit -- see <c>EncounterCinematicStepEditor.AddCommentTextField</c>'s own
		/// remarks for why a commit that destructively rebuilds this card mid-<see cref="UiTextField.WithVariants"/>
		/// swap would leave that swap's own trailing <c>SetLabel</c>/<c>SetText</c> calls touching an
		/// already-destroyed GameObject. Neither field feeds any other displayed label here, so
		/// skipping the immediate rebuild costs nothing.
		/// </remarks>
		private static void DrawBriefFields(UiStack section, AdventureSession adventure, AdventureFileModel file, UiTheme theme)
		{
			if (adventure == null || file == null)
			{
				return;
			}

			string adventureId = adventure.Id;

			section.Add(UiLabel.Create(section.ContentTransform, "Brief Title (atlas polaroid):", theme, 13).FixedHeight(20f));
			UiTextField titleField = UiTextField.Create(section.ContentTransform, file.BriefTitle ?? string.Empty, theme);
			section.Add(titleField.FixedHeight(28f));
			LabHoverInfo.Bind(titleField.GameObject, "adventure.brief.Title");
			titleField.WithVariants(LabLocFiles.AllSuffixes, LabLocFiles.CurrentDefault,
				suffix => LoadBriefField(file, adventureId, isTitle: true, suffix),
				(suffix, text) => CommitBriefField(file, adventureId, isTitle: true, suffix, text));
			titleField.OnEndEdit(value => CommitBriefField(file, adventureId, isTitle: true, titleField.CurrentVariant, value));

			section.Add(UiLabel.Create(section.ContentTransform, "Brief Description (atlas polaroid):", theme, 13).FixedHeight(20f));
			UiTextField descriptionField = UiTextField.Create(section.ContentTransform, file.BriefDescription ?? string.Empty, theme, multiline: true);
			section.Add(descriptionField.FixedHeight(56f));
			LabHoverInfo.Bind(descriptionField.GameObject, "adventure.brief.Description");
			descriptionField.WithVariants(LabLocFiles.AllSuffixes, LabLocFiles.CurrentDefault,
				suffix => LoadBriefField(file, adventureId, isTitle: false, suffix),
				(suffix, text) => CommitBriefField(file, adventureId, isTitle: false, suffix, text));
			descriptionField.OnEndEdit(value => CommitBriefField(file, adventureId, isTitle: false, descriptionField.CurrentVariant, value));
		}

		private static string LoadBriefField(AdventureFileModel file, string adventureId, bool isTitle, string suffix)
		{
			if (string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal))
			{
				return isTitle ? file.BriefTitle ?? string.Empty : file.BriefDescription ?? string.Empty;
			}

			string key = isTitle
				? LabCatalogRules.AdventureBriefTitleLocKey(adventureId)
				: LabCatalogRules.AdventureBriefDescriptionLocKey(adventureId);
			return LabLocFiles.GetLocalizedValue(file.Localizations, suffix, key);
		}

		private static void CommitBriefField(AdventureFileModel file, string adventureId, bool isTitle, string suffix, string text)
		{
			if (string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal))
			{
				if (isTitle)
				{
					file.BriefTitle = text ?? string.Empty;
				}
				else
				{
					file.BriefDescription = text ?? string.Empty;
				}
			}
			else
			{
				string key = isTitle
					? LabCatalogRules.AdventureBriefTitleLocKey(adventureId)
					: LabCatalogRules.AdventureBriefDescriptionLocKey(adventureId);
				LabLocFiles.SetLocalizedValue(file.Localizations, suffix, key, text);
			}

			LabSaveUx.MarkDirty();
		}

		/// <summary>Known vanilla map prefab picker (Adventure Creator Phase 1e). Matches Encounter's Template field.</summary>
		private static void DrawMapPrefabField(UiStack section, AdventureFileModel file, UiTheme theme)
		{
			section.Add(UiLabel.Create(section.ContentTransform,
				file != null && file.AuthoredMap ? "Host art (backdrop + road prefabs)" : "Map prefab",
				theme, 13).FixedHeight(20f));
			string current = file != null ? file.MapPrefab : AdventureMapPrefabRules.Forest;
			string[] options = AdventureMapPrefabRules.Options(current);
			UiDropdown mapPrefabField = UiDropdown.Create(section.ContentTransform, options, theme);
			mapPrefabField.SetValueSilently(AdventureMapPrefabRules.IndexOf(options, current));
			mapPrefabField.OnValueChanged(index =>
			{
				if (file == null || index < 0 || index >= options.Length)
				{
					return;
				}

				string next = AdventureMapPrefabRules.Normalize(options[index]);
				if (string.Equals(file.MapPrefab, next, System.StringComparison.Ordinal))
				{
					return;
				}

				file.MapPrefab = next;
				LabSaveUx.MarkDirty();
				if (!file.AuthoredMap)
				{
					ScaffoldNodes(file);
				}

				LokrLabApi.LokrLabApi.RequestRefresh();
			});
			section.Add(mapPrefabField.FixedHeight(28f));
			LabHoverInfo.Bind(mapPrefabField.GameObject, "adventure.mapPrefab");
		}

		/// <summary>Setup-board kind picker. Filters the Forced-quest list and can select a matching named pool.</summary>
		private static void DrawNodeKindField(UiStack section, AdventureFileModel file, AdventureNodeModel row, UiTheme theme)
		{
			section.Add(UiLabel.Create(section.ContentTransform, "Kind (board icon + assignment filter)", theme, 13).FixedHeight(20f));
			string current = row.Kind;
			string[] options = AdventureNodeKindRules.Options(current);
			string[] labels = new string[options.Length];
			for (int i = 0; i < options.Length; i++)
			{
				labels[i] = AdventureNodeKindRules.Label(options[i]);
			}

			UiDropdown kindField = UiDropdown.Create(section.ContentTransform, labels, theme);
			kindField.SetValueSilently(AdventureNodeKindRules.IndexOf(options, current));
			kindField.OnValueChanged(index =>
			{
				if (index < 0 || index >= options.Length)
				{
					return;
				}

				string next = AdventureNodeKindRules.Normalize(options[index]);
				if (string.Equals(row.Kind, next, System.StringComparison.Ordinal))
				{
					return;
				}

				row.Kind = next;
				AdventureQuestAssignmentRules.TryApplyKindGroup(file, row, next);
				LabSaveUx.MarkDirty();
				AdventureSetupViewport.Refresh();
				LokrLabApi.LokrLabApi.RequestRefresh();
			});
			section.Add(kindField.FixedHeight(28f));
			LabHoverInfo.Bind(kindField.GameObject, "adventure.node.Kind");
		}

		/// <summary>Adventure-wide fallback quest when a node's pool is empty after filtering.</summary>
		private static void DrawDefaultQuestField(UiStack section, AdventureFileModel file, UiTheme theme)
		{
			string[] ids = AdventureQuestAssignmentRules.ForcedQuestIds(
				AdventureNodeKindRules.None, file.DefaultQuest,
				AdventureQuestCatalogLive.IdsForKind(AdventureNodeKindRules.None));
			if (ids.Length > 0 && string.IsNullOrEmpty(ids[0]))
			{
				string[] withoutNone = new string[ids.Length - 1];
				System.Array.Copy(ids, 1, withoutNone, 0, withoutNone.Length);
				ids = withoutNone;
			}

			DrawIdDropdown(section, "Default quest", "adventure.defaultQuest", ids, ids,
				file.DefaultQuest ?? AdventureFileModel.RlDefaultQuest, theme, value =>
				{
					file.DefaultQuest = string.IsNullOrEmpty(value) ? AdventureFileModel.RlDefaultQuest : value;
					LabSaveUx.MarkDirty();
				});
		}

		/// <summary>Adventure-wide pool used when a node has no quest group.</summary>
		private static void DrawDefaultQuestGroupField(UiStack section, AdventureFileModel file, UiTheme theme)
		{
			string[] ids = AdventureQuestAssignmentRules.QuestGroupIds(file, file.DefaultQuestGroup);
			string[] labels = AdventureQuestAssignmentRules.QuestGroupLabels(ids);
			labels[0] = "(empty reserved pool)";
			DrawIdDropdown(section, "Default quest group", "adventure.defaultQuestGroup", ids, labels,
				file.DefaultQuestGroup ?? string.Empty, theme, value =>
				{
					file.DefaultQuestGroup = value ?? string.Empty;
					LabSaveUx.MarkDirty();
				});
		}

		/// <summary>Id dropdown whose option list may include an empty sentinel.</summary>
		private static void DrawIdDropdown(
			UiStack section,
			string label,
			string hoverKey,
			string[] ids,
			string[] labels,
			string current,
			UiTheme theme,
			System.Action<string> apply)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			if (ids == null || ids.Length == 0)
			{
				return;
			}

			if (labels == null || labels.Length != ids.Length)
			{
				labels = ids;
			}

			UiDropdown field = UiDropdown.Create(section.ContentTransform, labels, theme);
			field.SetValueSilently(IndexOfId(ids, current));
			field.OnValueChanged(index =>
			{
				if (index < 0 || index >= ids.Length)
				{
					return;
				}

				apply(ids[index] ?? string.Empty);
			});
			section.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}

		private static int IndexOfId(string[] ids, string current)
		{
			string value = current ?? string.Empty;
			for (int i = 0; i < ids.Length; i++)
			{
				if (string.Equals(ids[i] ?? string.Empty, value, System.StringComparison.Ordinal))
				{
					return i;
				}
			}

			return 0;
		}

		private static void DrawIntField(
			UiStack section,
			string label,
			int current,
			UiTheme theme,
			string hoverKey,
			System.Action<int> apply)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(section.ContentTransform,
				current.ToString(CultureInfo.InvariantCulture), theme);
			section.Add(field.FixedHeight(28f));
			field.OnEndEdit(value =>
			{
				if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
				{
					return;
				}

				apply(parsed);
			});
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}

		/// <summary>Browse / Clear for a project-local map backdrop PNG.</summary>
		private static void DrawBackgroundField(
			UiStack section, AdventureSession adventure, AdventureFileModel file, UiTheme theme)
		{
			section.Add(UiLabel.Create(section.ContentTransform, "Background image", theme, 13).FixedHeight(20f));
			section.Add(UiLabel.Create(section.ContentTransform,
				AdventureMapRules.HasCustomBackground(file)
					? file.Background
					: "Host art (no custom PNG).",
				theme, 12).FixedHeight(20f));
			UiStack row = UiStack.Horizontal(section.ContentTransform, theme, spacing: 4f, padding: 0f);
			section.Add(row.FixedHeight(28f));
			UiButton browse = UiButton.Create(row.ContentTransform, "Browse PNG",
				() => AdventureBackground.Pick(adventure), theme, primary: false);
			row.Add(browse.Grow());
			LabHoverInfo.Bind(browse.GameObject, "adventure.background.Browse");
			if (AdventureMapRules.HasCustomBackground(file))
			{
				UiButton clear = UiButton.Create(row.ContentTransform, "Clear",
					() => AdventureBackground.Clear(adventure), theme, primary: false);
				row.Add(clear.FixedWidth(80f));
				LabHoverInfo.Bind(clear.GameObject, "adventure.background.Clear");
			}
		}

		private static void DrawBoundsFields(UiStack section, AdventureFileModel file, UiTheme theme)
		{
			section.Add(UiLabel.Create(section.ContentTransform, "Camera bounds", theme, 13).FixedHeight(20f));
			DrawFloatField(section, "Min X", file.MinX, theme, "adventure.bounds.MinX", value =>
			{
				file.MinX = value;
				AdventureMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AdventureSetupViewport.Refresh();
			});
			DrawFloatField(section, "Min Y", file.MinY, theme, "adventure.bounds.MinY", value =>
			{
				file.MinY = value;
				AdventureMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AdventureSetupViewport.Refresh();
			});
			DrawFloatField(section, "Max X", file.MaxX, theme, "adventure.bounds.MaxX", value =>
			{
				file.MaxX = value;
				AdventureMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AdventureSetupViewport.Refresh();
			});
			DrawFloatField(section, "Max Y", file.MaxY, theme, "adventure.bounds.MaxY", value =>
			{
				file.MaxY = value;
				AdventureMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AdventureSetupViewport.Refresh();
			});
			section.Add(UiButton.Create(section.ContentTransform, "Fit bounds to nodes", () =>
			{
				AdventureMapRules.FitBoundsToNodes(file);
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
				AdventureSetupViewport.Refresh();
			}, theme, primary: false).FixedHeight(28f));
		}

		private static void DrawFloatField(
			UiStack section,
			string label,
			float current,
			UiTheme theme,
			string hoverKey,
			System.Action<float> apply)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(section.ContentTransform,
				current.ToString("0.###", CultureInfo.InvariantCulture), theme);
			section.Add(field.FixedHeight(28f));
			field.OnEndEdit(value =>
			{
				if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
				{
					return;
				}

				apply(parsed);
			});
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}

		/// <summary>
		/// Discovers <see cref="AdventureFileModel.MapPrefab"/>'s node ids and adds a blank row
		/// for any not already present (Phase 2/3 "Node discovery" lock). Never removes rows.
		/// Skipped on an authored map -- those ids come from the Setup board.
		/// </summary>
		internal static void ScaffoldNodes(AdventureFileModel file)
		{
			if (file == null || file.AuthoredMap)
			{
				return;
			}

			List<string> ids = AdventureNodeDiscovery.DiscoverNodeIds(file.MapPrefab, out string error);
			if (error != null)
			{
				LokrLab.Lab.SetStatus("Adventure: " + error);
				return;
			}

			int added = file.MergeDiscoveredNodes(ids);
			LokrLab.Lab.SetStatus(added > 0
				? "Adventure: added " + added + " node" + (added == 1 ? "" : "s") + " from " + file.MapPrefab + "."
				: "Adventure: " + file.MapPrefab + " has no new nodes to add.");
		}

		/// <summary>Comma-joins a quest id list for display in a single text field. Empty list -> empty string.</summary>
		private static string JoinList(List<string> values)
		{
			return values != null ? string.Join(", ", values.ToArray()) : string.Empty;
		}

		/// <summary>Splits a comma-separated field back into a quest id list, trimming and dropping empties.</summary>
		private static List<string> SplitList(string value)
		{
			List<string> result = new List<string>();
			if (string.IsNullOrEmpty(value))
			{
				return result;
			}

			foreach (string part in value.Split(','))
			{
				string trimmed = part.Trim();
				if (!string.IsNullOrEmpty(trimmed))
				{
					result.Add(trimmed);
				}
			}

			return result;
		}
	}
}
