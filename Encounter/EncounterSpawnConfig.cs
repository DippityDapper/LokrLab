using Ironhide.Legends.Model.Game.Units;

namespace LokrLab.Encounter
{
	/// <summary>
	/// Replays the tail of vanilla's own EncounterDefinition.CreateUnit (forcedStates split on '|',
	/// each trimmed and enabled; initiativeModifierCircumstance written straight to the stat) for
	/// units built directly rather than through CreateUnit itself -- every spawn path in this track
	/// (embed roster/decorations, campaign override) constructs its own Unit, so none of them get
	/// this for free the way vanilla's InstantiateEnemyTeam/InstantiateCinematicUnits do.
	/// </summary>
	internal static class EncounterSpawnConfig
	{
		internal static void Apply(Unit unit, string forcedStates, float? initiativeModifierCircumstance)
		{
			if (unit == null)
			{
				return;
			}

			if (!string.IsNullOrEmpty(forcedStates))
			{
				string[] states = forcedStates.Trim().Split('|');
				for (int i = 0; i < states.Length; i++)
				{
					string state = states[i].Trim();
					if (!string.IsNullOrEmpty(state))
					{
						unit.states.Enable(state);
					}
				}
			}

			if (initiativeModifierCircumstance.HasValue)
			{
				unit.stats.SetStatValue("initiativeModifierCircumstance", initiativeModifierCircumstance.Value);
			}
		}
	}
}
