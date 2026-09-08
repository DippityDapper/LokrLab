using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Marks a Lab-injected atlas polaroid with its atlas node id and keeps the authored map PNG on
	/// the photo graphics after the Forest template's Unlocked animator writes the vanilla landscape.
	/// </summary>
	/// <remarks>
	/// 0.12.242 disabled every Animator on the clone so the landscape could not overwrite the Lab PNG;
	/// that also killed the gold pointing arrow and the Unlocking cinematic. This component leaves the
	/// polaroid Animator running and only re-hides Forest landscape (not <c>Content</c>, whose
	/// <c>Enabled</c> child is the gold arrow) plus re-stamps photo Images (never overlay names,
	/// unlock FX canvases, or <c>enabledAdventureImage</c> / <c>inARunImage</c> / <c>lockedImage</c>).
	/// </remarks>
	internal sealed class AtlasPolaroidTag : MonoBehaviour
	{
		/// <summary>Atlas node id that launched this polaroid, used to record a real-campaign win.</summary>
		internal string NodeId;

		/// <summary>Atlas id this clone was spawned for, so an off-atlas Unlocking clip can be retired after it finishes.</summary>
		internal string AtlasId;

		private Sprite bound;

		/// <summary>Stores the state-appropriate map PNG and stamps it immediately.</summary>
		internal void BindMapSprite(Sprite sprite)
		{
			bound = sprite;
			if (sprite != null)
			{
				AtlasRuntimePopulator.ApplyBoundMapSprite(gameObject, sprite);
			}
		}

		private void LateUpdate()
		{
			AtlasRuntimePopulator.HideForestTemplateArt(gameObject);
			if (bound != null)
			{
				AtlasRuntimePopulator.ApplyBoundMapSprite(gameObject, bound);
			}
		}
	}
}
