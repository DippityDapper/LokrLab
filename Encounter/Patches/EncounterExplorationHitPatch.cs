using HarmonyLib;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace LokrLab.Encounter.Patches
{
	/// <summary>Wakes a parked exploration pocket when one of its members is hit or damaged.</summary>
	/// <remarks>
	/// Parked units stay <c>NOT_IN_INITIATIVE_BAR</c> but are still targetable, so a ranged hit
	/// can kill them without aggro. Pocket wake is the same path as aggro / trigger hex (music and
	/// cinematic included). See docs/issues/resolved/encounter-pocket-aggro-skips-trigger-music.md.
	/// </remarks>
	[HarmonyPatch(typeof(Unit), nameof(Unit.DoHit))]
	internal static class EncounterExplorationHitPatch
	{
		private static void Postfix(Unit __instance, HitExecution hitExecution)
		{
			if (__instance == null || hitExecution == null || hitExecution.hitData == null
				|| !hitExecution.hitData.hit)
			{
				return;
			}

			EncounterExploration.WakeIfParked(__instance, hitExecution.hitData.source);
		}
	}

	/// <summary>Wakes a parked pocket on any positive damage, covering skills that skip <c>DoHit</c>.</summary>
	/// <remarks>Same wake path as <see cref="EncounterExplorationHitPatch"/>. Idempotent if both fire for one attack.</remarks>
	[HarmonyPatch(typeof(Unit), nameof(Unit.DoDamage))]
	internal static class EncounterExplorationDamagePatch
	{
		private static void Postfix(Unit __instance, float damage)
		{
			if (__instance == null || damage <= 0f)
			{
				return;
			}

			EncounterExploration.WakeIfParked(__instance, null);
		}
	}
}
