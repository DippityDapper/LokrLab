using Ironhide.Legends.Model.Game;
using LokrCharacterLab;
using LokrLab.Adventure;

namespace LokrLab.Encounter
{
	/// <summary>Applies an authored Encounter's board sizing, terrain tiles, and props onto a live stage.</summary>
	/// <remarks>
	/// Extracted 2026-08-19 (`shared-encounter-runtime-api.md` Phase 2): both Sandbox's own
	/// <see cref="EncounterRoster.Spawn"/> and Adventure Play's own terrain-application step
	/// (`AdventureQuestEncounterOverridePatch.ApplyTerrainAfterBoardExistsPatch`) called
	/// <see cref="EncounterEdit.ApplyAuthoredBoard"/>/<see cref="EncounterTiles.ApplyAuthoredTiles"/>/
	/// <see cref="EncounterProps.Apply"/> independently, in the same order -- exactly the kind of
	/// duplication that let Phase 7b's fix chain drift out of sync with Sandbox's own proven
	/// sequence repeatedly in one day. One shared call site now; a future addition to this
	/// sequence needs one edit, not one per caller.
	///
	/// Deliberately does not include <see cref="EncounterForeground.Hide"/>: Sandbox hides its
	/// foreground earlier, from `EncounterParalaxPatch` (a postfix on `ParalaxPropConfigurerStatic.Generate`),
	/// specifically to avoid a one-frame flash. Folding it in here would either double-call it for
	/// Sandbox (harmless but pointless) or move Sandbox's own hide to this later point (reintroducing
	/// the flash that early call exists to avoid). Each caller keeps that call explicit at its own
	/// correct timing instead.
	///
	/// <see cref="AuthoredFloorLive"/> is set here so campaign Lab substitutions (polaroid-started
	/// fights that are neither an embed nor Adventure Play) still get hex-sprite correction and skip
	/// <c>ConstrainMap</c> while the authored floor is on the live tilemap. Cleared from
	/// <see cref="EncounterMusic.Reset"/>, the same teardown as fight music.
	/// </remarks>
	internal static class EncounterEnvironment
	{
		/// <summary>True after <see cref="Apply"/> until <see cref="ClearAuthoredFloor"/>; campaign Lab floors use this to keep sprite/crop patches on.</summary>
		internal static bool AuthoredFloorLive { get; private set; }

		/// <summary>Drops the authored-floor flag after the fight or atlas teardown.</summary>
		internal static void ClearAuthoredFloor()
		{
			AuthoredFloorLive = false;
		}

		/// <summary>True when hex-sprite correction and tilemap crop-skip should run for the live Lab floor.</summary>
		internal static bool ShouldCorrectAuthoredTiles()
		{
			bool encounterOwnsEmbed = EmbeddedFightHost.IsActive && EmbeddedFightHost.EncounterOwnsEmbed;
			return AuthoredFloorLive || encounterOwnsEmbed || AdventurePlay.IsActive;
		}

		/// <summary>Applies board sizing/walkability, then authored terrain tiles, then props, in that order.</summary>
		internal static void Apply(Stage stage, EncounterFileModel file)
		{
			AuthoredFloorLive = true;
			EncounterEdit.ApplyAuthoredBoard(stage, file);
			EncounterTiles.ApplyAuthoredTiles(file);
			EncounterProps.Apply(file);
		}
	}
}
