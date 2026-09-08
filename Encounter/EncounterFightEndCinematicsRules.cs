namespace LokrLab.Encounter
{
	/// <summary>Unity-free checks for whether a Lab-substituted fight still needs vanilla win/lose presentation cinematics.</summary>
	/// <remarks>
	/// Vanilla rooms author <c>OnEnd</c> / <c>OnLose</c> in encounter Lua
	/// (<c>ShowFightResume</c> / <c>ShowDefeated</c>). Lab quests host on
	/// empty-arena templates whose Lua is tester leftover, not the author's:
	/// 0.12.256 found <c>OnEnd</c> already present on <c>fighttesterempty</c>
	/// (so it did not stamp) and <c>OnLose</c> missing. A claimed vanilla room
	/// already has the real banners; leave those keys alone unless they are
	/// absent. See docs/issues/resolved/campaign-lab-encounter-skips-victory-defeat-screen.md.
	/// </remarks>
	internal static class EncounterFightEndCinematicsRules
	{
		/// <summary>True when a Lab-substituted fight should receive the default <c>OnEnd</c> cinematic.</summary>
		internal static bool NeedsOnEnd(bool labSubstitutionLive, bool hasOnEnd, bool emptyArenaHost)
		{
			return labSubstitutionLive && (emptyArenaHost || !hasOnEnd);
		}

		/// <summary>True when a Lab-substituted fight should receive the default <c>OnLose</c> cinematic.</summary>
		internal static bool NeedsOnLose(bool labSubstitutionLive, bool hasOnLose, bool emptyArenaHost)
		{
			return labSubstitutionLive && (emptyArenaHost || !hasOnLose);
		}

		/// <summary>True when HUD restore after a Lab cinematic should clear <c>LevelManager.runCinematics</c>.</summary>
		/// <remarks>
		/// Embeds skip <c>FightEndedHandler</c> and do not want vanilla OnEnd.
		/// Campaign Lab fights reuse the same HUD restore after OnStart; clearing
		/// the flag there made <c>ShowVictoryCoroutine</c> skip the banner
		/// (confirmed in-game 0.12.256, no fight-end <c>RunCinematic - PRE</c>).
		/// </remarks>
		internal static bool SuppressVanillaEndCinematics(bool embedActive)
		{
			return embedActive;
		}
	}
}
