using System;
using System.Collections.Generic;
using System.IO;
using LokrCharacterLab;
using LokrLab.Editor.General;
using LokrLab.Shell;
using LokrLabApi;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>Encounter Sandbox: Start sandbox plays the open encounter in the dock hole.</summary>
	internal static class EncounterSandboxViewport
	{
		/// <summary>Workspace tab name. Same as Character and Ability.</summary>
		internal const string WorkspaceName = LabSandboxChrome.WorkspaceName;

		private const string AllVariantsLabel = "All variants";

		private static LabSandboxChrome chrome;
		private static UiDropdown variantDropdown;
		private static readonly List<string> variantOptionIds = new List<string>();
		private static bool refreshingPicker;

		/// <summary>Builds the Sandbox toolbar and hole into the shell viewport.</summary>
		internal static GameObject Build(Transform parent)
		{
			chrome = LabSandboxChrome.Build(parent, Start, Stop, showLevel: true, onLoadEncounter: null, AddVariantPicker);
			return chrome.Host.GameObject;
		}

		/// <summary>Seeds the variant picker from the open session when entering Sandbox.</summary>
		internal static void OnActivated()
		{
			RefreshVariantPicker();
		}

		/// <summary>Stops the embed when leaving Sandbox.</summary>
		internal static void OnDeactivated()
		{
			Stop();
			chrome = null;
			variantDropdown = null;
			variantOptionIds.Clear();
		}

		/// <summary>Rebuilds the Sandbox variant dropdown from the open file and session selection.</summary>
		/// <remarks>
		/// Called from tree selection and AfterVariantsChanged so the picker tracks Setup without
		/// writing session during the rebuild (Unity Dropdown.SetOptions can fire onValueChanged).
		/// </remarks>
		internal static void RefreshVariantPicker()
		{
			if (variantDropdown == null)
			{
				return;
			}

			EncounterSession session = LokrLabApi.LokrLabApi.CurrentSession as EncounterSession;
			EncounterFileModel file = session != null ? session.File : null;
			List<string> labels = new List<string>();
			variantOptionIds.Clear();
			labels.Add(AllVariantsLabel);
			variantOptionIds.Add(string.Empty);
			if (file != null && file.Variants != null)
			{
				for (int i = 0; i < file.Variants.Count; i++)
				{
					EncounterVariantModel variant = file.Variants[i];
					if (variant == null || string.IsNullOrEmpty(variant.Id))
					{
						continue;
					}

					variantOptionIds.Add(variant.Id);
					labels.Add(string.IsNullOrEmpty(variant.Name) ? variant.Id : variant.Name);
				}
			}

			refreshingPicker = true;
			try
			{
				variantDropdown.SetOptions(labels);
				string selected = session != null ? session.SelectedVariantId ?? string.Empty : string.Empty;
				int index = 0;
				for (int i = 0; i < variantOptionIds.Count; i++)
				{
					if (string.Equals(variantOptionIds[i], selected, StringComparison.Ordinal))
					{
						index = i;
						break;
					}
				}

				variantDropdown.SetValueSilently(index);
			}
			finally
			{
				refreshingPicker = false;
			}
		}

		private static void AddVariantPicker(UiStack toolbar)
		{
			variantDropdown = UiDropdown.Create(
				toolbar.ContentTransform,
				new[] { AllVariantsLabel },
				UiTheme.Default);
			toolbar.Add(variantDropdown.FixedWidth(180f));
			LabHoverInfo.Bind(variantDropdown.GameObject, "sandbox.Variant");
			variantDropdown.OnValueChanged(OnVariantPicked);
			RefreshVariantPicker();
		}

		private static void OnVariantPicked(int index)
		{
			if (refreshingPicker)
			{
				return;
			}

			EncounterSession session = LokrLabApi.LokrLabApi.CurrentSession as EncounterSession;
			if (session == null || index < 0 || index >= variantOptionIds.Count)
			{
				return;
			}

			string id = variantOptionIds[index] ?? string.Empty;
			session.SelectedVariantId = id;
			EncounterEdit.SelectedVariantId = id;
		}

		private static void Start()
		{
			EncounterSession session = LokrLabApi.LokrLabApi.CurrentSession as EncounterSession;
			if (session == null || session.File == null)
			{
				LokrLab.Lab.SetStatus("No encounter payload.");
				return;
			}

			EncounterFileModel file = session.File;
			int level = chrome != null ? chrome.SelectedLevel : 1;
			if (EncounterPlayRules.FirstSpawnPoint(file) != null
				&& EncounterPlayRules.FirstGoodSide(file) == null)
			{
				LokrLabPlugin.Log.LogInfo(
					"Sandbox: '" + session.DisplayName + "' has hero spawn points and no GoodSide combatant -- pick a character to fill the first spawn.");
				LokrLab.Lab.SetStatus("Pick a character to fill the Hero Spawn Point.");
				ProjectReferencePickerModal.Show(LokrLabApi.LokrLabApi.CharacterTypeId, picked =>
				{
					StartArmed(session, file, UnitIdFromCharacter(picked), level);
				});
				return;
			}

			if (!TryReady(file, hasFill: false))
			{
				return;
			}

			StartArmed(session, file, null, level);
		}

		private static void StartArmed(
			EncounterSession session,
			EncounterFileModel file,
			string fillUnitId,
			int fillLevel)
		{
			if (!TryReady(file, !string.IsNullOrEmpty(fillUnitId)))
			{
				return;
			}

			Func<EmbeddedFightRequest, string> start = LabSandboxChrome.ResolveStart();
			if (start == null)
			{
				LokrLab.Lab.SetStatus("StartEmbeddedFight is not assigned.");
				return;
			}

			string casterId = fillUnitId;
			if (string.IsNullOrEmpty(casterId))
			{
				EncounterCombatantModel firstGood = EncounterPlayRules.FirstGoodSide(file);
				casterId = EncounterPlayRules.UnitId(firstGood);
			}

			if (string.IsNullOrEmpty(casterId))
			{
				LokrLab.Lab.SetStatus("Sandbox needs a GoodSide combatant or a character to fill a spawn point.");
				return;
			}

			string variantId = PickerVariantId(session);
			session.SelectedVariantId = variantId;
			EncounterEdit.SelectedVariantId = variantId;
			Stop();
			EncounterSandbox.Arm(file, fillUnitId, fillLevel, showDebugPanel: true, variantId, session.FolderPath);
			LokrLabPlugin.Log.LogInfo(
				"Sandbox: starting encounter '" + session.DisplayName + "' on " + EncounterSandbox.Template
				+ " with caster '" + casterId + "' at level " + fillLevel + ".");
			string error = start(new EmbeddedFightRequest
			{
				CasterUnitId = casterId,
				CasterLevel = fillLevel,
				Hole = chrome != null ? chrome.Hole : null,
				OnFailed = message =>
				{
					EncounterSandbox.Disarm();
					LokrLabPlugin.Log.LogWarning("Sandbox: embed failed -- " + message);
					LokrLab.Lab.SetStatus(message);
				},
				OnEnded = EncounterSandbox.Disarm,
			});
			if (error != null)
			{
				EncounterSandbox.Disarm();
				LokrLabPlugin.Log.LogWarning("Sandbox: embed failed -- " + error);
				LokrLab.Lab.SetStatus(error);
			}
		}

		/// <summary>Writes a CanStart rejection to the status bar and BepInEx log. True when the payload is legal.</summary>
		private static bool TryReady(EncounterFileModel file, bool hasFill)
		{
			string ready = EncounterPlayRules.CanStart(file, hasFill);
			if (ready == null)
			{
				return true;
			}

			LokrLabPlugin.Log.LogWarning("Sandbox: cannot start -- " + ready);
			LokrLab.Lab.SetStatus(ready);
			return false;
		}

		private static void Stop()
		{
			LabSandboxChrome.StopFight();
			EncounterSandbox.Disarm();
		}

		private static string PickerVariantId(EncounterSession session)
		{
			if (variantDropdown != null && variantDropdown.Dropdown != null)
			{
				int value = variantDropdown.Dropdown.value;
				if (value >= 0 && value < variantOptionIds.Count)
				{
					return variantOptionIds[value] ?? string.Empty;
				}
			}

			return session != null ? session.SelectedVariantId ?? string.Empty : string.Empty;
		}

		private static string UnitIdFromCharacter(ProjectReference picked)
		{
			if (picked == null || string.IsNullOrEmpty(picked.FolderPath))
			{
				return null;
			}

			CharacterProfile profile = CharacterProfileSidecar.Load(picked.FolderPath);
			if (profile != null && !string.IsNullOrEmpty(profile.SpawnUnitId))
			{
				return profile.SpawnUnitId;
			}

			return Path.GetFileName(picked.FolderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
		}
	}
}
