using System;
using System.Collections.Generic;
using Ironhide.AssetBundles;
using Ironhide.Legends.View.Map;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Reads the physical node ids off a vanilla <c>mapPrefab</c> (Adventure Creator Phase 2/3 "Node discovery" lock).</summary>
	/// <remarks>
	/// Instantiates the prefab, runs vanilla's own <see cref="MapNodesHelper.PrepareNodes"/>,
	/// reads the resulting <c>MapContentData.nodes</c> list, then destroys the instance.
	/// Reusing <c>PrepareNodes</c> (not a plain <c>GetComponentsInChildren</c> scan) matters:
	/// hyphenated intermediate node ids (Phase 1e's <c>start-woods1</c> style curve stops) do
	/// not exist on the raw prefab at all -- <c>PrepareNodes</c> synthesizes them from each
	/// road's spline (instantiating new intermediate nodes/connections and destroying the
	/// original connection components), the same way a real map scene bootstraps itself
	/// (<c>NewMapManagerComponent.Start</c>). A bare child scan would silently miss every
	/// intermediate id -- exactly the gap Phase 1e's forest dump found (23 terminal + 30
	/// hyphenated intermediates = 53 total).
	/// </remarks>
	internal static class AdventureNodeDiscovery
	{
		/// <summary>Instantiates <paramref name="mapPrefab"/>, runs <c>PrepareNodes</c>, and returns every discovered node id. Empty on failure, with a diagnostic in <paramref name="error"/>.</summary>
		internal static List<string> DiscoverNodeIds(string mapPrefab, out string error)
		{
			error = null;
			string name = AdventureMapPrefabRules.Normalize(mapPrefab);
			AssetBundle bundle = EnsureScenarioBundle();
			if (bundle == null)
			{
				error = "Could not load the scenario asset bundle.";
				return new List<string>();
			}

			GameObject prefab = bundle.LoadAsset<GameObject>(name.ToLowerInvariant());
			if (prefab == null)
			{
				error = "Could not find map prefab '" + name + "' in the scenario bundle.";
				return new List<string>();
			}

			GameObject instance = null;
			try
			{
				instance = UnityEngine.Object.Instantiate(prefab);
				MapContentData map = instance.GetComponent<MapContentData>();
				if (map == null)
				{
					error = "'" + name + "' has no MapContentData component.";
					return new List<string>();
				}

				new MapNodesHelper().PrepareNodes(map);
				List<string> ids = new List<string>();
				if (map.nodes != null)
				{
					foreach (MapNodeDataComponent node in map.nodes)
					{
						if (node != null && !string.IsNullOrEmpty(node.nodeId))
						{
							ids.Add(node.nodeId);
						}
					}
				}

				return ids;
			}
			catch (Exception ex)
			{
				error = "Failed reading nodes from '" + name + "': " + ex.Message;
				return new List<string>();
			}
			finally
			{
				if (instance != null)
				{
					UnityEngine.Object.Destroy(instance);
				}
			}
		}

		/// <summary>The boot-loaded scenario bundle, or a first-time load if it is missing. Same guard as <c>EncounterPropCatalog</c>'s.</summary>
		private static AssetBundle EnsureScenarioBundle()
		{
			AssetBundle bundle = AssetBundleManager.GetBundle("scenario");
			if (bundle != null)
			{
				return bundle;
			}

			foreach (AssetBundle loaded in AssetBundle.GetAllLoadedAssetBundles())
			{
				if (loaded != null && string.Equals(loaded.name, "scenario", StringComparison.OrdinalIgnoreCase))
				{
					return loaded;
				}
			}

			try
			{
				return AssetBundleManager.LoadAssetBundle("scenario");
			}
			catch (Exception)
			{
				return null;
			}
		}
	}
}
