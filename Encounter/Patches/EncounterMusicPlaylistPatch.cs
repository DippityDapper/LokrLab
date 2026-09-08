using DarkTonic.MasterAudio;
using HarmonyLib;
using Ironhide.Legends.Model.Game;
using LokrCharacterLab;
using System.Collections.Generic;
using System.Reflection;

namespace LokrLab.Encounter.Patches
{
	/// <summary>Re-applies Lab encounter music after vanilla starts the default Music playlist.</summary>
	/// <remarks>
	/// Fight load always calls <c>StartPlaylist("Music")</c>. That is the fight loop, not the
	/// authored cue. Without this postfix the Lab cue (HUD Main Theme, a WAV, or another
	/// playlist) is overwritten as soon as the embed finishes loading — Setup and Sandbox
	/// both hear fight music. Encounter Creator Phase 26.
	/// </remarks>
	[HarmonyPatch]
	internal static class EncounterMusicPlaylistPatch
	{
		private static IEnumerable<MethodBase> TargetMethods()
		{
			foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(MasterAudio)))
			{
				if (method != null && method.Name == nameof(MasterAudio.StartPlaylist))
				{
					yield return method;
				}
			}
		}

		private static void Postfix()
		{
			EncounterMusic.OnVanillaPlaylistStarted();
		}
	}

	/// <summary>Ticks trigger-region music during Adventure Play and campaign fights.</summary>
	/// <remarks>
	/// Setup/Sandbox replace <c>Stage.Update</c> and tick there. Live fights keep vanilla
	/// Update; this postfix adds the missing consume without touching the original body.
	/// </remarks>
	[HarmonyPatch(typeof(Stage), nameof(Stage.Update))]
	internal static class EncounterMusicTickPatch
	{
		private static void Postfix(Stage __instance)
		{
			if (EmbeddedFightHost.IsActive)
			{
				return;
			}

			EncounterMusic.Tick(__instance);
		}
	}

	/// <summary>
	/// Ticks trigger-region cinematics during Adventure Play and campaign fights. Same split as
	/// <see cref="EncounterMusicTickPatch"/> -- Setup/Sandbox tick through the embed's own
	/// <c>Stage.Update</c> replacement instead. Encounter Creator Phase 27.
	/// </summary>
	[HarmonyPatch(typeof(Stage), nameof(Stage.Update))]
	internal static class EncounterCinematicTickPatch
	{
		private static void Postfix(Stage __instance)
		{
			if (EmbeddedFightHost.IsActive)
			{
				return;
			}

			EncounterCinematic.Tick(__instance);
		}
	}

	/// <summary>Stops Lab encounter music when a live fight ends so the map playlist is not stolen.</summary>
	[HarmonyPatch(typeof(Stage), nameof(Stage.CheckFightEnd))]
	internal static class EncounterMusicFightEndPatch
	{
		private static void Postfix(bool __result)
		{
			if (__result && !EmbeddedFightHost.IsActive)
			{
				EncounterMusic.Reset();
				EncounterCinematic.Reset();
				EncounterExploration.Reset();
			}
		}
	}

	/// <summary>Stops Lab encounter music on Forfeit, which never goes through <c>CheckFightEnd</c>.</summary>
	/// <remarks>
	/// Campaign forfeit loads the atlas without a true fight-end. The atlas then
	/// <c>StartPlaylist</c>s, and <see cref="EncounterMusic.OnVanillaPlaylistStarted"/> would
	/// re-apply the fight cue if watches were still armed. Atlas scene-load Reset is the other
	/// belt. See docs/issues/unresolved/campaign-lab-encounter-music-leaks-to-atlas.md.
	/// </remarks>
	[HarmonyPatch(typeof(UIOptions), nameof(UIOptions.OnPressForfeit))]
	internal static class EncounterMusicForfeitPatch
	{
		private static void Prefix()
		{
			EncounterMusic.Reset();
			EncounterCinematic.Reset();
			EncounterExploration.Reset();
		}
	}
}
