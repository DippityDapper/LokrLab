using System.Collections.Generic;
using System.IO;
using LokrModAPI;

namespace LokrLab.Adventure
{
	/// <summary>Scans every saved Atlas Lab project on disk, across every installed mod folder (atlas-creator.md Phase 2).</summary>
	/// <remarks>
	/// Deliberately uncached, same choice as <see cref="AdventureCampaignRegistry"/> and for the same
	/// reason -- consumers of this registry (the vanilla-atlas polaroid injector, a future custom-atlas
	/// runtime populator, and the Setup UI's target-atlas picker) each run at most once per scene load
	/// or user action, not per frame, so a fresh disk scan is cheap and sidesteps a stale in-memory
	/// registry surviving a Lab delete.
	/// </remarks>
	internal static class AtlasCampaignRegistry
	{
		/// <summary>One scanned atlas project: its Lab folder id, on-disk folder, and payload.</summary>
		internal readonly struct Entry
		{
			internal readonly string Id;
			internal readonly string Folder;
			internal readonly AtlasFileModel File;

			internal Entry(string id, string folder, AtlasFileModel file)
			{
				Id = id;
				Folder = folder;
				File = file;
			}
		}

		/// <summary>A node surviving collision resolution, paired with the project folder that authored it (needed to resolve its brief/map PNG paths, which are relative to that project, not the atlas being displayed).</summary>
		internal readonly struct ResolvedNode
		{
			internal readonly string SourceFolder;
			internal readonly AtlasAdventureNodeModel Node;

			internal ResolvedNode(string sourceFolder, AtlasAdventureNodeModel node)
			{
				SourceFolder = sourceFolder;
				Node = node;
			}
		}

		/// <summary>Every Atlas Lab project (Owner or Extension) on disk right now, across every installed mod.</summary>
		internal static List<Entry> ScanAll()
		{
			List<Entry> entries = new List<Entry>();
			foreach ((string _, string folder) in ModAPI.Files.EnumerateCategorySubfolders(AtlasLabPaths.Category))
			{
				AtlasFileModel file = AtlasFileModel.LoadOrEmpty(folder);
				if (file == null)
				{
					continue;
				}

				string id = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}

				entries.Add(new Entry(id, folder, file));
			}

			return entries;
		}

		/// <summary>
		/// Every real atlas identity a <c>TargetAtlasId</c> picker can offer: the reserved
		/// <see cref="AtlasFileModel.VanillaAtlasId"/> plus every scanned Owner atlas's own id.
		/// </summary>
		internal static List<string> OwnerAtlasIds()
		{
			List<string> ids = new List<string> { AtlasFileModel.VanillaAtlasId };
			foreach (Entry entry in ScanAll())
			{
				if (entry.File.Mode == AtlasMode.Owner)
				{
					ids.Add(entry.Id);
				}
			}

			return ids;
		}

		/// <summary>
		/// Resolves the collision-filtered node list actually shown for <paramref name="atlasId"/>
		/// (vanilla, or an Owner atlas's own id): that atlas's own core nodes (when it is itself an
		/// Owner project) merged with every Extension project's nodes whose own <c>TargetAtlasId</c>
		/// matches, then run through <see cref="AtlasCollisionRules.ResolveCollisions"/>. Each surviving
		/// node is paired with the project folder that authored it. <paramref name="excludeFolder"/>
		/// skips one project's own on-disk contribution -- used by the Setup board to preview "everyone
		/// else's" nodes on this atlas without double-showing the project currently being edited (whose
		/// own in-memory, possibly-unsaved copy is rendered separately).
		/// </summary>
		internal static List<ResolvedNode> ResolveNodes(string atlasId, out List<string> warnings, string excludeFolder = null)
		{
			List<AtlasAdventureNodeModel> merged = new List<AtlasAdventureNodeModel>();
			Dictionary<AtlasAdventureNodeModel, string> sourceFolders = new Dictionary<AtlasAdventureNodeModel, string>();
			if (!string.IsNullOrEmpty(atlasId))
			{
				foreach (Entry entry in ScanAll())
				{
					if (!string.IsNullOrEmpty(excludeFolder)
						&& string.Equals(entry.Folder, excludeFolder, System.StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					bool contributes = entry.File.Mode == AtlasMode.Owner
						? string.Equals(entry.Id, atlasId, System.StringComparison.Ordinal)
						: string.Equals(entry.File.TargetAtlasId, atlasId, System.StringComparison.Ordinal);
					if (!contributes || entry.File.Nodes == null)
					{
						continue;
					}

					foreach (AtlasAdventureNodeModel node in entry.File.Nodes)
					{
						if (node == null)
						{
							continue;
						}

						merged.Add(node);
						sourceFolders[node] = entry.Folder;
					}
				}
			}

			List<AtlasAdventureNodeModel> kept = AtlasCollisionRules.ResolveCollisions(merged, out warnings);
			List<ResolvedNode> result = new List<ResolvedNode>();
			foreach (AtlasAdventureNodeModel node in kept)
			{
				sourceFolders.TryGetValue(node, out string folder);
				result.Add(new ResolvedNode(folder, node));
			}

			return result;
		}

		/// <summary>
		/// Resolves the camera bounds a Setup board should frame for <paramref name="atlasId"/> --
		/// <see cref="AtlasMapRules.VanillaMinX"/>/etc for the reserved vanilla id, or a real Owner
		/// atlas project's own bounds fields. Used by an Extension project's Setup board (which has no
		/// bounds fields of its own) to frame its target atlas as a read-only reference.
		/// </summary>
		internal static bool TryResolveBounds(string atlasId, out float minX, out float minY, out float maxX, out float maxY)
		{
			if (string.Equals(atlasId, AtlasFileModel.VanillaAtlasId, System.StringComparison.Ordinal))
			{
				minX = AtlasMapRules.VanillaMinX;
				minY = AtlasMapRules.VanillaMinY;
				maxX = AtlasMapRules.VanillaMaxX;
				maxY = AtlasMapRules.VanillaMaxY;
				return true;
			}

			if (TryFind(atlasId, out Entry entry) && entry.File.Mode == AtlasMode.Owner)
			{
				minX = entry.File.MinX;
				minY = entry.File.MinY;
				maxX = entry.File.MaxX;
				maxY = entry.File.MaxY;
				return true;
			}

			minX = 0f;
			minY = 0f;
			maxX = 0f;
			maxY = 0f;
			return false;
		}

		/// <summary>Looks up one scanned atlas project by id.</summary>
		internal static bool TryFind(string id, out Entry entry)
		{
			if (!string.IsNullOrEmpty(id))
			{
				foreach (Entry candidate in ScanAll())
				{
					if (string.Equals(candidate.Id, id, System.StringComparison.Ordinal))
					{
						entry = candidate;
						return true;
					}
				}
			}

			entry = default;
			return false;
		}

		/// <summary>
		/// Project-relative PNG for the adventure-details popup that launches
		/// <paramref name="adventureId"/> on <paramref name="atlasId"/>, or false when that node has
		/// no brief sprite file name.
		/// </summary>
		internal static bool TryResolveNodeSprite(string atlasId, string adventureId, out string folder, out string fileName)
		{
			return TryResolveNodeFile(atlasId, adventureId, brief: true, out folder, out fileName);
		}

		/// <summary>
		/// Project-relative PNG for the atlas-map polaroid that launches
		/// <paramref name="adventureId"/> on <paramref name="atlasId"/>, or false when that node has
		/// no map sprite file name.
		/// </summary>
		internal static bool TryResolveNodeMapSprite(string atlasId, string adventureId, out string folder, out string fileName)
		{
			return TryResolveNodeFile(atlasId, adventureId, brief: false, out folder, out fileName);
		}

		/// <summary>
		/// Project-relative PNG for the main-menu save slot / unlock-reward card of
		/// <paramref name="adventureId"/>. Prefers a node on <see cref="AtlasRuntime.CurrentAtlasId"/>,
		/// then any scanned atlas project. False when no matching node has a slot, map, or brief file.
		/// </summary>
		internal static bool TryResolveSlotSprite(string adventureId, out string folder, out string fileName)
		{
			if (TryResolveSlotOnAtlas(AtlasRuntime.CurrentAtlasId, adventureId, out folder, out fileName))
			{
				return true;
			}

			foreach (Entry entry in ScanAll())
			{
				if (entry.File == null || entry.File.Nodes == null || string.IsNullOrEmpty(entry.Folder))
				{
					continue;
				}

				if (!AtlasUnlockRules.TryResolveSlotSpriteFile(entry.File.Nodes, adventureId, out fileName))
				{
					continue;
				}

				folder = entry.Folder;
				return true;
			}

			folder = null;
			fileName = null;
			return false;
		}

		/// <summary>Slot PNG for one adventure on one already-resolved atlas, using collision winners.</summary>
		private static bool TryResolveSlotOnAtlas(string atlasId, string adventureId, out string folder, out string fileName)
		{
			folder = null;
			fileName = null;
			if (string.IsNullOrEmpty(adventureId))
			{
				return false;
			}

			foreach (ResolvedNode resolved in ResolveNodes(atlasId, out List<string> _))
			{
				if (resolved.Node == null
					|| !string.Equals(resolved.Node.AdventureId, adventureId, System.StringComparison.Ordinal)
					|| string.IsNullOrEmpty(resolved.SourceFolder))
				{
					continue;
				}

				string name = AtlasUnlockRules.ResolveSlotSpriteFile(resolved.Node);
				if (string.IsNullOrEmpty(name))
				{
					continue;
				}

				folder = resolved.SourceFolder;
				fileName = name;
				return true;
			}

			return false;
		}

		/// <summary>Resolves either the brief popup PNG or the atlas-map polaroid PNG for one adventure on one atlas.</summary>
		private static bool TryResolveNodeFile(string atlasId, string adventureId, bool brief, out string folder, out string fileName)
		{
			folder = null;
			fileName = null;
			if (string.IsNullOrEmpty(adventureId))
			{
				return false;
			}

			foreach (ResolvedNode resolved in ResolveNodes(atlasId, out List<string> _))
			{
				if (resolved.Node == null
					|| !string.Equals(resolved.Node.AdventureId, adventureId, System.StringComparison.Ordinal)
					|| string.IsNullOrEmpty(resolved.SourceFolder))
				{
					continue;
				}

				string name = brief ? resolved.Node.Sprite : resolved.Node.MapSprite;
				if (string.IsNullOrEmpty(name))
				{
					continue;
				}

				folder = resolved.SourceFolder;
				fileName = name;
				return true;
			}

			return false;
		}
	}
}
