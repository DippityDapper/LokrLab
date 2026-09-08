using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.View.Map.Screens;
using UnityEngine;

namespace LokrLab.Adventure.Patches
{
	/// <summary>
	/// Real-campaign half of atlas-creator.md Phase 1's node-to-node unlock progression.
	/// Lab Play does not mark atlas nodes -- a win only counts when the run started from a
	/// tagged Lab polaroid (see <see cref="AtlasPolaroidStartPatch"/>).
	/// </summary>
	/// <remarks>
	/// A Prefix, not a Postfix: vanilla's own win handling inside this same method calls
	/// <c>SaveGameManager.DeleteRun(true)</c> before <c>Awake</c> returns, which clears
	/// <c>GameManager.CurrentAdventure</c> back to null -- a Postfix would always read null.
	/// </remarks>
	[HarmonyPatch(typeof(VictoryWindow), "Awake")]
	internal static class AdventureWinRecordPatch
	{
		private static void Prefix()
		{
			if (!MetagameManager.IsInstanceValid)
			{
				return;
			}

			FightResult result = MetagameManager.instance.MapManager.LastFightResult.GetValueOrDefault(FightResult.WIN);
			if (result != FightResult.WIN)
			{
				return;
			}

			AtlasRuntime.RecordPendingWinIfAny();
		}
	}

	/// <summary>
	/// Stashes the Lab polaroid's node id when the player starts a run from it, so the later win
	/// marks that node beaten. Vanilla (untagged) polaroids clear the stash so they cannot complete
	/// a leftover Lab node.
	/// </summary>
	[HarmonyPatch(typeof(AdventurePolaroid), "SelectAdventure")]
	internal static class AtlasPolaroidStartPatch
	{
		private static void Prefix(AdventurePolaroid __instance)
		{
			if (__instance == null || __instance.IsLocked)
			{
				return;
			}

			AtlasPolaroidTag tag = __instance.GetComponent<AtlasPolaroidTag>();
			if (tag != null && !string.IsNullOrEmpty(tag.NodeId))
			{
				AtlasRuntime.RememberPolaroidStart(tag.NodeId);
			}
			else
			{
				AtlasRuntime.ClearPendingWin();
			}
		}
	}

	/// <summary>
	/// Enforces the current atlas node's <see cref="AtlasAdventureNodeModel.RequiredNodeId"/> once
	/// vanilla's own <c>unlockAchievement</c> check already says an id is unlocked. Only ever
	/// tightens vanilla's own result. Adventures with no node on the currently displayed atlas are
	/// left alone.
	/// </summary>
	[HarmonyPatch(typeof(AdventureManager), nameof(AdventureManager.IsUnlocked))]
	internal static class AdventureUnlockRequirementPatch
	{
		private static void Postfix(string id, ref bool __result)
		{
			if (!__result || string.IsNullOrEmpty(id))
			{
				return;
			}

			List<AtlasCampaignRegistry.ResolvedNode> nodes = AtlasCampaignRegistry.ResolveNodes(AtlasRuntime.CurrentAtlasId, out List<string> _);
			List<AtlasAdventureNodeModel> models = new List<AtlasAdventureNodeModel>(nodes.Count);
			for (int i = 0; i < nodes.Count; i++)
			{
				models.Add(nodes[i].Node);
			}

			if (!AtlasUnlockRules.TryGetRequiredNodeId(models, id, out string required) || string.IsNullOrEmpty(required))
			{
				return;
			}

			__result = AdventureProgressStore.IsNodeCompleted(SaveGameManager.GetActiveSlot(), AtlasRuntime.CurrentAtlasId, required);
		}
	}

	/// <summary>
	/// Feeds Lab-gated atlas nodes into vanilla's unseen-unlock list so polaroids play Unlocking
	/// (camera pan + gold-arrow animator) and <c>UIUnlockReward</c> can show a card. Vanilla only
	/// lists ids whose <c>unlockAchievement</c> completed; Lab adventures inject with that field
	/// null, so they would never appear otherwise.
	/// </summary>
	[HarmonyPatch(typeof(AdventureManager), nameof(AdventureManager.GetUnlockedUnseenAdventures))]
	internal static class AdventureUnseenUnlockListPatch
	{
		private static void Postfix(ref List<string> __result)
		{
			if (__result == null)
			{
				__result = new List<string>();
			}

			AtlasUnseenUnlock.AppendLabUnseen(__result);
		}
	}

	/// <summary>True when vanilla already has an unseen unlock, or a Lab-gated node on the current atlas has one.</summary>
	[HarmonyPatch(typeof(AdventureManager), nameof(AdventureManager.HasNewUnlock))]
	internal static class AdventureHasNewUnlockPatch
	{
		private static void Postfix(ref bool __result)
		{
			if (__result)
			{
				return;
			}

			List<string> unseen = new List<string>();
			AtlasUnseenUnlock.AppendLabUnseen(unseen);
			__result = unseen.Count > 0;
		}
	}

	/// <summary>
	/// Records the matching current-atlas node as unlock-seen when vanilla marks an adventure
	/// cinematic/card finished, so the polaroid does not replay Unlocking on the next atlas visit.
	/// </summary>
	[HarmonyPatch(typeof(AdventureManager), nameof(AdventureManager.SetSeenAdventureUnlocked))]
	internal static class AdventureUnlockSeenPatch
	{
		private static void Postfix(string adventureId)
		{
			AtlasUnseenUnlock.MarkUnlockSeenForAdventure(adventureId);
		}
	}

	/// <summary>
	/// Animation-event fallback: vanilla <c>FinishedUnlocking</c> only clears <c>IsUnlocking</c>
	/// and does not call <c>SetSeenAdventureUnlocked</c> (that lives on the reward-card close).
	/// Without this, a polaroid-only cinematic would replay every atlas visit.
	/// </summary>
	[HarmonyPatch(typeof(AdventurePolaroid), nameof(AdventurePolaroid.FinishedUnlocking))]
	internal static class AtlasPolaroidFinishedUnlockingPatch
	{
		private static void Postfix(AdventurePolaroid __instance)
		{
			if (__instance == null)
			{
				return;
			}

			AtlasPolaroidTag tag = __instance.GetComponent<AtlasPolaroidTag>();
			if (tag != null && !string.IsNullOrEmpty(tag.NodeId))
			{
				AdventureProgressStore.MarkUnlockSeen(
					SaveGameManager.GetActiveSlot(),
					string.IsNullOrEmpty(tag.AtlasId) ? AtlasRuntime.CurrentAtlasId : tag.AtlasId,
					tag.NodeId);
			}

			AtlasRuntimePopulator.OnPolaroidFinishedUnlocking(__instance);
		}
	}

	/// <summary>
	/// Vanilla <c>CenterCameraOnAdventureJustUnlocked</c> is a one-liner
	/// <c>FindObjectOfType&lt;CameraAtlasController&gt;().CenterOnPolaroidWithTween</c> with no null
	/// check. Calling it from a Lab clone (or while switching Owner atlases) NREs and aborted
	/// <see cref="AtlasRuntimePopulator.Populate"/> so the polaroid never finished spawning.
	/// </summary>
	[HarmonyPatch(typeof(AdventurePolaroid), nameof(AdventurePolaroid.CenterCameraOnAdventureJustUnlocked))]
	internal static class AtlasPolaroidCenterCameraPatch
	{
		private static bool Prefix(AdventurePolaroid __instance)
		{
			if (__instance == null)
			{
				return false;
			}

			string polaroidAtlas = AtlasFileModel.VanillaAtlasId;
			AtlasPolaroidTag tag = __instance.GetComponent<AtlasPolaroidTag>();
			if (tag != null && !string.IsNullOrEmpty(tag.AtlasId))
			{
				polaroidAtlas = tag.AtlasId;
			}

			if (!AtlasUnlockRules.IsUnlockOnCurrentAtlas(polaroidAtlas, AtlasRuntime.CurrentAtlasId))
			{
				return false;
			}

			CameraAtlasController camera = Object.FindObjectOfType<CameraAtlasController>();
			if (camera == null)
			{
				return false;
			}

			if (camera.leanZoom == null)
			{
				camera.CenterOnPolaroid(__instance.transform.position);
				return false;
			}

			return true;
		}
	}

	/// <summary>
	/// Drops the Lab atlas-progress sidecar when vanilla deletes a save slot, so a later new game
	/// in that slot cannot inherit beaten/unlock-seen flags from the previous file.
	/// </summary>
	[HarmonyPatch(typeof(SaveGameManager), nameof(SaveGameManager.DeleteSlot))]
	internal static class AdventureProgressDeleteSlotPatch
	{
		private static void Postfix(int i)
		{
			AdventureProgressStore.ClearSlot(i);
		}
	}

	/// <summary>
	/// Title-screen load and new game always open vanilla. The last Owner atlas viewed in this
	/// process must not carry into a different save.
	/// </summary>
	[HarmonyPatch(typeof(MetagameManager), nameof(MetagameManager.StartGame))]
	internal static class AtlasSaveLoadVanillaStartPatch
	{
		private static void Prefix()
		{
			AtlasRuntime.OnSaveLoadStarted();
		}
	}

	/// <summary>Shared current-atlas unseen-unlock helpers used by the Harmony patches in this file.</summary>
	internal static class AtlasUnseenUnlock
	{
		/// <summary>Appends Lab-gated unseen adventure ids for the currently displayed atlas.</summary>
		internal static void AppendLabUnseen(List<string> into)
		{
			if (into == null)
			{
				return;
			}

			int slot = SaveGameManager.GetActiveSlot();
			string atlasId = AtlasRuntime.CurrentAtlasId;
			List<AtlasCampaignRegistry.ResolvedNode> nodes = AtlasCampaignRegistry.ResolveNodes(atlasId, out List<string> _);
			List<AtlasAdventureNodeModel> models = new List<AtlasAdventureNodeModel>(nodes.Count);
			for (int i = 0; i < nodes.Count; i++)
			{
				models.Add(nodes[i].Node);
			}

			AtlasUnlockRules.AppendUnseenUnlockAdventureIds(
				models,
				nodeId => AdventureProgressStore.IsNodeCompleted(slot, atlasId, nodeId),
				nodeId => AdventureProgressStore.IsUnlockSeen(slot, atlasId, nodeId),
				into);
		}

		/// <summary>Marks every current-atlas node launching <paramref name="adventureId"/> as unlock-seen.</summary>
		internal static void MarkUnlockSeenForAdventure(string adventureId)
		{
			if (string.IsNullOrEmpty(adventureId))
			{
				return;
			}

			int slot = SaveGameManager.GetActiveSlot();
			string atlasId = AtlasRuntime.CurrentAtlasId;
			List<AtlasCampaignRegistry.ResolvedNode> nodes = AtlasCampaignRegistry.ResolveNodes(atlasId, out List<string> _);
			for (int i = 0; i < nodes.Count; i++)
			{
				AtlasAdventureNodeModel node = nodes[i].Node;
				if (node == null
					|| string.IsNullOrEmpty(node.NodeId)
					|| !string.Equals(node.AdventureId, adventureId, System.StringComparison.Ordinal))
				{
					continue;
				}

				AdventureProgressStore.MarkUnlockSeen(slot, atlasId, node.NodeId);
			}
		}
	}
}
