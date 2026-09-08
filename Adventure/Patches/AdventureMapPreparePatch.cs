using HarmonyLib;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.View.Map;
using LokrLabApi;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Replaces the host map's node graph with the Lab-authored layout before vanilla bakes paths.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 5. <c>NewMapManagerComponent.Start</c>
	/// still loads <c>AdventureConfig.mapPrefab</c> from the scenario bundle (connection prefabs
	/// and backdrop). This prefix runs immediately before <see cref="MapNodesHelper.PrepareNodes"/>
	/// so the bake sees Lab nodes and roads instead of the vanilla forest graph.
	///
	/// Live-map detection walks the instance parent, not
	/// <c>MonoSingleton&lt;NewMapManagerComponent&gt;.Instance.map</c>. The atlas scene already
	/// logs that singleton as missing; a stale or unset <c>map</c> field then skipped the rewrite
	/// on a real polaroid start while embedded Play (open session + a live singleton) still worked.
	/// <see cref="AdventureNodeDiscovery"/> instantiates a throwaway prefab with no map-manager
	/// parent, so v1 reused-prefab scaffolding still reads Forest node ids.
	/// </remarks>
	[HarmonyPatch(typeof(MapNodesHelper), nameof(MapNodesHelper.PrepareNodes))]
	internal static class AdventureMapPreparePatch
	{
		private static void Prefix(MapContentData map)
		{
			if (!IsLiveMapPrepare(map))
			{
				return;
			}

			AdventureSession session = LokrLabApi.LokrLabApi.CurrentSession as AdventureSession;
			AdventureFileModel diskFile = null;
			string diskFolder = null;
			string adventureId = null;
			if (MetagameManager.IsInstanceValid && MetagameManager.instance.GameManager != null)
			{
				adventureId = MetagameManager.instance.GameManager.CurrentAdventure;
				if (AdventureCampaignRegistry.TryFind(adventureId, out AdventureCampaignRegistry.Entry entry))
				{
					diskFile = entry.File;
					diskFolder = entry.Folder;
				}
			}

			if (!AdventureMapRules.TryResolveAuthoredLayout(
				AdventurePlay.IsActive,
				session?.File,
				session?.FolderPath,
				diskFile,
				diskFolder,
				out AdventureFileModel file,
				out string folder))
			{
				return;
			}

			AdventureMapRules.EnsureAuthoredDefaults(file);
			AdventureMapHost.ReplaceGraph(map, file, folder);
			LokrLabPlugin.Log.LogInfo(
				"Adventure map: applied authored layout for '" + (adventureId ?? file.MapPrefab) + "'.");
		}

		/// <summary>True when this <c>PrepareNodes</c> call is parented under the live map manager, not Lab node discovery.</summary>
		private static bool IsLiveMapPrepare(MapContentData map)
		{
			return map != null && map.GetComponentInParent<NewMapManagerComponent>() != null;
		}
	}
}
