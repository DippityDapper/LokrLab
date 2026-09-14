using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using LokrModAPI;
using UnityEngine;

namespace LokrLab
{
	/// <summary>
	/// File-based localization lookup for the Lab's own editor chrome (menu names, dialog titles and
	/// buttons) -- a different surface than <see cref="LabLocFiles"/>, which is the per-project
	/// player-facing content a translator authors through a field's own locale chip inside the Lab.
	/// There is deliberately no in-Lab authoring UI for this one: a translator hand-edits a plain
	/// <c>Mods/&lt;Mod&gt;/LabLocalization/lab_ui_&lt;suffix&gt;.txt</c> file, the same way any other
	/// mod-content convention in this solution is authored on disk. See
	/// docs/roadmaps/started/lab-ui-localization.md.
	/// </summary>
	/// <remarks>
	/// English never needs a file: every call site passes its own English text as
	/// <c>fallbackEnglish</c>, so an unresolved key (no override configured, no file for the active
	/// language, or a key that file doesn't define) just shows that text -- the same
	/// "untranslated stays English" rule every other localization convention in this solution
	/// already follows. Only a bounded set of call sites currently route through this (the shell's
	/// global File/View/Help/Settings menus, the About and Lab Settings dialogs) -- see the
	/// roadmap doc's own "out of scope" note on why this intentionally does not retrofit every
	/// hardcoded Lab string in one pass.
	/// </remarks>
	internal static class LabUiStrings
	{
		private const string Category = "LabLocalization";
		private const string FilePrefix = "lab_ui_";

		private static readonly Regex LinePattern = new Regex("^\\s*\"(.*)\"\\s*=\\s*\"(.*)\"\\s*$");

		private static string cachedSuffix;
		private static Dictionary<string, string> cachedStrings;

		/// <summary>
		/// Explicit Lab UI language override (a locale suffix, e.g. "uk"), mirrored from
		/// <see cref="LabSettings"/>' persisted config. Null/empty means follow whatever language the
		/// game itself is currently displaying in (<see cref="LabLocFiles.CurrentDefault"/>).
		/// </summary>
		internal static string LanguageOverride { get; set; }

		/// <summary>
		/// Resolves <paramref name="key"/> against the active Lab UI language's
		/// <c>lab_ui_&lt;suffix&gt;.txt</c> (merged across every mod folder's own
		/// <c>LabLocalization/</c>, last mod in enumeration order wins a collision), falling back to
		/// <paramref name="fallbackEnglish"/> if the language is English, unresolved, or simply
		/// doesn't define this key.
		/// </summary>
		internal static string T(string key, string fallbackEnglish)
		{
			string suffix = ResolveSuffix();
			if (string.IsNullOrEmpty(suffix) || suffix == LabLocFiles.English)
			{
				return fallbackEnglish;
			}

			Dictionary<string, string> strings = LoadForSuffix(suffix);
			return strings.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value) ? value : fallbackEnglish;
		}

		/// <summary>
		/// Drops the cached parsed file so the next <see cref="T"/> call re-reads disk. Called
		/// whenever the active suffix changes (language override edited in Lab Settings) -- new
		/// widgets built after that point pick up the change; already-built ones do not relabel
		/// themselves (this track's only in-place live-update is the font-size scale, not string
		/// content -- see docs/roadmaps/started/lab-ui-settings.md).
		/// </summary>
		internal static void InvalidateCache()
		{
			cachedSuffix = null;
			cachedStrings = null;
		}

		/// <summary>
		/// Every locale suffix with at least one real <c>lab_ui_&lt;suffix&gt;.txt</c> file in any
		/// mod's <c>LabLocalization/</c> folder, sorted, for the Lab Settings language dropdown.
		/// English is always available as the built-in fallback and is intentionally not included
		/// here (there is no <c>lab_ui_en_US.txt</c> to discover -- it would be a no-op file).
		/// </summary>
		internal static List<string> DiscoverAvailableSuffixes()
		{
			List<string> suffixes = new List<string>();
			foreach ((string _, string filePath) in ModAPI.Files.EnumerateCategoryFiles(Category, FilePrefix + "*.txt"))
			{
				string fileName = Path.GetFileNameWithoutExtension(filePath);
				if (fileName.Length <= FilePrefix.Length)
				{
					continue;
				}

				string suffix = fileName.Substring(FilePrefix.Length);
				if (!string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal) && !suffixes.Contains(suffix))
				{
					suffixes.Add(suffix);
				}
			}

			suffixes.Sort(StringComparer.Ordinal);
			return suffixes;
		}

		private static string ResolveSuffix()
		{
			return !string.IsNullOrEmpty(LanguageOverride) ? LanguageOverride : LabLocFiles.CurrentDefault;
		}

		private static Dictionary<string, string> LoadForSuffix(string suffix)
		{
			if (string.Equals(cachedSuffix, suffix, StringComparison.Ordinal) && cachedStrings != null)
			{
				return cachedStrings;
			}

			Dictionary<string, string> merged = new Dictionary<string, string>();
			foreach ((string _, string filePath) in ModAPI.Files.EnumerateCategoryFiles(Category, FilePrefix + suffix + ".txt"))
			{
				try
				{
					foreach (KeyValuePair<string, string> kv in ParseFile(filePath))
					{
						merged[kv.Key] = kv.Value;
					}
				}
				catch (Exception ex)
				{
					Debug.LogError(string.Format("[LokrLab] Failed to read Lab UI localization file '{0}': {1}", filePath, ex));
				}
			}

			cachedSuffix = suffix;
			cachedStrings = merged;
			return merged;
		}

		private static Dictionary<string, string> ParseFile(string path)
		{
			Dictionary<string, string> result = new Dictionary<string, string>();
			foreach (string line in File.ReadAllLines(path))
			{
				Match match = LinePattern.Match(line);
				if (match.Success)
				{
					result[match.Groups[1].Value] = Unescape(match.Groups[2].Value);
				}
			}

			return result;
		}

		/// <summary>Matches LabLocFiles' own escape convention (a literal two-character <c>\n</c> back to a real newline, then an escaped quote back to a bare one) so a translator can copy either file format's conventions interchangeably.</summary>
		private static string Unescape(string value)
		{
			return string.IsNullOrEmpty(value) ? string.Empty : value.Replace("\\n", "\n").Replace("\\\"", "\"");
		}
	}
}
