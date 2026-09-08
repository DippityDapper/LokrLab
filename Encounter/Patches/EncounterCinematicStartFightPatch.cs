using System;
using HarmonyLib;
using Ironhide.Legends.Model.Game;

namespace LokrLab.Encounter.Patches
{
	/// <summary>
	/// Gates the real <see cref="Stage.StartFight"/> on an armed <c>OnStartCinematic</c>, reproducing
	/// vanilla's own shape: the authored cinematic runs first, and its own <c>startFight</c> leaf is
	/// what actually unblocks the fight.
	/// </summary>
	/// <remarks>
	/// Encounter Creator Phase 27. Applies uniformly to every caller that arms
	/// <see cref="EncounterCinematic"/> (Sandbox/Setup via <c>EncounterRoster.Spawn</c>, a locked
	/// campaign override, or an Adventure-quest Lab Encounter substitution) -- no separate
	/// Lab-embed gate is needed, since <see cref="EncounterCinematic.HasPendingOnStart"/> is false
	/// for a real, untouched vanilla room that never called <see cref="EncounterCinematic.Arm"/> in
	/// the first place.
	///
	/// Default Harmony priority (400) deliberately runs after the two priority-600 prefixes that
	/// spawn combatants and apply terrain/props for this same <c>Stage.StartFight</c> hook
	/// (<c>EmbeddedFightStartFightSpawnPatch</c>, <c>AdventureQuestEncounterOverridePatch</c>'s own
	/// <c>ApplyTerrainAfterBoardExistsPatch</c>) -- an authored <c>move</c>/<c>animate</c> step needs
	/// those units and hexes to already exist.
	///
	/// Re-entrancy: the compiled <c>startFight</c> leaf calls the real <c>Stage.StartFight()</c> once
	/// the sequence reaches it, which re-enters this same Harmony-patched method. <see cref="allowReentry"/>
	/// lets that second call through instead of gating it again. <see cref="CinematicCurtainStartFightPatch"/>
	/// stays untouched as the safety net for fights with no authored <c>OnStartCinematic</c> at all;
	/// it checks <see cref="JustGatedThisCall"/> to tell the intercepted call apart from a real one,
	/// since Harmony still runs every patch's Postfix on the intercepted call too (a prefix returning
	/// <c>false</c> only skips the original method and any lower-priority prefixes -- it does not skip
	/// other patch classes' Postfixes on the same method). Confirmed in-game 2026-08-21: without this
	/// guard, the curtain patch's Postfix logged "lowered the curtain" on the very first (gated) call,
	/// before the OnStart cinematic's own intro beat had even started, leaving the whole intro
	/// unprotected -- the player could click/pan/zoom through it start to finish.
	/// </remarks>
	[HarmonyPatch(typeof(Stage), nameof(Stage.StartFight))]
	internal static class EncounterCinematicStartFightPatch
	{
		[ThreadStatic]
		private static bool allowReentry;

		/// <summary>True only while a Postfix on this same Harmony patch target is reacting to the call this Prefix just gated (returned false for), not a real <see cref="Stage.StartFight"/>.</summary>
		[ThreadStatic]
		internal static bool JustGatedThisCall;

		private static bool Prefix(Stage __instance)
		{
			JustGatedThisCall = false;

			if (allowReentry)
			{
				allowReentry = false;
				return true;
			}

			bool pending = EncounterCinematic.HasPendingOnStart();
			if (!pending)
			{
				return true;
			}

			JustGatedThisCall = true;
			Stage stage = __instance ?? Stage.instance;
			LokrLabPlugin.Log.LogInfo("EncounterCinematicStartFightPatch: gating Stage.StartFight for an armed OnStartCinematic.");
			EncounterCinematic.PlayOnStart(stage, () =>
			{
				Stage realStage = stage ?? Stage.instance;
				if (realStage == null)
				{
					LokrLabPlugin.Log.LogWarning("EncounterCinematicStartFightPatch: no Stage to start the fight on -- OnStartCinematic's startFight step could not unblock it.");
					return;
				}

				allowReentry = true;
				try
				{
					realStage.StartFight();
				}
				finally
				{
					allowReentry = false;
				}
			});
			return false;
		}
	}
}
