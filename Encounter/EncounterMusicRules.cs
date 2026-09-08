using System;
using System.Collections.Generic;
using System.IO;

namespace LokrLab.Encounter
{
	/// <summary>Unity-free music-cue pick and WAV path helpers for Encounter Lab.</summary>
	/// <remarks>
	/// Encounter Creator Phase 26. A cue is exclusive (one track at a time): a WAV under
	/// <see cref="FolderName"/> played through <c>ModAPI.Audio</c>, or a vanilla MasterAudio
	/// playlist clip / HUD music group. Same-hex overlap uses catalog order: the first
	/// still-unfired trigger whose region contains a GoodSide hex supplies the cue; every
	/// overlapping unfired trigger is consumed so a second cue does not start on the next
	/// tick. Empty music is a no-op (leave whatever is already playing). <see cref="StopId"/>
	/// stops both Lab WAV music and the vanilla playlist.
	/// </remarks>
	internal static class EncounterMusicRules
	{
		/// <summary>Project-relative folder that holds encounter WAV files.</summary>
		internal const string FolderName = "music";

		/// <summary>Authored token that stops Lab music instead of starting a WAV.</summary>
		internal const string StopId = "stop";

		/// <summary>Inspector caption for an empty (leave current) music field.</summary>
		internal const string DefaultLabel = "(default)";

		/// <summary>Inspector caption for <see cref="StopId"/>.</summary>
		internal const string StopLabel = "Stop music";

		/// <summary>True when <paramref name="music"/> is the stop token.</summary>
		internal static bool IsStop(string music)
		{
			return string.Equals(music, StopId, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>True when <paramref name="music"/> should change playback (WAV, vanilla track, or stop).</summary>
		internal static bool HasCue(string music)
		{
			return !string.IsNullOrEmpty(music);
		}

		/// <summary>True when <paramref name="music"/> is a project-relative WAV path.</summary>
		internal static bool IsWav(string music)
		{
			if (string.IsNullOrEmpty(music) || IsStop(music))
			{
				return false;
			}

			return music.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>True when <paramref name="music"/> is a vanilla MasterAudio track (playlist clip or HUD music group).</summary>
		internal static bool IsVanilla(string music)
		{
			return HasCue(music) && !IsStop(music) && !IsWav(music);
		}

		/// <summary>True when <paramref name="music"/> is a HUD music DynamicSoundGroup prefab.</summary>
		internal static bool IsHudGroup(string music)
		{
			return IsVanilla(music)
				&& music.IndexOf("HUDMusic", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		/// <summary>Human label for an authored music id (default, stop, WAV file, or vanilla track).</summary>
		internal static string Label(string music)
		{
			if (string.IsNullOrEmpty(music))
			{
				return DefaultLabel;
			}

			if (IsStop(music))
			{
				return StopLabel;
			}

			if (IsWav(music))
			{
				return "WAV — " + Path.GetFileNameWithoutExtension(music.Replace('\\', '/'));
			}

			return "Vanilla — " + HumanizeVanilla(music);
		}

		/// <summary>Inspector-friendly vanilla track name (strips HUD-music group prefix).</summary>
		internal static string HumanizeVanilla(string music)
		{
			if (string.IsNullOrEmpty(music))
			{
				return DefaultLabel;
			}

			string name = music.Trim();
			name = StripHudPrefix(name);
			return Humanize(name);
		}

		/// <summary>Strips <c>DynamicSoundGroupHUDMusic</c> / <c>DynamicSoundGroup</c> from a bundle prefab id.</summary>
		internal static string StripHudPrefix(string music)
		{
			if (string.IsNullOrEmpty(music))
			{
				return music;
			}

			const string groupPrefix = "DynamicSoundGroupHUDMusic";
			if (music.StartsWith(groupPrefix, StringComparison.OrdinalIgnoreCase))
			{
				return music.Substring(groupPrefix.Length);
			}

			const string dynPrefix = "DynamicSoundGroup";
			if (music.StartsWith(dynPrefix, StringComparison.OrdinalIgnoreCase))
			{
				return music.Substring(dynPrefix.Length);
			}

			return music;
		}

		/// <summary>True when an authored HUD/playlist cue refers to the same vanilla track as <paramref name="track"/>.</summary>
		internal static bool CueMatchesTrack(string cue, string track)
		{
			if (string.IsNullOrEmpty(cue) || string.IsNullOrEmpty(track))
			{
				return false;
			}

			if (string.Equals(cue, track, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}

			string a = Compact(StripHudPrefix(cue));
			string b = Compact(StripHudPrefix(track));
			if (a.Length == 0 || b.Length == 0)
			{
				return false;
			}

			if (string.Equals(a, b, StringComparison.Ordinal))
			{
				return true;
			}

			return (a.Length >= 4 && b.IndexOf(a, StringComparison.Ordinal) >= 0)
				|| (b.Length >= 4 && a.IndexOf(b, StringComparison.Ordinal) >= 0)
				|| TokensMatch(a, b);
		}

		private static readonly string[] Lexicon = SortLongestFirst(new[]
		{
			"silveroak", "wasteland", "tutorial", "mountain", "dungeon", "credits",
			"outside", "inside", "forest", "ruins", "arena", "comic", "theme",
			"fight", "combat", "boss", "map", "main", "post", "quick", "play"
		});

		private static readonly HashSet<string> Locations = new HashSet<string>(StringComparer.Ordinal)
		{
			"forest", "mountain", "ruins", "dungeon", "wasteland", "silveroak",
			"tutorial", "arena", "comic", "main"
		};

		private static readonly HashSet<string> StopWords = new HashSet<string>(StringComparer.Ordinal)
		{
			"krl", "music", "hud", "group", "dynamic", "sound", "the", "play", "quick"
		};

		private static string[] SortLongestFirst(string[] words)
		{
			Array.Sort(words, (left, right) => right.Length.CompareTo(left.Length));
			return words;
		}

		private static bool TokensMatch(string cueCompact, string trackCompact)
		{
			HashSet<string> cueTokens = TokensOf(cueCompact);
			HashSet<string> trackTokens = TokensOf(trackCompact);
			if (cueTokens.Count == 0 || trackTokens.Count == 0)
			{
				return false;
			}

			HashSet<string> cueLoc = Intersect(cueTokens, Locations);
			HashSet<string> trackLoc = Intersect(trackTokens, Locations);
			if (cueLoc.Count > 0 && trackLoc.Count > 0 && Intersect(cueLoc, trackLoc).Count == 0)
			{
				return false;
			}

			if (KindConflict(cueTokens, trackTokens))
			{
				return false;
			}

			int shared = 0;
			foreach (string token in cueTokens)
			{
				if (!StopWords.Contains(token) && trackTokens.Contains(token))
				{
					shared++;
				}
			}

			return shared >= 2 || (shared >= 1 && cueLoc.Count > 0 && Intersect(cueLoc, trackLoc).Count > 0);
		}

		private static bool KindConflict(HashSet<string> cue, HashSet<string> track)
		{
			bool cueMap = cue.Contains("map") && !cue.Contains("fight") && !cue.Contains("combat")
				&& !cue.Contains("boss");
			bool trackMap = track.Contains("map") && !track.Contains("fight") && !track.Contains("combat")
				&& !track.Contains("boss");
			bool cueBoss = cue.Contains("boss");
			bool trackBoss = track.Contains("boss");
			bool cueFight = cue.Contains("fight") || cue.Contains("combat");
			bool trackFight = track.Contains("fight") || track.Contains("combat");
			if (cueMap && (trackBoss || trackFight))
			{
				return true;
			}

			if (trackMap && (cueBoss || cueFight))
			{
				return true;
			}

			return cueBoss != trackBoss;
		}

		private static HashSet<string> TokensOf(string compact)
		{
			HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
			int i = 0;
			while (i < compact.Length)
			{
				int bestLen = 0;
				string best = null;
				for (int w = 0; w < Lexicon.Length; w++)
				{
					string word = Lexicon[w];
					if (word.Length <= bestLen || i + word.Length > compact.Length)
					{
						continue;
					}

					if (string.Compare(compact, i, word, 0, word.Length, StringComparison.Ordinal) == 0)
					{
						best = word;
						bestLen = word.Length;
					}
				}

				if (best != null)
				{
					found.Add(best);
					i += bestLen;
				}
				else
				{
					i++;
				}
			}

			return found;
		}

		private static HashSet<string> Intersect(HashSet<string> left, HashSet<string> right)
		{
			HashSet<string> result = new HashSet<string>(StringComparer.Ordinal);
			foreach (string token in left)
			{
				if (right.Contains(token))
				{
					result.Add(token);
				}
			}

			return result;
		}

		private static string Compact(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return string.Empty;
			}

			System.Text.StringBuilder text = new System.Text.StringBuilder(name.Length);
			for (int i = 0; i < name.Length; i++)
			{
				char c = name[i];
				if (char.IsLetterOrDigit(c))
				{
					text.Append(char.ToLowerInvariant(c));
				}
			}

			return text.ToString();
		}

		private static string Humanize(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return DefaultLabel;
			}

			System.Text.StringBuilder text = new System.Text.StringBuilder(name.Length + 8);
			for (int i = 0; i < name.Length; i++)
			{
				char c = name[i];
				if (i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]))
				{
					text.Append(' ');
				}

				text.Append(c);
			}

			return text.ToString();
		}

		/// <summary>Forward-slash project-relative path under <see cref="FolderName"/>.</summary>
		internal static string ToRelative(string fileName)
		{
			if (string.IsNullOrEmpty(fileName))
			{
				return string.Empty;
			}

			return FolderName + "/" + Path.GetFileName(fileName);
		}

		/// <summary>WAV files under <paramref name="projectFolder"/>/<see cref="FolderName"/>, as relative paths.</summary>
		internal static List<string> ListRelativeWavs(string projectFolder)
		{
			List<string> names = new List<string>();
			if (string.IsNullOrEmpty(projectFolder))
			{
				return names;
			}

			string dir = Path.Combine(projectFolder, FolderName);
			if (!Directory.Exists(dir))
			{
				return names;
			}

			string[] files = Directory.GetFiles(dir, "*.wav");
			for (int i = 0; i < files.Length; i++)
			{
				string relative = ToRelative(files[i]);
				if (!string.IsNullOrEmpty(relative))
				{
					names.Add(relative);
				}
			}

			names.Sort(StringComparer.OrdinalIgnoreCase);
			return names;
		}

		/// <summary>Copies <paramref name="sourcePath"/> into the project's music folder. Null when the copy fails.</summary>
		internal static string TryImport(string projectFolder, string sourcePath)
		{
			if (string.IsNullOrEmpty(projectFolder) || string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
			{
				return null;
			}

			if (!string.Equals(Path.GetExtension(sourcePath), ".wav", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			string destDir = Path.Combine(projectFolder, FolderName);
			Directory.CreateDirectory(destDir);
			string destName = Path.GetFileName(sourcePath);
			string destPath = Path.Combine(destDir, destName);
			File.Copy(sourcePath, destPath, true);
			return ToRelative(destName);
		}

		/// <summary>Resolves a project-relative WAV to a full path inside <paramref name="projectFolder"/>. False for stop, vanilla, empty, missing, or path escape.</summary>
		internal static bool TryResolve(string projectFolder, string relative, out string fullPath)
		{
			fullPath = null;
			if (string.IsNullOrEmpty(projectFolder) || !IsWav(relative))
			{
				return false;
			}

			string normalized = relative.Replace('\\', '/');
			if (normalized.IndexOf("..", StringComparison.Ordinal) >= 0)
			{
				return false;
			}

			string combined = Path.GetFullPath(Path.Combine(projectFolder, normalized.Replace('/', Path.DirectorySeparatorChar)));
			string root = Path.GetFullPath(projectFolder)
				.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
				+ Path.DirectorySeparatorChar;
			if (combined.Length <= root.Length
				|| combined.IndexOf(root, StringComparison.OrdinalIgnoreCase) != 0
				|| !combined.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
				|| !File.Exists(combined))
			{
				return false;
			}

			fullPath = combined;
			return true;
		}

		/// <summary>
		/// First catalog trigger that currently contains a GoodSide hex and still has a cue, in
		/// catalog order. Marks every overlapping unfired trigger as fired so a later overlapping
		/// cue cannot start on the next tick. Null when nothing new should play.
		/// </summary>
		internal static string Consume(
			IReadOnlyList<EncounterTriggerModel> catalog,
			IReadOnlyDictionary<string, HashSet<EncounterExplorationRules.HexPos>> regions,
			IReadOnlyList<EncounterExplorationRules.HexPos> goodHexes,
			HashSet<string> alreadyFired)
		{
			if (catalog == null || catalog.Count == 0 || regions == null || goodHexes == null
				|| goodHexes.Count == 0 || alreadyFired == null)
			{
				return null;
			}

			string music = null;
			for (int i = 0; i < catalog.Count; i++)
			{
				EncounterTriggerModel trigger = catalog[i];
				if (trigger == null || string.IsNullOrEmpty(trigger.Id) || alreadyFired.Contains(trigger.Id)
					|| EncounterPocketRules.PocketOwnsTrigger(trigger))
				{
					continue;
				}

				HashSet<EncounterExplorationRules.HexPos> region;
				if (!regions.TryGetValue(trigger.Id, out region) || region == null || region.Count == 0)
				{
					continue;
				}

				if (!ContainsAny(region, goodHexes))
				{
					continue;
				}

				alreadyFired.Add(trigger.Id);
				if (music == null && HasCue(trigger.Music))
				{
					music = trigger.Music;
				}
			}

			return music;
		}

		private static bool ContainsAny(
			HashSet<EncounterExplorationRules.HexPos> region,
			IReadOnlyList<EncounterExplorationRules.HexPos> goodHexes)
		{
			for (int i = 0; i < goodHexes.Count; i++)
			{
				if (region.Contains(goodHexes[i]))
				{
					return true;
				}
			}

			return false;
		}
	}
}
