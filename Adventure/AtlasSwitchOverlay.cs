using Ironhide.Legends.View.Metagame.Screens.UnlockReward;
using SimpleUI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Screen-anchored Left/Right arrows cycling <see cref="AtlasRuntime"/> between vanilla and every
	/// Owner atlas -- atlas-creator.md Phase 4, researched in adventure-creator.md Phase 1k. No vanilla
	/// precedent for this UI; follows <c>ModMenuOverlay</c>'s own "inject a plain UGUI Canvas into a
	/// vanilla scene" convention rather than SimpleUI's Lab-shell widgets, since this runs inside the
	/// real atlas scene, not the Lab.
	/// </summary>
	internal static class AtlasSwitchOverlay
	{
		private const int CanvasSortOrder = 50;

		private static Text label;
		private static Button previousButton;
		private static Button nextButton;

		/// <summary>Builds the overlay for the current scene if there is more than one atlas to switch between; otherwise no-ops (nothing built).</summary>
		/// <remarks>
		/// Label and arrow glyphs keep <c>Image</c> and <c>Text</c> on separate GameObjects -- UGUI
		/// allows only one <c>Graphic</c> per object, and stacking both on the label threw on first
		/// in-game land (see <c>docs/issues/resolved/atlas-switch-overlay-label-graphic-nre.md</c>).
		/// Arrows are non-interactable while the unlock-reward card is open. Padlock Unlocking stays
		/// live on the polaroid so switching atlases cannot abort the animator.
		/// </remarks>
		internal static void Build(Scene scene)
		{
			label = null;
			previousButton = null;
			nextButton = null;
			if (AtlasRuntime.CycleOrder().Count <= 1)
			{
				return;
			}

			GameObject canvasObject = new GameObject(
				"AtlasSwitchCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
			Canvas canvas = canvasObject.GetComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = CanvasSortOrder;
			CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
			scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			scaler.referenceResolution = new Vector2(1920f, 1080f);
			SceneManager.MoveGameObjectToScene(canvasObject, scene);
			canvasObject.AddComponent<AtlasSwitchOverlayTick>();

			GameObject row = new GameObject("Row", typeof(RectTransform));
			row.transform.SetParent(canvasObject.transform, false);
			RectTransform rowRect = (RectTransform)row.transform;
			rowRect.anchorMin = new Vector2(0.5f, 1f);
			rowRect.anchorMax = new Vector2(0.5f, 1f);
			rowRect.pivot = new Vector2(0.5f, 1f);
			rowRect.anchoredPosition = new Vector2(0f, -24f);
			rowRect.sizeDelta = new Vector2(360f, 48f);

			previousButton = BuildArrowButton(row.transform, "<", new Vector2(-140f, 0f), AtlasRuntime.Previous);
			label = BuildLabel(row.transform);
			nextButton = BuildArrowButton(row.transform, ">", new Vector2(140f, 0f), AtlasRuntime.Next);
			RefreshLabel();
			TickInteractable();
		}

		/// <summary>
		/// True while <c>UIUnlockReward</c> is showing. Padlock Unlocking is kept live on the polaroid
		/// so a switch cannot abort the animator; only the reward card blocks arrows.
		/// </summary>
		internal static bool IsRewardWindowOpen()
		{
			UIUnlockReward reward = Object.FindObjectOfType<UIUnlockReward>();
			bool rewardOpen = reward != null && (reward.IsShowing || reward.IsWindowOpen());
			return AtlasUnlockRules.ShouldBlockAtlasSwitch(rewardOpen);
		}

		/// <summary>Enables or disables the cycle arrows to match <see cref="IsRewardWindowOpen"/>.</summary>
		internal static void TickInteractable()
		{
			bool allow = !IsRewardWindowOpen();
			if (previousButton != null)
			{
				previousButton.interactable = allow;
			}

			if (nextButton != null)
			{
				nextButton.interactable = allow;
			}
		}

		/// <summary>Updates the current-atlas label after a switch. No-op if the overlay was never built this scene load.</summary>
		internal static void RefreshLabel()
		{
			if (label == null)
			{
				return;
			}

			string id = AtlasRuntime.CurrentAtlasId;
			label.text = string.Equals(id, AtlasFileModel.VanillaAtlasId, System.StringComparison.Ordinal)
				? "Vanilla"
				: ResolveDisplayName(id);
		}

		private static string ResolveDisplayName(string atlasId)
		{
			if (AtlasCampaignRegistry.TryFind(atlasId, out AtlasCampaignRegistry.Entry entry))
			{
				string display = LokrLab.Shell.ProjectMarker.TryReadDisplayName(entry.Folder);
				if (!string.IsNullOrEmpty(display))
				{
					return display;
				}
			}

			return atlasId;
		}

		private static Button BuildArrowButton(Transform parent, string glyph, Vector2 anchoredPosition, System.Action onClick)
		{
			GameObject buttonObject = new GameObject("Arrow_" + glyph, typeof(Image), typeof(Button));
			buttonObject.transform.SetParent(parent, false);
			RectTransform rect = (RectTransform)buttonObject.transform;
			rect.anchorMin = new Vector2(0.5f, 0.5f);
			rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.anchoredPosition = anchoredPosition;
			rect.sizeDelta = new Vector2(48f, 48f);

			Image image = buttonObject.GetComponent<Image>();
			image.color = new Color(0f, 0f, 0f, 0.55f);

			Button button = buttonObject.GetComponent<Button>();
			button.onClick.AddListener(() =>
			{
				if (IsRewardWindowOpen())
				{
					return;
				}

				onClick();
				RefreshLabel();
			});

			GameObject textObject = new GameObject("Text", typeof(Text));
			textObject.transform.SetParent(buttonObject.transform, false);
			Text text = textObject.GetComponent<Text>();
			text.font = UiTheme.Default.Font;
			text.fontSize = 28;
			text.alignment = TextAnchor.MiddleCenter;
			text.color = Color.white;
			text.text = glyph;
			text.raycastTarget = false;
			RectTransform textRect = (RectTransform)textObject.transform;
			textRect.anchorMin = Vector2.zero;
			textRect.anchorMax = Vector2.one;
			textRect.offsetMin = Vector2.zero;
			textRect.offsetMax = Vector2.zero;
			return button;
		}

		private static Text BuildLabel(Transform parent)
		{
			GameObject labelObject = new GameObject("Label", typeof(Image));
			labelObject.transform.SetParent(parent, false);
			RectTransform rect = (RectTransform)labelObject.transform;
			rect.anchorMin = new Vector2(0.5f, 0.5f);
			rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.anchoredPosition = Vector2.zero;
			rect.sizeDelta = new Vector2(220f, 40f);

			Image image = labelObject.GetComponent<Image>();
			image.color = new Color(0f, 0f, 0f, 0.4f);

			GameObject textObject = new GameObject("Text", typeof(Text));
			textObject.transform.SetParent(labelObject.transform, false);
			Text text = textObject.GetComponent<Text>();
			text.font = UiTheme.Default.Font;
			text.fontSize = 18;
			text.alignment = TextAnchor.MiddleCenter;
			text.color = Color.white;
			text.raycastTarget = false;
			RectTransform textRect = (RectTransform)textObject.transform;
			textRect.anchorMin = Vector2.zero;
			textRect.anchorMax = Vector2.one;
			textRect.offsetMin = Vector2.zero;
			textRect.offsetMax = Vector2.zero;
			return text;
		}

		/// <summary>Keeps cycle arrows disabled while the unlock-reward card is open.</summary>
		private sealed class AtlasSwitchOverlayTick : MonoBehaviour
		{
			private void LateUpdate()
			{
				TickInteractable();
			}
		}
	}
}
