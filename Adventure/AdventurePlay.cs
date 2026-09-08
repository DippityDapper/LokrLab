using System;
using System.Collections.Generic;
using Ironhide.Legends;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Adventures;
using LokrLab.Encounter;
using LokrLabApi;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Embedded Adventure Play: dedicated test-slot isolation plus additive map/fight swaps in the Lab hole.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 4. Play no longer leaves the Lab.
	/// Map ↔ fight go through <see cref="EmbeddedSceneHost"/> instead of
	/// <c>TransitionToNextScene</c>'s Single load. Victory/defeat reload the map;
	/// atlas/title stop Play. Isolation is held for the whole session and restored
	/// on Stop, workspace leave, or Lab close.
	/// </remarks>
	internal static class AdventurePlay
	{
		private static bool active;
		private static bool stopping;

		/// <summary>True while an Adventure Play session owns the embed and the test save slot.</summary>
		internal static bool IsActive => active;

		/// <summary>Hole the map/fight embed is cropped to. Set by the Play viewport.</summary>
		internal static RectTransform Hole { get; set; }

		/// <summary>Subscribes Lab close so a mid-Play Close Lab still restores the player's save slot.</summary>
		internal static void Bind()
		{
			LokrLabApi.LokrLabApi.LabClosing -= Stop;
			LokrLabApi.LokrLabApi.LabClosing += Stop;
		}

		/// <summary>Saves the adventure, switches onto slot 99, starts it, and embeds the map.</summary>
		internal static void Start(ProjectSession session)
		{
			if (!(session is AdventureSession adventure) || adventure.File == null)
			{
				LokrLab.Lab.SetStatus("Play: no adventure project open.");
				return;
			}

			if (adventure.File.AuthoredMap)
			{
				AdventureMapRules.EnsureAuthoredDefaults(adventure.File);
			}

			string playBlock = AdventureMapRules.PlayBlockReason(adventure.File);
			if (playBlock != null)
			{
				LokrLab.Lab.SetStatus(playBlock);
				return;
			}

			if (Hole == null)
			{
				LokrLab.Lab.SetStatus("Play: no embed hole.");
				return;
			}

			adventure.TrySave();
			Stop();

			if (!AdventureSaveIsolation.TryEnter(out string isolateError))
			{
				LokrLab.Lab.SetStatus(isolateError);
				return;
			}

			try
			{
				MetagameManager metagameManager = MetagameManager.instance;
				IAdventureManager adventureManager = metagameManager?.Player?.AdventureManager;
				if (adventureManager == null)
				{
					AdventureSaveIsolation.TryRestore();
					LokrLab.Lab.SetStatus("Play: game state not ready.");
					return;
				}

				IList<string> party = metagameManager.Player.HeroRosterManager?.Party;
				if (party == null || party.Count == 0)
				{
					AdventureSaveIsolation.TryRestore();
					LokrLab.Lab.SetStatus("Play: test slot has no party.");
					return;
				}

				if (string.IsNullOrEmpty(SROptions.Current.DefaultContainer.QuestAssignmentStrategy))
				{
					SROptions.Current.DefaultContainer.QuestAssignmentStrategy = "questAssigner-roguelike";
				}

				adventureManager.CreateNewAdventure(adventure.Id, true);
				active = true;
				string error = Embed(SceneDB.GetScene(SceneDB.MAP));
				if (error != null)
				{
					LokrLabPlugin.Log.LogWarning("Adventure Play: map embed failed — " + error);
					LokrLab.Lab.SetStatus(error);
					Stop();
					return;
				}

				LokrLab.Lab.SetStatus("Playing '" + adventure.DisplayName + "' on Lab save slot "
					+ AdventurePlayRules.TestSlotIndex + ".");
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogError("Adventure Play: start failed: " + ex);
				LokrLab.Lab.SetStatus("Play: " + ex.Message);
				Stop();
			}
		}

		/// <summary>Unloads the embed and restores the player's save slot. Safe to call when idle.</summary>
		internal static void Stop()
		{
			if (stopping)
			{
				return;
			}

			stopping = true;
			try
			{
				bool wasActive = active;
				active = false;
				if (wasActive)
				{
					EncounterMusic.Reset();
					EncounterCinematic.Reset();
					EmbeddedSceneHost.Stop();
				}

				AdventureSaveIsolation.TryRestore();
				if (wasActive)
				{
					LokrLab.Lab.SetStatus("Play stopped.");
				}
			}
			finally
			{
				stopping = false;
			}
		}

		/// <summary>Redirects an intercepted <c>TransitionToNextScene</c> while Play is active. Always swallows the Single load.</summary>
		/// <remarks>
		/// Every transition ends the current fight scene (or leaves the embed entirely) -- resets
		/// <see cref="EncounterExploration"/>'s tracking so stale parked-unit references from it
		/// never leak into whatever loads next, the same underlying tracking
		/// <c>EncounterSandbox.Disarm()</c> already resets for its own fight-end case.
		/// </remarks>
		internal static void HandleTransition(string bundleId, string sceneName)
		{
			if (!active)
			{
				return;
			}

			EncounterExploration.Reset();
			EncounterMusic.Reset();
			EncounterCinematic.Reset();

			string bundle = string.IsNullOrEmpty(bundleId) ? "scenes" : bundleId;
			AdventureTransitionKind kind = AdventurePlayRules.Classify(sceneName);
			if (kind == AdventureTransitionKind.Leave)
			{
				LokrLabPlugin.Log.LogInfo("Adventure Play: leaving embed for '" + sceneName + "'.");
				Stop();
				return;
			}

			string dest = kind == AdventureTransitionKind.ReturnToMap
				? SceneDB.GetScene(SceneDB.MAP)
				: sceneName;
			string error = Embed(dest, bundle);
			if (error != null)
			{
				LokrLabPlugin.Log.LogWarning("Adventure Play: embed of '" + dest + "' failed — " + error);
				LokrLab.Lab.SetStatus(error);
				Stop();
			}
		}

		private static string Embed(string sceneName, string bundleId = "scenes")
		{
			if (Hole == null)
			{
				return "Play: no embed hole.";
			}

			Func<EmbeddedSceneRequest, string> start = LokrLabApi.LokrLabApi.StartEmbeddedScene;
			LabHost host = LokrLabApi.LokrLabApi.Host;
			if (start == null && host != null)
			{
				start = host.StartEmbeddedScene;
			}

			if (start == null)
			{
				return "Play: StartEmbeddedScene is not assigned.";
			}

			return start(new EmbeddedSceneRequest
			{
				BundleId = bundleId,
				SceneName = sceneName,
				Hole = Hole
			});
		}
	}
}
