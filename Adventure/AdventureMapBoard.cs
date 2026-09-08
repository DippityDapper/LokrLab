using System;
using System.Collections.Generic;
using LokrLab.Shell;
using SimpleUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LokrLab.Adventure
{
	/// <summary>Setup-board pointer surface: place, select, drag, connect, curve handles, pan, zoom, and world-scale path-node markers.</summary>
	internal sealed class AdventureMapBoard : MonoBehaviour,
		IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
	{
		private const float ZoomStep = 1.15f;

		private RectTransform boardRect;
		private AdventureFileModel file;
		private AdventureMapTool tool;
		private string selectedId;
		private string connectFromId;
		private string dragNodeId;
		private AdventureRoadModel dragRoad;
		private int dragPointIndex = -1;
		private bool draggingNode;
		private bool draggingHandle;
		private bool panning;
		private bool ignoreNextPan;
		private Vector2 lastScreen;
		private float zoom = 1f;
		private float panX;
		private float panY;
		private bool framed;
		private Sprite backdrop;
		private Action changed;

		/// <summary>Last selected or connect-from node id on this board.</summary>
		internal string SelectedId => selectedId;

		/// <summary>First node of an in-progress Connect, or empty.</summary>
		internal string ConnectFromId => connectFromId ?? string.Empty;

		/// <summary>Current Setup zoom. 1 fits the authored bounds in the hole.</summary>
		internal float Zoom => zoom;

		/// <summary>World X at the hole center.</summary>
		internal float PanX => panX;

		/// <summary>World Y at the hole center.</summary>
		internal float PanY => panY;

		/// <summary>Rebuilds node and road widgets from <paramref name="nextFile"/> without resetting the view or Connect state.</summary>
		internal void Bind(
			AdventureFileModel nextFile,
			AdventureMapTool nextTool,
			string nextSelected,
			string nextConnectFrom,
			Sprite nextBackdrop,
			Action onChanged)
		{
			bool newFile = file != nextFile;
			file = nextFile;
			tool = nextTool;
			selectedId = nextSelected;
			connectFromId = nextTool == AdventureMapTool.Connect ? nextConnectFrom : null;
			backdrop = nextBackdrop;
			changed = onChanged;
			if (boardRect == null)
			{
				boardRect = (RectTransform)transform;
			}

			if (newFile || !framed)
			{
				FrameBounds();
			}

			Rebuild();
		}

		/// <summary>Centers the authored bounds in the hole at zoom 1.</summary>
		internal void FrameBounds()
		{
			if (file == null)
			{
				return;
			}

			AdventureMapRules.NormalizeBounds(file);
			zoom = 1f;
			panX = (file.MinX + file.MaxX) * 0.5f;
			panY = (file.MinY + file.MaxY) * 0.5f;
			framed = true;
		}

		/// <summary>Places a node, selects one in the Node Tree, inserts a curve handle, or toggles a road. Fires on down so a tiny mouse move cannot swallow Connect.</summary>
		public void OnPointerDown(PointerEventData eventData)
		{
			if (file == null || eventData == null)
			{
				return;
			}

			if (!TryWorld(eventData.position, eventData.pressEventCamera, out float x, out float y))
			{
				return;
			}

			if (eventData.button == PointerEventData.InputButton.Right)
			{
				if (AdventureRoadCurve.TryHitHandle(
						file, x, y, AdventureRoadCurve.HandleHitRadiusAt(CurrentScale()),
						out AdventureRoadModel handleRoad, out int handleIndex)
					&& AdventureRoadCurve.RemovePoint(handleRoad, handleIndex))
				{
					ignoreNextPan = true;
					ClearHandleDrag();
					Notify(selectedId);
				}

				return;
			}

			if (eventData.button != PointerEventData.InputButton.Left)
			{
				return;
			}

			if (tool == AdventureMapTool.Select
				&& AdventureRoadCurve.TryHitHandle(
					file, x, y, AdventureRoadCurve.HandleHitRadiusAt(CurrentScale()),
					out AdventureRoadModel hitRoad, out int hitIndex))
			{
				dragRoad = hitRoad;
				dragPointIndex = hitIndex;
				Rebuild();
				return;
			}

			AdventureNodeModel hit = Hit(x, y);
			if (tool == AdventureMapTool.Place && hit == null)
			{
				ClearHandleDrag();
				AdventureNodeModel added = AdventureMapRules.AddNode(file, x, y);
				if (added != null)
				{
					Notify(added.NodeId);
				}

				return;
			}

			if (hit == null)
			{
				if (tool == AdventureMapTool.Select
					&& AdventureRoadCurve.TryHitRoad(
						file, x, y, AdventureRoadCurve.RoadHitRadiusAt(CurrentScale()), out AdventureRoadModel road))
				{
					int inserted = AdventureRoadCurve.InsertPoint(file, road, x, y);
					if (inserted >= 0)
					{
						dragRoad = road;
						dragPointIndex = inserted;
						Notify(selectedId);
					}
				}

				return;
			}

			ClearHandleDrag();
			if (tool == AdventureMapTool.Connect)
			{
				HandleConnect(hit.NodeId);
				return;
			}

			Select(hit.NodeId);
		}

		/// <summary>Starts a handle or node drag in Select, or a pan when the press missed both or used right/middle.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			if (file == null || eventData == null)
			{
				return;
			}

			lastScreen = eventData.position;
			if (ignoreNextPan)
			{
				ignoreNextPan = false;
				return;
			}

			if (eventData.button == PointerEventData.InputButton.Right
				|| eventData.button == PointerEventData.InputButton.Middle)
			{
				panning = true;
				return;
			}

			if (eventData.button != PointerEventData.InputButton.Left)
			{
				return;
			}

			if (tool == AdventureMapTool.Select && dragRoad != null && dragPointIndex >= 0)
			{
				draggingHandle = true;
				return;
			}

			if (tool != AdventureMapTool.Select
				|| !TryWorld(eventData.position, eventData.pressEventCamera, out float x, out float y))
			{
				panning = true;
				return;
			}

			AdventureNodeModel hit = Hit(x, y);
			if (hit == null)
			{
				panning = true;
				return;
			}

			draggingNode = true;
			dragNodeId = hit.NodeId;
			selectedId = hit.NodeId;
		}

		/// <summary>Moves the dragged handle or node, or pans the view.</summary>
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

			if (draggingHandle)
			{
				if (!TryWorld(eventData.position, eventData.pressEventCamera, out float hx, out float hy)
					|| !AdventureRoadCurve.MovePoint(dragRoad, dragPointIndex, hx, hy))
				{
					return;
				}

				Rebuild();
				return;
			}

			if (!draggingNode)
			{
				return;
			}

			AdventureNodeModel node = AdventureMapRules.FindNode(file, dragNodeId);
			if (node == null || !TryWorld(eventData.position, eventData.pressEventCamera, out float x, out float y))
			{
				return;
			}

			node.X = x;
			node.Y = y;
			Rebuild();
		}

		/// <summary>Ends a handle drag, node drag, or pan and marks the project dirty when geometry moved.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			ignoreNextPan = false;
			if (draggingHandle)
			{
				draggingHandle = false;
				Notify(selectedId);
				return;
			}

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
			if (file == null || eventData == null || boardRect == null)
			{
				return;
			}

			if (!TryWorld(eventData.position, eventData.pressEventCamera, out float worldX, out float worldY))
			{
				return;
			}

			float factor = eventData.scrollDelta.y > 0f ? ZoomStep : 1f / ZoomStep;
			if (Mathf.Approximately(eventData.scrollDelta.y, 0f))
			{
				return;
			}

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

		private void HandleConnect(string nodeId)
		{
			ClearHandleDrag();
			if (string.IsNullOrEmpty(connectFromId))
			{
				connectFromId = nodeId;
				Notify(nodeId);
				return;
			}

			if (string.Equals(connectFromId, nodeId, StringComparison.Ordinal))
			{
				connectFromId = null;
				Notify(nodeId);
				return;
			}

			AdventureMapRules.ToggleRoad(file, connectFromId, nodeId);
			connectFromId = null;
			Notify(nodeId);
		}

		/// <summary>Highlights <paramref name="nodeId"/> and syncs the Node Tree without marking the project dirty.</summary>
		/// <remarks>
		/// A plain Select click is not a file edit. <see cref="Notify"/> is the dirty path for place, connect, curve, and drag.
		/// </remarks>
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

			if (file == null || !file.AuthoredMap || boardRect == null)
			{
				return;
			}

			UiTheme theme = UiTheme.Default;
			BuildBackdrop();
			if (file.Roads != null)
			{
				for (int i = 0; i < file.Roads.Count; i++)
				{
					BuildRoad(file.Roads[i], theme);
				}
			}

			if (file.Nodes != null)
			{
				for (int i = 0; i < file.Nodes.Count; i++)
				{
					BuildNode(file.Nodes[i], theme);
				}
			}

			if (file.Roads != null)
			{
				for (int i = 0; i < file.Roads.Count; i++)
				{
					BuildHandles(file.Roads[i], theme);
				}
			}
		}

		private void BuildBackdrop()
		{
			if (backdrop == null)
			{
				return;
			}

			AdventureMapRules.NormalizeBounds(file);
			float boundsW = file.MaxX - file.MinX;
			float boundsH = file.MaxY - file.MinY;
			Vector3 spriteSize = backdrop.bounds.size;
			AdventureMapRules.FitContentSize(boundsW, boundsH, spriteSize.x, spriteSize.y, out float worldW, out float worldH);
			float scale = CurrentScale();
			Rect rect = boardRect.rect;
			float cx = (file.MinX + file.MaxX) * 0.5f;
			float cy = (file.MinY + file.MaxY) * 0.5f;
			AdventureMapRules.WorldToView(cx, cy, rect.width, rect.height, panX, panY, scale, out float lx, out float ly);
			GameObject imageObject = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
			imageObject.transform.SetParent(transform, false);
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
			imageRect.sizeDelta = new Vector2(worldW * scale, worldH * scale);
		}

		private void BuildRoad(AdventureRoadModel road, UiTheme theme)
		{
			List<AdventureRoadKnot> samples = new List<AdventureRoadKnot>();
			if (!AdventureRoadCurve.TrySample(file, road, samples) || samples.Count < 2)
			{
				return;
			}

			float scale = CurrentScale();
			float thickness = AdventureRoadCurve.RoadPixelThickness(scale);
			Rect rect = boardRect.rect;
			for (int i = 0; i < samples.Count - 1; i++)
			{
				AdventureMapRules.WorldToView(
					samples[i].X, samples[i].Y, rect.width, rect.height, panX, panY, scale, out float ax, out float ay);
				AdventureMapRules.WorldToView(
					samples[i + 1].X, samples[i + 1].Y, rect.width, rect.height, panX, panY, scale, out float bx, out float by);
				DrawSegment(new Vector2(ax, ay), new Vector2(bx, by), theme.SplitterColor, thickness);
			}
		}

		private void BuildHandles(AdventureRoadModel road, UiTheme theme)
		{
			if (road == null || road.Points == null || boardRect == null)
			{
				return;
			}

			float scale = CurrentScale();
			Rect rect = boardRect.rect;
			float size = AdventureRoadCurve.HandlePixelSize(scale);
			for (int i = 0; i < road.Points.Count; i++)
			{
				AdventureRoadPoint point = road.Points[i];
				if (point == null)
				{
					continue;
				}

				AdventureMapRules.WorldToView(point.X, point.Y, rect.width, rect.height, panX, panY, scale, out float lx, out float ly);
				bool selected = road == dragRoad && i == dragPointIndex;
				GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
				handle.transform.SetParent(transform, false);
				Image image = handle.GetComponent<Image>();
				image.color = selected ? theme.AccentColor : theme.ButtonColor;
				image.raycastTarget = false;
				RectTransform handleRect = handle.GetComponent<RectTransform>();
				handleRect.anchorMin = Vector2.zero;
				handleRect.anchorMax = Vector2.zero;
				handleRect.pivot = new Vector2(0.5f, 0.5f);
				handleRect.anchoredPosition = new Vector2(lx, ly);
				handleRect.sizeDelta = new Vector2(size, size);
				handleRect.localEulerAngles = new Vector3(0f, 0f, 45f);
			}
		}

		private void DrawSegment(Vector2 a, Vector2 b, Color color, float thickness)
		{
			Vector2 delta = b - a;
			GameObject line = new GameObject("Road", typeof(RectTransform), typeof(Image));
			line.transform.SetParent(transform, false);
			Image image = line.GetComponent<Image>();
			image.color = color;
			image.raycastTarget = false;
			RectTransform lineRect = line.GetComponent<RectTransform>();
			lineRect.anchorMin = Vector2.zero;
			lineRect.anchorMax = Vector2.zero;
			lineRect.pivot = new Vector2(0f, 0.5f);
			lineRect.anchoredPosition = a;
			lineRect.sizeDelta = new Vector2(Mathf.Max(delta.magnitude, 1f), thickness);
			float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
			lineRect.localEulerAngles = new Vector3(0f, 0f, angle);
		}

		private void ClearHandleDrag()
		{
			dragRoad = null;
			dragPointIndex = -1;
			draggingHandle = false;
		}

		private void BuildNode(AdventureNodeModel node, UiTheme theme)
		{
			if (node == null || string.IsNullOrEmpty(node.NodeId))
			{
				return;
			}

			float scale = CurrentScale();
			Rect rect = boardRect.rect;
			AdventureMapRules.WorldToView(node.X, node.Y, rect.width, rect.height, panX, panY, scale, out float lx, out float ly);
			bool selected = string.Equals(node.NodeId, selectedId, StringComparison.Ordinal)
				|| string.Equals(node.NodeId, connectFromId, StringComparison.Ordinal);
			Sprite sprite = AdventureNodeMarker.Sprite(file);
			float worldW = AdventureNodeMarker.WorldWidth(file);
			float worldH = AdventureNodeMarker.WorldHeight(file);
			GameObject marker = new GameObject("Node_" + node.NodeId, typeof(RectTransform), typeof(Image));
			marker.transform.SetParent(transform, false);
			Image image = marker.GetComponent<Image>();
			image.sprite = sprite;
			image.preserveAspect = true;
			image.raycastTarget = false;
			image.color = sprite == null
				? (selected ? theme.AccentColor : theme.ButtonColor)
				: (selected ? theme.AccentColor : Color.white);
			RectTransform markerRect = marker.GetComponent<RectTransform>();
			markerRect.anchorMin = Vector2.zero;
			markerRect.anchorMax = Vector2.zero;
			markerRect.pivot = new Vector2(0.5f, 0.5f);
			markerRect.anchoredPosition = new Vector2(lx, ly);
			markerRect.sizeDelta = new Vector2(worldW * scale, worldH * scale);

			Sprite kindSprite = AdventureNodeMarker.KindSprite(node.Kind);
			if (kindSprite != null)
			{
				GameObject kindIcon = new GameObject("Kind", typeof(RectTransform), typeof(Image));
				kindIcon.transform.SetParent(marker.transform, false);
				Image kindImage = kindIcon.GetComponent<Image>();
				kindImage.sprite = kindSprite;
				kindImage.preserveAspect = true;
				kindImage.raycastTarget = false;
				RectTransform kindRect = kindIcon.GetComponent<RectTransform>();
				kindRect.anchorMin = new Vector2(1f, 1f);
				kindRect.anchorMax = new Vector2(1f, 1f);
				kindRect.pivot = new Vector2(0.5f, 0.5f);
				float kindSize = Mathf.Max(worldW, worldH) * scale * 0.6f;
				kindRect.sizeDelta = new Vector2(kindSize, kindSize);
				kindRect.anchoredPosition = Vector2.zero;
			}

			GameObject label = new GameObject("Label", typeof(RectTransform), typeof(Text));
			label.transform.SetParent(marker.transform, false);
			Text text = label.GetComponent<Text>();
			text.font = theme.Font;
			text.fontSize = 10;
			text.alignment = TextAnchor.UpperCenter;
			text.color = selected ? theme.AccentColor : theme.LabelColor;
			text.text = node.NodeId;
			text.raycastTarget = false;
			RectTransform labelRect = label.GetComponent<RectTransform>();
			labelRect.anchorMin = new Vector2(0.5f, 0f);
			labelRect.anchorMax = new Vector2(0.5f, 0f);
			labelRect.pivot = new Vector2(0.5f, 1f);
			labelRect.anchoredPosition = new Vector2(0f, -2f);
			labelRect.sizeDelta = new Vector2(96f, 14f);
		}

		private AdventureNodeModel Hit(float worldX, float worldY)
		{
			float radius = AdventureMapRules.NodeHitRadiusFor(
				AdventureNodeMarker.WorldWidth(file),
				AdventureNodeMarker.WorldHeight(file));
			return AdventureMapRules.HitNode(file, worldX, worldY, radius);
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
			if (file == null || boardRect == null)
			{
				return 1f;
			}

			AdventureMapRules.NormalizeBounds(file);
			Rect rect = boardRect.rect;
			return AdventureMapRules.ViewScale(rect.width, rect.height, file.MaxX - file.MinX, file.MaxY - file.MinY, zoom);
		}

		private bool TryWorld(Vector2 screen, Camera cam, out float worldX, out float worldY)
		{
			worldX = 0f;
			worldY = 0f;
			if (!TryLocal(screen, cam, out float lx, out float ly) || file == null)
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
