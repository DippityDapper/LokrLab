using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.View.Map;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Rewrites a vanilla host <see cref="MapContentData"/> into the Lab-authored node graph before <c>PrepareNodes</c>.</summary>
	/// <remarks>
	/// The host prefab still supplies connection / intermediate prefabs. Authored Play strips
	/// the host backdrop, props, and other renderers so the map is an empty slate; an optional
	/// project-local PNG is then placed with uniform scale (no stretch). Authored roads sample
	/// a Hermite spline when they have interior knots, otherwise the original five-point
	/// lerp. <c>GetPathTo</c>
	/// drops index 0 and <c>MoveToNode</c> drops it again, so a hop needs three points.
	/// Adding <see cref="MapNodeConnectionIntermediateInfo"/> is not enough — Awake caches
	/// a null field, <c>GetIntermediates</c> then invents a 0.5 stop named
	/// <c>start-node_2</c>, and a three-point split leaves the second hop with one vertex
	/// (<c>RemoveRange</c> throws; the party is already on the destination). The private
	/// field is assigned an empty list, and five points keep both halves valid if a stop
	/// is still invented.
	/// Camera bounds write <c>BoxCollider2D</c> size/offset by name so this file does not take a
	/// <c>UnityEngine.Physics2DModule</c> reference the rest of the solution does not have.
	/// </remarks>
	internal static class AdventureMapHost
	{
		private const string BackdropName = "__lokrBackdrop";

		/// <summary>Clears the host graph and spawns Lab nodes and roads. No-op when the file is not authored.</summary>
		internal static void ReplaceGraph(MapContentData map, AdventureFileModel file, string folder)
		{
			if (map == null || file == null || !file.AuthoredMap || file.Nodes == null)
			{
				return;
			}

			MapNodeDataComponent template = FindTemplateNode(map);
			if (template == null)
			{
				LokrLabPlugin.Log.LogWarning("Adventure map: host prefab has no node to clone.");
				return;
			}

			Transform nodeParent = template.transform.parent != null ? template.transform.parent : map.transform;
			float z = template.transform.position.z;
			int backdropLayer = 0;
			int backdropOrder = 0;
			SpriteRenderer sample = map.GetComponentInChildren<SpriteRenderer>(true);
			if (sample != null)
			{
				backdropLayer = sample.sortingLayerID;
				backdropOrder = sample.sortingOrder;
			}

			GameObject templateObject = Object.Instantiate(template.gameObject);
			templateObject.transform.SetParent(null, true);
			templateObject.SetActive(false);
			templateObject.name = "__lokrNodeTemplate";

			DestroyExisting(map, templateObject);
			ClearHostArt(map, nodeParent, templateObject);
			if (nodeParent == null)
			{
				nodeParent = map.transform;
			}

			SpawnNodes(map, file, nodeParent, z, templateObject);
			Object.DestroyImmediate(templateObject);
			SpawnRoads(map, file);
			ApplyBackground(map, file, folder, backdropLayer, backdropOrder);
			ApplyBounds(map, file);
		}

		private static void SpawnNodes(
			MapContentData map,
			AdventureFileModel file,
			Transform nodeParent,
			float z,
			GameObject templateObject)
		{
			for (int i = 0; i < file.Nodes.Count; i++)
			{
				AdventureNodeModel row = file.Nodes[i];
				if (row == null || string.IsNullOrEmpty(row.NodeId))
				{
					continue;
				}

				GameObject instance = Object.Instantiate(templateObject, nodeParent);
				instance.SetActive(true);
				instance.name = row.NodeId;
				instance.transform.position = new Vector3(row.X, row.Y, z);
				MapNodeDataComponent node = instance.GetComponent<MapNodeDataComponent>();
				if (node == null)
				{
					Object.DestroyImmediate(instance);
					continue;
				}

				node.nodeId = row.NodeId;
				node.isIntermediate = false;
				node.visual = null;
				node.slot = null;
				if (node.neighbourdata != null)
				{
					node.neighbourdata.node = node;
					node.neighbourdata.neighbours = new List<MapNodeConnectionComponent>();
					node.neighbourdata.neighbourNodes = new List<MapNodeDataComponent>();
				}
			}
		}

		private static MapNodeDataComponent FindTemplateNode(MapContentData map)
		{
			MapNodeDataComponent[] nodes = map.GetComponentsInChildren<MapNodeDataComponent>(true);
			for (int i = 0; i < nodes.Length; i++)
			{
				MapNodeDataComponent node = nodes[i];
				if (node == null || node.isIntermediate)
				{
					continue;
				}

				if (map.intermediateNodeContainerTransform != null
					&& node.transform.IsChildOf(map.intermediateNodeContainerTransform))
				{
					continue;
				}

				return node;
			}

			return nodes.Length > 0 ? nodes[0] : null;
		}

		private static void DestroyExisting(MapContentData map, GameObject keep)
		{
			MapNodeConnectionComponent[] connections = map.GetComponentsInChildren<MapNodeConnectionComponent>(true);
			for (int i = 0; i < connections.Length; i++)
			{
				if (connections[i] != null)
				{
					Object.DestroyImmediate(connections[i].gameObject);
				}
			}

			MapNodeDataComponent[] nodes = map.GetComponentsInChildren<MapNodeDataComponent>(true);
			for (int i = 0; i < nodes.Length; i++)
			{
				MapNodeDataComponent node = nodes[i];
				if (node == null || node.gameObject == keep)
				{
					continue;
				}

				Object.DestroyImmediate(node.gameObject);
			}

			if (map.nodes != null)
			{
				map.nodes.Clear();
			}
		}

		/// <summary>Deletes host backdrop/prop/decor objects so authored Play starts from an empty slate.</summary>
		private static void ClearHostArt(MapContentData map, Transform nodeParent, GameObject keepTemplate)
		{
			HashSet<Transform> keep = new HashSet<Transform>();
			keep.Add(map.transform);
			AddKeep(keep, map.backgroundTransform);
			AddKeep(keep, map.connectionContainerTransform);
			AddKeep(keep, map.intermediateNodeContainerTransform);
			AddKeep(keep, map.intermediateConnectionContainerTransform);
			AddKeep(keep, nodeParent);
			if (keepTemplate != null)
			{
				keep.Add(keepTemplate.transform);
			}

			List<GameObject> destroy = new List<GameObject>();
			CollectHostArt(map.transform, keep, map.backgroundTransform, destroy);
			for (int i = 0; i < destroy.Count; i++)
			{
				if (destroy[i] != null)
				{
					Object.DestroyImmediate(destroy[i]);
				}
			}

			if (map.backgroundTransform != null)
			{
				DestroyUnkeptChildren(map.backgroundTransform, keep);
				StripRenderers(map.backgroundTransform.gameObject);
				map.backgroundTransform.localScale = Vector3.one;
			}
		}

		private static void AddKeep(HashSet<Transform> keep, Transform transform)
		{
			if (transform != null)
			{
				keep.Add(transform);
			}
		}

		private static void CollectHostArt(
			Transform current,
			HashSet<Transform> keep,
			Transform background,
			List<GameObject> destroy)
		{
			for (int i = 0; i < current.childCount; i++)
			{
				Transform child = current.GetChild(i);
				if (child == background)
				{
					continue;
				}

				if (keep.Contains(child) || HasKeptDescendant(child, keep))
				{
					CollectHostArt(child, keep, background, destroy);
					continue;
				}

				destroy.Add(child.gameObject);
			}
		}

		private static bool HasKeptDescendant(Transform root, HashSet<Transform> keep)
		{
			foreach (Transform kept in keep)
			{
				if (kept != null && kept != root && kept.IsChildOf(root))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>Removes decorative children under a kept transform without deleting node or road parents.</summary>
		private static void DestroyUnkeptChildren(Transform parent, HashSet<Transform> keep)
		{
			List<GameObject> destroy = new List<GameObject>();
			for (int i = 0; i < parent.childCount; i++)
			{
				Transform child = parent.GetChild(i);
				if (keep.Contains(child) || HasKeptDescendant(child, keep))
				{
					continue;
				}

				destroy.Add(child.gameObject);
			}

			for (int i = 0; i < destroy.Count; i++)
			{
				if (destroy[i] != null)
				{
					Object.DestroyImmediate(destroy[i]);
				}
			}
		}

		private static void StripRenderers(GameObject gameObject)
		{
			Renderer[] renderers = gameObject.GetComponents<Renderer>();
			for (int i = 0; i < renderers.Length; i++)
			{
				Object.DestroyImmediate(renderers[i]);
			}
		}

		private static void SpawnRoads(MapContentData map, AdventureFileModel file)
		{
			if (file.Roads == null || map.connectionPrefab == null || map.connectionContainerTransform == null)
			{
				return;
			}

			Dictionary<string, MapNodeDataComponent> spawned = new Dictionary<string, MapNodeDataComponent>();
			MapNodeDataComponent[] nodes = map.GetComponentsInChildren<MapNodeDataComponent>(true);
			for (int i = 0; i < nodes.Length; i++)
			{
				MapNodeDataComponent node = nodes[i];
				if (node != null && !string.IsNullOrEmpty(node.nodeId))
				{
					spawned[node.nodeId] = node;
				}
			}

			for (int i = 0; i < file.Roads.Count; i++)
			{
				AdventureRoadModel road = file.Roads[i];
				if (road == null
					|| !spawned.TryGetValue(road.From, out MapNodeDataComponent from)
					|| !spawned.TryGetValue(road.To, out MapNodeDataComponent to)
					|| from.neighbourdata == null || to.neighbourdata == null)
				{
					continue;
				}

				List<AdventureRoadKnot> samples = new List<AdventureRoadKnot>();
				if (!AdventureRoadCurve.TrySample(file, road, samples) || samples.Count < 2)
				{
					continue;
				}

				MapNodeConnectionComponent connection = Object.Instantiate(
					map.connectionPrefab, map.connectionContainerTransform);
				connection.A = from.neighbourdata;
				connection.B = to.neighbourdata;
				Vector3 a = from.transform.position;
				Vector3 b = to.transform.position;
				connection.transform.position = (a + b) * 0.5f;
				Vector3[] path = new Vector3[samples.Count];
				for (int p = 0; p < samples.Count; p++)
				{
					path[p] = new Vector3(samples[p].X, samples[p].Y, a.z);
				}

				connection.cachedPath = path;
				Spline2DComponent spline = connection.GetComponent<Spline2DComponent>();
				if (spline != null)
				{
					spline.Clear();
					List<AdventureRoadKnot> knots = new List<AdventureRoadKnot>();
					if (AdventureRoadCurve.TryCollectKnots(file, road, knots))
					{
						for (int k = 0; k < knots.Count; k++)
						{
							spline.AddPoint(new Vector2(knots[k].X, knots[k].Y));
						}
					}
				}

				BindEmptyIntermediateInfo(connection);
				connection.SetupName();
			}
		}

		/// <summary>Gives the connection an empty intermediates list on the field <c>GetIntermediates</c> actually reads.</summary>
		/// <remarks>
		/// Awake caches <c>intermediateInfo</c> before this runs. Adding the component later
		/// leaves that field null, and a null field invents a 0.5 stop.
		/// </remarks>
		private static void BindEmptyIntermediateInfo(MapNodeConnectionComponent connection)
		{
			MapNodeConnectionIntermediateInfo info = connection.GetComponent<MapNodeConnectionIntermediateInfo>();
			if (info == null)
			{
				info = connection.gameObject.AddComponent<MapNodeConnectionIntermediateInfo>();
			}

			if (info.intermediates == null)
			{
				info.intermediates = new List<MapNodeConnectionIntermediateInfo.IntermediateInfo>();
			}
			else
			{
				info.intermediates.Clear();
			}

			Traverse.Create(connection).Field("intermediateInfo").SetValue(info);
		}

		/// <summary>Places a uniformly-scaled project PNG on a clean child, or leaves the backdrop empty.</summary>
		private static void ApplyBackground(
			MapContentData map,
			AdventureFileModel file,
			string folder,
			int sortingLayer,
			int sortingOrder)
		{
			if (map.backgroundTransform == null)
			{
				return;
			}

			Sprite sprite = AdventureBackground.Load(folder, file);
			if (sprite == null)
			{
				return;
			}

			AdventureMapRules.NormalizeBounds(file);
			float width = file.MaxX - file.MinX;
			float height = file.MaxY - file.MinY;
			Vector3 spriteSize = sprite.bounds.size;
			if (spriteSize.x < 0.0001f || spriteSize.y < 0.0001f || width < 0.0001f || height < 0.0001f)
			{
				return;
			}

			Vector3 position = map.backgroundTransform.position;
			map.backgroundTransform.localScale = Vector3.one;
			map.backgroundTransform.position = new Vector3(
				(file.MinX + file.MaxX) * 0.5f,
				(file.MinY + file.MaxY) * 0.5f,
				position.z);

			GameObject backdrop = new GameObject(BackdropName);
			backdrop.transform.SetParent(map.backgroundTransform, false);
			backdrop.transform.localPosition = Vector3.zero;
			float uniform = AdventureMapRules.UniformFitScale(width, height, spriteSize.x, spriteSize.y);
			backdrop.transform.localScale = new Vector3(uniform, uniform, 1f);
			SpriteRenderer renderer = backdrop.AddComponent<SpriteRenderer>();
			renderer.sprite = sprite;
			renderer.sortingLayerID = sortingLayer;
			renderer.sortingOrder = sortingOrder;
		}

		private static void ApplyBounds(MapContentData map, AdventureFileModel file)
		{
			if (map.backgroundTransform == null)
			{
				return;
			}

			AdventureMapRules.NormalizeBounds(file);
			Component box = map.backgroundTransform.GetComponent("BoxCollider2D");
			if (box == null)
			{
				return;
			}

			float width = file.MaxX - file.MinX;
			float height = file.MaxY - file.MinY;
			Vector3 background = map.backgroundTransform.position;
			Vector3 scale = map.backgroundTransform.lossyScale;
			System.Type boxType = box.GetType();
			boxType.GetProperty("size")?.SetValue(box, new Vector2(
				width / SafeScale(scale.x),
				height / SafeScale(scale.y)));
			boxType.GetProperty("offset")?.SetValue(box, new Vector2(
				((file.MinX + file.MaxX) * 0.5f - background.x) / SafeScale(scale.x),
				((file.MinY + file.MaxY) * 0.5f - background.y) / SafeScale(scale.y)));
		}

		/// <summary>Avoids dividing collider / sprite size by a zero transform scale.</summary>
		private static float SafeScale(float value)
		{
			return Mathf.Abs(value) < 0.0001f ? 1f : value;
		}
	}
}
