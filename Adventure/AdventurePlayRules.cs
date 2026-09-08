using System;

namespace LokrLab.Adventure
{
	/// <summary>What an intercepted scene transition means while Adventure Play is embedded.</summary>
	internal enum AdventureTransitionKind
	{
		/// <summary>Map, fight, or comic — swap the additive embed and stay in the Lab.</summary>
		Internal,

		/// <summary>Victory or defeat — skip that screen and reload the map embed.</summary>
		ReturnToMap,

		/// <summary>Atlas, title, or any other leave — stop Play and stay in the Lab.</summary>
		Leave
	}

	/// <summary>Unity-free Play rules: dedicated test-slot index and scene-transition classification.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 4. Slot 99 is never a player-visible
	/// save (vanilla StartGame uses 1–3). Classification compares both SceneDB logical keys
	/// and the shipped Unity names so tests do not need SceneDB.
	/// </remarks>
	internal static class AdventurePlayRules
	{
		/// <summary>Save-slot index used only by Lab Adventure Play. Never a player-facing slot.</summary>
		internal const int TestSlotIndex = 99;

		/// <summary>Vanilla default slot, used when restoring if the captured slot was already the test slot.</summary>
		internal const int FallbackPlayerSlotIndex = 1;

		/// <summary>Classifies a <c>TransitionToNextScene</c> destination while Play is embedded.</summary>
		internal static AdventureTransitionKind Classify(string sceneName)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return AdventureTransitionKind.Leave;
			}

			string name = sceneName.Trim();
			if (IsMap(name) || IsFight(name) || IsComic(name))
			{
				return AdventureTransitionKind.Internal;
			}

			if (IsVictoryOrDefeat(name))
			{
				return AdventureTransitionKind.ReturnToMap;
			}

			return AdventureTransitionKind.Leave;
		}

		/// <summary>True when <paramref name="slotIndex"/> is the Lab test slot, so a restore must not treat it as the player's slot.</summary>
		internal static bool IsTestSlot(int slotIndex)
		{
			return slotIndex == TestSlotIndex;
		}

		/// <summary>Slot to restore after Play: the captured player slot, or slot 1 when capture already pointed at the test slot.</summary>
		internal static int RestoreSlotIndex(int capturedSlot)
		{
			return IsTestSlot(capturedSlot) ? FallbackPlayerSlotIndex : capturedSlot;
		}

		private static bool IsMap(string name)
		{
			return NamesMatch(name, "map") || NamesMatch(name, "KRLegendsMap_Roguelike");
		}

		private static bool IsFight(string name)
		{
			return NamesMatch(name, "fight") || NamesMatch(name, "KRLegendsFightGameplay02");
		}

		private static bool IsComic(string name)
		{
			return NamesMatch(name, "comic") || NamesMatch(name, "KRLegendsComic");
		}

		private static bool IsVictoryOrDefeat(string name)
		{
			return NamesMatch(name, "victory")
				|| NamesMatch(name, "defeat")
				|| NamesMatch(name, "victoryArena")
				|| NamesMatch(name, "KRLegendsVictory")
				|| NamesMatch(name, "KRLegendsVictoryArena");
		}

		/// <summary>
		/// True specifically for a win transition (not defeat) -- atlas-creator.md Phase 1. Since
		/// Play's own <c>TransitionToNextScene</c> interception (<see cref="AdventurePlay.HandleTransition"/>)
		/// swallows the real <c>victory</c>/<c>defeat</c> scene loads before <c>VictoryWindow.Awake</c>
		/// ever runs (see <see cref="Classify"/>'s <see cref="AdventureTransitionKind.ReturnToMap"/>),
		/// the destination scene name is the only win/loss signal available to Play at all; arena is
		/// excluded since Play never reaches it.
		/// </summary>
		internal static bool IsVictoryScene(string name)
		{
			return NamesMatch(name, "victory") || NamesMatch(name, "KRLegendsVictory");
		}

		private static bool NamesMatch(string left, string right)
		{
			return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
		}
	}
}
