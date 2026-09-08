using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace LokrLab
{
	/// <summary>
	/// Generic <c>"KEY" = "VALUE"</c> localization file I/O shared by every Lab project type
	/// (Character, Ability, Encounter, Adventure, Atlas), reading/writing a project's own
	/// <c>localizations/&lt;suffix&gt;.txt</c>.
	/// </summary>
	/// <remarks>
	/// One file per locale suffix, many keys per file -- a character's name+lore, every
	/// <c>SKILL_*</c>/<c>COMBAT_MODIFIER_*</c> line an ability defines, every cinematic comment in an
	/// encounter, all live in the same <c>localizations/&lt;suffix&gt;.txt</c> for that project,
	/// gathered under one folder purely for on-disk organization (see
	/// docs/mods-folder-structure.md). Matches vanilla's own <c>"KEY" = "VALUE"</c> line format
	/// (<c>LocalizationManager.lineKVRegexp</c>) exactly -- the same format
	/// <c>RLHeroesGenerator</c>'s own upsert already used before this extraction.
	///
	/// This class only ever writes to the new <c>localizations/</c> folder. It intentionally does
	/// not move a leftover root <c>localization_&lt;suffix&gt;.txt</c> (the pre-this-feature
	/// convention) itself -- see each project's own Sync/write path (e.g.
	/// <c>RLHeroesGenerator.SyncLocalizationFile</c>) for the "delete the stale root file once this
	/// suffix has real content in the new folder" step, and each runtime loader
	/// (<c>CharacterLabContentLoader</c>, <c>AbilityLabContentLoader</c>) for the read-side fallback
	/// that means an unopened, pre-existing project still loads correctly either way. A passive
	/// boot-time file move felt like the wrong place for a write side-effect; letting the next real
	/// Lab save naturally supersede the old file is equivalent from the player's perspective and
	/// safer.
	/// </remarks>
	internal static class LabLocFiles
	{
		/// <summary>The base game's 16 <c>LanguageCode</c> suffixes, English first -- never changes (mirrors <c>LocalizationManager.fileNamesMapping</c>).</summary>
		internal static readonly IReadOnlyList<string> VanillaSuffixes = new List<string>
		{
			"en_US", "en-gb", "es", "de", "ru", "fr", "fr-ca", "it", "tr", "zh-Hans", "zh-Hant", "ar", "pt", "ja", "nl", "ko",
		};

		/// <summary>Non-vanilla suffixes added via <see cref="RegisterExtraSuffix"/>, in registration order.</summary>
		private static readonly List<string> extraSuffixes = new List<string>();

		/// <summary>Every locale suffix a Lab loc-aware field's chip offers: <see cref="VanillaSuffixes"/>, plus any language registered via <c>CharacterAPI.RegisterLanguage</c> (e.g. "uk" for Ukrainian) that <see cref="RegisterExtraSuffix"/> has added. Vanilla suffixes always come first, in their original order; extras follow in registration order.</summary>
		internal static IReadOnlyList<string> AllSuffixes => extraSuffixes.Count == 0 ? VanillaSuffixes : CombineWithExtras();

		private static List<string> CombineWithExtras()
		{
			List<string> combined = new List<string>(VanillaSuffixes);
			combined.AddRange(extraSuffixes);
			return combined;
		}

		/// <summary>Adds a non-vanilla locale suffix to <see cref="AllSuffixes"/>, so every Lab loc-aware field's chip offers it too. A no-op if the suffix is already vanilla or already registered.</summary>
		/// <remarks>This class has no Unity/Ironhide dependency (it is exercised by Unity-free xUnit tests), so it cannot ask <c>CharacterAPI.GetRegisteredLanguages()</c> for the list directly -- <c>LokrLabPlugin.Awake</c> bridges the two, once, at plugin startup.</remarks>
		internal static void RegisterExtraSuffix(string suffix)
		{
			if (string.IsNullOrEmpty(suffix))
			{
				return;
			}
			for (int i = 0; i < VanillaSuffixes.Count; i++)
			{
				if (string.Equals(VanillaSuffixes[i], suffix, StringComparison.Ordinal))
				{
					return;
				}
			}
			for (int i = 0; i < extraSuffixes.Count; i++)
			{
				if (string.Equals(extraSuffixes[i], suffix, StringComparison.Ordinal))
				{
					return;
				}
			}
			extraSuffixes.Add(suffix);
		}

		/// <summary>The English suffix -- the one locale every project always has, since it doubles as the in-Lab field's own source of truth.</summary>
		internal const string English = "en_US";

		/// <summary>Resolves the game's currently selected language to a locale suffix, or null if unset/unresolvable. Set once by <c>LokrLabPlugin.Awake</c>; kept as an injected delegate rather than a direct call so this Unity-free class stays exercisable by xUnit without an <c>Ironhide.Localization</c> dependency.</summary>
		private static Func<string> currentGameLanguageSuffixResolver;

		/// <summary>Wires the current-language resolver used by <see cref="CurrentDefault"/>.</summary>
		internal static void SetCurrentGameLanguageSuffixResolver(Func<string> resolver)
		{
			currentGameLanguageSuffixResolver = resolver;
		}

		/// <summary>The suffix a newly-opened Lab loc-aware field's chip should default to: whatever language the game is currently displaying in, if that language is one of <see cref="AllSuffixes"/>, else <see cref="English"/>. Lets a translator working in their own language see their own text first, instead of always having to swap the chip away from English.</summary>
		internal static string CurrentDefault
		{
			get
			{
				string suffix = currentGameLanguageSuffixResolver?.Invoke();
				return !string.IsNullOrEmpty(suffix) && ContainsSuffix(AllSuffixes, suffix) ? suffix : English;
			}
		}

		private static bool ContainsSuffix(IReadOnlyList<string> suffixes, string suffix)
		{
			for (int i = 0; i < suffixes.Count; i++)
			{
				if (string.Equals(suffixes[i], suffix, StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary><see cref="VanillaSuffixes"/> minus <see cref="English"/> -- for callers matching a translation file/column against a fixed non-English set (e.g. legacy-pack import scanning, which predates and is unaffected by any registered custom language).</summary>
		internal static readonly IReadOnlyList<string> NonEnglishSuffixes = BuildNonEnglishSuffixes();

		private static List<string> BuildNonEnglishSuffixes()
		{
			List<string> list = new List<string>();
			for (int i = 0; i < VanillaSuffixes.Count; i++)
			{
				if (!string.Equals(VanillaSuffixes[i], English))
				{
					list.Add(VanillaSuffixes[i]);
				}
			}

			return list;
		}

		/// <summary>The <c>localizations</c> subfolder under a project's own folder.</summary>
		internal static string FolderFor(string projectFolder)
		{
			return Path.Combine(projectFolder, "localizations");
		}

		/// <summary>Full path to one locale's file inside a project's <c>localizations/</c> folder.</summary>
		internal static string FilePath(string projectFolder, string suffix)
		{
			return Path.Combine(FolderFor(projectFolder), suffix + ".txt");
		}

		/// <summary>The pre-<c>localizations/</c>-folder path for one locale, directly under the project's own root. Only used as a read-side fallback.</summary>
		internal static string LegacyFilePath(string projectFolder, string suffix)
		{
			return Path.Combine(projectFolder, "localization_" + suffix + ".txt");
		}

		/// <summary>The project's own <c>localizations/&lt;suffix&gt;.txt</c> if present, else its legacy root <c>localization_&lt;suffix&gt;.txt</c>, else null. Mirrors <c>LokrCharacterLoader.CustomRigs.CharacterLabContentLoader.ResolveLocalizationPath</c> for the Lab-authoring (read-back-into-a-field) side, which cannot reference that internal runtime-loader method across the assembly boundary.</summary>
		internal static string ResolveReadPath(string projectFolder, string suffix)
		{
			string path = FilePath(projectFolder, suffix);
			if (File.Exists(path))
			{
				return path;
			}

			path = LegacyFilePath(projectFolder, suffix);
			return File.Exists(path) ? path : null;
		}

		/// <summary>Reads one key's value from a project's locale file (new folder, falling back to a legacy root file), or null if neither has it.</summary>
		internal static string Read(string projectFolder, string suffix, string key)
		{
			string path = ResolveReadPath(projectFolder, suffix);
			return path != null ? ReadFromPath(path, key) : null;
		}

		/// <summary>Reads one key from an explicit file path (new-folder or legacy-root), or null if the file/key does not exist.</summary>
		internal static string ReadFromPath(string path, string key)
		{
			if (string.IsNullOrEmpty(key) || !File.Exists(path))
			{
				return null;
			}

			Regex pattern = KeyValuePattern(key);
			foreach (string line in File.ReadAllLines(path))
			{
				Match match = pattern.Match(line);
				if (match.Success)
				{
					return Unescape(match.Groups[1].Value);
				}
			}

			return null;
		}

		/// <summary>
		/// Read-modify-writes a single key in a project's <c>localizations/&lt;suffix&gt;.txt</c>,
		/// creating the folder and file as needed. A null/empty value still writes an empty string
		/// (an authored, intentionally blank translation) -- callers wanting to omit the key
		/// entirely should call <see cref="RemoveKey"/> instead.
		/// </summary>
		internal static void Upsert(string projectFolder, string suffix, string key, string value)
		{
			if (string.IsNullOrEmpty(projectFolder) || string.IsNullOrEmpty(key))
			{
				return;
			}

			Directory.CreateDirectory(FolderFor(projectFolder));
			string path = FilePath(projectFolder, suffix);
			List<string> lines = File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string>();
			if (!ReplaceLine(lines, key, value))
			{
				lines.Add(FormatLine(key, value));
			}

			File.WriteAllLines(path, lines);
		}

		/// <summary>Reads every key in a project's locale file (new folder, falling back to a legacy root file) into a dictionary, or an empty dictionary if neither exists.</summary>
		internal static Dictionary<string, string> ReadAll(string projectFolder, string suffix)
		{
			string path = ResolveReadPath(projectFolder, suffix);
			Dictionary<string, string> result = new Dictionary<string, string>();
			if (path == null)
			{
				return result;
			}

			Regex pattern = new Regex("^\\s*\"(.*)\"\\s*=\\s*\"(.*)\"\\s*$");
			foreach (string line in File.ReadAllLines(path))
			{
				Match match = pattern.Match(line);
				if (match.Success)
				{
					result[match.Groups[1].Value] = Unescape(match.Groups[2].Value);
				}
			}

			return result;
		}

		/// <summary>
		/// Overwrites a project's <c>localizations/&lt;suffix&gt;.txt</c> with exactly these keys
		/// (sorted for stable diffs), deleting the file (and any leftover legacy root file) when
		/// <paramref name="keys"/> is null/empty. For a caller that already holds a whole locale's
		/// key set in memory (e.g. an ability's freeform SKILL_*/COMBAT_MODIFIER_* bag) rather than
		/// upserting one named field at a time.
		/// </summary>
		internal static void WriteAll(string projectFolder, string suffix, IReadOnlyDictionary<string, string> keys)
		{
			if (string.IsNullOrEmpty(projectFolder))
			{
				return;
			}

			string path = FilePath(projectFolder, suffix);
			if (keys == null || keys.Count == 0)
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}

				DeleteLegacyFile(projectFolder, suffix);
				return;
			}

			Directory.CreateDirectory(FolderFor(projectFolder));
			List<string> orderedKeys = new List<string>(keys.Keys);
			orderedKeys.Sort(StringComparer.Ordinal);
			List<string> lines = new List<string>(orderedKeys.Count);
			foreach (string key in orderedKeys)
			{
				lines.Add(FormatLine(key, keys[key]));
			}

			File.WriteAllLines(path, lines);
			DeleteLegacyFile(projectFolder, suffix);
		}

		/// <summary>Reads every locale's whole key set for a project into a fresh dictionary (one entry per suffix that actually has at least one key). Populates a Lab project's in-memory <c>Localizations</c> field once, at session open.</summary>
		internal static Dictionary<string, Dictionary<string, string>> LoadAll(string projectFolder)
		{
			Dictionary<string, Dictionary<string, string>> result = new Dictionary<string, Dictionary<string, string>>();
			if (string.IsNullOrEmpty(projectFolder))
			{
				return result;
			}

			IReadOnlyList<string> suffixes = AllSuffixes;
			for (int i = 0; i < suffixes.Count; i++)
			{
				string suffix = suffixes[i];
				Dictionary<string, string> keys = ReadAll(projectFolder, suffix);
				if (keys.Count > 0)
				{
					result[suffix] = keys;
				}
			}

			return result;
		}

		/// <summary>Writes every locale currently tracked in <paramref name="localizations"/> back to disk, for every known suffix (so a locale cleared to zero keys gets its stale file deleted too). Call once at each real project Save.</summary>
		internal static void SaveAll(string projectFolder, Dictionary<string, Dictionary<string, string>> localizations)
		{
			if (string.IsNullOrEmpty(projectFolder))
			{
				return;
			}

			IReadOnlyList<string> suffixes = AllSuffixes;
			for (int i = 0; i < suffixes.Count; i++)
			{
				string suffix = suffixes[i];
				Dictionary<string, string> keys = null;
				localizations?.TryGetValue(suffix, out keys);
				WriteAll(projectFolder, suffix, keys);
			}
		}

		/// <summary>Reads one key's value out of an in-memory <c>Localizations</c> dictionary, or empty if untranslated.</summary>
		internal static string GetLocalizedValue(Dictionary<string, Dictionary<string, string>> localizations, string suffix, string key)
		{
			if (localizations == null || string.IsNullOrEmpty(suffix) || string.IsNullOrEmpty(key))
			{
				return string.Empty;
			}

			return localizations.TryGetValue(suffix, out Dictionary<string, string> keys) && keys.TryGetValue(key, out string value)
				? value
				: string.Empty;
		}

		/// <summary>Sets one key's value in an in-memory <c>Localizations</c> dictionary, creating that locale's key set on first write and pruning it back out once every key in it is blank (so an untouched swap through a field's locale chip does not leave an empty stub locale).</summary>
		internal static void SetLocalizedValue(Dictionary<string, Dictionary<string, string>> localizations, string suffix, string key, string value)
		{
			if (localizations == null || string.IsNullOrEmpty(suffix) || string.IsNullOrEmpty(key))
			{
				return;
			}

			if (string.IsNullOrEmpty(value))
			{
				if (localizations.TryGetValue(suffix, out Dictionary<string, string> existing))
				{
					existing.Remove(key);
					if (existing.Count == 0)
					{
						localizations.Remove(suffix);
					}
				}

				return;
			}

			if (!localizations.TryGetValue(suffix, out Dictionary<string, string> keys))
			{
				keys = new Dictionary<string, string>();
				localizations[suffix] = keys;
			}

			keys[key] = value;
		}

		/// <summary>Removes a key's line from a project's locale file, if present. A no-op if the file does not exist.</summary>
		internal static void RemoveKey(string projectFolder, string suffix, string key)
		{
			string path = FilePath(projectFolder, suffix);
			if (string.IsNullOrEmpty(key) || !File.Exists(path))
			{
				return;
			}

			Regex pattern = KeyOnlyPattern(key);
			List<string> lines = new List<string>(File.ReadAllLines(path));
			for (int i = lines.Count - 1; i >= 0; i--)
			{
				if (pattern.IsMatch(lines[i]))
				{
					lines.RemoveAt(i);
				}
			}

			File.WriteAllLines(path, lines);
		}

		/// <summary>Deletes a leftover pre-<c>localizations/</c>-folder root file for one suffix, if present. Called once a project's Sync/save path has already written that suffix's real content into the new folder, so the stale copy does not linger beside it.</summary>
		internal static void DeleteLegacyFile(string projectFolder, string suffix)
		{
			string path = LegacyFilePath(projectFolder, suffix);
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}

		private static bool ReplaceLine(List<string> lines, string key, string value)
		{
			Regex pattern = KeyOnlyPattern(key);
			for (int i = 0; i < lines.Count; i++)
			{
				if (pattern.IsMatch(lines[i]))
				{
					lines[i] = FormatLine(key, value);
					return true;
				}
			}

			return false;
		}

		private static Regex KeyOnlyPattern(string key)
		{
			return new Regex("^\\s*\"" + Regex.Escape(key) + "\"\\s*=");
		}

		private static Regex KeyValuePattern(string key)
		{
			return new Regex("^\\s*\"" + Regex.Escape(key) + "\"\\s*=\\s*\"(.*)\"\\s*$");
		}

		private static string FormatLine(string key, string value)
		{
			return "\"" + key + "\" = \"" + Escape(value) + "\"";
		}

		/// <summary>
		/// Escapes a value for one physical <c>"KEY" = "VALUE"</c> line, matching vanilla's own
		/// <c>LocalizationManager.Load</c> convention exactly: quotes are backslash-escaped (a
		/// cosmetic-only trade-off matching <see cref="LokrModAPI.Serialization.TextEscaping.KvEscape"/>'s
		/// own precedent, since neither this format's own reader nor vanilla's unescapes a
		/// backslash-quote back to a bare quote), and -- critically, unlike KvEscape -- any real
		/// newline is escaped to the two-character sequence <c>\n</c>, since vanilla's own loader
		/// reverses exactly that sequence back into a real newline
		/// (<c>Regex.Replace(text2, "\\\\n", "\n")</c>) after matching this format's per-line regex.
		/// A raw, un-escaped newline in a value (e.g. from a multiline field like Description, where
		/// Enter inserts a line break instead of ending edit) would otherwise split one KV entry
		/// across two physical lines -- the head half still matches <see cref="KeyOnlyPattern"/> and
		/// gets replaced clean on the next edit, but the orphaned tail half never matches any key
		/// pattern and accumulates as permanent garbage in the file forever after.
		/// </summary>
		private static string Escape(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return string.Empty;
			}

			string normalized = value.Replace("\r\n", "\n").Replace("\r", "\n");
			return normalized.Replace("\"", "\\\"").Replace("\n", "\\n");
		}

		/// <summary>Reverses <see cref="Escape"/>: a literal <c>\n</c> two-character sequence back to a real newline, then a backslash-quote back to a bare quote (order matters -- neither sequence is a substring of the other, so this is unambiguous).</summary>
		private static string Unescape(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return string.Empty;
			}

			return value.Replace("\\n", "\n").Replace("\\\"", "\"");
		}
	}
}
