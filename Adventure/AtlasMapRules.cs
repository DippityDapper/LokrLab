using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>Setup-board tool for an Atlas project (atlas-creator.md Phase 2/3). No Connect -- nodes have no connectivity graph, unlike an adventure's physical map.</summary>
	internal enum AtlasMapTool
	{
		/// <summary>Click a node to select it; drag to move.</summary>
		Select = 0,

		/// <summary>Click empty board to place a new blank node.</summary>
		Place = 1
	}

	/// <summary>Which PNG inside <c>nodes/&lt;nodeId&gt;/</c> a picker or migrate step is targeting.</summary>
	internal enum AtlasNodeSpriteRole
	{
		/// <summary>Adventure-details popup (<c>brief.png</c>).</summary>
		Brief = 0,

		/// <summary>Unlocked, not-beaten polaroid (<c>map.png</c>).</summary>
		Map = 1,

		/// <summary>Locked polaroid (<c>map_locked.png</c>).</summary>
		MapLocked = 2,

		/// <summary>Unlocked and beaten polaroid (<c>map_beaten.png</c>).</summary>
		MapBeaten = 3,

		/// <summary>Main-menu save slot and unlock-reward card (<c>slot.png</c>).</summary>
		Slot = 4
	}

	/// <summary>
		/// Unity-free Atlas board rules: bounds defaults/normalization, node id minting, hit-testing,
		/// and per-node PNG paths under <c>nodes/&lt;nodeId&gt;/</c>.
	/// Deliberately reuses <see cref="AdventureMapRules"/>'s generic view/world math
	/// (<c>WorldToView</c>/<c>ViewToWorld</c>/<c>ViewScale</c>/<c>ClampZoom</c>) directly rather than
	/// duplicating it -- those already take raw floats, not an <c>AdventureFileModel</c>.
	/// </summary>
	internal static class AtlasMapRules
	{
		/// <summary>Default camera-bounds box for a brand-new Owner atlas.</summary>
		internal const float DefaultMinX = -10f;
		internal const float DefaultMinY = -6f;
		internal const float DefaultMaxX = 10f;
		internal const float DefaultMaxY = 6f;

		/// <summary>World-space size of a node marker on the Setup board -- roughly a polaroid's own aspect.</summary>
		internal const float NodeWorldWidth = 2.2f;
		internal const float NodeWorldHeight = 2.6f;

		/// <summary>Project-relative PNG file name for an Owner atlas's own backdrop, next to <c>atlas.json</c>.</summary>
		internal const string BackgroundFileName = "background.png";

		/// <summary>Folder under the atlas project that holds one subfolder per Adventure Node's PNGs.</summary>
		internal const string NodeArtFolderName = "nodes";

		/// <summary>Brief-popup file name inside a node's art folder.</summary>
		internal const string BriefSpriteFileName = "brief.png";

		/// <summary>Unlocked polaroid file name inside a node's art folder.</summary>
		internal const string MapSpriteFileName = "map.png";

		/// <summary>Locked polaroid file name inside a node's art folder.</summary>
		internal const string MapLockedSpriteFileName = "map_locked.png";

		/// <summary>Beaten polaroid file name inside a node's art folder.</summary>
		internal const string MapBeatenSpriteFileName = "map_beaten.png";

		/// <summary>Save-slot file name inside a node's art folder.</summary>
		internal const string SlotSpriteFileName = "slot.png";

		/// <summary>
		/// Real vanilla atlas camera bounds, for framing an Extension-mode Setup board targeting
		/// <see cref="AtlasFileModel.VanillaAtlasId"/> (which has no bounds fields of its own to read).
		/// Derived from <c>CameraAtlasController</c>'s own <c>CameraLimitBounds</c> collider, captured
		/// via a one-shot in-game diagnostic dump 2026-08-22 (center (-8.5, -3.1), size (13.1, 5.6)) --
		/// the same real-world-space every vanilla polaroid's own <c>transform.position</c> already
		/// lives in.
		/// </summary>
		internal const float VanillaMinX = -15.05f;
		internal const float VanillaMinY = -5.9f;
		internal const float VanillaMaxX = -1.95f;
		internal const float VanillaMaxY = -0.3f;

		/// <summary>
		/// Resting Owner-atlas zoom matching vanilla <c>CenterOnPolaroidWithTween</c> from
		/// <c>ZoomMax</c>: <c>ZoomMax - (ZoomMax - ZoomMin) / 2</c>. Fitting the full backdrop at
		/// ZoomMax is farther out than the table-sized vanilla view.
		/// </summary>
		internal static float ResolveRestingZoom(float zoomMax, float zoomMin)
		{
			return zoomMax - (zoomMax - zoomMin) / 2f;
		}

		/// <summary>
		/// World-X gap between parked atlases. Larger than vanilla's table plus a typical Owner
		/// backdrop so the pan collider cannot reach the other atlas.
		/// </summary>
		internal const float AtlasParkSpacing = 100f;

		/// <summary>
		/// World-X origin for <paramref name="atlasId"/>: vanilla stays at 0; each cycle slot is
		/// another <see cref="AtlasParkSpacing"/> so Owner content never overlaps the live table.
		/// </summary>
		internal static float ResolveWorldOffsetX(string atlasId, IList<string> cycleOrder)
		{
			if (string.IsNullOrEmpty(atlasId)
				|| string.Equals(atlasId, AtlasFileModel.VanillaAtlasId, StringComparison.Ordinal))
			{
				return 0f;
			}

			int index = cycleOrder != null ? cycleOrder.IndexOf(atlasId) : -1;
			if (index < 1)
			{
				index = 1;
			}

			return index * AtlasParkSpacing;
		}

		/// <summary>Resets to the default box when the stored bounds are degenerate (zero/negative area).</summary>
		internal static void NormalizeBounds(AtlasFileModel file)
		{
			if (file == null)
			{
				return;
			}

			if (file.MaxX <= file.MinX)
			{
				file.MinX = DefaultMinX;
				file.MaxX = DefaultMaxX;
			}

			if (file.MaxY <= file.MinY)
			{
				file.MinY = DefaultMinY;
				file.MaxY = DefaultMaxY;
			}
		}

		/// <summary>Writes the default camera box (no custom background).</summary>
		internal static void ResetBoundsToDefault(AtlasFileModel file)
		{
			if (file == null)
			{
				return;
			}

			file.MinX = DefaultMinX;
			file.MinY = DefaultMinY;
			file.MaxX = DefaultMaxX;
			file.MaxY = DefaultMaxY;
		}

		/// <summary>
		/// Centers a content rectangle on the current bounds midpoint so the camera box matches a
		/// background sprite's own world size (atlas visuals: camera fits the PNG, not a leftover default box).
		/// </summary>
		internal static void FitBoundsToContent(AtlasFileModel file, float contentWidth, float contentHeight)
		{
			if (file == null || contentWidth <= 0.0001f || contentHeight <= 0.0001f)
			{
				return;
			}

			float cx = (file.MinX + file.MaxX) * 0.5f;
			float cy = (file.MinY + file.MaxY) * 0.5f;
			file.MinX = cx - contentWidth * 0.5f;
			file.MaxX = cx + contentWidth * 0.5f;
			file.MinY = cy - contentHeight * 0.5f;
			file.MaxY = cy + contentHeight * 0.5f;
		}

		/// <summary>Nearest node within <paramref name="radius"/> of a world point, or null.</summary>
		internal static AtlasAdventureNodeModel HitNode(AtlasFileModel file, float worldX, float worldY, float radius)
		{
			if (file?.Nodes == null)
			{
				return null;
			}

			AtlasAdventureNodeModel best = null;
			float bestDistanceSq = radius * radius;
			foreach (AtlasAdventureNodeModel node in file.Nodes)
			{
				if (node == null)
				{
					continue;
				}

				float dx = node.X - worldX;
				float dy = node.Y - worldY;
				float distanceSq = dx * dx + dy * dy;
				if (distanceSq <= bestDistanceSq)
				{
					bestDistanceSq = distanceSq;
					best = node;
				}
			}

			return best;
		}

		/// <summary>Adds a new blank node at the given world position, minting a fresh id. Returns the new node.</summary>
		internal static AtlasAdventureNodeModel AddNode(AtlasFileModel file, float x, float y)
		{
			if (file == null)
			{
				return null;
			}

			if (file.Nodes == null)
			{
				file.Nodes = new List<AtlasAdventureNodeModel>();
			}

			AtlasAdventureNodeModel node = new AtlasAdventureNodeModel
			{
				NodeId = MintNodeId(file),
				X = x,
				Y = y
			};
			file.Nodes.Add(node);
			return node;
		}

		/// <summary>
		/// True when <paramref name="nodeId"/> is a usable atlas node id: non-empty, no
		/// <c>/</c>, <c>\</c>, <c>:</c>, or <c>..</c> (those separate atlas/node keys, or would
		/// escape the per-node art folder).
		/// </summary>
		internal static bool IsLegalNodeId(string nodeId)
		{
			return !string.IsNullOrWhiteSpace(nodeId)
				&& nodeId.IndexOf('/') < 0
				&& nodeId.IndexOf('\\') < 0
				&& nodeId.IndexOf(':') < 0
				&& nodeId.IndexOf("..", StringComparison.Ordinal) < 0;
		}

		/// <summary>Project-relative folder for one Adventure Node's PNGs (<c>nodes/&lt;nodeId&gt;</c>).</summary>
		internal static string NodeArtRelativeFolder(string nodeId)
		{
			return NodeArtFolderName + "/" + (nodeId ?? string.Empty);
		}

		/// <summary>Project-relative canonical PNG for <paramref name="nodeId"/>'s <paramref name="role"/>.</summary>
		internal static string SpriteFile(string nodeId, AtlasNodeSpriteRole role)
		{
			return NodeArtRelativeFolder(nodeId) + "/" + SpriteFileName(role);
		}

		/// <summary>Root-of-project file name used before per-node folders (<c>node_&lt;id&gt;_map.png</c> and friends).</summary>
		internal static string LegacySpriteFile(string nodeId, AtlasNodeSpriteRole role)
		{
			string id = nodeId ?? string.Empty;
			switch (role)
			{
				case AtlasNodeSpriteRole.Map:
					return "node_" + id + "_map.png";
				case AtlasNodeSpriteRole.MapLocked:
					return "node_" + id + "_map_locked.png";
				case AtlasNodeSpriteRole.MapBeaten:
					return "node_" + id + "_map_beaten.png";
				case AtlasNodeSpriteRole.Slot:
					return "node_" + id + "_slot.png";
				default:
					return "node_" + id + ".png";
			}
		}

		/// <summary>
		/// Maps a root-of-project <c>node_&lt;id&gt;_*.png</c> name onto <c>nodes/&lt;id&gt;/…</c>.
		/// False when <paramref name="relative"/> is already a folder path or not a known legacy name.
		/// </summary>
		internal static bool TryMapLegacySpriteFile(string relative, out string canonical)
		{
			canonical = null;
			if (string.IsNullOrEmpty(relative) || relative.IndexOf('/') >= 0 || relative.IndexOf('\\') >= 0)
			{
				return false;
			}

			if (!relative.StartsWith("node_", StringComparison.Ordinal) || !relative.EndsWith(".png", StringComparison.Ordinal))
			{
				return false;
			}

			string withoutExt = relative.Substring(0, relative.Length - 4);
			string id;
			AtlasNodeSpriteRole role;
			if (withoutExt.EndsWith("_map_locked", StringComparison.Ordinal))
			{
				id = withoutExt.Substring(5, withoutExt.Length - 5 - 11);
				role = AtlasNodeSpriteRole.MapLocked;
			}
			else if (withoutExt.EndsWith("_map_beaten", StringComparison.Ordinal))
			{
				id = withoutExt.Substring(5, withoutExt.Length - 5 - 11);
				role = AtlasNodeSpriteRole.MapBeaten;
			}
			else if (withoutExt.EndsWith("_map", StringComparison.Ordinal))
			{
				id = withoutExt.Substring(5, withoutExt.Length - 5 - 4);
				role = AtlasNodeSpriteRole.Map;
			}
			else if (withoutExt.EndsWith("_slot", StringComparison.Ordinal))
			{
				id = withoutExt.Substring(5, withoutExt.Length - 5 - 5);
				role = AtlasNodeSpriteRole.Slot;
			}
			else
			{
				id = withoutExt.Substring(5);
				role = AtlasNodeSpriteRole.Brief;
			}

			if (string.IsNullOrEmpty(id) || !IsLegalNodeId(id))
			{
				return false;
			}

			canonical = SpriteFile(id, role);
			return true;
		}

		/// <summary>Inverse of <see cref="TryMapLegacySpriteFile"/> for a canonical <c>nodes/&lt;id&gt;/…</c> path.</summary>
		internal static bool TryMapCanonicalToLegacy(string relative, out string legacy)
		{
			legacy = null;
			string normalized = NormalizeRelative(relative);
			if (string.IsNullOrEmpty(normalized) || !normalized.StartsWith(NodeArtFolderName + "/", StringComparison.Ordinal))
			{
				return false;
			}

			string rest = normalized.Substring(NodeArtFolderName.Length + 1);
			int slash = rest.IndexOf('/');
			if (slash <= 0 || slash == rest.Length - 1)
			{
				return false;
			}

			string id = rest.Substring(0, slash);
			string file = rest.Substring(slash + 1);
			if (!IsLegalNodeId(id) || !TryRoleFromFileName(file, out AtlasNodeSpriteRole role))
			{
				return false;
			}

			legacy = LegacySpriteFile(id, role);
			return true;
		}

		/// <summary>
		/// Distinct project-relative names to try when loading <paramref name="stored"/>: the stored
		/// path itself, then the legacy root name or canonical folder path when either maps onto the other.
		/// </summary>
		internal static void AddSpriteLookupRelatives(string stored, IList<string> into)
		{
			if (into == null)
			{
				return;
			}

			AddUniqueRelative(into, stored);
			if (TryMapLegacySpriteFile(stored, out string canonical))
			{
				AddUniqueRelative(into, canonical);
			}

			if (TryMapCanonicalToLegacy(stored, out string legacy))
			{
				AddUniqueRelative(into, legacy);
			}
		}

		/// <summary>
		/// Rewrites this node's five sprite fields from <paramref name="previousId"/> onto
		/// <paramref name="nextId"/> (canonical folder, known legacy root names, or a custom file
		/// already under <c>nodes/&lt;previousId&gt;/</c>).
		/// </summary>
		internal static void RelocateNodeSpriteFields(AtlasAdventureNodeModel node, string previousId, string nextId)
		{
			if (node == null || string.IsNullOrEmpty(previousId) || string.IsNullOrEmpty(nextId)
				|| string.Equals(previousId, nextId, StringComparison.Ordinal))
			{
				return;
			}

			node.Sprite = RelocateSpriteRelative(node.Sprite, previousId, nextId);
			node.MapSprite = RelocateSpriteRelative(node.MapSprite, previousId, nextId);
			node.MapSpriteLocked = RelocateSpriteRelative(node.MapSpriteLocked, previousId, nextId);
			node.MapSpriteBeaten = RelocateSpriteRelative(node.MapSpriteBeaten, previousId, nextId);
			node.SlotSprite = RelocateSpriteRelative(node.SlotSprite, previousId, nextId);
		}

		/// <summary>True when <paramref name="relative"/> is this node's canonical, legacy, or in-folder path for <paramref name="role"/> (empty counts as known so migrate can claim a leftover file).</summary>
		internal static bool IsKnownSpriteRelative(string relative, string nodeId, AtlasNodeSpriteRole role)
		{
			if (string.IsNullOrEmpty(relative))
			{
				return true;
			}

			string normalized = NormalizeRelative(relative);
			return string.Equals(normalized, SpriteFile(nodeId, role), StringComparison.Ordinal)
				|| string.Equals(normalized, LegacySpriteFile(nodeId, role), StringComparison.Ordinal)
				|| string.Equals(normalized, NodeArtRelativeFolder(nodeId) + "/" + SpriteFileName(role), StringComparison.Ordinal);
		}

		/// <summary>
		/// Renames <paramref name="node"/> to <paramref name="nextId"/> and retargets any
		/// <see cref="AtlasAdventureNodeModel.RequiredNodeId"/> in this file that pointed at the old
		/// id. False when the new id is illegal, empty, or already used by another node.
		/// </summary>
		internal static bool TryRenameNode(AtlasFileModel file, AtlasAdventureNodeModel node, string nextId)
		{
			if (file?.Nodes == null || node == null)
			{
				return false;
			}

			string trimmed = nextId != null ? nextId.Trim() : string.Empty;
			if (!IsLegalNodeId(trimmed))
			{
				return false;
			}

			if (string.Equals(node.NodeId, trimmed, StringComparison.Ordinal))
			{
				return true;
			}

			foreach (AtlasAdventureNodeModel other in file.Nodes)
			{
				if (other != null && other != node && string.Equals(other.NodeId, trimmed, StringComparison.Ordinal))
				{
					return false;
				}
			}

			string previous = node.NodeId;
			node.NodeId = trimmed;
			if (string.IsNullOrEmpty(previous))
			{
				return true;
			}

			foreach (AtlasAdventureNodeModel other in file.Nodes)
			{
				if (other != null && string.Equals(other.RequiredNodeId, previous, StringComparison.Ordinal))
				{
					other.RequiredNodeId = trimmed;
				}
			}

			RelocateNodeSpriteFields(node, previous, trimmed);
			return true;
		}

		private static string SpriteFileName(AtlasNodeSpriteRole role)
		{
			switch (role)
			{
				case AtlasNodeSpriteRole.Map:
					return MapSpriteFileName;
				case AtlasNodeSpriteRole.MapLocked:
					return MapLockedSpriteFileName;
				case AtlasNodeSpriteRole.MapBeaten:
					return MapBeatenSpriteFileName;
				case AtlasNodeSpriteRole.Slot:
					return SlotSpriteFileName;
				default:
					return BriefSpriteFileName;
			}
		}

		private static bool TryRoleFromFileName(string fileName, out AtlasNodeSpriteRole role)
		{
			if (string.Equals(fileName, BriefSpriteFileName, StringComparison.Ordinal))
			{
				role = AtlasNodeSpriteRole.Brief;
				return true;
			}

			if (string.Equals(fileName, MapSpriteFileName, StringComparison.Ordinal))
			{
				role = AtlasNodeSpriteRole.Map;
				return true;
			}

			if (string.Equals(fileName, MapLockedSpriteFileName, StringComparison.Ordinal))
			{
				role = AtlasNodeSpriteRole.MapLocked;
				return true;
			}

			if (string.Equals(fileName, MapBeatenSpriteFileName, StringComparison.Ordinal))
			{
				role = AtlasNodeSpriteRole.MapBeaten;
				return true;
			}

			if (string.Equals(fileName, SlotSpriteFileName, StringComparison.Ordinal))
			{
				role = AtlasNodeSpriteRole.Slot;
				return true;
			}

			role = AtlasNodeSpriteRole.Brief;
			return false;
		}

		private static string RelocateSpriteRelative(string relative, string previousId, string nextId)
		{
			if (string.IsNullOrEmpty(relative))
			{
				return relative;
			}

			string normalized = NormalizeRelative(relative);
			string oldFolder = NodeArtRelativeFolder(previousId);
			if (normalized.StartsWith(oldFolder + "/", StringComparison.Ordinal)
				|| string.Equals(normalized, oldFolder, StringComparison.Ordinal))
			{
				return NodeArtRelativeFolder(nextId) + normalized.Substring(oldFolder.Length);
			}

			for (int i = 0; i <= (int)AtlasNodeSpriteRole.Slot; i++)
			{
				AtlasNodeSpriteRole role = (AtlasNodeSpriteRole)i;
				if (string.Equals(normalized, LegacySpriteFile(previousId, role), StringComparison.Ordinal)
					|| string.Equals(normalized, SpriteFile(previousId, role), StringComparison.Ordinal))
				{
					return SpriteFile(nextId, role);
				}
			}

			return relative;
		}

		private static string NormalizeRelative(string relative)
		{
			return string.IsNullOrEmpty(relative) ? relative : relative.Replace('\\', '/');
		}

		private static void AddUniqueRelative(IList<string> into, string relative)
		{
			if (string.IsNullOrEmpty(relative))
			{
				return;
			}

			for (int i = 0; i < into.Count; i++)
			{
				if (string.Equals(into[i], relative, StringComparison.Ordinal))
				{
					return;
				}
			}

			into.Add(relative);
		}

		private static string MintNodeId(AtlasFileModel file)
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			foreach (AtlasAdventureNodeModel node in file.Nodes)
			{
				if (node != null && !string.IsNullOrEmpty(node.NodeId))
				{
					used.Add(node.NodeId);
				}
			}

			int index = 1;
			string id;
			do
			{
				id = "node_" + index;
				index++;
			}
			while (used.Contains(id));

			return id;
		}
	}
}
