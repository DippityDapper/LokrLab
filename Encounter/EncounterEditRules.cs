using System;

namespace LokrLab.Encounter
{
	/// <summary>Unity-free click-to-place checks for Encounter Setup.</summary>
	internal static class EncounterEditRules
	{
		/// <summary>Error that blocks placing <paramref name="combatant"/> on this hex, or null when legal.</summary>
		/// <remarks>
		/// Width and height are the live board, not the 24×24 estimate. The combatant's own hex
		/// is allowed so a re-tap is a no-op instead of a false duplicate. Authored walkability
		/// paint is later; <paramref name="isPassable"/> is the template cell as loaded.
		/// </remarks>
		internal static string CanPlace(
			EncounterFileModel file,
			EncounterCombatantModel combatant,
			int col,
			int row,
			int width,
			int height,
			bool isPassable = true)
		{
			if (combatant == null)
			{
				return "Select a combatant, then tap a hex.";
			}

			if (width <= 0 || height <= 0)
			{
				return "Board size is unknown.";
			}

			if (col < 0 || col >= width || row < 0 || row >= height)
			{
				return "Hex is outside the live " + width + "×" + height + " board.";
			}

			if (!isPassable)
			{
				return "Hex is not walkable.";
			}

			string other = EncounterPlacementRules.DuplicateHexId(file, combatant, col, row);
			if (other != null)
			{
				return "Combatant '" + other + "' already uses hex (" + col + ", " + row + ").";
			}

			return null;
		}

		/// <summary>True when initiative layout must not index <c>portraits[0]</c> or <c>initiativePositions[0]</c>.</summary>
		/// <remarks>
		/// Setup skips <c>AddUnitView</c> so the preview has no portraits. Units can still be on
		/// initiative, so <c>CreateInitiativePositions</c> then
		/// <c>InitializeInitiativeBarIconPositions</c> both throw on <c>FightStartedEvent</c> and
		/// abort the rest of <c>Stage.StartFight</c>. Skip the whole fight-started handler instead.
		/// </remarks>
		internal static bool ShouldSkipInitiativeLayout(int portraitCount)
		{
			return portraitCount <= 0;
		}
	}
}
