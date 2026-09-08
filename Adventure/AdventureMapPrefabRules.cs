using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>Vanilla campaign <c>mapPrefab</c> names used as host art (backdrop + connection prefabs). Phase 5 authored maps still pick one of these.</summary>
	internal static class AdventureMapPrefabRules
	{
		/// <summary>forest's map prefab. v1 default.</summary>
		internal const string Forest = "MapContentZogMapWIP";

		/// <summary>mountain's map prefab.</summary>
		internal const string Mountain = "MapTrollTavern";

		/// <summary>wasteland's map prefab.</summary>
		internal const string Wasteland = "MapContentWasteland";

		/// <summary>silveroak's map prefab.</summary>
		internal const string Silveroak = "MapSilveroak";

		/// <summary>tutorial's map prefab.</summary>
		internal const string Tutorial = "MapTutorial";

		/// <summary>v1 picker hosts. Default first.</summary>
		internal static readonly string[] Known =
		{
			Forest,
			Mountain,
			Wasteland,
			Silveroak,
			Tutorial
		};

		/// <summary>Trimmed prefab name, or <see cref="Forest"/> when empty.</summary>
		internal static string Normalize(string mapPrefab)
		{
			if (string.IsNullOrWhiteSpace(mapPrefab))
			{
				return Forest;
			}

			return mapPrefab.Trim();
		}

		/// <summary>Picker entries: known names, plus the current value when it is unknown.</summary>
		internal static string[] Options(string current)
		{
			List<string> options = new List<string>(Known.Length + 1);
			options.AddRange(Known);
			string normalized = Normalize(current);
			if (!Contains(options, normalized))
			{
				options.Add(normalized);
			}

			return options.ToArray();
		}

		/// <summary>Index of <paramref name="mapPrefab"/> in <paramref name="options"/>, or 0.</summary>
		internal static int IndexOf(IList<string> options, string mapPrefab)
		{
			if (options == null || options.Count == 0)
			{
				return 0;
			}

			string normalized = Normalize(mapPrefab);
			for (int i = 0; i < options.Count; i++)
			{
				if (string.Equals(options[i], normalized, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}

			return 0;
		}

		private static bool Contains(List<string> options, string value)
		{
			for (int i = 0; i < options.Count; i++)
			{
				if (string.Equals(options[i], value, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}

			return false;
		}
	}
}
