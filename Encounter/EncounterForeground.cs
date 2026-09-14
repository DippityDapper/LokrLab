using Ironhide.Legends.View.Paralax;
using LokrCharacterLab;
using LokrLab.Adventure;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>Hides vanilla fight Paralax foliage while the Lab embed camera is unclamped, or while a Lab-authored floor is live in a real campaign fight.</summary>
	/// <remarks>
	/// Campaign rooms keep the four-layer foreground (leaves, vines) because the
	/// fight camera stays clamped. The embed unclamps pan and zoom, so those
	/// layers sit in the wrong place. Vanilla debug already does
	/// <c>GameObject.Find("Paralax").SetActive(false)</c>. Do not destroy;
	/// scene unload tears the objects down. Do not touch EncounterBkgDefinition
	/// or the Tilemap.
	/// </remarks>
	internal static class EncounterForeground
	{
		/// <summary>Deactivates the Paralax root and each layer GameObject.</summary>
		/// <remarks>
		/// Also runs for <see cref="AdventurePlay"/> (2026-08-19): a Lab-Encounter-substituted
		/// quest fight is hosted on <c>fighttesterempty</c> through the same kind of unclamped
		/// embed camera Sandbox uses, via <c>EmbeddedSceneHost</c> -- the stale Paralax foreground
		/// baked into that template is wrong there for the same reason it is in Sandbox, but
		/// <see cref="EmbeddedFightHost.IsActive"/> alone never becomes true for Adventure Play (a
		/// real vanilla combat load, not an <c>EmbeddedFightHost</c> request).
		///
		/// Also runs when <see cref="EncounterEnvironment.AuthoredFloorLive"/> is set (2026-09-14,
		/// see docs/issues/unresolved/campaign-lab-encounter-vanilla-paralax-foreground.md): a
		/// polaroid-started **real** campaign fight substituting a Lab Encounter (neither an embed
		/// nor Adventure Play) already called this method from both of
		/// <c>AdventureQuestEncounterOverridePatch</c>'s own call sites, but the guard below returned
		/// early every time since neither other flag is ever true there -- the calls were a no-op.
		/// The vanilla foliage belongs to the inherited base-game room, not the authored fight, and
		/// the user asked for it gone in real gameplay, not merely disabled for the Lab hole.
		/// </remarks>
		internal static void Hide()
		{
			if (!EmbeddedFightHost.IsActive && !AdventurePlay.IsActive && !EncounterEnvironment.AuthoredFloorLive)
			{
				return;
			}

			ParalaxEditorManager manager = Object.FindObjectOfType<ParalaxEditorManager>();
			if (manager != null)
			{
				if (manager.layersConfig != null)
				{
					for (int i = 0; i < manager.layersConfig.Count; i++)
					{
						ParalaxEditorManager.ParalaxLayerConfig config = manager.layersConfig[i];
						if (config != null && config.go != null)
						{
							config.go.SetActive(false);
						}
					}
				}

				manager.enabled = false;
				if (manager.gameObject != null)
				{
					manager.gameObject.SetActive(false);
				}
			}

			GameObject root = GameObject.Find("Paralax");
			if (root != null)
			{
				root.SetActive(false);
			}

			ParalaxLayer[] layers = Object.FindObjectsOfType<ParalaxLayer>();
			if (layers == null)
			{
				return;
			}

			for (int i = 0; i < layers.Length; i++)
			{
				ParalaxLayer layer = layers[i];
				if (layer == null)
				{
					continue;
				}

				layer.enabled = false;
				if (layer.gameObject != null)
				{
					layer.gameObject.SetActive(false);
				}
			}
		}
	}
}
