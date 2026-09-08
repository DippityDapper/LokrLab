using System;
using System.IO;
using LokrLab.Shell;
using LokrLabApi;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Registers the Atlas project type on LokrLabApi: Owner/Extension modes, a node board Setup
	/// workspace, and node-sprite/AdventureId authoring (atlas-creator.md Phase 3).
	/// </summary>
	internal static class AtlasProjectType
	{
		/// <summary>Registers the type, create/load/delete, Setup workspace, and inspectors.</summary>
		internal static void Register()
		{
			AtlasLabPaths.EnsureFoldersExist();
			ProjectTypeRegistration registration = LokrLabApi.LokrLabApi.RegisterProjectType(
				LokrLabApi.LokrLabApi.AtlasTypeId,
				"Atlas",
				"adventure",
				AtlasLabPaths.Root);
			registration.IsSingleton = false;
			registration.ReferenceableProjectTypes = new string[0];
			registration.ScanCategory = AtlasLabPaths.Category;
			registration.CreateNew = CreateNew;
			registration.Load = Load;
			registration.Delete = DeleteAtlas;
			registration.ResolveDisplayName = ResolveDisplayName;
			registration.RegisterNodeTreeContributor(AtlasNodes.Contribute, priority: 0);
			registration.RegisterInspectorDrawer(AtlasNodes.AtlasKind, AtlasNodes.DrawAtlas);
			registration.RegisterInspectorDrawer(AtlasNodes.NodesKind, AtlasNodes.DrawNodesFolder);
			registration.RegisterInspectorDrawer(AtlasNodes.NodeKind, AtlasNodes.DrawNode);
			registration.RegisterWorkspace(new WorkspaceRegistration
			{
				Name = AtlasSetupViewport.WorkspaceName,
				IconKey = "Setup",
				Priority = 0,
				BuildViewport = AtlasSetupViewport.Build,
				OnActivated = AtlasSetupViewport.OnActivated,
				OnDeactivated = AtlasSetupViewport.OnDeactivated
			});
		}

		private static ProjectSession CreateNew()
		{
			string id = AtlasLabPaths.GenerateNewId("atlas");
			string folder = AtlasLabPaths.AtlasFolder(id);
			ProjectMarker.Write(folder, LokrLabApi.LokrLabApi.AtlasTypeId, "Atlas");
			AtlasFileModel file = AtlasFileModel.CreateEmpty();
			file.TryWrite(folder);
			return AtlasSession.Create(folder);
		}

		private static ProjectSession Load(string folder)
		{
			if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
			{
				return null;
			}

			return AtlasSession.Create(folder);
		}

		private static string DeleteAtlas(string folder)
		{
			if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
			{
				return "Folder does not exist.";
			}

			try
			{
				Directory.Delete(folder, true);
			}
			catch (Exception ex)
			{
				return ex.Message;
			}

			return null;
		}

		private static string ResolveDisplayName(string folder)
		{
			return ProjectMarker.TryReadDisplayName(folder);
		}
	}
}
