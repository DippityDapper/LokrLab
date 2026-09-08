using System;
using System.Collections.Generic;
using LokrCharacterLoader;

namespace LokrLab
{
	/// <summary>Session-scoped pending aliases.json maps, flushed on File → Save and dropped on Discard.</summary>
	/// <remarks>
	/// <c>LabAliasesInspector</c> used to call <see cref="LabAliases.Save"/> on every add/edit/delete,
	/// so aliases never participated in <c>LabSaveUx</c> dirty / Ctrl+S / Discard. Pending is created
	/// only on a real edit, not on Draw, so import-time <see cref="LabAliases.SeedSelf"/> still writes
	/// disk immediately.
	/// </remarks>
	internal static class LabAliasesDraft
	{
		private static readonly Dictionary<string, Dictionary<string, string>> Pending =
			new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

		/// <summary>The in-progress map for this folder, or a fresh load from disk when nothing is pending.</summary>
		internal static Dictionary<string, string> GetWorkingMap(string folder)
		{
			if (string.IsNullOrEmpty(folder))
			{
				return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}

			Dictionary<string, string> pending;
			if (Pending.TryGetValue(folder, out pending) && pending != null)
			{
				return pending;
			}

			return LabAliases.Load(folder);
		}

		/// <summary>True when this folder has unsaved alias edits in this session.</summary>
		internal static bool HasPending(string folder)
		{
			return !string.IsNullOrEmpty(folder) && Pending.ContainsKey(folder);
		}

		/// <summary>Stores <paramref name="map"/> as the pending aliases for <paramref name="folder"/>.</summary>
		internal static void Remember(string folder, Dictionary<string, string> map)
		{
			if (string.IsNullOrEmpty(folder) || map == null)
			{
				return;
			}

			Pending[folder] = map;
		}

		/// <summary>Writes every pending map to disk and clears the cache.</summary>
		internal static void FlushAll()
		{
			foreach (KeyValuePair<string, Dictionary<string, string>> pair in Pending)
			{
				LabAliases.Save(pair.Key, pair.Value);
			}

			Pending.Clear();
		}

		/// <summary>Drops every pending map without writing. Disk stays as last save/load.</summary>
		internal static void DiscardAll()
		{
			Pending.Clear();
		}
	}
}
