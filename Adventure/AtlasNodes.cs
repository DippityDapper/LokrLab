using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LokrLab.Encounter;
using LokrLab.Shell;
using LokrLabApi;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Node kinds, tree contributor, and inspector drawers for an Atlas project (atlas-creator.md Phase 3).</summary>
	internal static class AtlasNodes
	{
		/// <summary>Root node for the open atlas.</summary>
		internal const string AtlasKind = "Atlas";

		/// <summary>Folder that holds one row per Adventure Node.</summary>
		internal const string NodesKind = "AtlasNodes";

		/// <summary>One row in the Adventures folder, backed by an <see cref="AtlasAdventureNodeModel"/>.</summary>
		internal const string NodeKind = "AtlasNode";

		/// <summary>Root plus an Adventures folder (one child per Adventure Node).</summary>
		internal static IEnumerable<LabNode> Contribute(ProjectSession session)
		{
			AtlasSession atlas = session as AtlasSession;
			if (atlas == null || string.IsNullOrEmpty(atlas.FolderPath))
			{
				yield break;
			}

			LabNode root = new LabNode
			{
				Id = "atlas:" + atlas.Id,
				DisplayName = atlas.DisplayName ?? "Atlas",
				Kind = AtlasKind,
				IconKey = "Adv",
				Payload = atlas
			};
			root.Children.Add(ContributeNodes(atlas));
			yield return root;
		}

		private static LabNode ContributeNodes(AtlasSession atlas)
		{
			LabNode folder = new LabNode
			{
				Id = "atlas-nodes:" + atlas.Id,
				DisplayName = "Adventures",
				Kind = NodesKind,
				IconKey = "Adv",
				Payload = atlas
			};
			if (atlas.File == null || atlas.File.Nodes == null)
			{
				return folder;
			}

			foreach (AtlasAdventureNodeModel row in atlas.File.Nodes)
			{
				if (row == null || string.IsNullOrEmpty(row.NodeId))
				{
					continue;
				}

				folder.Children.Add(new LabNode
				{
					Id = "atlas-node:" + atlas.Id + ":" + row.NodeId,
					DisplayName = string.IsNullOrEmpty(row.AdventureId) ? row.NodeId + " (empty)" : row.NodeId + " -> " + row.AdventureId,
					Kind = NodeKind,
					IconKey = "Adv",
					Payload = row
				});
			}

			return folder;
		}

		/// <summary>Selects the Adventures folder in the Node Tree.</summary>
		internal static void FocusNodesFolder(AtlasSession atlas)
		{
			if (atlas == null || LokrLabApi.LokrLabApi.Host == null || LokrLabApi.LokrLabApi.Host.SelectNodeById == null)
			{
				return;
			}

			LokrLabApi.LokrLabApi.Host.SelectNodeById("atlas-nodes:" + atlas.Id);
		}

		/// <summary>Root inspector: display name, mode, and mode-specific fields.</summary>
		internal static void DrawAtlas(LabNode node, ProjectSession session, Transform contentParent)
		{
			AtlasSession atlas = session as AtlasSession;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, atlas != null ? atlas.DisplayName : "Atlas",
				theme, theme.TitleFontSize).FixedHeight(26f));
			if (atlas != null)
			{
				LokrLab.LabClipboard.AddIdRow(section, atlas.Id);
			}

			if (atlas == null || atlas.File == null)
			{
				return;
			}

			section.Add(UiLabel.Create(section.ContentTransform, "Display name", theme, 13).FixedHeight(20f));
			UiTextField nameField = UiTextField.Create(section.ContentTransform, atlas.DisplayName ?? string.Empty, theme);
			section.Add(nameField.FixedHeight(28f));
			nameField.OnEndEdit(value =>
			{
				string name = (value ?? string.Empty).Trim();
				if (string.IsNullOrEmpty(name) || name == atlas.DisplayName)
				{
					return;
				}

				atlas.DisplayName = name;
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
			});

			AtlasFileModel file = atlas.File;
			string[] modeIds = { "owner", "extension" };
			string[] modeLabels = { "Owner (a real atlas)", "Extension (adds nodes onto another atlas)" };
			DrawIdDropdown(section, "Mode", "atlas.Mode", modeIds, modeLabels,
				file.Mode == AtlasMode.Extension ? "extension" : "owner", theme, value =>
				{
					file.Mode = value == "extension" ? AtlasMode.Extension : AtlasMode.Owner;
					LabSaveUx.MarkDirty();
					LokrLabApi.LokrLabApi.RequestRefresh();
					AtlasSetupViewport.Refresh();
				});

			if (file.Mode == AtlasMode.Extension)
			{
				DrawTargetAtlasField(section, atlas, file, theme);
			}
			else
			{
				DrawBackgroundField(section, atlas, file, theme);
				DrawMusicField(section, atlas, file, theme);
				DrawBoundsFields(section, file, theme);
				DrawIntField(section, "Display order (switch-arrow cycle)", file.DisplayOrder, theme, "atlas.DisplayOrder", value =>
				{
					file.DisplayOrder = value;
					LabSaveUx.MarkDirty();
				});
			}

			section.Add(UiLabel.Create(section.ContentTransform,
				file.NodeCount + " adventure" + (file.NodeCount == 1 ? "" : "s") + ". Use Place on the Setup board to add one.",
				theme, 12).FixedHeight(20f));
		}

		private static void DrawTargetAtlasField(UiStack section, AtlasSession atlas, AtlasFileModel file, UiTheme theme)
		{
			List<string> ownerIds = AtlasCampaignRegistry.OwnerAtlasIds();
			ownerIds.RemoveAll(id => string.Equals(id, atlas.Id, System.StringComparison.Ordinal));
			if (!ownerIds.Contains(AtlasFileModel.VanillaAtlasId))
			{
				ownerIds.Insert(0, AtlasFileModel.VanillaAtlasId);
			}

			string[] ids = ownerIds.ToArray();
			string[] labels = new string[ids.Length];
			for (int i = 0; i < ids.Length; i++)
			{
				labels[i] = string.Equals(ids[i], AtlasFileModel.VanillaAtlasId, System.StringComparison.Ordinal)
					? "Vanilla atlas"
					: ids[i];
			}

			DrawIdDropdown(section, "Target atlas", "atlas.TargetAtlasId", ids, labels,
				string.IsNullOrEmpty(file.TargetAtlasId) ? AtlasFileModel.VanillaAtlasId : file.TargetAtlasId, theme, value =>
				{
					file.TargetAtlasId = string.IsNullOrEmpty(value) ? AtlasFileModel.VanillaAtlasId : value;
					LabSaveUx.MarkDirty();
					LokrLabApi.LokrLabApi.RequestRefresh();
					AtlasSetupViewport.Refresh();
				});
		}

		private static void DrawBackgroundField(UiStack section, AtlasSession atlas, AtlasFileModel file, UiTheme theme)
		{
			section.Add(UiLabel.Create(section.ContentTransform, "Background image", theme, 13).FixedHeight(20f));
			section.Add(UiLabel.Create(section.ContentTransform,
				!string.IsNullOrEmpty(file.Background) ? file.Background : "No custom PNG.",
				theme, 12).FixedHeight(20f));
			UiStack row = UiStack.Horizontal(section.ContentTransform, theme, spacing: 4f, padding: 0f);
			section.Add(row.FixedHeight(28f));
			UiButton browse = UiButton.Create(row.ContentTransform, "Browse PNG", () => AtlasBackground.PickBackground(atlas), theme, primary: false);
			row.Add(browse.Grow());
			LabHoverInfo.Bind(browse.GameObject, "atlas.background.Browse");
			if (!string.IsNullOrEmpty(file.Background))
			{
				UiButton clear = UiButton.Create(row.ContentTransform, "Clear", () => AtlasBackground.ClearBackground(atlas), theme, primary: false);
				row.Add(clear.FixedWidth(80f));
				LabHoverInfo.Bind(clear.GameObject, "atlas.background.Clear");
			}
		}

		/// <summary>
		/// Owner-only music cue picker: default, stop, vanilla tracks, project WAVs, or Browse to copy
		/// a WAV into <c>music/</c> -- same convention as Encounter's own music field
		/// (<c>EncounterNodes.DrawMusicField</c>), atlas-creator.md Phase 5. Not shared with that
		/// method directly since it is written against <c>EncounterSession</c>, not
		/// <see cref="AtlasSession"/>; both are thin UI wrappers around the same
		/// <see cref="EncounterMusicRules"/>/<see cref="EncounterMusicCatalog"/>/<see cref="EncounterMusic"/>
		/// primitives.
		/// </summary>
		private static void DrawMusicField(UiStack section, AtlasSession atlas, AtlasFileModel file, UiTheme theme)
		{
			section.Add(UiLabel.Create(section.ContentTransform, "Music", theme, 13).FixedHeight(20f));
			string folder = atlas != null ? atlas.FolderPath : string.Empty;
			string current = file.Music ?? string.Empty;

			List<string> ids = new List<string> { string.Empty, EncounterMusicRules.StopId };
			IReadOnlyList<string> vanilla = EncounterMusicCatalog.ListVanilla();
			for (int i = 0; i < vanilla.Count; i++)
			{
				ids.Add(vanilla[i]);
			}

			List<string> wavs = EncounterMusicRules.ListRelativeWavs(folder);
			ids.AddRange(wavs);
			if (EncounterMusicRules.HasCue(current) && !EncounterMusicRules.IsStop(current) && ids.IndexOf(current) < 0)
			{
				ids.Add(current);
			}

			string[] labels = new string[ids.Count];
			for (int i = 0; i < ids.Count; i++)
			{
				labels[i] = EncounterMusicRules.Label(ids[i]);
			}

			int selected = ids.IndexOf(current);
			UiDropdown field = UiDropdown.Create(section.ContentTransform, labels, theme);
			field.SetValueSilently(selected < 0 ? 0 : selected);
			field.OnValueChanged(index =>
			{
				string next = index < 0 || index >= ids.Count ? string.Empty : ids[index];
				if (string.Equals(next, file.Music, StringComparison.Ordinal))
				{
					return;
				}

				file.Music = next;
				LabSaveUx.MarkDirty();
				EncounterMusic.Preview(folder, next);
			});
			section.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, "atlas.Music");

			section.Add(UiButton.Create(section.ContentTransform, "Browse WAV…", () => PickAtlasMusicWav(atlas, file), theme, primary: false)
				.FixedHeight(28f));
			LabHoverInfo.Bind(section.GameObject, "atlas.Music");
		}

		/// <summary>Copies a picked WAV into the atlas's own <c>music/</c> folder and assigns the relative path.</summary>
		private static void PickAtlasMusicWav(AtlasSession atlas, AtlasFileModel file)
		{
			if (atlas == null || string.IsNullOrEmpty(atlas.FolderPath) || LokrLab.Lab.Canvas == null)
			{
				LokrLab.Lab.SetStatus("Open an atlas before browsing for music.");
				return;
			}

			string musicDir = Path.Combine(atlas.FolderPath, EncounterMusicRules.FolderName);
			Directory.CreateDirectory(musicDir);
			UiFileBrowser.PickFile(LokrLab.Lab.Canvas, "Select a WAV", musicDir, new[] { ".wav" }, path =>
			{
				string relative = EncounterMusicRules.TryImport(atlas.FolderPath, path);
				if (string.IsNullOrEmpty(relative))
				{
					LokrLab.Lab.SetStatus("Music must be a WAV file.");
					return;
				}

				file.Music = relative;
				LabSaveUx.MarkDirty();
				EncounterMusic.Preview(atlas.FolderPath, relative);
				LokrLabApi.LokrLabApi.RequestRefresh();
				LokrLab.Lab.SetStatus("Music: " + EncounterMusicRules.Label(relative) + ".");
			}, new[]
			{
				new UiFileBrowserPlace("This atlas", atlas.FolderPath),
				new UiFileBrowserPlace("Music", musicDir),
				new UiFileBrowserPlace("LokrLab", EncounterLabPaths.SuiteRoot)
			});
		}

		private static void DrawBoundsFields(UiStack section, AtlasFileModel file, UiTheme theme)
		{
			section.Add(UiLabel.Create(section.ContentTransform, "Camera bounds", theme, 13).FixedHeight(20f));
			DrawFloatField(section, "Min X", file.MinX, theme, "atlas.bounds.MinX", value =>
			{
				file.MinX = value;
				AtlasMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AtlasSetupViewport.Refresh();
			});
			DrawFloatField(section, "Min Y", file.MinY, theme, "atlas.bounds.MinY", value =>
			{
				file.MinY = value;
				AtlasMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AtlasSetupViewport.Refresh();
			});
			DrawFloatField(section, "Max X", file.MaxX, theme, "atlas.bounds.MaxX", value =>
			{
				file.MaxX = value;
				AtlasMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AtlasSetupViewport.Refresh();
			});
			DrawFloatField(section, "Max Y", file.MaxY, theme, "atlas.bounds.MaxY", value =>
			{
				file.MaxY = value;
				AtlasMapRules.NormalizeBounds(file);
				LabSaveUx.MarkDirty();
				AtlasSetupViewport.Refresh();
			});
		}

		/// <summary>Adventures folder: count and a hint. Place is done on the Setup board, not here.</summary>
		internal static void DrawNodesFolder(LabNode node, ProjectSession session, Transform contentParent)
		{
			AtlasSession atlas = session as AtlasSession;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, "Adventures", theme, theme.TitleFontSize).FixedHeight(26f));
			int count = atlas != null && atlas.File != null ? atlas.File.NodeCount : 0;
			section.Add(UiLabel.Create(section.ContentTransform,
				count + " adventure" + (count == 1 ? "" : "s") + ". Switch to Place on the Setup board and click to add one.",
				theme, 12, TextAnchor.UpperLeft).FixedHeight(36f));
		}

		/// <summary>One Adventure Node row: editable node id, position, brief/map sprites, AdventureId, loc-backed brief title/description, and required-node dropdown.</summary>
		internal static void DrawNode(LabNode node, ProjectSession session, Transform contentParent)
		{
			AtlasAdventureNodeModel row = node != null ? node.Payload as AtlasAdventureNodeModel : null;
			AtlasSession atlas = session as AtlasSession;
			UiTheme theme = UiTheme.Default;
			UiStack section = UiStack.Vertical(contentParent, theme, spacing: 6f, padding: 0f);
			section.Add(UiLabel.Create(section.ContentTransform, row != null ? row.NodeId : "Adventure",
				theme, theme.TitleFontSize).FixedHeight(26f));
			if (row == null || atlas == null)
			{
				return;
			}

			section.Add(UiLabel.Create(section.ContentTransform, "Node id", theme, 13).FixedHeight(20f));
			UiTextField idField = UiTextField.Create(section.ContentTransform, row.NodeId ?? string.Empty, theme);
			section.Add(idField.FixedHeight(28f));
			LabHoverInfo.Bind(idField.GameObject, "atlas.node.NodeId");
			idField.OnEndEdit(value =>
			{
				string previousId = row.NodeId;
				if (!AtlasMapRules.TryRenameNode(atlas.File, row, value))
				{
					return;
				}

				AtlasBackground.RelocateNodeArt(atlas, previousId, row.NodeId);
				AtlasBriefRules.RekeyBriefs(
					atlas.File.Localizations, row.AdventureId, previousId, row.AdventureId, row.NodeId);
				LabSaveUx.MarkDirty();
				LokrLabApi.LokrLabApi.RequestRefresh();
				if (LokrLabApi.LokrLabApi.Host != null && LokrLabApi.LokrLabApi.Host.SelectNodeById != null)
				{
					LokrLabApi.LokrLabApi.Host.SelectNodeById("atlas-node:" + atlas.Id + ":" + row.NodeId);
				}

				AtlasSetupViewport.Refresh();
			});

			section.Add(UiLabel.Create(section.ContentTransform,
				"Position (" + row.X.ToString("0.##", CultureInfo.InvariantCulture) + ", "
					+ row.Y.ToString("0.##", CultureInfo.InvariantCulture) + "). Drag it on the Setup board to move.",
				theme, 12, TextAnchor.UpperLeft).FixedHeight(28f));

			DrawPngField(section, theme,
				"Brief sprite (adventure details popup)",
				row.Sprite,
				"atlas.node.SpriteBrowse",
				"atlas.node.SpriteClear",
				() => AtlasBackground.PickNodeSprite(atlas, row),
				() => AtlasBackground.ClearNodeSprite(atlas, row));
			DrawPngField(section, theme,
				"Map sprite (unlocked, not beaten)",
				row.MapSprite,
				"atlas.node.MapSpriteBrowse",
				"atlas.node.MapSpriteClear",
				() => AtlasBackground.PickNodeMapSprite(atlas, row),
				() => AtlasBackground.ClearNodeMapSprite(atlas, row));
			DrawPngField(section, theme,
				"Map sprite (locked)",
				row.MapSpriteLocked,
				"atlas.node.MapSpriteLockedBrowse",
				"atlas.node.MapSpriteLockedClear",
				() => AtlasBackground.PickNodeMapSpriteLocked(atlas, row),
				() => AtlasBackground.ClearNodeMapSpriteLocked(atlas, row));
			DrawPngField(section, theme,
				"Map sprite (unlocked, beaten)",
				row.MapSpriteBeaten,
				"atlas.node.MapSpriteBeatenBrowse",
				"atlas.node.MapSpriteBeatenClear",
				() => AtlasBackground.PickNodeMapSpriteBeaten(atlas, row),
				() => AtlasBackground.ClearNodeMapSpriteBeaten(atlas, row));
			DrawPngField(section, theme,
				"Save-slot sprite (main menu)",
				row.SlotSprite,
				"atlas.node.SlotSpriteBrowse",
				"atlas.node.SlotSpriteClear",
				() => AtlasBackground.PickNodeSlotSprite(atlas, row),
				() => AtlasBackground.ClearNodeSlotSprite(atlas, row));

			List<string> adventureIds = new List<string> { string.Empty };
			foreach (AdventureCampaignRegistry.Entry entry in AdventureCampaignRegistry.ScanAll())
			{
				adventureIds.Add(entry.Id);
			}

			string[] ids = adventureIds.ToArray();
			string[] labels = new string[ids.Length];
			labels[0] = "(none -- placeholder)";
			for (int i = 1; i < ids.Length; i++)
			{
				labels[i] = ids[i];
			}

			DrawIdDropdown(section, "Adventure (hot-swappable)", "atlas.node.AdventureId", ids, labels,
				row.AdventureId ?? string.Empty, theme, value =>
				{
					string next = value ?? string.Empty;
					AtlasBriefRules.RekeyBriefs(
						atlas.File.Localizations, row.AdventureId, row.NodeId, next, row.NodeId);
					row.AdventureId = next;
					LabSaveUx.MarkDirty();
					LokrLabApi.LokrLabApi.RequestRefresh();
					AtlasSetupViewport.Refresh();
				});

			DrawBriefTitleField(section, atlas, row, theme);
			DrawBriefDescriptionField(section, atlas, row, theme);

			DrawRequiredNodeField(section, atlas, row, theme);

			section.Add(UiButton.Create(section.ContentTransform, "Remove", () =>
			{
				if (atlas.File == null || atlas.File.Nodes == null)
				{
					return;
				}

				AtlasBackground.ClearAllNodeSprites(atlas, row);
				AtlasBriefRules.ClearBriefsIfUnused(atlas.File, row);
				atlas.File.Nodes.Remove(row);
				LabSaveUx.MarkDirty();
				FocusNodesFolder(atlas);
				LokrLabApi.LokrLabApi.RequestRefresh();
				AtlasSetupViewport.Refresh();
			}, theme, primary: false).FixedHeight(28f));
		}

		/// <summary>
		/// Adventure-brief Title with a locale chip. English is
		/// <see cref="AtlasAdventureNodeModel.BriefTitle"/>; every other locale lives in this
		/// atlas project's own <c>localizations/&lt;suffix&gt;.txt</c>.
		/// </summary>
		/// <remarks>
		/// Marks the session dirty directly (<see cref="LabSaveUx.MarkDirty"/>) rather than calling
		/// <c>LokrLabApi.RequestRefresh()</c> -- a commit that rebuilds this card mid-
		/// <see cref="UiTextField.WithVariants"/> swap would leave that swap's trailing
		/// <c>SetLabel</c>/<c>SetText</c> calls touching an already-destroyed GameObject. The field
		/// does not feed any other displayed label here, so skipping the immediate rebuild costs nothing.
		/// </remarks>
		private static void DrawBriefTitleField(
			UiStack section,
			AtlasSession atlas,
			AtlasAdventureNodeModel row,
			UiTheme theme)
		{
			if (atlas?.File == null || row == null)
			{
				return;
			}

			section.Add(UiLabel.Create(section.ContentTransform, "Brief Title (adventure details popup):", theme, 13).FixedHeight(20f));
			UiTextField titleField = UiTextField.Create(
				section.ContentTransform, row.BriefTitle ?? string.Empty, theme);
			section.Add(titleField.FixedHeight(28f));
			LabHoverInfo.Bind(titleField.GameObject, "atlas.node.BriefTitle");
			titleField.WithVariants(LabLocFiles.AllSuffixes, LabLocFiles.CurrentDefault,
				suffix => LoadBriefTitle(atlas.File, row, suffix),
				(suffix, text) => CommitBriefTitle(atlas.File, row, suffix, text));
			titleField.OnEndEdit(value =>
				CommitBriefTitle(atlas.File, row, titleField.CurrentVariant, value));
		}

		/// <summary>Reads this node's brief title for the given locale suffix.</summary>
		private static string LoadBriefTitle(AtlasFileModel file, AtlasAdventureNodeModel row, string suffix)
		{
			if (row == null)
			{
				return string.Empty;
			}

			if (string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal))
			{
				return row.BriefTitle ?? string.Empty;
			}

			return LabLocFiles.GetLocalizedValue(file?.Localizations, suffix, AtlasBriefRules.TitleLocKey(row));
		}

		/// <summary>Writes this node's brief title for the given locale suffix and marks the atlas dirty.</summary>
		private static void CommitBriefTitle(AtlasFileModel file, AtlasAdventureNodeModel row, string suffix, string text)
		{
			if (file == null || row == null)
			{
				return;
			}

			if (string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal))
			{
				row.BriefTitle = text ?? string.Empty;
			}
			else
			{
				LabLocFiles.SetLocalizedValue(file.Localizations, suffix, AtlasBriefRules.TitleLocKey(row), text);
			}

			LabSaveUx.MarkDirty();
		}

		/// <summary>
		/// Adventure-brief Description with a locale chip. English is
		/// <see cref="AtlasAdventureNodeModel.BriefDescription"/>; every other locale lives in this
		/// atlas project's own <c>localizations/&lt;suffix&gt;.txt</c>.
		/// </summary>
		/// <remarks>
		/// Marks the session dirty directly (<see cref="LabSaveUx.MarkDirty"/>) rather than calling
		/// <c>LokrLabApi.RequestRefresh()</c> -- a commit that rebuilds this card mid-
		/// <see cref="UiTextField.WithVariants"/> swap would leave that swap's trailing
		/// <c>SetLabel</c>/<c>SetText</c> calls touching an already-destroyed GameObject. The field
		/// does not feed any other displayed label here, so skipping the immediate rebuild costs nothing.
		/// </remarks>
		private static void DrawBriefDescriptionField(
			UiStack section,
			AtlasSession atlas,
			AtlasAdventureNodeModel row,
			UiTheme theme)
		{
			if (atlas?.File == null || row == null)
			{
				return;
			}

			section.Add(UiLabel.Create(section.ContentTransform, "Brief Description (adventure details popup):", theme, 13).FixedHeight(20f));
			UiTextField descriptionField = UiTextField.Create(
				section.ContentTransform, row.BriefDescription ?? string.Empty, theme, multiline: true);
			section.Add(descriptionField.FixedHeight(56f));
			LabHoverInfo.Bind(descriptionField.GameObject, "atlas.node.BriefDescription");
			descriptionField.WithVariants(LabLocFiles.AllSuffixes, LabLocFiles.CurrentDefault,
				suffix => LoadBriefDescription(atlas.File, row, suffix),
				(suffix, text) => CommitBriefDescription(atlas.File, row, suffix, text));
			descriptionField.OnEndEdit(value =>
				CommitBriefDescription(atlas.File, row, descriptionField.CurrentVariant, value));
		}

		/// <summary>Reads this node's brief description for the given locale suffix.</summary>
		private static string LoadBriefDescription(AtlasFileModel file, AtlasAdventureNodeModel row, string suffix)
		{
			if (row == null)
			{
				return string.Empty;
			}

			if (string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal))
			{
				return row.BriefDescription ?? string.Empty;
			}

			return LabLocFiles.GetLocalizedValue(file?.Localizations, suffix, AtlasBriefRules.DescriptionLocKey(row));
		}

		/// <summary>Writes this node's brief description for the given locale suffix and marks the atlas dirty.</summary>
		private static void CommitBriefDescription(AtlasFileModel file, AtlasAdventureNodeModel row, string suffix, string text)
		{
			if (file == null || row == null)
			{
				return;
			}

			if (string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal))
			{
				row.BriefDescription = text ?? string.Empty;
			}
			else
			{
				LabLocFiles.SetLocalizedValue(file.Localizations, suffix, AtlasBriefRules.DescriptionLocKey(row), text);
			}

			LabSaveUx.MarkDirty();
		}

		/// <summary>Browse/Clear row for a node PNG field (brief popup or atlas-map polaroid).</summary>
		private static void DrawPngField(
			UiStack section,
			UiTheme theme,
			string label,
			string fileName,
			string browseHoverKey,
			string clearHoverKey,
			UnityEngine.Events.UnityAction browse,
			UnityEngine.Events.UnityAction clear)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			section.Add(UiLabel.Create(section.ContentTransform,
				!string.IsNullOrEmpty(fileName) ? fileName : "No custom PNG.",
				theme, 12).FixedHeight(20f));
			UiStack rowStack = UiStack.Horizontal(section.ContentTransform, theme, spacing: 4f, padding: 0f);
			section.Add(rowStack.FixedHeight(28f));
			UiButton browseButton = UiButton.Create(rowStack.ContentTransform, "Browse PNG", browse, theme, primary: false);
			rowStack.Add(browseButton.Grow());
			LabHoverInfo.Bind(browseButton.GameObject, browseHoverKey);
			if (!string.IsNullOrEmpty(fileName))
			{
				UiButton clearButton = UiButton.Create(rowStack.ContentTransform, "Clear", clear, theme, primary: false);
				rowStack.Add(clearButton.FixedWidth(80f));
				LabHoverInfo.Bind(clearButton.GameObject, clearHoverKey);
			}
		}

		/// <summary>
		/// Per-node <see cref="AtlasAdventureNodeModel.RequiredNodeId"/> editor -- atlas-creator.md
		/// Phase 1. One dropdown: none, or the single other node that unlocks this one.
		/// </summary>
		private static void DrawRequiredNodeField(UiStack section, AtlasSession atlas, AtlasAdventureNodeModel row, UiTheme theme)
		{
			List<AtlasAdventureNodeModel> choices = CollectRequiredNodeChoices(atlas, row.NodeId);
			List<string> ids = new List<string> { string.Empty };
			List<string> labels = new List<string> { "(none -- always unlocked)" };
			for (int i = 0; i < choices.Count; i++)
			{
				ids.Add(choices[i].NodeId);
				labels.Add(FormatNodeChoice(choices[i]));
			}

			if (!string.IsNullOrEmpty(row.RequiredNodeId) && !ids.Contains(row.RequiredNodeId))
			{
				ids.Add(row.RequiredNodeId);
				labels.Add(row.RequiredNodeId + " (missing)");
			}

			DrawIdDropdown(section, "Required node (beat this atlas node to unlock this one)",
				"atlas.node.RequiredNodeId", ids.ToArray(), labels.ToArray(),
				row.RequiredNodeId ?? string.Empty, theme, value =>
				{
					row.RequiredNodeId = value ?? string.Empty;
					LabSaveUx.MarkDirty();
				});
		}

		private static string FormatNodeChoice(AtlasAdventureNodeModel node)
		{
			if (node == null || string.IsNullOrEmpty(node.NodeId))
			{
				return string.Empty;
			}

			return string.IsNullOrEmpty(node.AdventureId)
				? node.NodeId + " (empty)"
				: node.NodeId + " (" + node.AdventureId + ")";
		}

		private static List<AtlasAdventureNodeModel> CollectRequiredNodeChoices(AtlasSession atlas, string exceptNodeId)
		{
			List<AtlasAdventureNodeModel> result = new List<AtlasAdventureNodeModel>();
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			if (!string.IsNullOrEmpty(exceptNodeId))
			{
				seen.Add(exceptNodeId);
			}

			void Add(AtlasAdventureNodeModel node)
			{
				if (node == null || string.IsNullOrEmpty(node.NodeId) || !seen.Add(node.NodeId))
				{
					return;
				}

				result.Add(node);
			}

			if (atlas?.File?.Nodes != null)
			{
				foreach (AtlasAdventureNodeModel node in atlas.File.Nodes)
				{
					Add(node);
				}
			}

			string atlasId = atlas?.File != null && atlas.File.Mode == AtlasMode.Extension
				? atlas.File.TargetAtlasId
				: atlas != null ? atlas.Id : null;
			foreach (AtlasCampaignRegistry.ResolvedNode resolved in AtlasCampaignRegistry.ResolveNodes(atlasId, out List<string> _, atlas != null ? atlas.FolderPath : null))
			{
				Add(resolved.Node);
			}

			return result;
		}

		private static void DrawIdDropdown(
			UiStack section,
			string label,
			string hoverKey,
			string[] ids,
			string[] labels,
			string current,
			UiTheme theme,
			System.Action<string> apply)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			if (ids == null || ids.Length == 0)
			{
				return;
			}

			if (labels == null || labels.Length != ids.Length)
			{
				labels = ids;
			}

			UiDropdown field = UiDropdown.Create(section.ContentTransform, labels, theme);
			field.SetValueSilently(IndexOfId(ids, current));
			field.OnValueChanged(index =>
			{
				if (index < 0 || index >= ids.Length)
				{
					return;
				}

				apply(ids[index] ?? string.Empty);
			});
			section.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}

		private static int IndexOfId(string[] ids, string current)
		{
			string value = current ?? string.Empty;
			for (int i = 0; i < ids.Length; i++)
			{
				if (string.Equals(ids[i] ?? string.Empty, value, System.StringComparison.Ordinal))
				{
					return i;
				}
			}

			return 0;
		}

		private static void DrawIntField(
			UiStack section, string label, int current, UiTheme theme, string hoverKey, System.Action<int> apply)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(section.ContentTransform, current.ToString(CultureInfo.InvariantCulture), theme);
			section.Add(field.FixedHeight(28f));
			field.OnEndEdit(value =>
			{
				if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
				{
					return;
				}

				apply(parsed);
			});
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}

		private static void DrawFloatField(
			UiStack section, string label, float current, UiTheme theme, string hoverKey, System.Action<float> apply)
		{
			section.Add(UiLabel.Create(section.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(section.ContentTransform, current.ToString("0.###", CultureInfo.InvariantCulture), theme);
			section.Add(field.FixedHeight(28f));
			field.OnEndEdit(value =>
			{
				if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
				{
					return;
				}

				apply(parsed);
			});
			LabHoverInfo.Bind(field.GameObject, hoverKey);
		}
	}
}
