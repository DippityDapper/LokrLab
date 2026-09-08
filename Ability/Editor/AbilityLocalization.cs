using System.Collections.Generic;
using LokrLab;

namespace LokrAbilityLab.Editor
{
	/// <summary>Ability-specific loc-key helpers on top of <see cref="LabLocFiles"/>'s generic <c>Localizations</c> dictionary support.</summary>
	/// <remarks>
	/// An ability's own loc file is a free-form KV bag, not a fixed two-field pair like a
	/// character's Name/Lore -- <c>SKILL_&lt;locStem&gt;_NAME</c>/<c>_DESCRIPTION</c>/<c>_DESCRIPTION_DATA</c>/
	/// <c>_DESCRIPTION_EPIC</c>/<c>_DESCRIPTION_EXTRA</c>, plus one <c>COMBAT_MODIFIER_&lt;id&gt;_TITLE</c>/
	/// <c>_DESCRIPTION</c> pair per modifier the body defines, plus whatever else an imported
	/// ability's own file already had. <see cref="LabLocFiles.LoadAll"/>/<see cref="LabLocFiles.SaveAll"/>
	/// already round-trip that whole per-locale key set verbatim, so an unknown key an import
	/// brought over is never silently dropped; this class only adds <see cref="LocStem"/> and thin
	/// <see cref="GetKey"/>/<see cref="SetKey"/> wrappers scoped to one <see cref="AbilityFileModel"/>.
	/// </remarks>
	internal static class AbilityLocalization
	{
		/// <summary>Reads every locale's whole key set for this ability folder. Called once when an ability is loaded into the editor.</summary>
		internal static Dictionary<string, Dictionary<string, string>> Load(string abilityFolder)
		{
			return LabLocFiles.LoadAll(abilityFolder);
		}

		/// <summary>Writes every locale currently tracked in <paramref name="localizations"/> back to disk.</summary>
		internal static void Save(string abilityFolder, Dictionary<string, Dictionary<string, string>> localizations)
		{
			LabLocFiles.SaveAll(abilityFolder, localizations);
		}

		/// <summary>Reads one key's value for one locale, or empty if untranslated.</summary>
		internal static string GetKey(AbilityFileModel model, string suffix, string key)
		{
			return LabLocFiles.GetLocalizedValue(model?.Localizations, suffix, key);
		}

		/// <summary>Sets one key's value for one locale.</summary>
		internal static void SetKey(AbilityFileModel model, string suffix, string key, string value)
		{
			if (model == null)
			{
				return;
			}

			LabLocFiles.SetLocalizedValue(model.Localizations, suffix, key, value);
		}

		/// <summary>The ability's own loc-key stem: <c>LocalizationId</c> when set, else its own <c>Id</c> -- matches vanilla's own default and <see cref="LabCatalogRules.SkillNameLocKey"/>'s callers elsewhere in this plugin.</summary>
		internal static string LocStem(AbilityFileModel model)
		{
			return model != null && !string.IsNullOrEmpty(model.LocalizationId) ? model.LocalizationId : model?.Id ?? string.Empty;
		}
	}
}
