using HarmonyLib;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Utils;
using UnityEngine;

namespace LokrLab.Encounter.Patches
{
	/// <summary>Lowers vanilla's own cinematic input-blocking curtain when a Lab fight actually starts.</summary>
	/// <remarks>
	/// Confirmed 2026-08-19 via decompiled source: <c>CinematicHelper.SetCurtain(bool up)</c> --
	/// a Lua-callable helper real vanilla room cinematics use -- does
	/// <c>MonoSingleton&lt;CinematicManagerComponent&gt;.Instance.curtain.SetActive(!up)</c>; nothing
	/// else in the base game ever touches that field. A real campaign room's own authored cinematic
	/// always calls <c>SetCurtain(true)</c> once its opening beat finishes, lowering (deactivating)
	/// the curtain so the player can actually interact with the fight. <c>fighttesterempty</c> (Sandbox
	/// and every Lab-quest substitution, including a polaroid-started campaign) ships the curtain
	/// active, so without this call Unity's EventSystem delivers every click to
	/// <c>ScreenHUD/Curtain</c> and nothing underneath it.
	///
	/// Not gated on Sandbox or Adventure Play. Those flags miss a real campaign fight, which is
	/// how this same curtain swallowed clicks after an OnStart cinematic on a polaroid-started
	/// Lab adventure (docs/issues/unresolved/atlas-campaign-curtain-blocks-clicks.md). A vanilla
	/// room that already lowered the curtain no-ops on <c>activeSelf</c>.
	///
	/// Encounter Creator Phase 27: this Postfix still runs, and still fires correctly, whether or
	/// not an authored <c>OnStartCinematic</c> exists. <see cref="EncounterCinematicStartFightPatch"/>'s
	/// own Prefix on this same method returns <c>true</c> (no interception) when nothing is armed,
	/// so this class stays the exact safety net it always was; when a sequence IS armed, the
	/// real <c>StartFight</c> at the <c>startFight</c> leaf is what lowers it here.
	/// </remarks>
	/// <remarks>
	/// Bug fixed 2026-08-21 (confirmed in-game): Harmony runs every patch class's Postfix on a
	/// patched method regardless of whether a different patch class's Prefix returned <c>false</c>
	/// for that same call -- a prefix returning <c>false</c> only skips the original method body and
	/// any lower-priority prefixes. This Postfix was firing (and lowering the curtain) on
	/// <see cref="EncounterCinematicStartFightPatch"/>'s gated call too, immediately at the start of
	/// the OnStart cinematic instead of only on the real call at the end, leaving the whole intro
	/// beat's input-blocking curtain down from frame one. <see cref="EncounterCinematicStartFightPatch.JustGatedThisCall"/>
	/// distinguishes the two.
	/// </remarks>
	[HarmonyPatch(typeof(Stage), nameof(Stage.StartFight))]
	internal static class CinematicCurtainStartFightPatch
	{
		private static void Postfix()
		{
			if (EncounterCinematicStartFightPatch.JustGatedThisCall)
			{
				return;
			}

			if (!MonoSingleton<CinematicManagerComponent>.IsInstanceValid)
			{
				return;
			}

			GameObject curtain = MonoSingleton<CinematicManagerComponent>.Instance.curtain;
			if (curtain != null && curtain.activeSelf)
			{
				curtain.SetActive(false);
				LokrLabPlugin.Log.LogInfo(
					"CinematicCurtainStartFightPatch: lowered the cinematic input-blocking curtain.");
			}
		}
	}
}
