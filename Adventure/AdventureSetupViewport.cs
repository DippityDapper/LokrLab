using LokrLab.Shell;
using LokrLabApi;
using SimpleUI;
using UnityEngine;
using UnityEngine.UI;

namespace LokrLab.Adventure
{
	/// <summary>Setup workspace: authored-map board (Select / Place / Connect, pan/zoom) or a v1 reused-prefab summary plus convert.</summary>
	internal static class AdventureSetupViewport
	{
		/// <summary>Workspace tab name.</summary>
		internal const string WorkspaceName = "Setup";

		private static UiStack host;
		private static UiLabel hintLabel;
		private static UiButton selectButton;
		private static UiButton placeButton;
		private static UiButton connectButton;
		private static AdventureMapBoard board;
		private static AdventureMapTool tool = AdventureMapTool.Select;
		private static string selectedNodeId = AdventureMapRules.StartNodeId;
		private static string connectFromId = string.Empty;

		/// <summary>Active Setup tool.</summary>
		internal static AdventureMapTool Tool => tool;

		/// <summary>Currently selected authored node id, or empty.</summary>
		internal static string SelectedNodeId => selectedNodeId ?? string.Empty;

		/// <summary>Builds the Setup toolbar and board into the shell viewport.</summary>
		internal static GameObject Build(Transform parent)
		{
			host = UiStack.Vertical(parent, UiTheme.Default, spacing: 6f, padding: 8f);
			Stretch(host);
			ClearImage(host.GameObject);

			UiStack tools = UiStack.Horizontal(host.ContentTransform, UiTheme.Default, spacing: 4f, padding: 0f);
			host.Add(tools.FixedHeight(28f));
			selectButton = UiButton.Create(tools.ContentTransform, "Select", () => SetTool(AdventureMapTool.Select), primary: true);
			tools.Add(selectButton.FixedWidth(80f));
			LabHoverInfo.Bind(selectButton.GameObject, "adventure.setup.Select");
			placeButton = UiButton.Create(tools.ContentTransform, "Place Node", () => SetTool(AdventureMapTool.Place), primary: false);
			tools.Add(placeButton.FixedWidth(100f));
			LabHoverInfo.Bind(placeButton.GameObject, "adventure.setup.Place");
			connectButton = UiButton.Create(tools.ContentTransform, "Connect", () => SetTool(AdventureMapTool.Connect), primary: false);
			tools.Add(connectButton.FixedWidth(90f));
			LabHoverInfo.Bind(connectButton.GameObject, "adventure.setup.Connect");

			hintLabel = UiLabel.Create(host.ContentTransform, HintText(), UiTheme.Default, 12);
			host.Add(hintLabel.FixedHeight(20f));

			UiPanel hole = UiPanel.Create(host.ContentTransform, UiTheme.Default);
			hole.Name("AdventureSetupBoard");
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
			board = hole.GameObject.AddComponent<AdventureMapBoard>();
			ReleaseFit(host);
			return host.GameObject;
		}

		/// <summary>Rebinds the board to the open adventure.</summary>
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
			connectButton = null;
			board = null;
			tool = AdventureMapTool.Select;
			connectFromId = string.Empty;
		}

		/// <summary>Selects <paramref name="nodeId"/> on the board and in the Node Tree.</summary>
		internal static void SelectNode(string nodeId)
		{
			selectedNodeId = nodeId ?? string.Empty;
			Refresh();
			FocusNode(selectedNodeId);
		}

		/// <summary>Rebuilds hint, tool chrome, and board widgets without destroying the hole.</summary>
		internal static void Refresh()
		{
			RefreshToolButtons();
			if (hintLabel != null)
			{
				hintLabel.SetText(HintText());
			}

			AdventureSession adventure = LokrLabApi.LokrLabApi.CurrentSession as AdventureSession;
			AdventureFileModel file = adventure != null ? adventure.File : null;
			ClearHoleSprite();
			if (board != null)
			{
				board.Bind(
					file,
					tool,
					selectedNodeId,
					connectFromId,
					AdventureBackground.Load(adventure),
					OnBoardChanged);
			}
		}

		/// <summary>Keeps the hole as a raycast fill so the PNG can sit in view space without being stretched.</summary>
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
			if (board != null)
			{
				if (!string.IsNullOrEmpty(board.SelectedId))
				{
					selectedNodeId = board.SelectedId;
				}

				connectFromId = board.ConnectFromId;
			}

			LokrLabApi.LokrLabApi.RequestRefresh();
			FocusNode(selectedNodeId);
			Refresh();
		}

		private static void SetTool(AdventureMapTool next)
		{
			if (tool != next)
			{
				connectFromId = string.Empty;
			}

			tool = next;
			Refresh();
		}

		private static void RefreshToolButtons()
		{
			AdventureSession adventure = LokrLabApi.LokrLabApi.CurrentSession as AdventureSession;
			bool authored = adventure != null && adventure.File != null && adventure.File.AuthoredMap;
			SetButtonState(selectButton, authored && tool == AdventureMapTool.Select);
			SetButtonState(placeButton, authored && tool == AdventureMapTool.Place);
			SetButtonState(connectButton, authored && tool == AdventureMapTool.Connect);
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
			AdventureSession adventure = LokrLabApi.LokrLabApi.CurrentSession as AdventureSession;
			if (adventure == null || adventure.File == null)
			{
				return "Open an Adventure project to edit its map.";
			}

			if (!adventure.File.AuthoredMap)
			{
				return "This project still uses a vanilla map prefab. Switch to an authored map from the Adventure inspector.";
			}

			if (tool == AdventureMapTool.Place)
			{
				return "Click empty board to place a node. Scroll to zoom; right-drag or middle-drag to pan.";
			}

			if (tool == AdventureMapTool.Connect)
			{
				return "Click two nodes to add or remove a road. Scroll to zoom; right-drag or middle-drag to pan.";
			}

			return "Click a node to select it, or a road to add a curve handle. Drag a node or handle to move it. Right-click a handle to remove it. Scroll to zoom; right-drag, middle-drag, or drag empty space to pan.";
		}

		private static void FocusNode(string nodeId)
		{
			AdventureSession adventure = LokrLabApi.LokrLabApi.CurrentSession as AdventureSession;
			if (adventure == null || string.IsNullOrEmpty(nodeId) || LokrLabApi.LokrLabApi.Host == null
				|| LokrLabApi.LokrLabApi.Host.SelectNodeById == null)
			{
				return;
			}

			LokrLabApi.LokrLabApi.Host.SelectNodeById("adventure-node:" + adventure.Id + ":" + nodeId);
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
