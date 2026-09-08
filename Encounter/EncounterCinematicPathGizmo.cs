using System.Collections.Generic;
using Ironhide.Legends.Model.Game;
using LokrLabApi;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>World-space path overlay for the selected cinematic's authored <c>move</c> steps.</summary>
	/// <remarks>
	/// Encounter Creator Phase 29. One line plus dest marker per previewable move, parented under
	/// HexGridRoot like <see cref="EncounterCameraGizmo"/>. Relative trigger moves have no authored
	/// start hex and are skipped. Absolute moves without a start still show the dest hex.
	/// </remarks>
	internal static class EncounterCinematicPathGizmo
	{
		private const float LineWidth = 0.07f;
		private const float MarkerWorld = 0.32f;
		private const float OverlayZ = -0.18f;

		private static GameObject root;
		private static readonly List<LineRenderer> lines = new List<LineRenderer>();
		private static readonly List<GameObject> markers = new List<GameObject>();

		/// <summary>Rebuilds the overlay from the selected cinematic. Hidden when Setup is disarmed or another node is selected.</summary>
		internal static void Refresh()
		{
			if (!EncounterEdit.IsArmed || EncounterEdit.File == null || Stage.instance == null)
			{
				Dispose();
				return;
			}

			EncounterCinematicModel cinematic = SelectedCinematic();
			if (cinematic == null)
			{
				Hide();
				return;
			}

			List<EncounterCinematicMoveRules.MovePreview> moves =
				EncounterCinematicMoveRules.CollectMoves(EncounterEdit.File, cinematic);
			EnsureRoot();
			root.SetActive(true);
			EnsureCapacity(moves.Count);
			Stage stage = Stage.instance;
			for (int i = 0; i < moves.Count; i++)
			{
				EncounterCinematicMoveRules.MovePreview move = moves[i];
				Vector3 dest = EncounterCinematicActors.OffsetWorld(
					stage, move.DestCol, move.DestRow, Vector3.zero);
				dest.z = OverlayZ;
				PlaceMarker(markers[i], dest, true);
				if (move.HasStart)
				{
					Vector3 start = EncounterCinematicActors.OffsetWorld(
						stage, move.StartCol, move.StartRow, Vector3.zero);
					start.z = OverlayZ;
					DrawLine(lines[i], start, dest, true);
				}
				else
				{
					DrawLine(lines[i], dest, dest, false);
				}
			}

			for (int i = moves.Count; i < lines.Count; i++)
			{
				DrawLine(lines[i], Vector3.zero, Vector3.zero, false);
				PlaceMarker(markers[i], Vector3.zero, false);
			}
		}

		/// <summary>Destroys the overlay when Setup hides.</summary>
		internal static void Dispose()
		{
			lines.Clear();
			markers.Clear();
			if (root != null)
			{
				Object.Destroy(root);
				root = null;
			}
		}

		private static void Hide()
		{
			if (root != null)
			{
				root.SetActive(false);
			}
		}

		private static EncounterCinematicModel SelectedCinematic()
		{
			LabNode node = LokrLabApi.LokrLabApi.Selection != null
				? LokrLabApi.LokrLabApi.Selection.Primary
				: null;
			return node != null ? node.Payload as EncounterCinematicModel : null;
		}

		private static void EnsureRoot()
		{
			if (root != null)
			{
				return;
			}

			GameObject parent = GameObject.Find("HexGridRoot");
			root = new GameObject("EncounterCinematicPathGizmo");
			if (parent != null)
			{
				root.transform.SetParent(parent.transform, false);
			}
		}

		private static void EnsureCapacity(int count)
		{
			Shader shader = Shader.Find("Sprites/Default");
			while (lines.Count < count)
			{
				GameObject lineObject = new GameObject("Path" + lines.Count);
				lineObject.transform.SetParent(root.transform, false);
				LineRenderer line = lineObject.AddComponent<LineRenderer>();
				line.positionCount = 2;
				line.useWorldSpace = true;
				line.widthMultiplier = LineWidth;
				line.numCapVertices = 2;
				line.textureMode = LineTextureMode.Stretch;
				if (shader != null)
				{
					line.material = new Material(shader);
				}

				Color color = new Color(1f, 0.72f, 0.2f, 0.95f);
				line.startColor = color;
				line.endColor = color;
				line.sortingOrder = 78;
				lines.Add(line);

				GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
				marker.name = "Dest" + markers.Count;
				marker.transform.SetParent(root.transform, false);
				marker.transform.localScale = new Vector3(MarkerWorld, MarkerWorld, 1f);
				Object.Destroy(marker.GetComponent<Collider>());
				MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
				if (shader != null)
				{
					renderer.sharedMaterial = new Material(shader);
				}

				renderer.sharedMaterial.color = new Color(1f, 0.85f, 0.35f, 1f);
				markers.Add(marker);
			}
		}

		private static void DrawLine(LineRenderer line, Vector3 start, Vector3 dest, bool show)
		{
			if (line == null)
			{
				return;
			}

			line.enabled = show;
			if (!show)
			{
				return;
			}

			line.SetPosition(0, start);
			line.SetPosition(1, dest);
		}

		private static void PlaceMarker(GameObject marker, Vector3 position, bool show)
		{
			if (marker == null)
			{
				return;
			}

			marker.SetActive(show);
			if (show)
			{
				marker.transform.position = position;
			}
		}
	}
}
