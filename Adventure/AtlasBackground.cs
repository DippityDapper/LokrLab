using System;
using System.Collections.Generic;
using System.IO;
using LokrLab.Shell;
using LokrLabApi;
using LokrModAPI;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Copies a PNG into the atlas folder and loads it -- an Owner atlas's own backdrop, a node's brief popup, polaroid states, or save-slot thumbnail (atlas-creator.md Phase 3).</summary>
	/// <remarks>
	/// Mirrors <see cref="AdventureBackground"/>'s pick/copy/load shape. An Owner's own backdrop always
	/// uses <see cref="AtlasMapRules.BackgroundFileName"/> at the project root. Each Adventure Node's
	/// PNGs live in <c>nodes/&lt;nodeId&gt;/</c> (<c>brief.png</c>, <c>map.png</c>, <c>map_locked.png</c>,
	/// <c>map_beaten.png</c>, <c>slot.png</c>). Picking a backdrop also writes camera bounds to that
	/// PNG's world size so Setup and the live atlas camera frame it. Load still accepts the older
	/// root <c>node_&lt;id&gt;_*.png</c> names so gameplay keeps working until the next Lab save migrates.
	/// </remarks>
	internal static class AtlasBackground
	{
		private static string lastDirectory;

		/// <summary>Loads an Owner atlas's own backdrop, or null when unset/missing.</summary>
		internal static Sprite LoadBackground(AtlasSession atlas)
		{
			if (atlas == null || atlas.File == null || string.IsNullOrEmpty(atlas.File.Background))
			{
				return null;
			}

			string path = Path.Combine(atlas.FolderPath, atlas.File.Background);
			return File.Exists(path) ? ModAPI.Assets.LoadSprite(path) : null;
		}

		/// <summary>Opens the PNG file browser and copies the pick in as this atlas's own backdrop.</summary>
		internal static void PickBackground(AtlasSession atlas)
		{
			if (atlas == null || string.IsNullOrEmpty(atlas.FolderPath))
			{
				Lab.SetStatus("Atlas: open a project before picking a background.");
				return;
			}

			Transform canvas = LokrLabApi.LokrLabApi.Host != null ? LokrLabApi.LokrLabApi.Host.Canvas : null;
			if (canvas == null)
			{
				Lab.SetStatus("Atlas: no canvas for the file browser.");
				return;
			}

			string start = FirstExisting(lastDirectory, UiFileBrowser.HostStartDirectory, atlas.FolderPath,
				AtlasLabPaths.Root, AtlasLabPaths.SuiteRoot, AtlasLabPaths.GameModsRoot,
				Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
				Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

			UiFileBrowser.PickFile(canvas, "Pick atlas background", start, new[] { ".png" }, path =>
			{
				if (string.IsNullOrEmpty(path))
				{
					return;
				}

				lastDirectory = Path.GetDirectoryName(path);
				if (!TryCopy(path, atlas.FolderPath, AtlasMapRules.BackgroundFileName, out string error))
				{
					Lab.SetStatus("Atlas: " + error);
					return;
				}

				atlas.File.Background = AtlasMapRules.BackgroundFileName;
				FitCameraToBackground(atlas);
				LabSaveUx.MarkDirty();
				Lab.SetStatus("Atlas: copied background.png.");
				LokrLabApi.LokrLabApi.RequestRefresh();
				AtlasSetupViewport.Refresh(reframe: true);
			}, Places(atlas.FolderPath));
		}

		/// <summary>Clears the backdrop field and deletes the copied PNG when still in the project folder.</summary>
		internal static void ClearBackground(AtlasSession atlas)
		{
			if (atlas == null || atlas.File == null)
			{
				return;
			}

			DeleteIfPresent(atlas.FolderPath, atlas.File.Background);
			atlas.File.Background = string.Empty;
			AtlasMapRules.ResetBoundsToDefault(atlas.File);
			LabSaveUx.MarkDirty();
			LokrLabApi.LokrLabApi.RequestRefresh();
			AtlasSetupViewport.Refresh(reframe: true);
		}

		/// <summary>Writes camera bounds to the loaded backdrop's world size so Setup and gameplay frame the PNG.</summary>
		private static void FitCameraToBackground(AtlasSession atlas)
		{
			Sprite sprite = LoadBackground(atlas);
			if (sprite == null)
			{
				return;
			}

			Vector3 size = sprite.bounds.size;
			AtlasMapRules.FitBoundsToContent(atlas.File, size.x, size.y);
		}

		/// <summary>Loads a node's adventure-details popup PNG from <paramref name="folder"/>, or null when unset/missing.</summary>
		internal static Sprite LoadNodeSprite(string folder, AtlasAdventureNodeModel node)
		{
			return LoadNodeFile(folder, node != null ? node.Sprite : null);
		}

		/// <summary>Loads a node's atlas-map polaroid PNG from <paramref name="folder"/>, or null when unset/missing.</summary>
		internal static Sprite LoadNodeMapSprite(string folder, AtlasAdventureNodeModel node)
		{
			return LoadNodeFile(folder, node != null ? node.MapSprite : null);
		}

		/// <summary>Opens the PNG file browser and copies the pick in as <paramref name="node"/>'s brief popup art.</summary>
		internal static void PickNodeSprite(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			PickNodeFile(atlas, node, "Pick brief sprite", AtlasNodeSpriteRole.Brief,
				() => node.Sprite, value => node.Sprite = value);
		}

		/// <summary>Opens the PNG file browser and copies the pick in as <paramref name="node"/>'s unlocked atlas-map polaroid.</summary>
		internal static void PickNodeMapSprite(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			PickNodeFile(atlas, node, "Pick map sprite (unlocked)", AtlasNodeSpriteRole.Map,
				() => node.MapSprite, value => node.MapSprite = value);
		}

		/// <summary>Opens the PNG file browser and copies the pick in as <paramref name="node"/>'s locked atlas-map polaroid.</summary>
		internal static void PickNodeMapSpriteLocked(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			PickNodeFile(atlas, node, "Pick map sprite (locked)", AtlasNodeSpriteRole.MapLocked,
				() => node.MapSpriteLocked, value => node.MapSpriteLocked = value);
		}

		/// <summary>Opens the PNG file browser and copies the pick in as <paramref name="node"/>'s beaten atlas-map polaroid.</summary>
		internal static void PickNodeMapSpriteBeaten(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			PickNodeFile(atlas, node, "Pick map sprite (beaten)", AtlasNodeSpriteRole.MapBeaten,
				() => node.MapSpriteBeaten, value => node.MapSpriteBeaten = value);
		}

		/// <summary>Opens the PNG file browser and copies the pick in as <paramref name="node"/>'s main-menu save-slot thumbnail.</summary>
		internal static void PickNodeSlotSprite(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			PickNodeFile(atlas, node, "Pick save-slot sprite", AtlasNodeSpriteRole.Slot,
				() => node.SlotSprite, value => node.SlotSprite = value);
		}

		/// <summary>Clears a node's brief popup art and deletes the copied PNG when still in the project folder.</summary>
		internal static void ClearNodeSprite(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			ClearNodeFile(atlas, node, () => node.Sprite, value => node.Sprite = value);
		}

		/// <summary>Clears a node's unlocked atlas-map polaroid and deletes the copied PNG when still in the project folder.</summary>
		internal static void ClearNodeMapSprite(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			ClearNodeFile(atlas, node, () => node.MapSprite, value => node.MapSprite = value);
		}

		/// <summary>Clears a node's locked atlas-map polaroid and deletes the copied PNG when still in the project folder.</summary>
		internal static void ClearNodeMapSpriteLocked(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			ClearNodeFile(atlas, node, () => node.MapSpriteLocked, value => node.MapSpriteLocked = value);
		}

		/// <summary>Clears a node's beaten atlas-map polaroid and deletes the copied PNG when still in the project folder.</summary>
		internal static void ClearNodeMapSpriteBeaten(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			ClearNodeFile(atlas, node, () => node.MapSpriteBeaten, value => node.MapSpriteBeaten = value);
		}

		/// <summary>Clears a node's save-slot thumbnail and deletes the copied PNG when still in the project folder.</summary>
		internal static void ClearNodeSlotSprite(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			ClearNodeFile(atlas, node, () => node.SlotSprite, value => node.SlotSprite = value);
		}

		/// <summary>Deletes every copied polaroid / brief / slot PNG for <paramref name="node"/> when removing it from the atlas.</summary>
		internal static void ClearAllNodeSprites(AtlasSession atlas, AtlasAdventureNodeModel node)
		{
			ClearNodeSprite(atlas, node);
			ClearNodeMapSprite(atlas, node);
			ClearNodeMapSpriteLocked(atlas, node);
			ClearNodeMapSpriteBeaten(atlas, node);
			ClearNodeSlotSprite(atlas, node);
			if (atlas != null && node != null)
			{
				TryDeleteEmptyNodeArtFolder(atlas.FolderPath, node.NodeId);
			}
		}

		/// <summary>
		/// Moves <c>nodes/&lt;previousId&gt;/</c> onto the renamed id and rewrites leftover root files.
		/// Call after <see cref="AtlasMapRules.TryRenameNode"/> has already updated the JSON fields.
		/// </summary>
		internal static void RelocateNodeArt(AtlasSession atlas, string previousId, string nextId)
		{
			if (atlas == null || string.IsNullOrEmpty(atlas.FolderPath)
				|| string.IsNullOrEmpty(previousId) || string.IsNullOrEmpty(nextId)
				|| string.Equals(previousId, nextId, StringComparison.Ordinal))
			{
				return;
			}

			string folder = atlas.FolderPath;
			string oldDir = Path.Combine(folder, AtlasMapRules.NodeArtFolderName, previousId);
			string newDir = Path.Combine(folder, AtlasMapRules.NodeArtFolderName, nextId);
			if (Directory.Exists(oldDir))
			{
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(newDir));
					if (Directory.Exists(newDir))
					{
						foreach (string file in Directory.GetFiles(oldDir))
						{
							string dest = Path.Combine(newDir, Path.GetFileName(file));
							if (!File.Exists(dest))
							{
								File.Move(file, dest);
							}
							else
							{
								File.Delete(file);
							}
						}

						Directory.Delete(oldDir, false);
					}
					else
					{
						Directory.Move(oldDir, newDir);
					}
				}
				catch (IOException ex)
				{
					Lab.SetStatus("Atlas: could not rename node art folder (" + ex.Message + ").");
				}
			}

			for (int i = 0; i <= (int)AtlasNodeSpriteRole.Slot; i++)
			{
				AtlasNodeSpriteRole role = (AtlasNodeSpriteRole)i;
				string legacy = AtlasMapRules.LegacySpriteFile(previousId, role);
				string destRel = AtlasMapRules.SpriteFile(nextId, role);
				TryMoveFile(folder, legacy, destRel);
			}

			TryDeleteEmptyNodeArtFolder(folder, previousId);
		}

		/// <summary>
		/// Moves leftover root <c>node_&lt;id&gt;_*.png</c> files into <c>nodes/&lt;id&gt;/</c> and
		/// rewrites those fields. True when any field or file changed.
		/// </summary>
		internal static bool MigrateProjectArt(string folder, AtlasFileModel file)
		{
			if (string.IsNullOrEmpty(folder) || file?.Nodes == null)
			{
				return false;
			}

			bool dirty = false;
			foreach (AtlasAdventureNodeModel node in file.Nodes)
			{
				if (node == null || string.IsNullOrEmpty(node.NodeId))
				{
					continue;
				}

				dirty |= MigrateNodeRole(folder, node, AtlasNodeSpriteRole.Brief, () => node.Sprite, value => node.Sprite = value);
				dirty |= MigrateNodeRole(folder, node, AtlasNodeSpriteRole.Map, () => node.MapSprite, value => node.MapSprite = value);
				dirty |= MigrateNodeRole(folder, node, AtlasNodeSpriteRole.MapLocked, () => node.MapSpriteLocked, value => node.MapSpriteLocked = value);
				dirty |= MigrateNodeRole(folder, node, AtlasNodeSpriteRole.MapBeaten, () => node.MapSpriteBeaten, value => node.MapSpriteBeaten = value);
				dirty |= MigrateNodeRole(folder, node, AtlasNodeSpriteRole.Slot, () => node.SlotSprite, value => node.SlotSprite = value);
			}

			return dirty;
		}

		/// <summary>Loads a project-relative PNG from <paramref name="folder"/>, or null when unset/missing.</summary>
		private static Sprite LoadNodeFile(string folder, string fileName)
		{
			string path = ResolveExistingNodeFile(folder, fileName);
			return !string.IsNullOrEmpty(path) ? ModAPI.Assets.LoadSprite(path) : null;
		}

		/// <summary>Absolute path of <paramref name="fileName"/> or its legacy/canonical twin when that file exists.</summary>
		internal static string ResolveExistingNodeFile(string folder, string fileName)
		{
			if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(fileName))
			{
				return null;
			}

			List<string> relatives = new List<string>();
			AtlasMapRules.AddSpriteLookupRelatives(fileName, relatives);
			for (int i = 0; i < relatives.Count; i++)
			{
				string path = Path.Combine(folder, relatives[i]);
				if (File.Exists(path))
				{
					return path;
				}
			}

			return null;
		}

		/// <summary>Copies a PNG into the node's art folder and assigns it to one node field.</summary>
		private static void PickNodeFile(
			AtlasSession atlas,
			AtlasAdventureNodeModel node,
			string title,
			AtlasNodeSpriteRole role,
			Func<string> get,
			Action<string> set)
		{
			if (atlas == null || node == null || string.IsNullOrEmpty(atlas.FolderPath)
				|| string.IsNullOrEmpty(node.NodeId) || set == null || get == null)
			{
				return;
			}

			string destFileName = AtlasMapRules.SpriteFile(node.NodeId, role);
			Transform canvas = LokrLabApi.LokrLabApi.Host != null ? LokrLabApi.LokrLabApi.Host.Canvas : null;
			if (canvas == null)
			{
				Lab.SetStatus("Atlas: no canvas for the file browser.");
				return;
			}

			string start = FirstExisting(lastDirectory, UiFileBrowser.HostStartDirectory, atlas.FolderPath,
				AtlasLabPaths.Root, AtlasLabPaths.SuiteRoot, AtlasLabPaths.GameModsRoot,
				Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
				Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

			UiFileBrowser.PickFile(canvas, title, start, new[] { ".png" }, path =>
			{
				if (string.IsNullOrEmpty(path))
				{
					return;
				}

				lastDirectory = Path.GetDirectoryName(path);
				if (!TryCopy(path, atlas.FolderPath, destFileName, out string error))
				{
					Lab.SetStatus("Atlas: " + error);
					return;
				}

				string previous = get();
				if (!string.Equals(previous, destFileName, StringComparison.Ordinal))
				{
					DeleteIfPresent(atlas.FolderPath, previous);
					string legacy = AtlasMapRules.LegacySpriteFile(node.NodeId, role);
					if (!string.Equals(legacy, destFileName, StringComparison.Ordinal)
						&& !string.Equals(legacy, previous, StringComparison.Ordinal))
					{
						DeleteIfPresent(atlas.FolderPath, legacy);
					}
				}

				set(destFileName);
				LabSaveUx.MarkDirty();
				Lab.SetStatus("Atlas: copied " + destFileName + ".");
				LokrLabApi.LokrLabApi.RequestRefresh();
				AtlasSetupViewport.Refresh();
			}, Places(atlas.FolderPath));
		}

		/// <summary>Clears one node PNG field and deletes the copied file when it is still in the project folder.</summary>
		private static void ClearNodeFile(
			AtlasSession atlas,
			AtlasAdventureNodeModel node,
			Func<string> get,
			Action<string> set)
		{
			if (atlas == null || node == null || get == null || set == null)
			{
				return;
			}

			DeleteIfPresent(atlas.FolderPath, get());
			set(string.Empty);
			if (node != null)
			{
				TryDeleteEmptyNodeArtFolder(atlas.FolderPath, node.NodeId);
			}
			LabSaveUx.MarkDirty();
			LokrLabApi.LokrLabApi.RequestRefresh();
			AtlasSetupViewport.Refresh();
		}

		private static void DeleteIfPresent(string folder, string fileName)
		{
			if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(fileName))
			{
				return;
			}

			string path = Path.Combine(folder, fileName);
			if (File.Exists(path))
			{
				try
				{
					File.Delete(path);
				}
				catch (IOException ex)
				{
					Lab.SetStatus("Atlas: could not delete " + fileName + " (" + ex.Message + ").");
				}
			}

			List<string> relatives = new List<string>();
			AtlasMapRules.AddSpriteLookupRelatives(fileName, relatives);
			for (int i = 0; i < relatives.Count; i++)
			{
				if (string.Equals(relatives[i], fileName, StringComparison.Ordinal))
				{
					continue;
				}

				string alt = Path.Combine(folder, relatives[i]);
				if (!File.Exists(alt))
				{
					continue;
				}

				try
				{
					File.Delete(alt);
				}
				catch (IOException)
				{
				}
			}
		}

		private static bool TryCopy(string sourcePng, string destFolder, string destFileName, out string error)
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
			string dest = Path.Combine(destFolder, destFileName);
			string destParent = Path.GetDirectoryName(dest);
			if (!string.IsNullOrEmpty(destParent))
			{
				Directory.CreateDirectory(destParent);
			}
			string sourceFull = Path.GetFullPath(sourcePng);
			string destFull = Path.GetFullPath(dest);
			if (!string.Equals(sourceFull, destFull, StringComparison.OrdinalIgnoreCase))
			{
				File.Copy(sourceFull, destFull, overwrite: true);
			}

			return true;
		}

		private static bool MigrateNodeRole(
			string folder,
			AtlasAdventureNodeModel node,
			AtlasNodeSpriteRole role,
			Func<string> get,
			Action<string> set)
		{
			string current = get();
			if (!AtlasMapRules.IsKnownSpriteRelative(current, node.NodeId, role))
			{
				return false;
			}

			string destRel = AtlasMapRules.SpriteFile(node.NodeId, role);
			string destPath = Path.Combine(folder, destRel);
			if (!string.IsNullOrEmpty(current))
			{
				TryMoveFile(folder, current, destRel);
			}

			TryMoveFile(folder, AtlasMapRules.LegacySpriteFile(node.NodeId, role), destRel);

			if (!File.Exists(destPath))
			{
				return false;
			}

			if (string.Equals(current, destRel, StringComparison.Ordinal))
			{
				return false;
			}

			set(destRel);
			return true;
		}

		private static void TryMoveFile(string folder, string sourceRel, string destRel)
		{
			if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(sourceRel) || string.IsNullOrEmpty(destRel)
				|| string.Equals(sourceRel.Replace('\\', '/'), destRel.Replace('\\', '/'), StringComparison.Ordinal))
			{
				return;
			}

			string source = Path.Combine(folder, sourceRel);
			string dest = Path.Combine(folder, destRel);
			if (!File.Exists(source))
			{
				return;
			}

			try
			{
				string destParent = Path.GetDirectoryName(dest);
				if (!string.IsNullOrEmpty(destParent))
				{
					Directory.CreateDirectory(destParent);
				}

				if (File.Exists(dest))
				{
					File.Delete(source);
				}
				else
				{
					File.Move(source, dest);
				}
			}
			catch (IOException ex)
			{
				Lab.SetStatus("Atlas: could not move " + sourceRel + " (" + ex.Message + ").");
			}
		}

		private static void TryDeleteEmptyNodeArtFolder(string folder, string nodeId)
		{
			if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(nodeId))
			{
				return;
			}

			TryDeleteEmptyDirectory(Path.Combine(folder, AtlasMapRules.NodeArtFolderName, nodeId));
			TryDeleteEmptyDirectory(Path.Combine(folder, AtlasMapRules.NodeArtFolderName));
		}

		private static void TryDeleteEmptyDirectory(string path)
		{
			if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
			{
				return;
			}

			try
			{
				if (Directory.GetFileSystemEntries(path).Length == 0)
				{
					Directory.Delete(path);
				}
			}
			catch (IOException)
			{
			}
		}

		private static UiFileBrowserPlace[] Places(string atlasFolder)
		{
			return new[]
			{
				new UiFileBrowserPlace("This atlas", atlasFolder),
				new UiFileBrowserPlace("Atlas Lab", AtlasLabPaths.Root),
				new UiFileBrowserPlace("LokrLab", AtlasLabPaths.SuiteRoot),
				new UiFileBrowserPlace("Mods", AtlasLabPaths.GameModsRoot)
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
