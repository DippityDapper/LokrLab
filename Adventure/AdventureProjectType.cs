using System;
using System.IO;
using LokrLab.Shell;
using LokrLabApi;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Registers the Adventure project type on LokrLabApi: Setup workspace
	/// (Phase 3/3a) plus embedded Play (Phase 4) via <see cref="AdventurePlay"/>,
	/// backed by the two additive campaign-injection Harmony patches under
	/// Patches/ (Phase 1c). docs/roadmaps/started/adventure-creator.md Phase 2
	/// (locked 2026-08-18) plus Phase 4's dedicated test-slot embed.
	/// </summary>
	internal static class AdventureProjectType
	{
		/// <summary>Registers the type, create/load/delete, Setup workspace, and inspectors.</summary>
		internal static void Register()
		{
			AdventureLabPaths.EnsureFoldersExist();
			AdventurePlay.Bind();
			ProjectTypeRegistration registration = LokrLabApi.LokrLabApi.RegisterProjectType(
				LokrLabApi.LokrLabApi.AdventureTypeId,
				"Adventure",
				"adventure",
				AdventureLabPaths.Root);
			registration.IsSingleton = false;
			registration.ReferenceableProjectTypes = new string[0];
			registration.ScanCategory = AdventureLabPaths.Category;
			registration.CreateNew = CreateNew;
			registration.BuildCreateSheet = AdventureCreateSheet.Build;
			registration.CommitCreateSheet = AdventureCreateSheet.Commit;
			registration.Load = Load;
			registration.Delete = DeleteAdventure;
			registration.ResolveDisplayName = ResolveDisplayName;
			registration.RegisterNodeTreeContributor(AdventureNodes.Contribute, priority: 0);
			registration.RegisterNodeFactory(AdventureNodes.QuestGroupKind, new[] { AdventureNodes.QuestGroupsKind },
				AdventureNodes.CreateQuestGroup);
			registration.RegisterNodeFactory(AdventureNodes.QuestKind, new[] { AdventureNodes.QuestsKind },
				AdventureNodes.CreateQuest);
			registration.RegisterInspectorDrawer(AdventureNodes.AdventureKind, AdventureNodes.DrawAdventure);
			registration.RegisterInspectorDrawer(AdventureNodes.NodesKind, AdventureNodes.DrawNodesFolder);
			registration.RegisterInspectorDrawer(AdventureNodes.NodeKind, AdventureNodes.DrawNode);
			registration.RegisterInspectorDrawer(AdventureNodes.QuestGroupsKind, AdventureNodes.DrawQuestGroupsFolder);
			registration.RegisterInspectorDrawer(AdventureNodes.QuestGroupKind, AdventureNodes.DrawQuestGroup);
			registration.RegisterInspectorDrawer(AdventureNodes.QuestsKind, AdventureNodes.DrawQuestsFolder);
			registration.RegisterInspectorDrawer(AdventureNodes.QuestKind, AdventureNodes.DrawQuest);
			registration.RegisterInspectorDrawer(AdventureNodes.AliasesKind, AdventureNodes.DrawAliases);
			LokrLabApi.LokrLabApi.RegisterMenu("File", priority: 0);
			LokrLabApi.LokrLabApi.RegisterMenuItem("File", "Add Quest Group", PromptAddQuestGroup, priority: 5,
				isVisible: IsAdventureSession);
			LokrLabApi.LokrLabApi.RegisterMenuItem("File", "Add Quest", PromptAddQuest, priority: 6,
				isVisible: IsAdventureSession);
			registration.RegisterWorkspace(new WorkspaceRegistration
			{
				Name = AdventureSetupViewport.WorkspaceName,
				IconKey = "Setup",
				Priority = 0,
				BuildViewport = AdventureSetupViewport.Build,
				OnActivated = AdventureSetupViewport.OnActivated,
				OnDeactivated = AdventureSetupViewport.OnDeactivated
			});
			registration.RegisterWorkspace(new WorkspaceRegistration
			{
				Name = AdventurePlayViewport.WorkspaceName,
				IconKey = "Sandbox",
				Priority = 10,
				BuildViewport = AdventurePlayViewport.Build,
				OnActivated = AdventurePlayViewport.OnActivated,
				OnDeactivated = AdventurePlayViewport.OnDeactivated
			});
		}

		/// <summary>True when the open session is an Adventure project.</summary>
		internal static bool IsAdventureSession()
		{
			ProjectSession session = LokrLabApi.LokrLabApi.CurrentSession;
			return session != null && session.ProjectTypeId == LokrLabApi.LokrLabApi.AdventureTypeId;
		}

		private static ProjectSession CreateNew()
		{
			AdventureCreateRequest request = AdventureCreateSheet.TakePending();
			string name = request != null && !string.IsNullOrEmpty(request.Name)
				? request.Name
				: "Adventure";
			string slug = request != null && !string.IsNullOrEmpty(request.Slug)
				? request.Slug
				: LokrLab.LabSlugIds.LegalizeSlug(name, "adventure");
			string id = AdventureLabPaths.GenerateNewId(slug);
			string folder = AdventureLabPaths.AdventureFolder(id);
			ProjectMarker.Write(folder, LokrLabApi.LokrLabApi.AdventureTypeId, name);
			AdventureFileModel file = AdventureFileModel.CreateEmpty();
			AdventureMapRules.EnsureAuthoredDefaults(file);
			file.TryWrite(folder);
			if (request != null)
			{
				AdventureCreateSheet.WriteAlias(folder, id, request.Alias);
			}

			return AdventureSession.Create(folder);
		}

		private static ProjectSession Load(string folder)
		{
			if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
			{
				return null;
			}

			return AdventureSession.Create(folder);
		}

		private static string DeleteAdventure(string folder)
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

		private static void PromptAddQuestGroup()
		{
			AdventureSession adventure = LokrLabApi.LokrLabApi.CurrentSession as AdventureSession;
			AdventureNodes.CreateQuestGroup(null, adventure);
			LabSaveUx.MarkDirty();
			LokrLabApi.LokrLabApi.RequestRefresh();
			AdventureNodes.FocusQuestGroupsFolder(adventure);
		}

		private static void PromptAddQuest()
		{
			AdventureSession adventure = LokrLabApi.LokrLabApi.CurrentSession as AdventureSession;
			AdventureNodes.CreateQuest(null, adventure);
			LabSaveUx.MarkDirty();
			LokrLabApi.LokrLabApi.RequestRefresh();
			AdventureNodes.FocusQuestsFolder(adventure);
		}
	}
}
