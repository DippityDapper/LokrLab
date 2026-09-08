using LokrLabApi;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Play workspace: Start / Stop plus the embed hole. Map and fight load additively into the hole.</summary>
	internal static class AdventurePlayViewport
	{
		/// <summary>Workspace tab name.</summary>
		internal const string WorkspaceName = "Play";

		private static LabSandboxChrome chrome;

		/// <summary>Builds the Play toolbar and hole into the shell viewport.</summary>
		internal static GameObject Build(Transform parent)
		{
			chrome = LabSandboxChrome.Build(
				parent,
				() => AdventurePlay.Start(LokrLabApi.LokrLabApi.CurrentSession),
				AdventurePlay.Stop,
				showLevel: false,
				onLoadEncounter: null,
				extraToolbar: null,
				startLabel: "Start",
				stopLabel: "Stop",
				startHoverKey: "adventure.play.Start",
				stopHoverKey: "adventure.play.Stop");
			AdventurePlay.Hole = chrome.Hole;
			return chrome.Host.GameObject;
		}

		/// <summary>Rebinds the hole if the viewport was rebuilt.</summary>
		internal static void OnActivated()
		{
			if (chrome != null)
			{
				AdventurePlay.Hole = chrome.Hole;
			}
		}

		/// <summary>Stops Play and drops the hole when leaving the tab.</summary>
		internal static void OnDeactivated()
		{
			AdventurePlay.Stop();
			AdventurePlay.Hole = null;
			chrome = null;
		}
	}
}
