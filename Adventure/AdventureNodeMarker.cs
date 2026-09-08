using System;
using Ironhide.AssetBundles;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Utils;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Loads the real in-game node-slot sprite and world size for the Setup board.</summary>
	/// <remarks>
	/// Not the host map's own content -- confirmed 2026-08-18 by scanning every
	/// <c>MapNodeDataComponent</c> on a real campaign map prefab (<c>MapContentZogMapWIP</c>): none
	/// of them carry a <c>SpriteRenderer</c> at all. The round, clickable node players actually see
	/// is <c>NodeSlotComponent</c>, one shared prefab <c>NewMapManagerComponent</c> instantiates per
	/// node at runtime (<c>NewMapManagerComponent.nodeSlotPrefab</c>) -- not part of any map's own
	/// baked content, so it can't be read off <see cref="AdventureFileModel.MapPrefab"/>.
	///
	/// That shared prefab is still a directly loadable <c>scenario</c>-bundle asset in its own
	/// right, confirmed by dumping the bundle's asset catalog
	/// (<c>AssetStudioModCLI -m dump --export-asset-list xml</c>, same tool
	/// <c>docs/character-reference/_extracted/base-game/scenario/catalog/</c> already uses) rather
	/// than guessing a name: container <c>mapnodeslotnew</c>, root GameObject <c>MapNodeSlotNew</c>
	/// carrying a real <c>NodeSlotComponent</c> with children matching its fields exactly
	/// (<c>Normal</c>/<c>Selectable</c>/<c>Confirm</c>/<c>Targeted</c>/<c>NodeVisited</c>/etc., each
	/// with its own <c>SpriteRenderer</c>). One prefab, shared by every adventure (the overworld
	/// scene itself is reused for all of them, not per-map), so the lookup takes no
	/// <see cref="AdventureFileModel"/> dependency at runtime even though callers still pass one for
	/// forward-compat with a possible future per-map override.
	///
	/// <c>selectableSprite</c> (the idle/at-rest look, <c>NodeSlotComponent.ShowDefault()</c>'s
	/// default state) is the one used here. Sprite bounds times the renderer's cumulative local
	/// scale up the transform chain is the Play-accurate world size.
	/// </remarks>
	internal static class AdventureNodeMarker
	{
		private const string SlotContainer = "mapnodeslotnew";

		private static bool attempted;
		private static Sprite cachedSprite;
		private static float cachedWidth = AdventureMapRules.PathNodeFallbackSize;
		private static float cachedHeight = AdventureMapRules.PathNodeFallbackSize;
		private static SpriteListAsset cachedFlagIcons;

		/// <summary>Path-node sprite for <paramref name="file"/>'s host art, or null.</summary>
		internal static Sprite Sprite(AdventureFileModel file)
		{
			Ensure(file);
			return cachedSprite;
		}

		/// <summary>The flag-icon sprite for <paramref name="kind"/> (one of <see cref="AdventureNodeKindRules.Known"/>), or null when <see cref="AdventureNodeKindRules.None"/> or unavailable.</summary>
		internal static Sprite KindSprite(string kind)
		{
			Ensure(null);
			string spriteName = AdventureNodeKindRules.FlagSpriteName(kind);
			if (string.IsNullOrEmpty(spriteName) || cachedFlagIcons == null)
			{
				return null;
			}

			return cachedFlagIcons.GetSpriteByName(spriteName, (Sprite)null);
		}

		/// <summary>World width of the path-node sprite for <paramref name="file"/>.</summary>
		internal static float WorldWidth(AdventureFileModel file)
		{
			Ensure(file);
			return cachedWidth;
		}

		/// <summary>World height of the path-node sprite for <paramref name="file"/>.</summary>
		internal static float WorldHeight(AdventureFileModel file)
		{
			Ensure(file);
			return cachedHeight;
		}

		private static void Ensure(AdventureFileModel file)
		{
			if (attempted)
			{
				return;
			}

			attempted = true;
			AssetBundle bundle = EnsureScenarioBundle();
			if (bundle == null)
			{
				Log("could not get or load the 'scenario' asset bundle.");
				return;
			}

			GameObject prefab = bundle.LoadAsset<GameObject>(SlotContainer);
			if (prefab == null)
			{
				Log("bundle.LoadAsset<GameObject>('" + SlotContainer + "') returned null.");
				return;
			}

			NodeSlotComponent slot = prefab.GetComponent<NodeSlotComponent>();
			CacheFlagIcons(slot);
			GameObject visual = slot != null ? slot.selectableSprite : null;
			if (visual == null)
			{
				Log("'" + SlotContainer + "' has no NodeSlotComponent.selectableSprite -- scanning the whole prefab instead.");
				visual = prefab;
			}

			if (TryRead(visual, out Sprite sprite, out float width, out float height))
			{
				cachedSprite = sprite;
				cachedWidth = width;
				cachedHeight = height;
				Log("using '" + SlotContainer + "' sprite '" + sprite.name + "' (" + width.ToString("F2") + "x" + height.ToString("F2") + ").");
				return;
			}

			Log("'" + SlotContainer + "' has no SpriteRenderer with a sprite assigned -- falling back to the placeholder box.");
		}

		private static void Log(string message)
		{
			LokrLabPlugin.Log?.LogInfo("AdventureNodeMarker: " + message);
		}

		/// <summary>Caches <see cref="NodeSlotComponent.flagIcons"/> for <see cref="KindSprite"/>. Confirmed 2026-08-18: 6 sprites (Challenge/Combat/Enigma/Recruit/Store/Visited), see <see cref="AdventureNodeKindRules"/>.</summary>
		private static void CacheFlagIcons(NodeSlotComponent slot)
		{
			cachedFlagIcons = slot != null ? slot.flagIcons : null;
			if (cachedFlagIcons == null || cachedFlagIcons.sprites == null)
			{
				Log("'" + SlotContainer + "' has no NodeSlotComponent.flagIcons -- node-kind icons unavailable.");
				return;
			}

			Log("'" + SlotContainer + "' flagIcons has " + cachedFlagIcons.sprites.Count + " sprite(s).");
		}

		private static bool TryRead(GameObject root, out Sprite sprite, out float width, out float height)
		{
			sprite = null;
			width = AdventureMapRules.PathNodeFallbackSize;
			height = AdventureMapRules.PathNodeFallbackSize;
			if (root == null)
			{
				return false;
			}

			SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
			SpriteRenderer best = null;
			float bestArea = 0f;
			for (int i = 0; i < renderers.Length; i++)
			{
				SpriteRenderer renderer = renderers[i];
				if (renderer == null || renderer.sprite == null)
				{
					continue;
				}

				Measure(renderer, out float w, out float h);
				float area = w * h;
				if (area > bestArea)
				{
					bestArea = area;
					best = renderer;
					width = w;
					height = h;
				}
			}

			if (best == null)
			{
				return false;
			}

			sprite = best.sprite;
			return true;
		}

		private static void Measure(SpriteRenderer renderer, out float width, out float height)
		{
			Vector3 size = renderer.sprite.bounds.size;
			float sx = 1f;
			float sy = 1f;
			Transform transform = renderer.transform;
			while (transform != null)
			{
				sx *= transform.localScale.x;
				sy *= transform.localScale.y;
				transform = transform.parent;
			}

			width = Mathf.Abs(size.x * sx);
			height = Mathf.Abs(size.y * sy);
			if (width < 0.05f)
			{
				width = AdventureMapRules.PathNodeFallbackSize;
			}

			if (height < 0.05f)
			{
				height = AdventureMapRules.PathNodeFallbackSize;
			}
		}

		private static AssetBundle EnsureScenarioBundle()
		{
			AssetBundle bundle = AssetBundleManager.GetBundle("scenario");
			if (bundle != null)
			{
				return bundle;
			}

			foreach (AssetBundle loaded in AssetBundle.GetAllLoadedAssetBundles())
			{
				if (loaded != null && string.Equals(loaded.name, "scenario", StringComparison.OrdinalIgnoreCase))
				{
					return loaded;
				}
			}

			try
			{
				return AssetBundleManager.LoadAssetBundle("scenario");
			}
			catch (Exception)
			{
				return null;
			}
		}
	}
}
