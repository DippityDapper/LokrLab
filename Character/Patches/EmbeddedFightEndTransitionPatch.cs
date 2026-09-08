using HarmonyLib;
using Ironhide.Legends;
using Ironhide.Legends.View.Screens.Transition;
using LokrLab;
using LokrLab.Adventure;

namespace LokrCharacterLab.Patches
{
	/// <summary>Keeps an embedded wipe inside the Lab. Vanilla would Single-load the victory or defeat scene.</summary>
	/// <remarks>
	/// <see cref="LevelManager.FightEndedHandler"/> starts HideHud / FadeScreen /
	/// <see cref="TransitionSceneComponent.TransitionToNextScene"/>. That loads
	/// <c>transitionscene</c> as Single, destroys the Lab, then
	/// <c>VictoryWindow.Awake</c> throws (no LEGEND hero on an ephemeral quest).
	/// <see cref="EmbeddedFightHost.OnFightEnded"/> already <c>Stop()</c>s the hole.
	/// Gate on Lab open, not only embed-active: Stop clears the embed flag before
	/// other <c>FightEnded</c> listeners run. Close Lab sets <c>IsOpen</c> false
	/// before its own transition, so that path still leaves.
	/// </remarks>
	[HarmonyPatch(typeof(LevelManager), nameof(LevelManager.FightEndedHandler))]
	internal static class EmbeddedFightEndHandlerPatch
	{
		/// <summary>Skips victory / defeat coroutines while the Lab is open.</summary>
		/// <remarks>
		/// Adventure Play lets the handler run so <c>RegisterFightResult</c> and next-encounter
		/// logic still fire; the following <c>TransitionToNextScene</c> is redirected.
		/// </remarks>
		private static bool Prefix()
		{
			if (AdventurePlay.IsActive)
			{
				return true;
			}

			return !CharacterLabScene.IsOpen && !EmbeddedFightHost.IsActive;
		}
	}

	/// <summary>Blocks <c>transitionscene</c> Single loads while the Lab is still open.</summary>
	[HarmonyPatch(typeof(TransitionSceneComponent), nameof(TransitionSceneComponent.TransitionToNextScene))]
	internal static class EmbeddedFightEndTransitionPatch
	{
		/// <summary>Skips the Single load so Close Lab (IsOpen already false) still works.</summary>
		/// <remarks>
		/// Adventure Play keeps the Lab open and needs map ↔ fight to succeed, so those
		/// destinations are redirected to an additive embed instead of blocked outright.
		/// </remarks>
		private static bool Prefix(string theBundleId, string theNextScene)
		{
			if (AdventurePlay.IsActive)
			{
				AdventurePlay.HandleTransition(theBundleId, theNextScene);
				return false;
			}

			return !CharacterLabScene.IsOpen;
		}
	}
}
