using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using Ironhide.Legends.Model.Metagame.Map.Quests.Lua;
using UnityEngine;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Additively registers every Lab-authored quest (Phase 7, 7a) into vanilla's own quest dictionary.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 7, 7a schema lock. Postfixes
	/// <see cref="LuaMapQuestDefinitionLoader.LoadData"/> -- confirmed the single place
	/// <c>MapManager.Init</c> reads from (<c>questDefinitions = loader.LoadData()</c>, a plain field
	/// assignment), so mutating the returned dictionary here flows straight into
	/// <c>MapManager.GetAllQuestDefinitions</c>/<c>GetMapQuestDefinition</c> exactly like the two
	/// existing campaign-injection patches (<see cref="AdventureQuestAssignerInjectPatch"/>,
	/// <see cref="AdventureDefinitionInjectPatch"/>) already do for adventures. Strictly additive:
	/// never overwrites an existing key (vanilla or another Lab project's quest), matching the
	/// 7a lock's "never claims an unported vanilla id" rule.
	/// </remarks>
	[HarmonyPatch(typeof(LuaMapQuestDefinitionLoader), nameof(LuaMapQuestDefinitionLoader.LoadData))]
	internal static class AdventureQuestInjectPatch
	{
		private static void Postfix(Dictionary<string, MapQuestDefinition> __result)
		{
			if (__result == null)
			{
				return;
			}

			foreach (AdventureCampaignRegistry.Entry entry in AdventureCampaignRegistry.ScanAll())
			{
				List<AdventureQuestModel> quests = entry.File != null ? entry.File.Quests : null;
				if (quests == null)
				{
					continue;
				}

				foreach (AdventureQuestModel model in quests)
				{
					if (model == null || string.IsNullOrWhiteSpace(model.Id))
					{
						continue;
					}

					if (__result.ContainsKey(model.Id))
					{
						Debug.LogWarning("AdventureQuestInjectPatch: '" + model.Id
							+ "' (from adventure '" + entry.Id + "') already exists -- skipped. Quest ids must not collide with a vanilla id or another Lab quest.");
						continue;
					}

					MapQuestDefinition quest = AdventureQuestBuilder.Build(model);
					if (quest == null)
					{
						Debug.LogWarning("AdventureQuestInjectPatch: could not build '" + model.Id
							+ "' (from adventure '" + entry.Id + "') -- missing id or encounter.");
						continue;
					}

					__result.Add(model.Id, quest);
				}
			}
		}
	}
}
