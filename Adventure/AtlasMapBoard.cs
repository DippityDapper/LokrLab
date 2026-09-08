using System;
using System.Collections.Generic;
using LokrLab.Shell;
using SimpleUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Setup-board pointer surface for an Atlas project: place, select, drag, pan, zoom (atlas-creator.md
	/// Phase 3). Forked from <see cref="AdventureMapBoard"/> but simplified -- no roads/Connect tool,
	/// since Adventure Nodes have no connectivity graph (atlas-creator.md's own Phase 1j/1k research:
	/// polaroids are independent clickable objects, closer to flat prop placement).
	/// </summary>
	internal sealed class AtlasMapBoard : MonoBehaviour,
		IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
	{
		private const float ZoomStep = 1.15f;

		private RectTransform boardRect;
		private AtlasFileModel file;
		private AtlasMapTool tool;
		private string selectedId;
		private string dragNodeId;
		private bool draggingNode;
		private bool panning;
		private Vector2 lastScreen;
		private float zoom = 1f;
		private float panX;
		private float panY;
		private bool framed;
		private Sprite backdrop;
		private string sourceFolder;
		private List<AtlasCampaignRegistry.ResolvedNode> referenceNodes;
		private float minX;
		private float minY;
		private float maxX;
		private float maxY;
		private Action changed;

		/// <summary>Last selected node id on this board.</summary>
		internal string SelectedId => selectedId;

		/// <summary>
		/// Rebuilds node widgets from <paramref name="session"/> without resetting the view, unless
		/// <paramref name="reframe"/> is set (background pick). Frames this project's own bounds in
		/// Owner mode, or the resolved <c>TargetAtlasId</c>'s bounds (read-only reference) in
		/// Extension mode -- <see cref="AtlasCampaignRegistry.TryResolveBounds"/>.
		/// </summary>
		internal void Bind(AtlasSession session, AtlasMapTool nextTool, string nextSelected, Action onChanged, bool reframe = false)
		{
			AtlasFileModel nextFile = session != null ? session.File : null;
			bool newFile = file != nextFile;
			file = nextFile;
			tool = nextTool;
			selectedId = nextSelected;
			changed = onChanged;
			sourceFolder = session != null ? session.FolderPath : null;
			if (boardRect == null)
			{
				boardRect = (RectTransform)transform;
			}

			ResolveFraming(session);
			if (newFile || !framed || reframe)
			{
				FrameBounds();
			}

			Rebuild();
		}

		private void ResolveFraming(AtlasSession session)
		{
			backdrop = null;
			referenceNodes = null;
			if (file == null)
			{
				minX = AtlasMapRules.DefaultMinX;
				minY = AtlasMapRules.DefaultMinY;
				maxX = AtlasMapRules.DefaultMaxX;
				maxY = AtlasMapRules.DefaultMaxY;
				return;
			}

			if (file.Mode == AtlasMode.Extension)
			{
				if (!AtlasCampaignRegistry.TryResolveBounds(file.TargetAtlasId, out minX, out minY, out maxX, out maxY))
				{
					minX = AtlasMapRules.DefaultMinX;
					minY = AtlasMapRules.DefaultMinY;
					maxX = AtlasMapRules.DefaultMaxX;
					maxY = AtlasMapRules.DefaultMaxY;
				}

				referenceNodes = AtlasCampaignRegistry.ResolveNodes(file.TargetAtlasId, out List<string> _, session != null ? session.FolderPath : null);
			}
			else
			{
				AtlasMapRules.NormalizeBounds(file);
				minX = file.MinX;
				minY = file.MinY;
				maxX = file.MaxX;
				maxY = file.MaxY;
				backdrop = AtlasBackground.LoadBackground(session);
				referenceNodes = AtlasCampaignRegistry.ResolveNodes(session != null ? session.Id : null, out List<string> _, session != null ? session.FolderPath : null);
			}
		}

		/// <summary>Centers the resolved bounds in the hole at zoom 1.</summary>
		internal void FrameBounds()
		{
			zoom = 1f;
			panX = (minX + maxX) * 0.5f;
			panY = (minY + maxY) * 0.5f;
			framed = true;
		}

		/// <summary>Places a blank node, or selects one. Extension mode's reference ghosts are never hit-testable.</summary>
		public void OnPointerDown(PointerEventData eventData)
		{
			if (file == null || eventData == null || eventData.button != PointerEventData.InputButton.Left)
			{
				return;
			}

			if (!TryWorld(eventData.position, eventData.pressEventCamera, out float x, out float y))
			{
				return;
			}

			AtlasAdventureNodeModel hit = Hit(x, y);
			if (tool == AtlasMapTool.Place && hit == null)
			{
				AtlasAdventureNodeModel added = AtlasMapRules.AddNode(file, x, y);
				if (added != null)
				{
					Notify(added.NodeId);
				}

				return;
			}

			if (hit == null)
			{
				return;
			}

			Select(hit.NodeId);
		}

		/// <summary>Starts a node drag in Select, or a pan otherwise.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			if (file == null || eventData == null)
			{
				return;
			}

			lastScreen = eventData.position;
			if (eventData.button == PointerEventData.InputButton.Right
				|| eventData.button == PointerEventData.InputButton.Middle)
			{
				panning = true;
				return;
			}

			if (eventData.button != PointerEventData.InputButton.Left
				|| tool != AtlasMapTool.Select
				|| !TryWorld(eventData.position, eventData.pressEventCamera, out float x, out float y))
			{
				panning = true;
				return;
			}

			AtlasAdventureNodeModel hit = Hit(x, y);
			if (hit == null)
			{
				panning = true;
				return;
			}

			draggingNode = true;
			dragNodeId = hit.NodeId;
			selectedId = hit.NodeId;
		}

		/// <summary>Moves the dragged node, or pans the view.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (file == null || eventData == null)
			{
				return;
			}

			if (panning)
			{
				PanByScreen(eventData.position - lastScreen);
				lastScreen = eventData.position;
				Rebuild();
				return;
			}

			if (!draggingNode)
			{
				return;
			}

			AtlasAdventureNodeModel node = FindNode(dragNodeId);
			if (node == null || !TryWorld(eventData.position, eventData.pressEventCamera, out float x, out float y))
			{
				return;
			}

			node.X = x;
			node.Y = y;
			Rebuild();
		}

		/// <summary>Ends a node drag or pan and marks the project dirty when geometry moved.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			if (draggingNode)
			{
				draggingNode = false;
				dragNodeId = null;
				Notify(selectedId);
			}

			panning = false;
		}

		/// <summary>Zooms toward the cursor so the world point under the wheel stays put.</summary>
		public void OnScroll(PointerEventData eventData)
		{
			if (file == null || eventData == null || boardRect == null || Mathf.Approximately(eventData.scrollDelta.y, 0f))
			{
				return;
			}

			if (!TryWorld(eventData.position, eventData.pressEventCamera, out float worldX, out float worldY))
			{
				return;
			}

			float factor = eventData.scrollDelta.y > 0f ? ZoomStep : 1f / ZoomStep;
			zoom = AdventureMapRules.ClampZoom(zoom * factor);
			if (!TryLocal(eventData.position, eventData.pressEventCamera, out float lx, out float ly))
			{
				Rebuild();
				return;
			}

			Rect rect = boardRect.rect;
			float scale = CurrentScale();
			AdventureMapRules.ViewToWorld(lx, ly, rect.width, rect.height, panX, panY, scale, out float afterX, out float afterY);
			panX += worldX - afterX;
			panY += worldY - afterY;
			Rebuild();
		}

		private void Select(string nodeId)
		{
			selectedId = nodeId;
			changed?.Invoke();
			Rebuild();
		}

		private void Notify(string nodeId)
		{
			selectedId = nodeId;
			LabSaveUx.MarkDirty();
			changed?.Invoke();
			Rebuild();
		}

		private void Rebuild()
		{
			for (int i = transform.childCount - 1; i >= 0; i--)
			{
				Destroy(transform.GetChild(i).gameObject);
			}

			if (file == null || boardRect == null)
			{
				return;
			}

			UiTheme theme = UiTheme.Default;
			BuildBoundsFrame(theme);
			BuildBackdrop();
			if (referenceNodes != null)
			{
				foreach (AtlasCampaignRegistry.ResolvedNode reference in referenceNodes)
				{
					BuildNode(reference.Node, reference.SourceFolder, theme, isReference: true);
				}
			}

			if (file.Nodes != null)
			{
				foreach (AtlasAdventureNodeModel own in file.Nodes)
				{
					BuildNode(own, sourceFolder, theme, isReference: false);
				}
			}
		}

		private void BuildBoundsFrame(UiTheme theme)
		{
			float scale = CurrentScale();
			Rect rect = boardRect.rect;
			AdventureMapRules.WorldToView(minX, minY, rect.width, rect.height, panX, panY, scale, out float ax, out float ay);
			AdventureMapRules.WorldToView(maxX, maxY, rect.width, rect.height, panX, panY, scale, out float bx, out float by);
			DrawEdge(new Vector2(ax, ay), new Vector2(bx, ay), theme.SplitterColor);
			DrawEdge(new Vector2(bx, ay), new Vector2(bx, by), theme.SplitterColor);
			DrawEdge(new Vector2(bx, by), new Vector2(ax, by), theme.SplitterColor);
			DrawEdge(new Vector2(ax, by), new Vector2(ax, ay), theme.SplitterColor);
		}

		private void DrawEdge(Vector2 a, Vector2 b, Color color)
		{
			Vector2 delta = b - a;
			GameObject line = new GameObject("BoundsEdge", typeof(RectTransform), typeof(Image));
			line.transform.SetParent(transform, false);
			Image image = line.GetComponent<Image>();
			image.color = color;
			image.raycastTarget = false;
			RectTransform lineRect = line.GetComponent<RectTransform>();
			lineRect.anchorMin = Vector2.zero;
			lineRect.anchorMax = Vector2.zero;
			lineRect.pivot = new Vector2(0f, 0.5f);
			lineRect.anchoredPosition = a;
			lineRect.sizeDelta = new Vector2(Mathf.Max(delta.magnitude, 1f), 1.5f);
			float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
			lineRect.localEulerAngles = new Vector3(0f, 0f, angle);
		}

		private void BuildBackdrop()
		{
			if (backdrop == null)
			{
				return;
			}

			float boundsW = maxX - minX;
			float boundsH = maxY - minY;
			if (boundsW <= 0.0001f || boundsH <= 0.0001f)
			{
				return;
			}

			float scale = CurrentScale();
			Rect rect = boardRect.rect;
			float cx = (minX + maxX) * 0.5f;
			float cy = (minY + maxY) * 0.5f;
			AdventureMapRules.WorldToView(cx, cy, rect.width, rect.height, panX, panY, scale, out float lx, out float ly);
			GameObject imageObject = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
			imageObject.transform.SetParent(transform, false);
			imageObject.transform.SetAsFirstSibling();
			Image image = imageObject.GetComponent<Image>();
			image.sprite = backdrop;
			image.color = Color.white;
			image.preserveAspect = true;
			image.raycastTarget = false;
			RectTransform imageRect = imageObject.GetComponent<RectTransform>();
			imageRect.anchorMin = Vector2.zero;
			imageRect.anchorMax = Vector2.zero;
			imageRect.pivot = new Vector2(0.5f, 0.5f);
			imageRect.anchoredPosition = new Vector2(lx, ly);
			imageRect.sizeDelta = new Vector2(boundsW * scale, boundsH * scale);
		}

		private void BuildNode(AtlasAdventureNodeModel node, string nodeFolder, UiTheme theme, bool isReference)
		{
			if (node == null || string.IsNullOrEmpty(node.NodeId))
			{
				return;
			}

			float scale = CurrentScale();
			Rect rect = boardRect.rect;
			AdventureMapRules.WorldToView(node.X, node.Y, rect.width, rect.height, panX, panY, scale, out float lx, out float ly);
			bool selected = !isReference && string.Equals(node.NodeId, selectedId, StringComparison.Ordinal);
			Sprite sprite = AtlasBackground.LoadNodeMapSprite(nodeFolder, node);
			GameObject marker = new GameObject((isReference ? "Ref_" : "Node_") + node.NodeId, typeof(RectTransform), typeof(Image));
			marker.transform.SetParent(transform, false);
			Image image = marker.GetComponent<Image>();
			image.sprite = sprite;
			image.preserveAspect = true;
			image.raycastTarget = false;
			Color baseColor = sprite == null ? theme.ButtonColor : Color.white;
			if (selected)
			{
				baseColor = theme.AccentColor;
			}
			else if (isReference)
			{
				baseColor.a *= 0.45f;
			}
			else if (string.IsNullOrEmpty(node.AdventureId))
			{
				baseColor.a *= 0.6f;
			}

			image.color = baseColor;
			RectTransform markerRect = marker.GetComponent<RectTransform>();
			markerRect.anchorMin = Vector2.zero;
			markerRect.anchorMax = Vector2.zero;
			markerRect.pivot = new Vector2(0.5f, 0.5f);
			markerRect.anchoredPosition = new Vector2(lx, ly);
			markerRect.sizeDelta = new Vector2(AtlasMapRules.NodeWorldWidth * scale, AtlasMapRules.NodeWorldHeight * scale);

			GameObject label = new GameObject("Label", typeof(RectTransform), typeof(Text));
			label.transform.SetParent(marker.transform, false);
			Text text = label.GetComponent<Text>();
			text.font = theme.Font;
			text.fontSize = 10;
			text.alignment = TextAnchor.UpperCenter;
			text.color = selected ? theme.AccentColor : theme.LabelColor;
			text.text = string.IsNullOrEmpty(node.AdventureId) ? node.NodeId : node.AdventureId;
			text.raycastTarget = false;
			RectTransform labelRect = label.GetComponent<RectTransform>();
			labelRect.anchorMin = new Vector2(0.5f, 0f);
			labelRect.anchorMax = new Vector2(0.5f, 0f);
			labelRect.pivot = new Vector2(0.5f, 1f);
			labelRect.anchoredPosition = new Vector2(0f, -2f);
			labelRect.sizeDelta = new Vector2(140f, 14f);
		}

		private AtlasAdventureNodeModel Hit(float worldX, float worldY)
		{
			float radius = AdventureMapRules.NodeHitRadiusFor(AtlasMapRules.NodeWorldWidth, AtlasMapRules.NodeWorldHeight);
			return AtlasMapRules.HitNode(file, worldX, worldY, radius);
		}

		private AtlasAdventureNodeModel FindNode(string nodeId)
		{
			if (file == null || file.Nodes == null || string.IsNullOrEmpty(nodeId))
			{
				return null;
			}

			foreach (AtlasAdventureNodeModel node in file.Nodes)
			{
				if (node != null && string.Equals(node.NodeId, nodeId, StringComparison.Ordinal))
				{
					return node;
				}
			}

			return null;
		}

		private void PanByScreen(Vector2 delta)
		{
			float scale = CurrentScale();
			if (scale <= 0.0001f)
			{
				return;
			}

			panX -= delta.x / scale;
			panY -= delta.y / scale;
		}

		private float CurrentScale()
		{
			if (boardRect == null)
			{
				return 1f;
			}

			Rect rect = boardRect.rect;
			return AdventureMapRules.ViewScale(rect.width, rect.height, maxX - minX, maxY - minY, zoom);
		}

		private bool TryWorld(Vector2 screen, Camera cam, out float worldX, out float worldY)
		{
			worldX = 0f;
			worldY = 0f;
			if (!TryLocal(screen, cam, out float lx, out float ly))
			{
				return false;
			}

			Rect rect = boardRect.rect;
			AdventureMapRules.ViewToWorld(lx, ly, rect.width, rect.height, panX, panY, CurrentScale(), out worldX, out worldY);
			return true;
		}

		private bool TryLocal(Vector2 screen, Camera cam, out float localX, out float localY)
		{
			localX = 0f;
			localY = 0f;
			if (boardRect == null)
			{
				return false;
			}

			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, screen, cam, out Vector2 local))
			{
				return false;
			}

			Rect rect = boardRect.rect;
			if (rect.width <= 0f || rect.height <= 0f)
			{
				return false;
			}

			localX = local.x - rect.xMin;
			localY = local.y - rect.yMin;
			return true;
		}
	}
}
