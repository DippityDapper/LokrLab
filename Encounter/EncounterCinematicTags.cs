using Ironhide.Legends.Utils;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>Re-applies an authored <c>cinematicId</c>/<c>cinematicIds</c> tag to a spawned GameObject so room Lua can find it.</summary>
	/// <remarks>
	/// Encounter Creator Phase 18. Vanilla's own spawn path
	/// (<c>EncounterDefinition.CreateUnit</c>/<c>InitializeMetaGameUnit</c>/<c>InitializeObjects</c>)
	/// tags every spawned unit/prop via <c>ConfigureCinematicIds(GameObject, LevelPieceConfig, bool)</c>
	/// so a room's <c>EncounterLogic</c> cinematic can look it up later by id
	/// (<c>CinematicHelper.FindCinematicUnit</c>/<c>FindCinematicGO</c>). Lab-spawned combatants,
	/// decorations, and props (<c>SandboxRoster.SpawnAt</c>, <c>EncounterProps.Spawn</c>) never went
	/// through that path, so anything referencing them by id came back null -- the root cause of the
	/// "villager01" crash and the enemies-invisible-during-cinematic gap on
	/// docs/roadmaps/started/vanilla-encounter-edit.md Phase 5. The room's own cinematic Lua is never
	/// touched by this mod at all (see encounter-fidelity-gaps.md item 1); this is the one missing
	/// step that lets it find what it's looking for.
	///
	/// <c>ConfigureCinematicIds</c> is an instance method on <c>EncounterDefinition</c> -- resolved
	/// fresh each call via <c>LevelManager.instance.GetCurrEncounter().selectedEncounterDef</c> rather
	/// than threaded through call sites. <c>InitializeEncounterTemplate</c> (which sets
	/// <c>selectedEncounterDef</c>) already runs before <c>InitializeEncounter</c> in the untouched
	/// load path, so it is populated by the time any of this track's spawn code runs, in both the
	/// campaign-override and Setup/Sandbox embed contexts (both go through the same fight-scene load).
	/// </remarks>
	internal static class EncounterCinematicTags
	{
		/// <summary>Tags <paramref name="go"/> with <paramref name="cinematicId"/>/<paramref name="cinematicIds"/> if either is set. No-op when neither is set, the live encounter can't be resolved, or <paramref name="go"/> is null.</summary>
		internal static void Apply(GameObject go, string cinematicId, string cinematicIds, bool isUnit)
		{
			if (string.IsNullOrEmpty(cinematicId) && string.IsNullOrEmpty(cinematicIds))
			{
				return;
			}

			string tagLabel = !string.IsNullOrEmpty(cinematicId) ? cinematicId : cinematicIds;
			if (go == null)
			{
				LokrLabPlugin.Log.LogWarning("EncounterCinematicTags: GameObject was null for tag '" + tagLabel + "'; skipped.");
				return;
			}

			EncounterDefinition definition = ResolveLiveDefinition();
			if (definition == null)
			{
				LokrLabPlugin.Log.LogWarning("EncounterCinematicTags: no live EncounterDefinition resolved for tag '"
					+ tagLabel + "' on '" + go.name + "'; skipped.");
				return;
			}

			LevelPieceConfig config = new LevelPieceConfig();
			if (!string.IsNullOrEmpty(cinematicId))
			{
				config.SetConfig("cinematicId", cinematicId);
			}

			if (!string.IsNullOrEmpty(cinematicIds))
			{
				config.SetConfig("cinematicIds", cinematicIds);
			}

			definition.ConfigureCinematicIds(go, config, isUnit);
			LokrLabPlugin.Log.LogInfo("EncounterCinematicTags: tagged '" + go.name + "' with '" + tagLabel + "' (isUnit=" + isUnit + ").");
		}

		private static EncounterDefinition ResolveLiveDefinition()
		{
			if (!MonoSingleton<LevelManager>.IsInstanceValid)
			{
				return null;
			}

			EncounterTemplate template = MonoSingleton<LevelManager>.Instance.GetCurrEncounter();
			return template != null ? template.selectedEncounterDef : null;
		}
	}
}
