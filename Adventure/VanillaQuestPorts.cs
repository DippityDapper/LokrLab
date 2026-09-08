using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Hand-verified C# ports of real vanilla quest definitions -- adventure-creator.md Phase
	/// 7a-ii. Each port's field values are checked directly against the actual dumped Lua in
	/// <c>quests-assigners/catalog</c>, not guessed, and built through the exact same
	/// <see cref="AdventureQuestBuilder"/>/<see cref="AdventureQuestModel"/> pipeline Phase 7a-i
	/// already proved end-to-end in-game (Stage 0 of the "Finish Adventure Creator" plan,
	/// 2026-08-22) -- a real vanilla quest gets no separate code path from a Lab-authored one.
	/// </summary>
	internal static class VanillaQuestPorts
	{
		/// <summary>
		/// The real vanilla quest id this port replaces in <c>LuaMapQuestDefinitionLoader.LoadData</c>'s
		/// dictionary. See <see cref="Patches.WolfRoadPortPatch"/> for the replacement itself --
		/// unlike <see cref="Patches.AdventureQuestInjectPatch"/>'s Lab-quest injection, this
		/// deliberately overwrites an existing vanilla key rather than skip on collision.
		/// </summary>
		internal const string WolfRoadId = "WolfRoad";

		/// <summary>
		/// Verified field-for-field against <c>sample-WolfRoad.lua.txt</c>. Two Lua fields that needed
		/// a second look rather than a copy-paste:
		/// <list type="bullet">
		/// <item><description>
		/// <c>visual = "MidWolf"</c> -- real, user-visible (the map node's own graphic) --
		/// carried over via <see cref="AdventureQuestModel.Visual"/>.
		/// </description></item>
		/// <item><description>
		/// The <c>onReach</c> cinematic's <c>context.SetObject("variant", RandomItem({"1","2","3","4"}))</c>
		/// write is carried by <see cref="AdventureQuestBuilder"/> (every Lab-built combat quest,
		/// including this port). A Lua-catalog scan finds no Lua reader for a single-room quest, but
		/// <c>EncounterDefinition.CheckCanSpawn</c> matches that key against spawn-row
		/// <c>variant-quest-context</c> -- without it, <c>combat_wolfRoad</c>'s cinematic wolves never
		/// spawn and the opening cinematic NREs looking up <c>wulf02</c>/<c>wulf04</c>.
		/// </description></item>
		/// </list>
		/// </summary>
		internal static AdventureQuestModel WolfRoad()
		{
			return new AdventureQuestModel
			{
				Id = WolfRoadId,
				Kind = "Combat",
				Tags = new List<string> { "COMBAT", "EASY", "TERRAIN_PLAINS", "TERRAIN_WOODS" },
				Encounter = "combat_wolfRoad",
				RevealDistance = 1f,
				Visual = "MidWolf",
				SimpleLootTier = "low",
				SimpleXpTier = "low",
				SimpleItemLootTableId = "lowHealing",
				ComplexLootTier = "mid",
				ComplexXpTier = "mid",
				ComplexItemLootTableId = "midHealing",
				ItemChanceKey = "rewards.itemChance.mid",
				LeaveDarknessKey = "rewards.darkness.leave"
			};
		}
	}
}
