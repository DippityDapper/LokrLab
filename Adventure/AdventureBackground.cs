using System;
using System.IO;
using LokrLab.Shell;
using LokrLabApi;
using LokrModAPI;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Copies a PNG into the adventure folder and loads it as Setup / Play map art.</summary>
	/// <remarks>
	/// The file lives next to <c>adventure.json</c> as <see cref="AdventureMapRules.BackgroundFileName"/>
	/// so the project stays portable. Play still uses the host prefab for nodes and roads; this only
	/// replaces the backdrop sprite.
	/// </remarks>
	internal static class AdventureBackground
	{
		private static string lastDirectory;

		/// <summary>Loads the project's copied PNG, or null when the file is missing or unnamed.</summary>
		internal static Sprite Load(AdventureSession adventure)
		{
			if (adventure == null)
			{
				return null;
			}

			return Load(adventure.FolderPath, adventure.File);
		}

		/// <summary>Loads <paramref name="file"/>'s backdrop from <paramref name="folder"/>, or null.</summary>
		internal static Sprite Load(string folder, AdventureFileModel file)
		{
			string path = AdventureMapRules.ResolveBackgroundPath(folder, file);
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				return null;
			}

			return ModAPI.Assets.LoadSprite(path);
		}

		/// <summary>Opens the PNG file browser and copies the pick into the open adventure folder.</summary>
		internal static void Pick(AdventureSession adventure)
		{
			if (adventure == null || string.IsNullOrEmpty(adventure.FolderPath))
			{
				Lab.SetStatus("Adventure: open a project before picking a background.");
				return;
			}

			Transform canvas = LokrLabApi.LokrLabApi.Host != null ? LokrLabApi.LokrLabApi.Host.Canvas : null;
			if (canvas == null)
			{
				Lab.SetStatus("Adventure: no canvas for the file browser.");
				return;
			}

			string start = FirstExisting(
				lastDirectory,
				UiFileBrowser.HostStartDirectory,
				adventure.FolderPath,
				AdventureLabPaths.Root,
				AdventureLabPaths.SuiteRoot,
				AdventureLabPaths.GameModsRoot,
				Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
				Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

			UiFileBrowser.PickFile(canvas, "Pick map background", start, new[] { ".png" }, path =>
			{
				if (string.IsNullOrEmpty(path))
				{
					return;
				}

				lastDirectory = Path.GetDirectoryName(path);
				if (!TryCopy(path, adventure.FolderPath, out string error))
				{
					Lab.SetStatus("Adventure: " + error);
					return;
				}

				adventure.File.Background = AdventureMapRules.BackgroundFileName;
				LabSaveUx.MarkDirty();
				Lab.SetStatus("Adventure: copied background.png.");
				LokrLabApi.LokrLabApi.RequestRefresh();
				AdventureSetupViewport.Refresh();
			}, Places(adventure.FolderPath));
		}

		/// <summary>Clears the backdrop field and deletes the copied PNG when it is still in the project folder.</summary>
		internal static void Clear(AdventureSession adventure)
		{
			if (adventure == null || adventure.File == null)
			{
				return;
			}

			string path = AdventureMapRules.ResolveBackgroundPath(adventure.FolderPath, adventure.File);
			adventure.File.Background = string.Empty;
			if (!string.IsNullOrEmpty(path) && File.Exists(path))
			{
				try
				{
					File.Delete(path);
				}
				catch (IOException ex)
				{
					Lab.SetStatus("Adventure: could not delete background.png (" + ex.Message + ").");
				}
			}

			LabSaveUx.MarkDirty();
			LokrLabApi.LokrLabApi.RequestRefresh();
			AdventureSetupViewport.Refresh();
		}

		private static bool TryCopy(string sourcePng, string destFolder, out string error)
		{
			error = null;
			if (string.IsNullOrEmpty(sourcePng) || !File.Exists(sourcePng))
			{
				error = "That file is gone.";
				return false;
			}

			if (!string.Equals(Path.GetExtension(sourcePng), ".png", StringComparison.OrdinalIgnoreCase))
			{
				error = "Pick a PNG.";
				return false;
			}

			Directory.CreateDirectory(destFolder);
			string dest = Path.Combine(destFolder, AdventureMapRules.BackgroundFileName);
			string sourceFull = Path.GetFullPath(sourcePng);
			string destFull = Path.GetFullPath(dest);
			if (!string.Equals(sourceFull, destFull, StringComparison.OrdinalIgnoreCase))
			{
				File.Copy(sourceFull, destFull, overwrite: true);
			}

			return true;
		}

		private static UiFileBrowserPlace[] Places(string adventureFolder)
		{
			return new[]
			{
				new UiFileBrowserPlace("This adventure", adventureFolder),
				new UiFileBrowserPlace("Adventure Lab", AdventureLabPaths.Root),
				new UiFileBrowserPlace("LokrLab", AdventureLabPaths.SuiteRoot),
				new UiFileBrowserPlace("Mods", AdventureLabPaths.GameModsRoot)
			};
		}

		private static string FirstExisting(params string[] paths)
		{
			for (int i = 0; i < paths.Length; i++)
			{
				if (!string.IsNullOrEmpty(paths[i]) && Directory.Exists(paths[i]))
				{
					return paths[i];
				}
			}

			return null;
		}
	}
}
