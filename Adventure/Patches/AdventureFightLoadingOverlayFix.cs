using HarmonyLib;
using Ironhide.Legends;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Utils;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Dismisses the loading overlay once an Adventure Play fight is confirmed ready.</summary>
	/// <remarks>
	/// <c>EmbeddedFightEndTransitionPatch</c> (LokrCharacterLab) fully replaces
	/// <c>TransitionSceneComponent.TransitionToNextScene</c> while <see cref="AdventurePlay.IsActive"/>
	/// -- "always swallows the Single load" per its own doc comment -- redirecting to
	/// <see cref="AdventurePlay.HandleTransition"/>'s additive <c>EmbeddedSceneHost</c> load instead.
	/// Vanilla's own <c>TransitionToNextScene</c> is what calls <c>FadeScreen.ShowFadeIn</c> to
	/// dismiss the loading overlay after a Single load completes -- skipped entirely here, so
	/// whatever showed the overlay before the transition (<c>ShowFadeOut</c>, elsewhere) never gets a
	/// matching dismiss call, leaving an infinite loading screen. This is the same family of bug as
	/// docs/issues/resolved/campaign-fight-loading-stuck.md and lab-reopen-loading-screen-stuck.md
	/// (both resolved by an explicit <c>ShowFadeIn</c>/transition-state reset once loading is
	/// actually done, not by touching combat logic).
	///
	/// Gated on <c>Stage.StartFight</c> being reached -- the same proven-safe "combat is now
	/// actually ready" signal <c>EncounterCampaignSpawnPatch</c> already uses for its own
	/// InitiativeBar fix, avoiding the "flash an incomplete fight" risk noted in
	/// campaign-fight-loading-stuck.md's own proposed solution.
	/// </remarks>
	[HarmonyPatch(typeof(Stage), nameof(Stage.StartFight))]
	internal static class AdventureFightLoadingOverlayFix
	{
		private static void Postfix()
		{
			if (!AdventurePlay.IsActive)
			{
				return;
			}

			if (MonoSingleton<FadeScreen>.IsInstanceValid)
			{
				MonoSingleton<FadeScreen>.Instance.ShowFadeIn();
			}
		}
	}
}
