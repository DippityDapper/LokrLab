using HarmonyLib;
using LokrModAPI;
using UnityEngine;

namespace LokrLab.Adventure.Patches
{
	/// <summary>
	/// Supplies a Lab-authored PNG when vanilla's <c>Asst_SlotAdventure_&lt;id&gt;</c> bundle lookup
	/// returns null -- the main-menu save slot and the adventure unlock-reward card both use this
	/// path, so an unknown Lab id otherwise shows a white rectangle.
	/// </summary>
	internal static class AtlasMapSlotPatches
	{
		/// <summary>Replaces a missing save-slot sprite with the matching atlas node's slot/map/brief PNG.</summary>
		[HarmonyPatch(typeof(DataHelper), nameof(DataHelper.LoadMapSlot))]
		private static class LoadMapSlotPatch
		{
			private static void Postfix(string adventureId, ref Sprite __result)
			{
				TryReplace(adventureId, ref __result);
			}
		}

		/// <summary>Same lookup as <c>LoadMapSlot</c>, used by the unlock-reward adventure card.</summary>
		[HarmonyPatch(typeof(DataHelper), nameof(DataHelper.LoadMapUnlock))]
		private static class LoadMapUnlockPatch
		{
			private static void Postfix(string adventureId, ref Sprite __result)
			{
				TryReplace(adventureId, ref __result);
			}
		}

		private static void TryReplace(string adventureId, ref Sprite result)
		{
			if (result != null || string.IsNullOrEmpty(adventureId))
			{
				return;
			}

			if (!AtlasCampaignRegistry.TryResolveSlotSprite(adventureId, out string folder, out string fileName)
				|| string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(fileName))
			{
				return;
			}

			string path = AtlasBackground.ResolveExistingNodeFile(folder, fileName);
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			Sprite sprite = ModAPI.Assets.LoadSprite(path);
			if (sprite != null)
			{
				result = sprite;
			}
		}
	}
}
