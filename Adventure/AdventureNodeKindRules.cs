using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>Legal per-node kind-flag values for the Setup board's node-kind picker (Phase 6 leftover from Phase 5).</summary>
	/// <remarks>
	/// Confirmed live in-game 2026-08-18 via <see cref="AdventureNodeMarker"/>'s diagnostic
	/// logging: the shared <c>mapnodeslotnew</c> prefab's <c>NodeSlotComponent.flagIcons</c> holds
	/// exactly six sprites -- <c>Asst_FlagChallenge</c>/<c>Asst_FlagCombat</c>/<c>Asst_FlagEnigma</c>/
	/// <c>Asst_FlagRecruit</c>/<c>Asst_FlagStore</c>/<c>Asst_FlagVisited</c>. <c>Visited</c> is a
	/// runtime state overlay (vanilla flips to it after a node resolves), not an author-chosen
	/// kind, so it is excluded from the picker. <c>None</c> (blank <see cref="AdventureNodeModel.Kind"/>)
	/// is the default -- most vanilla quests never set <c>kindFlag</c> at all (Phase 1i).
	///
		/// The flag icon vanilla actually shows in a real game comes from the *assigned quest's*
		/// own <c>MapQuestDefinition.kindFlag</c>. Setup Kind still paints the board icon, filters
		/// the Forced-quest picker, and can select a same-named quest group when that pool exists.
	/// </remarks>
	internal static class AdventureNodeKindRules
	{
		/// <summary>No kind flag. Default.</summary>
		internal const string None = "";

		internal const string Combat = "Combat";
		internal const string Recruit = "Recruit";
		internal const string Challenge = "Challenge";
		internal const string Store = "Store";
		internal const string Enigma = "Enigma";

		/// <summary>Picker entries, <see cref="None"/> first.</summary>
		internal static readonly string[] Known =
		{
			None,
			Combat,
			Recruit,
			Challenge,
			Store,
			Enigma
		};

		/// <summary>Display label for a picker entry -- "None" for the blank value, the value itself otherwise.</summary>
		internal static string Label(string kind)
		{
			return string.IsNullOrEmpty(kind) ? "None" : kind;
		}

		/// <summary>Trimmed kind, or <see cref="None"/> when blank or unrecognized casing doesn't matter here -- any non-blank value round-trips as-is.</summary>
		internal static string Normalize(string kind)
		{
			return string.IsNullOrWhiteSpace(kind) ? None : kind.Trim();
		}

		/// <summary>Picker entries: <see cref="Known"/>, plus the current value when it is a non-blank unknown.</summary>
		internal static string[] Options(string current)
		{
			List<string> options = new List<string>(Known);
			string normalized = Normalize(current);
			if (!string.IsNullOrEmpty(normalized) && !Contains(options, normalized))
			{
				options.Add(normalized);
			}

			return options.ToArray();
		}

		/// <summary>Index of <paramref name="kind"/> in <paramref name="options"/>, or 0 (<see cref="None"/>).</summary>
		internal static int IndexOf(IList<string> options, string kind)
		{
			if (options == null || options.Count == 0)
			{
				return 0;
			}

			string normalized = Normalize(kind);
			for (int i = 0; i < options.Count; i++)
			{
				if (string.Equals(options[i], normalized, StringComparison.Ordinal))
				{
					return i;
				}
			}

			return 0;
		}

		/// <summary>The <c>flagIcons</c> sprite name for <paramref name="kind"/> (vanilla's own <c>"Asst_Flag" + kindFlagId</c> convention), or empty when <see cref="None"/>.</summary>
		internal static string FlagSpriteName(string kind)
		{
			string normalized = Normalize(kind);
			return string.IsNullOrEmpty(normalized) ? string.Empty : "Asst_Flag" + normalized;
		}

		private static bool Contains(List<string> options, string value)
		{
			for (int i = 0; i < options.Count; i++)
			{
				if (string.Equals(options[i], value, StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}
	}
}
