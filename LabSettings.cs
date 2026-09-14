using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using SimpleUI;

namespace LokrLab
{
	/// <summary>
	/// Persisted Lab-only preferences: editor font-size preset and an optional Lab UI language
	/// override. Backed by BepInEx's own ConfigFile (the same convention <c>LokrModAPI.ModConfig</c>
	/// already uses), not <c>ModAPI.Config</c> itself, since these are LokrLab's own settings, not a
	/// cross-plugin one. See docs/roadmaps/started/lab-ui-settings.md and lab-ui-localization.md.
	/// </summary>
	internal static class LabSettings
	{
		/// <summary>The unscaled, original font size this class always used before this track.</summary>
		internal const string DefaultFontPreset = "Default";

		/// <summary>Every selectable font-size preset, in display order, mapped to its <see cref="UiTheme.GlobalFontScale"/> multiplier.</summary>
		internal static readonly IReadOnlyList<string> FontPresetOrder = new List<string> { "Small", DefaultFontPreset, "Large", "ExtraLarge" };

		private static readonly IReadOnlyDictionary<string, float> FontScales = new Dictionary<string, float>
		{
			{ "Small", 0.85f },
			{ "Default", 1f },
			{ "Large", 1.2f },
			{ "ExtraLarge", 1.4f },
		};

		private static ConfigEntry<string> fontPresetEntry;
		private static ConfigEntry<string> languageOverrideEntry;

		/// <summary>Raised after either setting is changed through <see cref="SetFontSizePreset"/>/<see cref="SetLanguageOverride"/>.</summary>
		internal static event Action Changed;

		/// <summary>The currently persisted font-size preset (one of <see cref="FontPresetOrder"/>).</summary>
		internal static string FontSizePreset => fontPresetEntry != null ? fontPresetEntry.Value : DefaultFontPreset;

		/// <summary>The currently persisted Lab UI language override suffix, or empty when following the game's own language.</summary>
		internal static string LanguageOverride => languageOverrideEntry != null ? languageOverrideEntry.Value : string.Empty;

		/// <summary>
		/// Binds both config entries and applies them once, before any Lab widget has been built --
		/// call this from <see cref="LokrLabPlugin"/>'s own <c>Awake</c>, early.
		/// </summary>
		internal static void Bind(ConfigFile config)
		{
			fontPresetEntry = config.Bind(
				"LabUi",
				"FontSizePreset",
				DefaultFontPreset,
				"Lab editor font size preset: Small, Default, Large, or ExtraLarge.");

			languageOverrideEntry = config.Bind(
				"LabUi",
				"LanguageOverride",
				"",
				"Lab editor UI language suffix override (e.g. \"uk\"). Empty follows the current in-game language. "
				+ "Requires a matching Mods/*/LabLocalization/lab_ui_<suffix>.txt file -- see docs/roadmaps/started/lab-ui-localization.md.");

			UiTheme.InitializeFontScale(ResolveScale(fontPresetEntry.Value));
			LabUiStrings.LanguageOverride = languageOverrideEntry.Value;
		}

		/// <summary>Persists a new font-size preset and applies it live via <see cref="UiTheme.SetGlobalFontScale"/> (a no-op if unchanged or unrecognized).</summary>
		internal static void SetFontSizePreset(string preset)
		{
			if (fontPresetEntry == null || !FontScales.ContainsKey(preset) || string.Equals(preset, fontPresetEntry.Value, StringComparison.Ordinal))
			{
				return;
			}

			fontPresetEntry.Value = preset;
			UiTheme.SetGlobalFontScale(ResolveScale(preset));
			Changed?.Invoke();
		}

		/// <summary>Persists a new Lab UI language override (empty/null means follow the game's own language) and invalidates the cached parsed strings so the next lookup re-reads disk.</summary>
		internal static void SetLanguageOverride(string suffixOrEmpty)
		{
			suffixOrEmpty = suffixOrEmpty ?? string.Empty;
			if (languageOverrideEntry == null || string.Equals(languageOverrideEntry.Value, suffixOrEmpty, StringComparison.Ordinal))
			{
				return;
			}

			languageOverrideEntry.Value = suffixOrEmpty;
			LabUiStrings.LanguageOverride = suffixOrEmpty;
			LabUiStrings.InvalidateCache();
			Changed?.Invoke();
		}

		private static float ResolveScale(string preset)
		{
			return FontScales.TryGetValue(preset, out float scale) ? scale : 1f;
		}

		/// <summary>Index of <paramref name="preset"/> in <see cref="FontPresetOrder"/>, or -1 if not found (plain loop since <c>IReadOnlyList&lt;T&gt;</c> has no IndexOf).</summary>
		internal static int IndexOfFontPreset(string preset)
		{
			for (int i = 0; i < FontPresetOrder.Count; i++)
			{
				if (string.Equals(FontPresetOrder[i], preset, StringComparison.Ordinal))
				{
					return i;
				}
			}

			return -1;
		}
	}
}
