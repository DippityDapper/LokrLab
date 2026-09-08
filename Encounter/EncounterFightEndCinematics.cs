using System.Collections.Generic;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Encounters;
using Ironhide.Legends.Utils;
using Ironhide.Legends.View.Game.Units;

namespace LokrLab.Encounter
{
	/// <summary>Stamps vanilla <c>OnEnd</c> / <c>OnLose</c> presentation onto a Lab-substituted fight.</summary>
	/// <remarks>
	/// Field-for-field C# of the Lua every real combat room ships (Victory anim, follow GoodSide,
	/// <see cref="CinematicHelper.ShowFightResume"/>; look-at-all, BadSide Victory,
	/// <see cref="CinematicHelper.ShowDefeated"/>). Instant Lua is a
	/// <see cref="CinematicItemWithDelegate"/> so a missing <c>HeroUnit</c> tag cannot abort the
	/// banner. Empty-arena hosts replace tester Lua even when the keys already exist.
	/// See <see cref="EncounterFightEndCinematicsRules"/>.
	/// </remarks>
	internal static class EncounterFightEndCinematics
	{
		/// <summary>Adds or replaces default win/lose cinematics for a Lab-substituted fight.</summary>
		internal static void EnsureDefaults(EncounterLogic logic, string hostEncounter)
		{
			if (logic == null || !EncounterCinematic.IsArmed)
			{
				return;
			}

			bool emptyArena = EncounterTemplateRules.IsEmptyEnough(hostEncounter);
			bool hasOnEnd = logic.GetCinematic(EncounterLogic.ON_END) != null;
			bool hasOnLose = logic.GetCinematic(EncounterLogic.ON_LOSE) != null;
			if (!EncounterFightEndCinematicsRules.NeedsOnEnd(true, hasOnEnd, emptyArena)
				&& !EncounterFightEndCinematicsRules.NeedsOnLose(true, hasOnLose, emptyArena))
			{
				return;
			}

			CinematicHelper helper = new CinematicHelper();
			if (EncounterFightEndCinematicsRules.NeedsOnEnd(true, hasOnEnd, emptyArena))
			{
				PutCinematic(logic, EncounterLogic.ON_END, BuildOnEnd(helper));
				LokrLabPlugin.Log.LogInfo(
					hasOnEnd
						? "EncounterFightEndCinematics: replaced host OnEnd with ShowFightResume for this Lab fight."
						: "EncounterFightEndCinematics: stamped default OnEnd (ShowFightResume) for this Lab fight.");
			}

			if (EncounterFightEndCinematicsRules.NeedsOnLose(true, hasOnLose, emptyArena))
			{
				PutCinematic(logic, EncounterLogic.ON_LOSE, BuildOnLose(helper));
				LokrLabPlugin.Log.LogInfo(
					hasOnLose
						? "EncounterFightEndCinematics: replaced host OnLose with ShowDefeated for this Lab fight."
						: "EncounterFightEndCinematics: stamped default OnLose (ShowDefeated) for this Lab fight.");
			}
		}

		/// <summary>Writes <paramref name="cinematic"/> under <paramref name="key"/>, replacing a host entry if one exists.</summary>
		private static void PutCinematic(EncounterLogic logic, string key, Cinematic cinematic)
		{
			cinematic.name = key;
			logic.events[key] = cinematic;
		}

		private static Cinematic BuildOnEnd(CinematicHelper helper)
		{
			return helper.Cinematic(new List<CinematicItem>
			{
				new CinematicItemWithDelegate((manager, item) =>
				{
					UnitViewComponent view = helper.FindCinematicUnit("HeroUnit");
					if (view != null)
					{
						helper.PlayInstantAnimation(view, "Victory");
					}

					item.isDone = true;
				}),
				helper.CameraFollowGroup(UnitGroup.GoodSide),
				helper.ShowFightResume(),
			});
		}

		private static Cinematic BuildOnLose(CinematicHelper helper)
		{
			return helper.Cinematic(new List<CinematicItem>
			{
				helper.CameraLooksAtAllUnits(),
				helper.PlayAnimation(
					() => helper.GetViewComponentsByGroup(UnitGroup.BadSide),
					() => new List<string> { "Victory" }),
				helper.ShowDefeated(),
			});
		}
	}
}
