using System;
using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.View.Map;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Additively appends every Lab-authored adventure into the resolved quest-assigner config so it can actually be selected and played.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 1c / 3b. Postfixes
	/// <see cref="MapQuestAssignerPerNodeList"/>'s constructor -- the point where vanilla's own
	/// <c>parent</c>/<c>includedAdventures</c> chain has already been resolved into the final, flat
	/// <c>Config</c> (<see cref="MapQuestAssignerPerNodeList.LoadedConfig"/> exposes the same object
	/// this postfix mutates in place). <see cref="GameManager.LoadedQuestAssigner"/> constructs this
	/// exactly once per game session and caches it, so this patch also runs once per session.
	///
	/// Never touches an existing vanilla <c>AdventureConfig</c> entry -- only appends entries whose
	/// id doesn't already exist, so a Lab folder can never shadow or corrupt a real campaign adventure.
	///
	/// <c>newMapGenerationConfig</c> must never be null even though v1's schema has no map-generation
	/// fields: <c>MapQuestAssignerPerNodeList.AssignQuests</c> unconditionally calls
	/// <c>RoadAssignerHelper.Assign(adventureConfig.newMapGenerationConfig)</c> regardless of
	/// <c>enabled</c>, and that method NREs on a null argument. An empty (not null) <c>roads</c> list
	/// makes <c>Assign</c> a true no-op -- confirmed by reading its body directly.
	///
	/// <c>RoadQuestAssigner.Assign</c>'s fallback-to-default only fires when a node's
	/// <c>questGroup</c> is exactly <c>null</c> (<c>if (questGroup == null) questGroup =
	/// config.defaultQuestGroup;</c>) -- confirmed in-game 2026-08-18 the hard way, a real crash
	/// (<c>Exception: Could not find definition for quest group  in node zog3-zog5</c>,
	/// uncaught inside <c>NewMapManagerComponent.Start</c>, which then left the map manager
	/// half-initialized and <c>UIMapNavProxy</c> NREing every frame). <see cref="AdventureNodeModel.QuestGroup"/>
	/// defaults to <c>""</c>, never null, so a blank Lab node was looking up a group literally
	/// named <c>""</c> instead of falling through. Blank strings are normalized to <c>null</c> below
	/// so the fallback actually triggers, and <c>defaultQuestGroup</c>/<c>defaultEmergentQuestGroup</c>
	/// are guaranteed to resolve to a real, always-present <see cref="ReservedEmptyGroupName"/> group
	/// when the file leaves them blank (Phase 2's schema requires "may be an empty named group," not
	/// "may be blank" -- the Lab never actually created that named group until this fix).
	/// </remarks>
	[HarmonyPatch(typeof(MapQuestAssignerPerNodeList), MethodType.Constructor, new[] { typeof(string), typeof(Func<string, string>) })]
	internal static class AdventureQuestAssignerInjectPatch
	{
		/// <summary>Always-present, always-empty quest group every injected adventure gets, used whenever the file leaves a default group name blank.</summary>
		private const string ReservedEmptyGroupName = "__lokrEmpty";

		private static void Postfix(MapQuestAssignerPerNodeList __instance)
		{
			if (!(__instance.LoadedConfig is MapQuestAssignerPerNodeList.Config config))
			{
				return;
			}

			if (config.adventures == null)
			{
				config.adventures = new List<MapQuestAssignerPerNodeList.AdventureConfig>();
			}

			foreach (AdventureCampaignRegistry.Entry entry in AdventureCampaignRegistry.ScanAll())
			{
				if (config.adventures.Exists(a => a != null && a.id == entry.Id))
				{
					continue;
				}

				config.adventures.Add(BuildAdventureConfig(entry.Id, entry.File));
			}
		}

		private static MapQuestAssignerPerNodeList.AdventureConfig BuildAdventureConfig(string id, AdventureFileModel file)
		{
			MapQuestAssignerPerNodeList.AdventureConfig config = new MapQuestAssignerPerNodeList.AdventureConfig
			{
				id = id,
				level = 1,
				defaultQuest = file.DefaultQuest,
				defaultQuestGroup = !string.IsNullOrEmpty(file.DefaultQuestGroup) ? file.DefaultQuestGroup : ReservedEmptyGroupName,
				defaultEmergentQuestGroup = !string.IsNullOrEmpty(file.DefaultEmergentQuestGroup) ? file.DefaultEmergentQuestGroup : ReservedEmptyGroupName,
				questGroups = new List<MapQuestAssignerPerNodeList.ConfigQuestGroup>
				{
					new MapQuestAssignerPerNodeList.ConfigQuestGroup { name = ReservedEmptyGroupName, quests = new List<string>() }
				},
				nodes = new List<MapQuestAssignerPerNodeList.ConfigNode>(),
				globalQuests = new List<string>(),
				mapPrefab = file.MapPrefab,
				newMapGenerationConfig = new MapQuestAssignerPerNodeList.NewMapGeneration
				{
					enabled = false,
					roads = new List<MapQuestAssignerPerNodeList.NewMapGeneration.Road>(),
					rules = new List<MapQuestAssignerPerNodeList.NewMapGeneration.Rule>(),
					refineRules = new List<MapQuestAssignerPerNodeList.NewMapGeneration.Rule>()
				},
				emergentInterruptChance = file.EmergentInterruptChance,
				limits = new List<MapQuestAssignerPerNodeList.Limit>(),
				mapOrientation = null,
				guild = new MapQuestAssignerPerNodeList.ConfigGuild { food = file.GuildFood, loot = file.GuildLoot },
				inventory = file.Inventory != null ? new List<string>(file.Inventory) : new List<string>()
			};

			if (file.QuestGroups != null)
			{
				foreach (AdventureQuestGroupModel group in file.QuestGroups)
				{
					if (group == null || string.IsNullOrEmpty(group.Name)
						|| string.Equals(group.Name, ReservedEmptyGroupName, StringComparison.Ordinal))
					{
						continue;
					}

					config.questGroups.Add(new MapQuestAssignerPerNodeList.ConfigQuestGroup
					{
						name = group.Name,
						quests = group.Quests != null ? new List<string>(group.Quests) : new List<string>()
					});
				}
			}

			if (file.Nodes != null)
			{
				foreach (AdventureNodeModel node in file.Nodes)
				{
					if (node == null || string.IsNullOrEmpty(node.NodeId))
					{
						continue;
					}

					List<MapQuestAssignerPerNodeList.ConfigQuest> quests = new List<MapQuestAssignerPerNodeList.ConfigQuest>();
					if (node.Quests != null)
					{
						foreach (string questName in node.Quests)
						{
							if (!string.IsNullOrEmpty(questName))
							{
								quests.Add(new MapQuestAssignerPerNodeList.ConfigQuest { name = questName });
							}
						}
					}

					config.nodes.Add(new MapQuestAssignerPerNodeList.ConfigNode
					{
						name = node.NodeId,
						questGroup = !string.IsNullOrEmpty(node.QuestGroup) ? node.QuestGroup : null,
						emergentQuestGroup = null,
						quests = quests,
						forcedQuest = node.ForcedQuest,
						tags = new List<string>()
					});
				}
			}

			return config;
		}
	}
}
