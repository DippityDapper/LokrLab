using LokrLab.Shell;
using LokrLabApi;
using SimpleUI;
using UnityEngine;
using UnityEngine.UI;

namespace LokrLab.Adventure
{
	/// <summary>Setup workspace: Adventure Node board (Select / Place, pan/zoom) for an Atlas project (atlas-creator.md Phase 3).</summary>
	internal static class AtlasSetupViewport
	{
		/// <summary>Workspace tab name.</summary>
		internal const string WorkspaceName = "Setup";

		private static UiStack host;
		private static UiLabel hintLabel;
		private static UiButton selectButton;
		private static UiButton placeButton;
		private static AtlasMapBoard board;
		private static AtlasMapTool tool = AtlasMapTool.Select;
		private static string selectedNodeId = string.Empty;

		/// <summary>Builds the Setup toolbar and board into the shell viewport.</summary>
		internal static GameObject Build(Transform parent)
		{
			host = UiStack.Vertical(parent, UiTheme.Default, spacing: 6f, padding: 8f);
			Stretch(host);
			ClearImage(host.GameObject);

			UiStack tools = UiStack.Horizontal(host.ContentTransform, UiTheme.Default, spacing: 4f, padding: 0f);
			host.Add(tools.FixedHeight(28f));
			selectButton = UiButton.Create(tools.ContentTransform, "Select", () => SetTool(AtlasMapTool.Select), primary: true);
			tools.Add(selectButton.FixedWidth(80f));
			LabHoverInfo.Bind(selectButton.GameObject, "atlas.setup.Select");
			placeButton = UiButton.Create(tools.ContentTransform, "Place Node", () => SetTool(AtlasMapTool.Place), primary: false);
			tools.Add(placeButton.FixedWidth(100f));
			LabHoverInfo.Bind(placeButton.GameObject, "atlas.setup.Place");

			hintLabel = UiLabel.Create(host.ContentTransform, HintText(), UiTheme.Default, 12);
			host.Add(hintLabel.FixedHeight(20f));

			UiPanel hole = UiPanel.Create(host.ContentTransform, UiTheme.Default);
			hole.Name("AtlasSetupBoard");
			Image holeImage = hole.GameObject.GetComponent<Image>();
			if (holeImage != null)
			{
				holeImage.sprite = null;
				holeImage.color = UiTheme.Default.TabBackground;
				holeImage.raycastTarget = true;
				holeImage.preserveAspect = true;
			}

			if (hole.GameObject.GetComponent<RectMask2D>() == null)
			{
				hole.GameObject.AddComponent<RectMask2D>();
			}

			LayoutElement holeLayout = hole.GameObject.GetComponent<LayoutElement>();
			if (holeLayout == null)
			{
				holeLayout = hole.GameObject.AddComponent<LayoutElement>();
			}

			holeLayout.minHeight = 64f;
			host.Add(hole.Grow());
			board = hole.GameObject.AddComponent<AtlasMapBoard>();
			ReleaseFit(host);
			return host.GameObject;
		}

		/// <summary>Rebinds the board to the open atlas.</summary>
		internal static void OnActivated()
		{
			Refresh();
		}

		/// <summary>Drops toolbar references when leaving Setup.</summary>
		internal static void OnDeactivated()
		{
			host = null;
			hintLabel = null;
			selectButton = null;
			placeButton = null;
			board = null;
			tool = AtlasMapTool.Select;
		}

		/// <summary>Rebuilds hint, tool chrome, and board widgets without destroying the hole.</summary>
		internal static void Refresh()
		{
			Refresh(reframe: false);
		}

		/// <summary>
		/// Rebuilds the Setup board. <paramref name="reframe"/> recenters zoom 1 on the current
		/// camera box -- used after a background pick so the PNG is not left letterboxed inside the
		/// previous default bounds.
		/// </summary>
		internal static void Refresh(bool reframe)
		{
			RefreshToolButtons();
			if (hintLabel != null)
			{
				hintLabel.SetText(HintText());
			}

			AtlasSession atlas = LokrLabApi.LokrLabApi.CurrentSession as AtlasSession;
			ClearHoleSprite();
			if (board != null)
			{
				board.Bind(atlas, tool, selectedNodeId, OnBoardChanged, reframe);
			}
		}

		private static void ClearHoleSprite()
		{
			if (board == null)
			{
				return;
			}

			Image image = board.GetComponent<Image>();
			if (image == null)
			{
				return;
			}

			image.sprite = null;
			image.color = UiTheme.Default.TabBackground;
			image.preserveAspect = true;
			image.raycastTarget = true;
		}

		private static void OnBoardChanged()
		{
			if (board != null && !string.IsNullOrEmpty(board.SelectedId))
			{
				selectedNodeId = board.SelectedId;
			}

			LokrLabApi.LokrLabApi.RequestRefresh();
			FocusNode(selectedNodeId);
			Refresh();
		}

		private static void SetTool(AtlasMapTool next)
		{
			tool = next;
			Refresh();
		}

		private static void RefreshToolButtons()
		{
			SetButtonState(selectButton, tool == AtlasMapTool.Select);
			SetButtonState(placeButton, tool == AtlasMapTool.Place);
		}

		private static void SetButtonState(UiButton button, bool active)
		{
			if (button == null)
			{
				return;
			}

			Image image = button.GameObject.GetComponent<Image>();
			if (image != null)
			{
				image.color = active ? UiTheme.Default.AccentColor : UiTheme.Default.RowButtonColor;
			}
		}

		private static string HintText()
		{
			AtlasSession atlas = LokrLabApi.LokrLabApi.CurrentSession as AtlasSession;
			if (atlas == null || atlas.File == null)
			{
				return "Open an Atlas project to edit its layout.";
			}

			string modeHint = atlas.File.Mode == AtlasMode.Extension
				? " Dimmed nodes are the target atlas's own layout (read-only reference)."
				: " Dimmed nodes are contributed by other mods' Extension atlases (read-only reference).";

			if (tool == AtlasMapTool.Place)
			{
				return "Click empty board to place a blank node, then set its sprite and adventure in the inspector." + modeHint;
			}

			return "Click a node to select it. Drag to move. Scroll to zoom; right-drag or middle-drag to pan." + modeHint;
		}

		private static void FocusNode(string nodeId)
		{
			AtlasSession atlas = LokrLabApi.LokrLabApi.CurrentSession as AtlasSession;
			if (atlas == null || string.IsNullOrEmpty(nodeId) || LokrLabApi.LokrLabApi.Host == null
				|| LokrLabApi.LokrLabApi.Host.SelectNodeById == null)
			{
				return;
			}

			LokrLabApi.LokrLabApi.Host.SelectNodeById("atlas-node:" + atlas.Id + ":" + nodeId);
		}

		private static void Stretch(UiStack stack)
		{
			RectTransform rect = stack.RectTransform;
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
		}

		private static void ClearImage(GameObject gameObject)
		{
			if (gameObject == null)
			{
				return;
			}

			Image image = gameObject.GetComponent<Image>();
			if (image != null)
			{
				image.color = Color.clear;
				image.raycastTarget = false;
			}
		}

		private static void ReleaseFit(UiStack stack)
		{
			if (stack == null || stack.GameObject == null)
			{
				return;
			}

			ContentSizeFitter fitter = stack.GameObject.GetComponent<ContentSizeFitter>();
			if (fitter != null)
			{
				fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
				fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
			}
		}
	}
}
