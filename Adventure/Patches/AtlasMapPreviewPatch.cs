using System.IO;
using HarmonyLib;
using LokrModAPI;
using UnityEngine;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Serves a Lab atlas node's brief PNG from <c>DataHelper.LoadMapPreview</c> so the details popup is not Forest art or a missing <c>Asst_MapPreview_</c> lookup.</summary>
	[HarmonyPatch(typeof(DataHelper), nameof(DataHelper.LoadMapPreview))]
	internal static class AtlasMapPreviewPatch
	{
		private static bool Prefix(string adventureId, ref Sprite __result)
		{
			if (!AtlasCampaignRegistry.TryResolveNodeSprite(
					AtlasRuntime.CurrentAtlasId, adventureId, out string folder, out string fileName))
			{
				return true;
			}

			string path = Path.Combine(folder, fileName);
			if (!File.Exists(path))
			{
				return true;
			}

			Sprite sprite = ModAPI.Assets.LoadSprite(path);
			if (sprite == null)
			{
				return true;
			}

			__result = sprite;
			return false;
		}
	}
}
