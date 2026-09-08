using System.IO;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Folder layout for Adventure projects under <c>Mods/LokrLab/</c>.</summary>
	internal static class AdventureLabPaths
	{
		/// <summary>Payload file name inside each adventure folder.</summary>
		internal const string FileName = AdventureFileModel.FileName;

		/// <summary>Scan category for <c>ModAPI.Files</c> / Project Browser folder discovery.</summary>
		internal const string Category = "LokrAdventureLab";

		/// <summary>Game Mods folder. Background file-browser Places start here.</summary>
		internal static string GameModsRoot => Path.Combine(Application.dataPath, "Mods");

		/// <summary>Suite-wide write root every Lab project type shares.</summary>
		internal static string SuiteRoot => Path.Combine(GameModsRoot, "LokrLab");

		/// <summary>Root folder for every adventure project.</summary>
		internal static string Root => Path.Combine(SuiteRoot, Category);

		/// <summary>Full folder path for a given adventure id.</summary>
		internal static string AdventureFolder(string adventureId) => Path.Combine(Root, adventureId);

		/// <summary>Full <c>adventure.json</c> path for a given folder.</summary>
		internal static string AdventureFile(string folder) => Path.Combine(folder, FileName);

		/// <summary>Creates the root folder if missing.</summary>
		internal static void EnsureFoldersExist()
		{
			Directory.CreateDirectory(Root);
		}

		/// <summary>Mints an id from a slug stem that has no existing folder.</summary>
		internal static string GenerateNewId(string slug = null)
		{
			string stem = string.IsNullOrEmpty(slug) ? "adventure" : slug;
			return LokrLab.LabSlugIds.MintUniqueId(stem, id => Directory.Exists(AdventureFolder(id)));
		}
	}
}
