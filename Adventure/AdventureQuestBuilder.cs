using System;
using System.Collections.Generic;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Heroes;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Loot;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using Ironhide.Legends.Model.Metagame.Results;
using Ironhide.Legends.Utils;
using Ironhide.Legends.View.Map;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Builds a real <c>MapQuestDefinition</c> directly in C# from an <see cref="AdventureQuestModel"/>
	/// -- adventure-creator.md Phase 7, 7a schema lock. No Lua involved: <c>MapQuestDefinition</c>/
	/// <c>Cinematic</c>/<c>ResultProvider</c> are already plain C# types with <c>Func</c>/<c>Action</c>
	/// fields once built, exactly like the Phase 6c tavern port this mirrors.
	/// </summary>
	/// <remarks>
	/// Every shape decision here is a verified port of <c>WolfRoad</c>'s real Lua (checked against
	/// the decompiled source and the actual dumped script, not guessed): fixed
	/// <c>canAbandonCombat = false</c>, <c>onReach</c> writes <c>diffVariant</c> and
	/// <c>variant</c> (the latter is what <c>EncounterDefinition.CheckCanSpawn</c> matches against
	/// <c>variant-quest-context</c> on the room's own spawn rows -- not a Lua-catalog reader) and
	/// copies <c>quest.encounters</c> onto the live status, <c>onWinCombat</c> <c>ShowRewards</c>s
	/// then <c>GoToVictoryScreen</c> when the live node is <c>boss</c> (Lab maps can put any combat
	/// quest there; vanilla WolfRoad never sits on Forest's boss), <c>onLeaveCombat</c> only
	/// <c>ShowRewards</c>s, both via the real 3-arg
	/// <c>ShowRewards(string, Func&lt;ResultProvider&gt;, Func&lt;Dictionary&lt;string,object&gt;&gt;)</c>
	/// overload (the <c>Func&lt;bool&gt;</c> one throws -- dead code, must not be used), and the
	/// success reward keeps <c>WolfRoad</c>'s own two-tier (simple/complex) split rather than
	/// flattening it. <c>consumesDay</c> is deliberately left unset, matching <c>WolfRoad</c> exactly
	/// (confirmed null-safe at its only call site, <c>MapLogicComponentNew</c>).
	/// </remarks>
	internal static class AdventureQuestBuilder
	{
		/// <summary>
		/// Real, confirmed-empty, fully-walkable vanilla arena template (16x20 hex board, zero
		/// baked heroes/enemies/cinematic units) -- the same host Sandbox/Play already use for
		/// standalone Lab Encounter testing (sandbox-workstation.md), reused here as the physical
		/// room whenever a quest names a <see cref="AdventureQuestModel.LabEncounterId"/> instead
		/// of a specific vanilla room. A real asset-bundle name, unlike a Lab project's own folder
		/// id -- see <see cref="AdventureEncounterCatalog"/>'s remarks for why that distinction
		/// matters (confirmed in-game 2026-08-19: a bare Lab project id here NREs the room load).
		/// </summary>
		internal const string EmptyArenaTemplate = "fighttesterempty";

		/// <summary>
		/// <see cref="MapQuestStatus.context"/> key <see cref="Patches.AdventureQuestEncounterOverridePatch"/>
		/// reads back (via <c>EncounterManager.QuestStatus.context</c>, the same live-status read
		/// <c>EncounterSpawnContext.Campaign()</c> already proves works from inside this same
		/// patch family) to know which Lab Encounter project substitutes into this fight.
		/// </summary>
		internal const string LabEncounterContextKey = "lokrLabEncounterId";

		/// <summary>Map-side cinematic helper used for onReach / ShowRewards / IsNodeBossI.</summary>
		private static readonly CinematicMapHelper Helper = new CinematicMapHelper();

		/// <summary>Fight-side cinematic helper -- <c>GoToVictoryScreen</c> lives here, not on <see cref="Helper"/>.</summary>
		private static readonly CinematicHelper FightHelper = new CinematicHelper();

		/// <summary>Builds one <c>MapQuestDefinition</c>, or null when the model is missing required fields.</summary>
		internal static MapQuestDefinition Build(AdventureQuestModel model)
		{
			if (model == null || string.IsNullOrWhiteSpace(model.Id))
			{
				return null;
			}

			bool usesLabEncounter = !string.IsNullOrWhiteSpace(model.LabEncounterId);
			if (!usesLabEncounter && string.IsNullOrWhiteSpace(model.Encounter))
			{
				return null;
			}

			string roomName = usesLabEncounter ? EmptyArenaTemplate : model.Encounter;
			string labEncounterId = model.LabEncounterId;

			MapQuestDefinition quest = new MapQuestDefinition
			{
				id = model.Id,
				shouldRun = status => !status.visited,
				canAbandonCombat = status => false,
				autoRevealWhenClose = status => true,
				isBlocked = status => false,
				canReenter = status => false,
				init = InitVisualState,
				encounters = new List<string> { roomName },
				kindFlag = string.IsNullOrWhiteSpace(model.Kind) ? "Combat" : model.Kind,
				tags = model.Tags != null ? new List<string>(model.Tags) : new List<string> { "COMBAT" },
				revealDistance = model.RevealDistance > 0f ? model.RevealDistance : 1f
			};

			if (!string.IsNullOrWhiteSpace(model.Visual))
			{
				quest.visual = model.Visual;
			}

			quest.AddCinematic("onReach", Helper.Cinematic(new List<CinematicItem>
			{
				new CinematicItemWithDelegate(delegate(CinematicManager manager, CinematicItemWithDelegate item)
				{
					bool complex = IsComplex();
					MapQuestStatus status = Helper.CurrentQuestStatus();
					status.context.SetObject(
						AdventureQuestOnReachRules.DiffVariantContextKey,
						AdventureQuestOnReachRules.DiffVariantValue(complex));
					status.context.SetObject(
						AdventureQuestOnReachRules.VariantContextKey,
						(string)Helper.RandomItem(AdventureQuestOnReachRules.RoomVariants));
					status.encounters = quest.encounters;
					if (usesLabEncounter)
					{
						status.context.SetObject(LabEncounterContextKey, labEncounterId);
					}

					item.isDone = true;
				})
			}));

			ResultProvider successProvider = new AdventureQuestResultProvider(model, forLeave: false);
			ResultProvider leaveProvider = new AdventureQuestResultProvider(model, forLeave: true);

			quest.AddCinematic("onWinCombat", Helper.Cinematic(new List<CinematicItem>
			{
				Helper.ShowRewards(
					"MAP_RESULT_TITLE_VICTORY",
					() => successProvider,
					() => new Dictionary<string, object> { { "complex", IsComplex() } }),
				Helper.ConditionalIf(
					() => Helper.IsNodeBossI(),
					FightHelper.GoToVictoryScreen())
			}));

			quest.AddCinematic("onLeaveCombat", Helper.Cinematic(new List<CinematicItem>
			{
				Helper.ShowRewards(
					"MAP_RESULT_TITLE_LEAVE",
					() => leaveProvider,
					() => new Dictionary<string, object>())
			}));

			return quest;
		}

		/// <summary>Port of <c>Helper.QuestDefinition()</c>'s own <c>init</c> lambda -- sets the node's visual state and reveals it if due.</summary>
		private static void InitVisualState(MapQuestStatus status)
		{
			MapNodeDataComponent node = MonoSingleton<NewMapManagerComponent>.Instance.FindNodeByQuestInstanceId(status.questInstanceId);
			if (node == null)
			{
				return;
			}

			string visualState = status.context.GetObject("visualState") as string ?? "default";
			node.SetVisualState(visualState);
			bool revealed = status.context.GetInt("visualRevealed") > 0;
			MapQuestDefinition definition = MetagameManager.instance.MapManager.GetMapQuestDefinition(status.questName);
			if (revealed || (definition != null && definition.startRevealed))
			{
				node.RevealNode();
			}
		}

		/// <summary>
		/// Dev-only test override for <see cref="IsComplex"/>: null (default) uses the real
		/// <c>PartyStars</c> check; forcing true/false lets a tester exercise both reward tiers
		/// without needing to actually level a party past <c>starLimit.normal</c>. Exposed via
		/// SRDebugger by <see cref="Patches.AdventureRewardTierCheatsPatch"/> -- never set from
		/// normal gameplay code.
		/// </summary>
		internal static bool? DebugForceComplex;

		/// <summary>The same difficulty check <c>WolfRoad</c> makes at both <c>onReach</c> and <c>onWinCombat</c> -- re-evaluated each time, not cached, matching vanilla (party composition can change mid-fight).</summary>
		private static bool IsComplex()
		{
			if (DebugForceComplex.HasValue)
			{
				return DebugForceComplex.Value;
			}

			int stars = Helper.PartyStars();
			int limit = ResolveIntConfig("starLimit.normal");
			return stars >= limit;
		}

		/// <summary>Resolves a dotted <c>Config</c> key to a live int, or 0 when the key or its closure is missing.</summary>
		internal static int ResolveIntConfig(string key)
		{
			if (string.IsNullOrWhiteSpace(key))
			{
				return 0;
			}

			Func<int> func = MetagameManager.instance.MapManager.Config.GetConfig<Func<int>>(key);
			return func != null ? func() : 0;
		}

		/// <summary>Resolves a dotted <c>Config</c> key to a live float, or 0 when the key or its closure is missing.</summary>
		internal static float ResolveFloatConfig(string key)
		{
			if (string.IsNullOrWhiteSpace(key))
			{
				return 0f;
			}

			Func<float> func = MetagameManager.instance.MapManager.Config.GetConfig<Func<float>>(key);
			return func != null ? func() : 0f;
		}

		/// <summary>
		/// Resolves a dotted <c>Config</c> key to a live bool, or false when the key or its closure
		/// is missing. Some vanilla <c>Config</c> entries (e.g. <c>rewards.itemChance.mid</c>, a
		/// coin-flip) are authored as Lua functions returning a real boolean rather than 0/1 -- Lua
		/// call sites do the <c>and 1 or 0</c> conversion themselves (see <c>sample-WolfRoad.lua.txt</c>).
		/// Requesting <see cref="ResolveIntConfig"/> against one of these throws inside MoonSharp's
		/// own <c>DynValueToObjectOfType</c> ("cannot convert a boolean to a clr type System.Int32"),
		/// confirmed via a live in-game reward-tier soft-lock -- this must be used for any key whose
		/// underlying closure returns bool, not int.
		/// </summary>
		internal static bool ResolveBoolConfig(string key)
		{
			if (string.IsNullOrWhiteSpace(key))
			{
				return false;
			}

			Func<bool> func = MetagameManager.instance.MapManager.Config.GetConfig<Func<bool>>(key);
			return func != null && func();
		}
	}

	/// <summary>
	/// C#-native <see cref="ResultProvider"/> for a Phase 7 quest -- the same real <c>Result</c>
	/// subclasses (<see cref="GuildAttributeResult"/>/<see cref="UnitGainXPResult"/>/<see cref="ItemResult"/>/
	/// <see cref="DarknessModifiedResult"/>/<see cref="UnitAttributeResult"/>) vanilla's own Lua results
	/// build, constructed directly instead of parsed from a MoonSharp table.
	/// </summary>
	internal sealed class AdventureQuestResultProvider : ResultProvider
	{
		private readonly AdventureQuestModel model;
		private readonly bool forLeave;

		internal AdventureQuestResultProvider(AdventureQuestModel model, bool forLeave)
		{
			this.model = model;
			this.forLeave = forLeave;
		}

		public List<Result> Get(Dictionary<string, object> param)
		{
			List<Result> results = new List<Result>();
			if (forLeave)
			{
				results.Add(new DarknessModifiedResult(AdventureQuestBuilder.ResolveIntConfig(model.LeaveDarknessKey)));
				AddCheckInjuries(results);
				return results;
			}

			bool complex = param != null && param.TryGetValue("complex", out object raw) && raw is bool flag && flag;
			string lootTier = complex ? model.ComplexLootTier : model.SimpleLootTier;
			string xpTier = complex ? model.ComplexXpTier : model.SimpleXpTier;
			string itemLootTableId = complex ? model.ComplexItemLootTableId : model.SimpleItemLootTableId;

			results.Add(new GuildAttributeResult("loot", AdventureQuestBuilder.ResolveFloatConfig("rewards.loot." + NormalizeTier(lootTier))));
			results.Add(new UnitGainXPResult(AdventureQuestBuilder.ResolveFloatConfig("rewards.starXp." + NormalizeTier(xpTier))));
			AddCheckInjuries(results);
			AddItemReward(results, itemLootTableId);
			return results;
		}

		/// <summary>Same per-hero <c>deaths_in_fights</c> -&gt; <c>-1 health_max</c> conversion as <c>ResultLuaHelper.ParseCheckInjuriesResult</c>.</summary>
		private static void AddCheckInjuries(List<Result> results)
		{
			foreach (Hero hero in MetagameManager.instance.HeroManager.GetAllHeroes())
			{
				float deaths = hero.stats.GetStatValue("deaths_in_fights");
				if (deaths > 0f)
				{
					results.Add(new UnitAttributeResult("health_max", -1, hero));
					hero.stats.SetStatValue("deaths_in_fights", 0f);
					hero.stats.IncreseStatValue("total_deaths", deaths);
				}
			}
		}

		/// <summary>
		/// WolfRoad's own quantity-gate: the item only rolls when the configured chance key
		/// resolves non-zero (default <c>rewards.itemChance.mid</c>, a 0/1 coin-flip) -- not an
		/// unconditional draw. Draws the named vanilla <c>LootTables</c> id directly via
		/// <c>InventoryManager.GetLootTable(id).Get()</c>, the same roll <c>StoreContentFromLootTable</c>
		/// itself performs once it reaches the named sublist.
		/// </summary>
		private void AddItemReward(List<Result> results, string itemLootTableId)
		{
			if (string.IsNullOrWhiteSpace(itemLootTableId))
			{
				return;
			}

			if (!AdventureQuestBuilder.ResolveBoolConfig(model.ItemChanceKey))
			{
				return;
			}

			LootTable table = MetagameManager.instance.InventoryManager.GetLootTable(itemLootTableId);
			if (table == null)
			{
				return;
			}

			foreach (LootTable.LootItem lootItem in table.Get().GetItems())
			{
				results.Add(new ItemResult(lootItem.itemId, lootItem.quantity));
			}
		}

		private static string NormalizeTier(string tier)
		{
			return string.IsNullOrWhiteSpace(tier) ? "low" : tier.Trim();
		}
	}
}
