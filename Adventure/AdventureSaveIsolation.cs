using System;
using Ironhide.Legends.Model.Metagame;

namespace LokrLab.Adventure
{
	/// <summary>Switches Play onto dedicated save slot 99 and restores the player's slot afterward.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 4. <see cref="SaveGameManager.SetActiveSlot"/>
	/// plus <see cref="MetagameManager.Reset"/> is the locked isolation path: Play's
	/// <c>CreateNewAdventure</c> → <c>DeleteRun(triggerSave: true)</c> writes only slot 99.
	/// The player's in-memory save is snapshotted with <c>CreateSaveGame</c> before the switch
	/// and loaded back on restore so unsaved run progress is not discarded with the rebuild,
	/// and the original slot file is never written. Also wipes slot 99's
	/// <see cref="AdventureProgressStore"/> and any leftover atlas-node start stash each time it is
	/// entered -- Lab Play does not mark atlas nodes, and a leaked polaroid start must not.
	/// </remarks>
	internal static class AdventureSaveIsolation
	{
		private static bool held;
		private static int originalSlot = AdventurePlayRules.FallbackPlayerSlotIndex;
		private static SaveGame snapshot;

		/// <summary>True while Play has switched <see cref="SaveGameManager.SLOTIDX"/> onto the test slot.</summary>
		internal static bool IsHeld => held;

		/// <summary>Switches onto slot 99, wiping that slot first so each Play starts from a default save.</summary>
		internal static bool TryEnter(out string error)
		{
			if (held)
			{
				TryRestore();
			}

			int captured = SaveGameManager.GetActiveSlot();
			originalSlot = AdventurePlayRules.RestoreSlotIndex(captured);
			snapshot = TrySnapshot();
			held = true;
			try
			{
				SaveGameManager.SetActiveSlot(AdventurePlayRules.TestSlotIndex);
				SaveGameManager.DeleteSlot(AdventurePlayRules.TestSlotIndex, syncCloud: false);
				AdventureProgressStore.ClearSlot(AdventurePlayRules.TestSlotIndex);
				AtlasRuntime.ClearPendingWin();
				MetagameManager.Reset();
				if (MetagameManager.instance == null)
				{
					TryRestore();
					error = "Play: could not build a test-slot metagame.";
					return false;
				}

				error = null;
				return true;
			}
			catch (Exception ex)
			{
				TryRestore();
				error = "Play: test-slot switch failed — " + ex.Message;
				return false;
			}
		}

		/// <summary>Restores the captured player slot and reloads the pre-Play snapshot. No-op when not held.</summary>
		internal static void TryRestore()
		{
			if (!held)
			{
				return;
			}

			int slot = originalSlot;
			SaveGame restore = snapshot;
			held = false;
			originalSlot = AdventurePlayRules.FallbackPlayerSlotIndex;
			snapshot = null;
			try
			{
				SaveGameManager.SetActiveSlot(slot);
				MetagameManager.Reset();
				MetagameManager instance = MetagameManager.instance;
				if (instance != null && restore != null)
				{
					instance.SaveGameManager.Load(restore);
				}
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogError("Adventure Play: failed to restore save slot " + slot + ": " + ex);
				try
				{
					SaveGameManager.SetActiveSlot(slot);
				}
				catch (Exception slotEx)
				{
					LokrLabPlugin.Log.LogError("Adventure Play: failed to put SLOTIDX back to " + slot + ": " + slotEx);
				}
			}
		}

		private static SaveGame TrySnapshot()
		{
			if (!MetagameManager.IsInstanceValid)
			{
				return null;
			}

			try
			{
				ISaveGameManager save = MetagameManager.instance.SaveGameManager;
				return save != null ? save.CreateSaveGame() : null;
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("Adventure Play: could not snapshot the active save before switching slots: " + ex.Message);
				return null;
			}
		}
	}
}
