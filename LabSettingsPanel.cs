using System.Collections.Generic;
using SimpleUI;
using UnityEngine;

namespace LokrLab
{
	/// <summary>
	/// The Settings dialog reachable from the shell's Settings menu: Lab editor font size, and an
	/// optional Lab UI language override. See docs/roadmaps/started/lab-ui-settings.md and
	/// lab-ui-localization.md.
	/// </summary>
	internal static class LabSettingsPanel
	{
		private static UiModal modal;
		private static UiDropdown fontDropdown;
		private static UiDropdown languageDropdown;
		private static List<string> languageOptionSuffixes;

		/// <summary>Builds (on first call) and shows the Settings modal, syncing its controls to the currently persisted values.</summary>
		internal static void Show()
		{
			if (modal == null && !Build())
			{
				return;
			}

			RefreshSelections();
			modal.Show();
		}

		/// <summary>Drops widget refs after the lab scene is destroyed (mirrors <see cref="LokrLab.Shell.LabMenuBar.ResetSession"/>, which calls this).</summary>
		internal static void ResetSession()
		{
			modal = null;
			fontDropdown = null;
			languageDropdown = null;
			languageOptionSuffixes = null;
		}

		private static bool Build()
		{
			Transform canvas = CharacterLabScene.Canvas;
			if (canvas == null)
			{
				return false;
			}

			modal = UiModal.Create(canvas, UiTheme.Default, LabUiStrings.T("LAB_SETTINGS_TITLE", "Lab Settings"), 420f, 280f);
			UiStack content = UiStack.Vertical(modal.ContentParent, UiTheme.Default, spacing: 10f, padding: 14f);
			modal.Add(content);

			content.Add(UiLabel.Create(content.ContentTransform,
				LabUiStrings.T("LAB_SETTINGS_FONT_SIZE_LABEL", "Font Size"), UiTheme.Default));

			List<string> fontLabels = new List<string>
			{
				LabUiStrings.T("LAB_SETTINGS_FONT_SMALL", "Small"),
				LabUiStrings.T("LAB_SETTINGS_FONT_DEFAULT", "Default"),
				LabUiStrings.T("LAB_SETTINGS_FONT_LARGE", "Large"),
				LabUiStrings.T("LAB_SETTINGS_FONT_EXTRA_LARGE", "Extra Large"),
			};
			fontDropdown = UiDropdown.Create(content.ContentTransform, fontLabels, UiTheme.Default).FixedHeight(30f);
			fontDropdown.OnValueChanged(index =>
			{
				if (index >= 0 && index < LabSettings.FontPresetOrder.Count)
				{
					LabSettings.SetFontSizePreset(LabSettings.FontPresetOrder[index]);
				}
			});
			content.Add(fontDropdown);

			content.Add(UiLabel.Create(content.ContentTransform,
				LabUiStrings.T("LAB_SETTINGS_LANGUAGE_LABEL", "Lab UI Language"), UiTheme.Default));

			languageOptionSuffixes = new List<string> { string.Empty };
			languageOptionSuffixes.AddRange(LabUiStrings.DiscoverAvailableSuffixes());
			List<string> languageLabels = new List<string>
			{
				LabUiStrings.T("LAB_SETTINGS_LANGUAGE_FOLLOW_GAME", "Follow Game Language"),
			};
			for (int i = 1; i < languageOptionSuffixes.Count; i++)
			{
				languageLabels.Add(languageOptionSuffixes[i]);
			}

			languageDropdown = UiDropdown.Create(content.ContentTransform, languageLabels, UiTheme.Default).FixedHeight(30f);
			languageDropdown.OnValueChanged(index =>
			{
				if (index >= 0 && index < languageOptionSuffixes.Count)
				{
					LabSettings.SetLanguageOverride(languageOptionSuffixes[index]);
				}
			});
			content.Add(languageDropdown);

			content.Add(UiLabel.Create(content.ContentTransform,
				LabUiStrings.T("LAB_SETTINGS_LANGUAGE_NOTE", "Reopen the Lab for a language change to relabel already-open menus/dialogs."),
				UiTheme.Default, 11, TextAnchor.UpperLeft).Grow());

			content.Add(UiButton.Create(content.ContentTransform,
				LabUiStrings.T("LAB_SETTINGS_CLOSE", "Close"), modal.Hide, primary: true).FixedHeight(36f));

			return true;
		}

		private static void RefreshSelections()
		{
			if (fontDropdown != null)
			{
				int index = LabSettings.IndexOfFontPreset(LabSettings.FontSizePreset);
				fontDropdown.SetValueSilently(index >= 0 ? index : 1);
			}

			if (languageDropdown != null && languageOptionSuffixes != null)
			{
				int index = languageOptionSuffixes.IndexOf(LabSettings.LanguageOverride ?? string.Empty);
				languageDropdown.SetValueSilently(index >= 0 ? index : 0);
			}
		}
	}
}
