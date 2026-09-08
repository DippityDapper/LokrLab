using HarmonyLib;
using Ironhide.Legends.Model.Metagame.Encounters;

namespace LokrLab.Encounter.Patches
{
	/// <summary>Stamps vanilla win/lose presentation after encounter Lua loads for a Lab-substituted fight.</summary>
	/// <remarks>
	/// <see cref="EncounterManager.LoadEncounterLogic"/> runs in <c>LevelManager.Start</c> after
	/// <c>InitializeEncounter</c> (where Lab substitution <see cref="EncounterCinematic.Arm"/>s)
	/// and before <c>StartEncounterFight</c>. That is the first moment
	/// <see cref="EncounterManager.EncounterLogic"/> exists. Empty-arena hosts replace tester
	/// <c>OnEnd</c>/<c>OnLose</c>; a locked vanilla room that already has those keys is left
	/// alone. See docs/issues/resolved/campaign-lab-encounter-skips-victory-defeat-screen.md.
	/// </remarks>
	[HarmonyPatch(typeof(EncounterManager), nameof(EncounterManager.LoadEncounterLogic))]
	internal static class EncounterFightEndCinematicsPatch
	{
		private static void Postfix(EncounterManager __instance, string encounter)
		{
			if (__instance == null)
			{
				return;
			}

			EncounterFightEndCinematics.EnsureDefaults(__instance.EncounterLogic, encounter);
		}
	}
}
