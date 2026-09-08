using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using Ironhide.Legends.Model.Metagame.Map.Quests.Lua;
using UnityEngine;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Replaces vanilla's own <c>WolfRoad</c> quest with the C# port -- adventure-creator.md Phase 7a-ii.</summary>
	/// <remarks>
	/// A separate postfix from <see cref="AdventureQuestInjectPatch"/> on purpose: that patch is
	/// strictly additive (skips on any id collision, vanilla or Lab, per the 7a lock's "never
	/// claims an unported vanilla id" rule) and stays that way for every future Lab-authored quest.
	/// This one does the opposite on purpose for exactly one, already-verified id -- overwriting
	/// the dictionary entry <c>MapManager.Init</c> reads from (<c>questDefinitions = loader.LoadData()</c>,
	/// the same single injection point both patches share) -- only after Phase 7a-i's reward-tier
	/// checkpoint (Stage 0 of "Finish Adventure Creator") was confirmed in-game against a
	/// Lab-authored quest exercising the identical builder/result-provider code path this reuses.
	/// Both postfixes target the same method and mutate the same <c>__result</c> dictionary by
	/// reference; harmless since they touch disjoint keys and Harmony runs every registered
	/// postfix regardless of the other's presence.
	/// </remarks>
	[HarmonyPatch(typeof(LuaMapQuestDefinitionLoader), nameof(LuaMapQuestDefinitionLoader.LoadData))]
	internal static class WolfRoadPortPatch
	{
		private static void Postfix(Dictionary<string, MapQuestDefinition> __result)
		{
			if (__result == null)
			{
				return;
			}

			MapQuestDefinition quest = AdventureQuestBuilder.Build(VanillaQuestPorts.WolfRoad());
			if (quest == null)
			{
				Debug.LogWarning("WolfRoadPortPatch: failed to build the C# WolfRoad replacement -- leaving vanilla's own Lua entry in place.");
				return;
			}

			__result[VanillaQuestPorts.WolfRoadId] = quest;
			Debug.Log("WolfRoadPortPatch: replaced vanilla 'WolfRoad' quest definition with the C# port.");
		}
	}
}
