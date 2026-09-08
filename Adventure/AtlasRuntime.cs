using System.Collections.Generic;
using Ironhide.Legends.Model.Metagame;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Tracks which atlas is currently displayed on the real (non-Lab) atlas screen and drives
	/// switching between them -- atlas-creator.md Phase 4. Returning from a run reopens the atlas
	/// the player last viewed (the Owner they started from), so unlock cards and polaroid cinematics
	/// run on that atlas rather than always vanilla.
	/// </summary>
	internal static class AtlasRuntime
	{
		private static string currentAtlasId = AtlasFileModel.VanillaAtlasId;
		private static string lastAtlasId = AtlasFileModel.VanillaAtlasId;
		private static string pendingWinAtlasId;
		private static string pendingWinNodeId;
		private static bool saveLoadStart;

		/// <summary>The atlas id currently populated on screen.</summary>
		internal static string CurrentAtlasId => currentAtlasId;

		/// <summary>
		/// Remembers that the player started a real run from this atlas node, so a later win can mark
		/// that node beaten (not the adventure id -- hot-swap must not retarget the gate).
		/// </summary>
		internal static void RememberPolaroidStart(string nodeId)
		{
			if (string.IsNullOrEmpty(nodeId))
			{
				ClearPendingWin();
				return;
			}

			pendingWinAtlasId = currentAtlasId;
			pendingWinNodeId = nodeId;
			lastAtlasId = currentAtlasId;
		}

		/// <summary>Marks the remembered start node completed for the active slot. No-op when nothing was started from a Lab polaroid.</summary>
		internal static void RecordPendingWinIfAny()
		{
			if (string.IsNullOrEmpty(pendingWinAtlasId) || string.IsNullOrEmpty(pendingWinNodeId))
			{
				return;
			}

			AdventureProgressStore.MarkNodeCompleted(SaveGameManager.GetActiveSlot(), pendingWinAtlasId, pendingWinNodeId);
		}

		/// <summary>Drops a leftover start (Lab Play isolation, or a vanilla polaroid click).</summary>
		internal static void ClearPendingWin()
		{
			pendingWinAtlasId = null;
			pendingWinNodeId = null;
		}

		/// <summary>
		/// Title-screen load or new game: the next atlas scene must open vanilla, not the last Owner
		/// viewed in this process.
		/// </summary>
		internal static void OnSaveLoadStarted()
		{
			saveLoadStart = true;
			lastAtlasId = AtlasFileModel.VanillaAtlasId;
		}

		/// <summary>Restores the last viewed atlas after a run, or vanilla after a save load.</summary>
		internal static void OnAtlasSceneLoaded()
		{
			AtlasRuntimePopulator.ResetSceneCache();
			bool fromSave = saveLoadStart;
			saveLoadStart = false;
			currentAtlasId = AtlasUnlockRules.ResolveSessionStartAtlasId(
				fromSave, lastAtlasId, CycleOrder(), AtlasFileModel.VanillaAtlasId);
			lastAtlasId = currentAtlasId;
			AtlasRuntimePopulator.Populate(currentAtlasId);
		}

		/// <summary>
		/// Every atlas a player can switch to, in cycle order: vanilla first, then every scanned Owner
		/// atlas sorted by its own <see cref="AtlasFileModel.DisplayOrder"/> (ties broken by id for a
		/// stable order).
		/// </summary>
		internal static List<string> CycleOrder()
		{
			List<string> ids = new List<string> { AtlasFileModel.VanillaAtlasId };
			List<AtlasCampaignRegistry.Entry> owners = new List<AtlasCampaignRegistry.Entry>();
			foreach (AtlasCampaignRegistry.Entry entry in AtlasCampaignRegistry.ScanAll())
			{
				if (entry.File.Mode == AtlasMode.Owner)
				{
					owners.Add(entry);
				}
			}

			owners.Sort((a, b) =>
			{
				int byOrder = a.File.DisplayOrder.CompareTo(b.File.DisplayOrder);
				return byOrder != 0 ? byOrder : string.CompareOrdinal(a.Id, b.Id);
			});
			foreach (AtlasCampaignRegistry.Entry entry in owners)
			{
				ids.Add(entry.Id);
			}

			return ids;
		}

		/// <summary>Switches to the next atlas in <see cref="CycleOrder"/>, wrapping around.</summary>
		internal static void Next()
		{
			Shift(1);
		}

		/// <summary>Switches to the previous atlas in <see cref="CycleOrder"/>, wrapping around.</summary>
		internal static void Previous()
		{
			Shift(-1);
		}

		private static void Shift(int direction)
		{
			if (AtlasSwitchOverlay.IsRewardWindowOpen())
			{
				return;
			}

			List<string> order = CycleOrder();
			if (order.Count == 0)
			{
				return;
			}

			int index = order.IndexOf(currentAtlasId);
			if (index < 0)
			{
				index = 0;
			}

			index = (index + direction + order.Count) % order.Count;
			currentAtlasId = order[index];
			lastAtlasId = currentAtlasId;
			AtlasRuntimePopulator.Populate(currentAtlasId, atlasSwitch: true);
		}
	}
}
