using System;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Unity-free <c>onReach</c> context keys and boss-win end rule for a Lab-built combat quest.
	/// </summary>
	/// <remarks>
	/// Phase 7a-ii originally skipped <see cref="VariantContextKey"/> after a Lua-catalog scan found
	/// no reader for a single-room quest. That scan never saw <c>EncounterDefinition.CheckCanSpawn</c>,
	/// which matches <c>variant-quest-context</c> (e.g. <c>variant=1</c>) on cinematic and enemy
	/// spawn rows. Without this write, Forest rooms such as <c>combat_wolfRoad</c> spawn none of the
	/// gated wolves the opening cinematic still looks up, and <c>PlayInstantAnimation</c> NREs after
	/// skip-fade (black screen).
	/// </remarks>
	internal static class AdventureQuestOnReachRules
	{
		/// <summary>Quest-status context key vanilla spawn rows match via <c>variant-quest-context</c>.</summary>
		internal const string VariantContextKey = "variant";

		/// <summary>Difficulty-band key WolfRoad's Lua also writes at onReach (<c>0</c> simple / <c>1</c> complex).</summary>
		internal const string DiffVariantContextKey = "diffVariant";

		/// <summary>The four room-composition rolls WolfRoad's Lua picks with <c>RandomItem({"1","2","3","4"})</c>.</summary>
		internal static readonly string[] RoomVariants = { "1", "2", "3", "4" };

		/// <summary>Picks one of <see cref="RoomVariants"/> by wrapping <paramref name="roll"/> into range.</summary>
		internal static string PickRoomVariant(int roll)
		{
			int n = RoomVariants.Length;
			int i = ((roll % n) + n) % n;
			return RoomVariants[i];
		}

		/// <summary>WolfRoad's own <c>diffVariant</c> string: <c>1</c> when the party is at the complex star band, otherwise <c>0</c>.</summary>
		internal static string DiffVariantValue(bool complex)
		{
			return complex ? "1" : "0";
		}

		/// <summary>
		/// True when a Lab-built combat win should leave the map for the victory screen -- the
		/// reserved <c>boss</c> node, matching vanilla <c>CinematicMapHelper.IsNodeBossI</c>.
		/// </summary>
		/// <remarks>
		/// WolfRoad's own Lua only <c>ShowRewards</c>s, because vanilla never assigns it to
		/// <c>boss</c> (Forest forces <c>KrumThrone</c> there, whose <c>onWinCombat</c> is
		/// <c>GoToNextAdventure</c>). A Lab authored map can put any combat quest on <c>boss</c>;
		/// that node id is what vanilla RecalcDijkstras treats as the end, so a win there ends the
		/// run. Uses <c>GoToVictoryScreen</c> (atlas after Done), not <c>GoToNextAdventure</c>
		/// (vanilla's Forest→metagame hub chain, which a Lab adventure is not on).
		/// </remarks>
		internal static bool EndsAdventureOnWin(string lastNodeVisited)
		{
			return string.Equals(lastNodeVisited, AdventureMapRules.BossNodeId, StringComparison.Ordinal);
		}
	}
}
