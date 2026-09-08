using System.IO;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Folder layout for Atlas projects under <c>Mods/LokrLab/</c> (atlas-creator.md Phase 2).</summary>
	internal static class AtlasLabPaths
	{
		/// <summary>Payload file name inside each atlas folder.</summary>
		internal const string FileName = AtlasFileModel.FileName;

		/// <summary>Scan category for <c>ModAPI.Files</c> / Project Browser folder discovery.</summary>
		internal const string Category = "LokrAtlasLab";

		/// <summary>Game Mods folder. Background file-browser Places start here.</summary>
		internal static string GameModsRoot => Path.Combine(Application.dataPath, "Mods");

		/// <summary>Suite-wide write root every Lab project type shares.</summary>
		internal static string SuiteRoot => Path.Combine(GameModsRoot, "LokrLab");

		/// <summary>Root folder for every atlas project.</summary>
		internal static string Root => Path.Combine(SuiteRoot, Category);

		/// <summary>Full folder path for a given atlas id.</summary>
		internal static string AtlasFolder(string atlasId) => Path.Combine(Root, atlasId);

		/// <summary>Full <c>atlas.json</c> path for a given folder.</summary>
		internal static string AtlasFile(string folder) => Path.Combine(folder, FileName);

		/// <summary>Creates the root folder if missing.</summary>
		internal static void EnsureFoldersExist()
		{
			Directory.CreateDirectory(Root);
		}

		/// <summary>Mints an id from a slug stem that has no existing folder.</summary>
		internal static string GenerateNewId(string slug = null)
		{
			string stem = string.IsNullOrEmpty(slug) ? "atlas" : slug;
			return LokrLab.LabSlugIds.MintUniqueId(stem, id => Directory.Exists(AtlasFolder(id)));
		}
	}
}
