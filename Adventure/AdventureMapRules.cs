using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LokrLab.Adventure
{
	/// <summary>Setup board tool for an authored adventure map.</summary>
	internal enum AdventureMapTool
	{
		/// <summary>Click a node to select it; drag to move.</summary>
		Select = 0,

		/// <summary>Click empty board to place a new terminal node.</summary>
		Place = 1,

		/// <summary>Click two nodes to add or remove a road.</summary>
		Connect = 2
	}

	/// <summary>Unity-free authored-map rules: ids, roads, bounds, play checks, live-map layout pick, and v1-to-authored conversion.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 5. New projects author the node
	/// graph; <c>mapPrefab</c> is host art (connection prefabs only on authored Play —
	/// backdrop/props/decor are stripped). Schema v1 files keep
	/// <see cref="AdventureFileModel.AuthoredMap"/> false and still play the reused
	/// vanilla prefab.
	/// </remarks>
	internal static class AdventureMapRules
	{
		/// <summary>Vanilla party-start node id. Required on an authored map.</summary>
		internal const string StartNodeId = "start";

		/// <summary>Vanilla end-node id. <c>MapLogicComponentNew.RecalcDijkstras</c> always pathfinds this and NREs if it is missing.</summary>
		internal const string BossNodeId = "boss";

		/// <summary>Default world X for an auto-added <see cref="BossNodeId"/>.</summary>
		internal const float DefaultBossX = 8f;

		/// <summary>Copied custom backdrop file name inside the adventure folder.</summary>
		internal const string BackgroundFileName = "background.png";

		/// <summary>Default camera-bounds min X, matching a compact forest-scale play area.</summary>
		internal const float DefaultMinX = -16f;

		/// <summary>Default camera-bounds min Y.</summary>
		internal const float DefaultMinY = -10f;

		/// <summary>Default camera-bounds max X.</summary>
		internal const float DefaultMaxX = 16f;

		/// <summary>Default camera-bounds max Y.</summary>
		internal const float DefaultMaxY = 10f;

		/// <summary>World-space click radius matching half of <see cref="PathNodeFallbackSize"/>.</summary>
		/// <remarks>
		/// Setup uses <see cref="NodeHitRadiusFor"/> with the drawn marker. This constant is only
		/// the fallback when no sprite size is available. A previous 1.25 floor was larger than the
		/// ~0.6 marker, so empty space around a node stole road clicks.
		/// </remarks>
		internal const float NodeHitRadius = PathNodeFallbackSize * 0.5f;

		/// <summary>Closest Setup-board zoom (shows more map).</summary>
		internal const float MinZoom = 0.25f;

		/// <summary>Furthest Setup-board zoom (shows less map).</summary>
		internal const float MaxZoom = 16f;

		/// <summary>Padding added around node AABB when fitting bounds from placed nodes.</summary>
		internal const float BoundsPadding = 4f;

		/// <summary>World size used when the host path-node sprite cannot be measured.</summary>
		internal const float PathNodeFallbackSize = 0.6f;

		/// <summary>Vertices on a straight authored road, including both ends.</summary>
		/// <remarks>
		/// <c>GetPathTo</c> drops index 0 and <c>MoveToNode</c> drops it again, so one hop
		/// needs at least <see cref="MinHopPathPoints"/>. When
		/// <c>MapNodeConnectionComponent.intermediateInfo</c> is still null after Awake,
		/// <c>GetIntermediates</c> invents a 0.5 stop and <c>PrepareNodes</c> splits at
		/// <c>Round(0.5 * length)</c>. Five points keep both halves at three.
		/// </remarks>
		internal const int StraightPathPointCount = 5;

		/// <summary>Vertices a hop must keep so <c>GetPathTo</c> then <c>MoveToNode</c> leave a last point.</summary>
		internal const int MinHopPathPoints = 3;

		/// <summary>Lerp t for authored-road vertex <paramref name="index"/> of <see cref="StraightPathPointCount"/>.</summary>
		internal static float StraightPathT(int index)
		{
			if (index <= 0)
			{
				return 0f;
			}

			if (index >= StraightPathPointCount - 1)
			{
				return 1f;
			}

			return index / (float)(StraightPathPointCount - 1);
		}

		/// <summary>Polyline index of a <c>PrepareNodes</c> intermediate, matching vanilla <c>RoundToInt(position * length)</c>.</summary>
		internal static int IntermediateSplitIndex(int pathLength, float position)
		{
			if (pathLength < 1)
			{
				return 0;
			}

			int index = (int)Math.Round(position * pathLength);
			if (index < 0)
			{
				return 0;
			}

			if (index > pathLength - 1)
			{
				return pathLength - 1;
			}

			return index;
		}

		/// <summary>How many vertices <c>PrepareNodes</c> copies into one hop (<c>SubArray(from, to - from + 1)</c>).</summary>
		internal static int SplitHopPointCount(int fromIndex, int toIndex)
		{
			return toIndex - fromIndex + 1;
		}

		/// <summary>True when a hop still has a last vertex after both travel drops.</summary>
		internal static bool HopSurvivesTravelDrops(int hopPointCount)
		{
			return hopPointCount >= MinHopPathPoints;
		}

		/// <summary>True when <see cref="AdventureFileModel.Background"/> names a project-local PNG.</summary>
		internal static bool HasCustomBackground(AdventureFileModel file)
		{
			return file != null && !string.IsNullOrWhiteSpace(file.Background);
		}

		/// <summary>Absolute path of the custom backdrop, or null when missing or the name is unsafe.</summary>
		internal static string ResolveBackgroundPath(string folder, AdventureFileModel file)
		{
			if (string.IsNullOrEmpty(folder) || !HasCustomBackground(file))
			{
				return null;
			}

			string name = file.Background.Trim();
			if (name.IndexOf("..", StringComparison.Ordinal) >= 0
				|| name.IndexOf(':') >= 0
				|| name.IndexOf('/') >= 0
				|| name.IndexOf('\\') >= 0)
			{
				return null;
			}

			return Path.Combine(folder, name);
		}

		/// <summary>True when this file owns its node graph instead of a vanilla <c>mapPrefab</c> layout.</summary>
		internal static bool HasAuthoredLayout(AdventureFileModel file)
		{
			return file != null && file.AuthoredMap;
		}

		/// <summary>
		/// Picks which authored layout to stamp onto a live map: the open Play session first (unsaved
		/// Setup edits), otherwise the on-disk project for the running adventure id.
		/// </summary>
		/// <remarks>
		/// Real polaroid starts have no <c>AdventureSession</c>. Keying only on the open Lab session
		/// left a from-scratch adventure on Forest host art whose Lab node ids do not exist there —
		/// an empty vanilla Forest map. See
		/// <c>docs/issues/resolved/atlas-polaroid-starts-empty-forest.md</c>.
		/// </remarks>
		internal static bool TryResolveAuthoredLayout(
			bool playActive,
			AdventureFileModel sessionFile,
			string sessionFolder,
			AdventureFileModel diskFile,
			string diskFolder,
			out AdventureFileModel file,
			out string folder)
		{
			file = null;
			folder = null;
			if (playActive && HasAuthoredLayout(sessionFile))
			{
				file = sessionFile;
				folder = sessionFolder ?? string.Empty;
				return true;
			}

			if (HasAuthoredLayout(diskFile))
			{
				file = diskFile;
				folder = diskFolder ?? string.Empty;
				return true;
			}

			return false;
		}

		/// <summary>Why Play cannot start, or null when the file is playable.</summary>
		internal static string PlayBlockReason(AdventureFileModel file)
		{
			if (file == null)
			{
				return "Play: no adventure project open.";
			}

			if (string.IsNullOrWhiteSpace(file.MapPrefab))
			{
				return HasAuthoredLayout(file)
					? "Play: set host map art before playing."
					: "Play: set a map prefab before playing.";
			}

			if (!HasAuthoredLayout(file))
			{
				return null;
			}

			if (!HasStartNode(file))
			{
				return "Play: an authored map needs a start node.";
			}

			if (!HasBossNode(file))
			{
				return "Play: an authored map needs a boss node.";
			}

			return RoadError(file);
		}

		/// <summary>True when a node named <see cref="StartNodeId"/> exists.</summary>
		internal static bool HasStartNode(AdventureFileModel file)
		{
			return FindNode(file, StartNodeId) != null;
		}

		/// <summary>True when a node named <see cref="BossNodeId"/> exists.</summary>
		internal static bool HasBossNode(AdventureFileModel file)
		{
			return FindNode(file, BossNodeId) != null;
		}

		/// <summary>True for vanilla-reserved ids that the Lab must not delete or remint.</summary>
		internal static bool IsReservedNodeId(string nodeId)
		{
			return string.Equals(nodeId, StartNodeId, StringComparison.Ordinal)
				|| string.Equals(nodeId, BossNodeId, StringComparison.Ordinal);
		}

		/// <summary>The named node, or null.</summary>
		internal static AdventureNodeModel FindNode(AdventureFileModel file, string nodeId)
		{
			if (file == null || file.Nodes == null || string.IsNullOrEmpty(nodeId))
			{
				return null;
			}

			for (int i = 0; i < file.Nodes.Count; i++)
			{
				AdventureNodeModel node = file.Nodes[i];
				if (node != null && string.Equals(node.NodeId, nodeId, StringComparison.Ordinal))
				{
					return node;
				}
			}

			return null;
		}

		/// <summary>Fills authored defaults: flag, bounds, <c>start</c> at the origin, and <c>boss</c> to the right. Does not invent roads on an existing file.</summary>
		internal static void EnsureAuthoredDefaults(AdventureFileModel file)
		{
			if (file == null)
			{
				return;
			}

			file.AuthoredMap = true;
			ApplyDefaultBoundsIfUnset(file);
			if (file.Roads == null)
			{
				file.Roads = new List<AdventureRoadModel>();
			}

			if (file.Nodes == null)
			{
				file.Nodes = new List<AdventureNodeModel>();
			}

			if (!HasStartNode(file))
			{
				file.Nodes.Insert(0, new AdventureNodeModel { NodeId = StartNodeId, X = 0f, Y = 0f });
			}

			if (!HasBossNode(file))
			{
				file.Nodes.Add(new AdventureNodeModel { NodeId = BossNodeId, X = DefaultBossX, Y = 0f });
			}
		}

		/// <summary>Writes the default camera rect when the file still has a collapsed (all-zero) bounds box.</summary>
		internal static void ApplyDefaultBoundsIfUnset(AdventureFileModel file)
		{
			if (file == null)
			{
				return;
			}

			if (file.MinX == 0f && file.MinY == 0f && file.MaxX == 0f && file.MaxY == 0f)
			{
				file.MinX = DefaultMinX;
				file.MinY = DefaultMinY;
				file.MaxX = DefaultMaxX;
				file.MaxY = DefaultMaxY;
			}

			NormalizeBounds(file);
		}

		/// <summary>Swaps inverted min/max so width and height stay non-negative.</summary>
		internal static void NormalizeBounds(AdventureFileModel file)
		{
			if (file == null)
			{
				return;
			}

			if (file.MaxX < file.MinX)
			{
				float swap = file.MinX;
				file.MinX = file.MaxX;
				file.MaxX = swap;
			}

			if (file.MaxY < file.MinY)
			{
				float swap = file.MinY;
				file.MinY = file.MaxY;
				file.MaxY = swap;
			}

			if (file.MaxX - file.MinX < 1f)
			{
				file.MaxX = file.MinX + 1f;
			}

			if (file.MaxY - file.MinY < 1f)
			{
				file.MaxY = file.MinY + 1f;
			}
		}

		/// <summary>Mints <c>node_2</c>, <c>node_3</c>, … skipping <see cref="StartNodeId"/> and existing ids.</summary>
		internal static string NextNodeId(AdventureFileModel file)
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			if (file != null && file.Nodes != null)
			{
				for (int i = 0; i < file.Nodes.Count; i++)
				{
					AdventureNodeModel node = file.Nodes[i];
					if (node != null && !string.IsNullOrEmpty(node.NodeId))
					{
						used.Add(node.NodeId);
					}
				}
			}

			int n = 2;
			string id;
			do
			{
				id = "node_" + n.ToString(CultureInfo.InvariantCulture);
				n++;
			}
			while (used.Contains(id));

			return id;
		}

		/// <summary>Appends a terminal node at <paramref name="x"/>,<paramref name="y"/> and returns it.</summary>
		internal static AdventureNodeModel AddNode(AdventureFileModel file, float x, float y)
		{
			if (file == null)
			{
				return null;
			}

			if (file.Nodes == null)
			{
				file.Nodes = new List<AdventureNodeModel>();
			}

			AdventureNodeModel node = new AdventureNodeModel
			{
				NodeId = NextNodeId(file),
				X = x,
				Y = y
			};
			file.Nodes.Add(node);
			return node;
		}

		/// <summary>Removes a node and every road that touched it. Refuses to delete reserved <c>start</c>/<c>boss</c> ids.</summary>
		internal static bool RemoveNode(AdventureFileModel file, string nodeId)
		{
			if (file == null || IsReservedNodeId(nodeId))
			{
				return false;
			}

			AdventureNodeModel node = FindNode(file, nodeId);
			if (node == null)
			{
				return false;
			}

			file.Nodes.Remove(node);
			if (file.Roads == null)
			{
				return true;
			}

			for (int i = file.Roads.Count - 1; i >= 0; i--)
			{
				AdventureRoadModel road = file.Roads[i];
				if (road != null && (string.Equals(road.From, nodeId, StringComparison.Ordinal)
					|| string.Equals(road.To, nodeId, StringComparison.Ordinal)))
				{
					file.Roads.RemoveAt(i);
				}
			}

			return true;
		}

		/// <summary>True when an undirected road already joins the two ids.</summary>
		internal static bool HasRoad(AdventureFileModel file, string from, string to)
		{
			if (file == null || file.Roads == null)
			{
				return false;
			}

			for (int i = 0; i < file.Roads.Count; i++)
			{
				if (SameRoad(file.Roads[i], from, to))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>Adds a road, or removes it when the pair is already connected. False when the pair is illegal.</summary>
		internal static bool ToggleRoad(AdventureFileModel file, string from, string to)
		{
			if (file == null || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)
				|| string.Equals(from, to, StringComparison.Ordinal)
				|| FindNode(file, from) == null || FindNode(file, to) == null)
			{
				return false;
			}

			if (file.Roads == null)
			{
				file.Roads = new List<AdventureRoadModel>();
			}

			for (int i = 0; i < file.Roads.Count; i++)
			{
				if (SameRoad(file.Roads[i], from, to))
				{
					file.Roads.RemoveAt(i);
					return true;
				}
			}

			file.Roads.Add(new AdventureRoadModel
			{
				From = from,
				To = to,
				Points = new List<AdventureRoadPoint>()
			});
			return true;
		}

		/// <summary>Why a road row is illegal, or null when every road is valid.</summary>
		internal static string RoadError(AdventureFileModel file)
		{
			if (file == null || file.Roads == null)
			{
				return null;
			}

			for (int i = 0; i < file.Roads.Count; i++)
			{
				AdventureRoadModel road = file.Roads[i];
				if (road == null)
				{
					continue;
				}

				if (string.IsNullOrEmpty(road.From) || string.IsNullOrEmpty(road.To))
				{
					return "Play: a road is missing an endpoint.";
				}

				if (string.Equals(road.From, road.To, StringComparison.Ordinal))
				{
					return "Play: a road cannot connect a node to itself.";
				}

				if (FindNode(file, road.From) == null || FindNode(file, road.To) == null)
				{
					return "Play: a road points at a missing node.";
				}
			}

			return null;
		}

		/// <summary>Uniform scale that fits content into bounds without stretching.</summary>
		internal static float UniformFitScale(float boundsW, float boundsH, float contentW, float contentH)
		{
			if (contentW <= 0f || contentH <= 0f || boundsW <= 0f || boundsH <= 0f)
			{
				return 1f;
			}

			float sx = boundsW / contentW;
			float sy = boundsH / contentH;
			return sx < sy ? sx : sy;
		}

		/// <summary>World size of content after a contain-fit into bounds.</summary>
		internal static void FitContentSize(
			float boundsW, float boundsH, float contentW, float contentH, out float width, out float height)
		{
			float scale = UniformFitScale(boundsW, boundsH, contentW, contentH);
			width = contentW * scale;
			height = contentH * scale;
		}

		/// <summary>Clamps a Setup-board zoom into <see cref="MinZoom"/>..<see cref="MaxZoom"/>.</summary>
		internal static float ClampZoom(float zoom)
		{
			if (zoom < MinZoom)
			{
				return MinZoom;
			}

			if (zoom > MaxZoom)
			{
				return MaxZoom;
			}

			return zoom;
		}

		/// <summary>Pixels per world unit that fit the authored bounds into the hole at <paramref name="zoom"/>.</summary>
		internal static float ViewScale(float holeW, float holeH, float boundsW, float boundsH, float zoom)
		{
			if (holeW <= 0f || holeH <= 0f || boundsW <= 0f || boundsH <= 0f)
			{
				return 1f;
			}

			float fit = holeW / boundsW < holeH / boundsH ? holeW / boundsW : holeH / boundsH;
			return fit * ClampZoom(zoom);
		}

		/// <summary>Maps a hole-local point (origin at the hole center) to world space.</summary>
		internal static void ViewToWorld(
			float localX, float localY, float holeW, float holeH, float panX, float panY, float scale,
			out float worldX, out float worldY)
		{
			if (scale <= 0f)
			{
				scale = 1f;
			}

			worldX = panX + (localX - holeW * 0.5f) / scale;
			worldY = panY + (localY - holeH * 0.5f) / scale;
		}

		/// <summary>Maps a world point into hole-local space (origin at the hole's bottom-left).</summary>
		internal static void WorldToView(
			float worldX, float worldY, float holeW, float holeH, float panX, float panY, float scale,
			out float localX, out float localY)
		{
			localX = holeW * 0.5f + (worldX - panX) * scale;
			localY = holeH * 0.5f + (worldY - panY) * scale;
		}

		/// <summary>World-space click radius that matches a drawn marker of <paramref name="worldWidth"/> by <paramref name="worldHeight"/>.</summary>
		internal static float NodeHitRadiusFor(float worldWidth, float worldHeight)
		{
			float width = worldWidth > 0f ? worldWidth : PathNodeFallbackSize;
			float height = worldHeight > 0f ? worldHeight : PathNodeFallbackSize;
			float half = (width > height ? width : height) * 0.5f;
			return half > 0f ? half : NodeHitRadius;
		}

		/// <summary>Nearest node within <see cref="NodeHitRadius"/>, or null.</summary>
		internal static AdventureNodeModel HitNode(AdventureFileModel file, float worldX, float worldY)
		{
			return HitNode(file, worldX, worldY, NodeHitRadius);
		}

		/// <summary>Nearest node within <paramref name="radius"/> world units, or null.</summary>
		internal static AdventureNodeModel HitNode(AdventureFileModel file, float worldX, float worldY, float radius)
		{
			if (file == null || file.Nodes == null)
			{
				return null;
			}

			if (radius <= 0f)
			{
				radius = NodeHitRadius;
			}

			AdventureNodeModel best = null;
			float bestDist = radius * radius;
			for (int i = 0; i < file.Nodes.Count; i++)
			{
				AdventureNodeModel node = file.Nodes[i];
				if (node == null)
				{
					continue;
				}

				float dx = node.X - worldX;
				float dy = node.Y - worldY;
				float dist = dx * dx + dy * dy;
				if (dist <= bestDist)
				{
					bestDist = dist;
					best = node;
				}
			}

			return best;
		}

		/// <summary>Maps a world point into 0..1 across the authored bounds.</summary>
		internal static void WorldToNormalized(AdventureFileModel file, float worldX, float worldY, out float nx, out float ny)
		{
			float minX = file != null ? file.MinX : DefaultMinX;
			float minY = file != null ? file.MinY : DefaultMinY;
			float maxX = file != null ? file.MaxX : DefaultMaxX;
			float maxY = file != null ? file.MaxY : DefaultMaxY;
			float width = maxX - minX;
			float height = maxY - minY;
			nx = width <= 0f ? 0.5f : Clamp01((worldX - minX) / width);
			ny = height <= 0f ? 0.5f : Clamp01((worldY - minY) / height);
		}

		/// <summary>Maps a 0..1 board point back into world space.</summary>
		internal static void NormalizedToWorld(AdventureFileModel file, float nx, float ny, out float worldX, out float worldY)
		{
			float minX = file != null ? file.MinX : DefaultMinX;
			float minY = file != null ? file.MinY : DefaultMinY;
			float maxX = file != null ? file.MaxX : DefaultMaxX;
			float maxY = file != null ? file.MaxY : DefaultMaxY;
			worldX = minX + Clamp01(nx) * (maxX - minX);
			worldY = minY + Clamp01(ny) * (maxY - minY);
		}

		/// <summary>
		/// Converts a v1 reused-prefab project onto an authored layout: drops hyphenated
		/// intermediate ids, grids the remaining terminals, and clears roads.
		/// </summary>
		internal static int ConvertToAuthored(AdventureFileModel file)
		{
			if (file == null)
			{
				return 0;
			}

			if (file.Nodes == null)
			{
				file.Nodes = new List<AdventureNodeModel>();
			}

			int removed = 0;
			for (int i = file.Nodes.Count - 1; i >= 0; i--)
			{
				AdventureNodeModel node = file.Nodes[i];
				if (node == null || string.IsNullOrEmpty(node.NodeId) || node.NodeId.IndexOf('-') >= 0)
				{
					file.Nodes.RemoveAt(i);
					removed++;
				}
			}

			file.AuthoredMap = true;
			file.Roads = new List<AdventureRoadModel>();
			ApplyDefaultBoundsIfUnset(file);
			if (!HasStartNode(file))
			{
				file.Nodes.Insert(0, new AdventureNodeModel { NodeId = StartNodeId });
			}

			if (!HasBossNode(file))
			{
				file.Nodes.Add(new AdventureNodeModel { NodeId = BossNodeId, X = DefaultBossX, Y = 0f });
			}

			LayoutGrid(file);
			return removed;
		}

		/// <summary>Spreads terminal nodes across a row-major grid inside the current bounds.</summary>
		internal static void LayoutGrid(AdventureFileModel file)
		{
			if (file == null || file.Nodes == null || file.Nodes.Count == 0)
			{
				return;
			}

			NormalizeBounds(file);
			int count = 0;
			for (int i = 0; i < file.Nodes.Count; i++)
			{
				if (file.Nodes[i] != null)
				{
					count++;
				}
			}

			if (count == 0)
			{
				return;
			}

			int columns = count < 4 ? count : 4;
			if (columns < 1)
			{
				columns = 1;
			}

			int rows = (count + columns - 1) / columns;
			float innerMinX = file.MinX + BoundsPadding;
			float innerMaxX = file.MaxX - BoundsPadding;
			float innerMinY = file.MinY + BoundsPadding;
			float innerMaxY = file.MaxY - BoundsPadding;
			int placed = 0;
			for (int i = 0; i < file.Nodes.Count; i++)
			{
				AdventureNodeModel node = file.Nodes[i];
				if (node == null)
				{
					continue;
				}

				int col = placed % columns;
				int row = placed / columns;
				float tx = columns == 1 ? 0.5f : col / (float)(columns - 1);
				float ty = rows == 1 ? 0.5f : 1f - row / (float)(rows - 1);
				node.X = innerMinX + tx * (innerMaxX - innerMinX);
				node.Y = innerMinY + ty * (innerMaxY - innerMinY);
				placed++;
			}
		}

		/// <summary>Fits bounds around every node plus <see cref="BoundsPadding"/>.</summary>
		internal static void FitBoundsToNodes(AdventureFileModel file)
		{
			if (file == null || file.Nodes == null || file.Nodes.Count == 0)
			{
				return;
			}

			float minX = file.Nodes[0].X;
			float minY = file.Nodes[0].Y;
			float maxX = minX;
			float maxY = minY;
			for (int i = 0; i < file.Nodes.Count; i++)
			{
				AdventureNodeModel node = file.Nodes[i];
				if (node == null)
				{
					continue;
				}

				if (node.X < minX)
				{
					minX = node.X;
				}

				if (node.Y < minY)
				{
					minY = node.Y;
				}

				if (node.X > maxX)
				{
					maxX = node.X;
				}

				if (node.Y > maxY)
				{
					maxY = node.Y;
				}
			}

			file.MinX = minX - BoundsPadding;
			file.MinY = minY - BoundsPadding;
			file.MaxX = maxX + BoundsPadding;
			file.MaxY = maxY + BoundsPadding;
			NormalizeBounds(file);
		}

		private static bool SameRoad(AdventureRoadModel road, string from, string to)
		{
			if (road == null)
			{
				return false;
			}

			return (string.Equals(road.From, from, StringComparison.Ordinal)
					&& string.Equals(road.To, to, StringComparison.Ordinal))
				|| (string.Equals(road.From, to, StringComparison.Ordinal)
					&& string.Equals(road.To, from, StringComparison.Ordinal));
		}

		private static float Clamp01(float value)
		{
			if (value < 0f)
			{
				return 0f;
			}

			if (value > 1f)
			{
				return 1f;
			}

			return value;
		}
	}
}
