using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ironhide.Legends.Model.Metagame;
using SimpleJSON;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Per-save-slot record of which atlas nodes a player has beaten and which unlock cinematics
	/// they have already seen, backing <see cref="AtlasAdventureNodeModel.RequiredNodeId"/> unlock
	/// gating (atlas-creator.md Phase 1).
	/// </summary>
	/// <remarks>
	/// Keys are <c>atlasId/nodeId</c>, not adventure ids -- beating a node is what unlocks dependents,
	/// so hot-swapping the adventure on either node leaves the chain intact. Sidecar file, not vanilla
	/// save serialization, following <c>RecentProjectsStore</c>. Bound to
	/// <see cref="ISaveGameManager.SaveGuid"/> inside each <c>slot_N.json</c> so a new game in the
	/// same slot cannot inherit another save's beaten/unlock-seen flags. Slot 99 is cleared by
	/// <see cref="AdventureSaveIsolation.TryEnter"/> each Play session; vanilla
	/// <see cref="SaveGameManager.DeleteSlot"/> also wipes that slot's sidecar. Completing a gate
	/// node does not auto-mark dependents seen -- that happens when vanilla's atlas cinematic (or
	/// unlock-reward card) finishes, so the polaroid can still play Unlocking the first time the
	/// player returns.
	/// </remarks>
	internal static class AdventureProgressStore
	{
		private static string ProgressRoot => Path.Combine(AdventureLabPaths.Root, "_progress");

		private static string SlotFile(int slot) => Path.Combine(ProgressRoot, "slot_" + slot.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json");

		/// <summary>Stable sidecar key for one node on one atlas.</summary>
		internal static string NodeKey(string atlasId, string nodeId)
		{
			return (atlasId ?? string.Empty) + "/" + (nodeId ?? string.Empty);
		}

		/// <summary>True when <paramref name="nodeId"/> on <paramref name="atlasId"/> has been beaten for <paramref name="slot"/>.</summary>
		internal static bool IsNodeCompleted(int slot, string atlasId, string nodeId)
		{
			return !string.IsNullOrEmpty(atlasId) && !string.IsNullOrEmpty(nodeId) && Load(slot).Completed.Contains(NodeKey(atlasId, nodeId));
		}

		/// <summary>True when this node's atlas unlock cinematic has already played (or been skipped) for <paramref name="slot"/>.</summary>
		internal static bool IsUnlockSeen(int slot, string atlasId, string nodeId)
		{
			return !string.IsNullOrEmpty(atlasId) && !string.IsNullOrEmpty(nodeId) && Load(slot).UnlockSeen.Contains(NodeKey(atlasId, nodeId));
		}

		/// <summary>Marks <paramref name="nodeId"/> on <paramref name="atlasId"/> completed for <paramref name="slot"/>. No-op if already marked.</summary>
		internal static void MarkNodeCompleted(int slot, string atlasId, string nodeId)
		{
			if (string.IsNullOrEmpty(atlasId) || string.IsNullOrEmpty(nodeId))
			{
				return;
			}

			SlotData data = Load(slot);
			if (data.Completed.Add(NodeKey(atlasId, nodeId)))
			{
				Save(slot, data);
			}
		}

		/// <summary>Marks this node's atlas unlock cinematic as already played for <paramref name="slot"/>. No-op if already marked.</summary>
		internal static void MarkUnlockSeen(int slot, string atlasId, string nodeId)
		{
			if (string.IsNullOrEmpty(atlasId) || string.IsNullOrEmpty(nodeId))
			{
				return;
			}

			SlotData data = Load(slot);
			if (data.UnlockSeen.Add(NodeKey(atlasId, nodeId)))
			{
				Save(slot, data);
			}
		}

		/// <summary>Wipes every recorded completion and unlock-seen flag for <paramref name="slot"/>. Used to reset slot 99 each Play session.</summary>
		internal static void ClearSlot(int slot)
		{
			string path = SlotFile(slot);
			try
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
			catch (IOException)
			{
			}
		}

		private static SlotData Load(int slot)
		{
			SlotData result = new SlotData();
			string path = SlotFile(slot);
			if (!File.Exists(path))
			{
				return result;
			}

			try
			{
				JSONNode root = JSON.Parse(File.ReadAllText(path));
				string storedGuid = root["saveGuid"] != null ? root["saveGuid"].Value : string.Empty;
				if (!AtlasUnlockRules.SidecarMatchesSave(storedGuid, LiveSaveGuid()))
				{
					return result;
				}

				result.SaveGuid = storedGuid;
				ReadStringArray(root["completed"], result.Completed);
				ReadStringArray(root["unlockSeen"], result.UnlockSeen);
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("AdventureProgressStore: failed to parse " + path + ": " + ex.Message);
			}

			return result;
		}

		/// <summary>Stable identity of the save currently loaded in <see cref="SaveGameManager"/>, or empty when none is live.</summary>
		private static string LiveSaveGuid()
		{
			if (!MetagameManager.IsInstanceValid)
			{
				return string.Empty;
			}

			ISaveGameManager manager = MetagameManager.instance.SaveGameManager;
			return manager != null && !string.IsNullOrEmpty(manager.SaveGuid) ? manager.SaveGuid : string.Empty;
		}

		private static void ReadStringArray(JSONNode array, HashSet<string> into)
		{
			if (array == null || into == null)
			{
				return;
			}

			foreach (JSONNode node in array.Children)
			{
				string id = node.Value;
				if (!string.IsNullOrEmpty(id))
				{
					into.Add(id);
				}
			}
		}

		private static void Save(int slot, SlotData data)
		{
			string guid = LiveSaveGuid();
			if (string.IsNullOrEmpty(guid))
			{
				return;
			}

			StringBuilder json = new StringBuilder();
			json.Append("{\"saveGuid\":\"").Append(guid.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\",\"completed\":");
			WriteStringArray(json, data.Completed);
			json.Append(",\"unlockSeen\":");
			WriteStringArray(json, data.UnlockSeen);
			json.Append("}");

			string path = SlotFile(slot);
			try
			{
				Directory.CreateDirectory(ProgressRoot);
				File.WriteAllText(path, json.ToString());
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("AdventureProgressStore: failed to write " + path + ": " + ex.Message);
			}
		}

		private static void WriteStringArray(StringBuilder json, HashSet<string> values)
		{
			json.Append("[");
			bool first = true;
			foreach (string id in values)
			{
				if (!first)
				{
					json.Append(",");
				}

				first = false;
				json.Append("\"").Append(id.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\"");
			}

			json.Append("]");
		}

		private sealed class SlotData
		{
			/// <summary>Vanilla <c>SaveGame.saveGuid</c> this sidecar was last written for.</summary>
			internal string SaveGuid = string.Empty;

			/// <summary>Completed <c>atlasId/nodeId</c> keys for this save.</summary>
			internal readonly HashSet<string> Completed = new HashSet<string>(StringComparer.Ordinal);

			/// <summary>Unlock-cinematic-seen <c>atlasId/nodeId</c> keys for this save.</summary>
			internal readonly HashSet<string> UnlockSeen = new HashSet<string>(StringComparer.Ordinal);
		}
	}
}
