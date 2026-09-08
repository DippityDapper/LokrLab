using UnityEngine.SceneManagement;
using LokrLab.Encounter;

namespace LokrLab.Adventure.Patches
{
	/// <summary>
	/// Atlas scene-load entry point (atlas-creator.md Phases 2/4): populates the real vanilla atlas
	/// with every Adventure Node resolved onto it, and builds the switch-arrow overlay if there is more
	/// than one atlas to cycle through. Actual scene mutation lives in <see cref="AtlasRuntimePopulator"/>
	/// (shared with mid-session atlas switches); this class only owns the one-time-per-load wiring.
	/// </summary>
	/// <remarks>
	/// The scene's actual runtime name is <c>krlegendsatlasscreen</c> (lowercase) despite the
	/// mixed-case <c>KRLegendsAtlasScreen</c> identifier vanilla's own <c>SceneDB</c> uses to key into
	/// its scene-bundle lookup -- matched case-insensitively here for that reason (confirmed 2026-08-22
	/// diagnostic dump). Tapping an injected polaroid runs vanilla's own unmodified <c>SelectAdventure</c>
	/// with no Lab-launch interception at all: <see cref="AdventureDefinitionInjectPatch"/> already makes
	/// every scanned Lab adventure a real, always-unlocked <c>AdventureManager</c> id, so vanilla's own
	/// start-adventure flow (including its own overwrite-confirmation prompt) already resolves and
	/// starts it correctly. Lab encounter music is Reset here before populate: forfeit never hits
	/// <c>CheckFightEnd</c>, so the fight cue would otherwise keep playing and re-apply on the atlas
	/// playlist start.
	/// </remarks>
	internal static class AtlasPolaroidInjector
	{
		private const string AtlasSceneName = "krlegendsatlasscreen";

		/// <summary>Subscribes the atlas scene-load hook. Call once from plugin Awake.</summary>
		internal static void Register()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			SceneManager.sceneLoaded += OnSceneLoaded;
		}

		private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			if (!string.Equals(scene.name, AtlasSceneName, System.StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			EncounterMusic.Reset();
			EncounterCinematic.Reset();
			EncounterExploration.Reset();
			AtlasRuntime.OnAtlasSceneLoaded();
			AtlasSwitchOverlay.Build(scene);
		}
	}
}
