using SimpleUI;
using UnityEngine;
using UnityEngine.UI;

namespace LokrLab
{
	/// <summary>
	/// Rescales every already-built <see cref="Text"/> component under the Lab's own canvas when the
	/// Lab Settings font-size preset changes, so an open Lab session updates live instead of only
	/// affecting widgets built after the change. See docs/roadmaps/started/lab-ui-settings.md.
	/// </summary>
	internal static class LabFontScaleApplier
	{
		/// <summary>
		/// Multiplies every <see cref="Text"/> component's current <c>fontSize</c> under
		/// <paramref name="root"/> by <paramref name="newScale"/> / <paramref name="oldScale"/>. Every
		/// SimpleUI widget's Text was originally sized from either <see cref="UiTheme.TitleFontSize"/>/
		/// <see cref="UiTheme.BodyFontSize"/> (baseSize * whatever <see cref="UiTheme.GlobalFontScale"/>
		/// was active when it was built) or an explicit caller-supplied size -- applying the same ratio
		/// uniformly restores exactly <c>baseSize * newScale</c> for the former and simply scales the
		/// latter proportionally too, which is the expected "everything a bit bigger/smaller" behavior
		/// for a font-size preference.
		/// </summary>
		internal static void RescaleTree(Transform root, float oldScale, float newScale)
		{
			if (root == null || oldScale <= 0f || Mathf.Approximately(oldScale, newScale))
			{
				return;
			}

			float ratio = newScale / oldScale;
			Text[] texts = root.GetComponentsInChildren<Text>(true);
			for (int i = 0; i < texts.Length; i++)
			{
				Text text = texts[i];
				text.fontSize = Mathf.Max(1, Mathf.RoundToInt(text.fontSize * ratio));
			}
		}
	}
}
