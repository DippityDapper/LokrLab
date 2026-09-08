using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>Which polaroid PNG to stamp for one atlas node's current lock/progress state.</summary>
	internal enum AtlasPolaroidArtState
	{
		/// <summary>Still gated; uses <see cref="AtlasAdventureNodeModel.MapSpriteLocked"/> when set.</summary>
		Locked = 0,

		/// <summary>Unlocked and not beaten, including the in-progress unlock cinematic.</summary>
		Unlocked = 1,

		/// <summary>This node has been beaten; uses <see cref="AtlasAdventureNodeModel.MapSpriteBeaten"/> when set.</summary>
		Beaten = 2
	}

	/// <summary>
	/// Resolves per-node unlock requirements and polaroid/slot art for an atlas (atlas-creator.md
	/// Phase 1). Pure: takes the already-resolved node list so xUnit can cover it without a disk scan.
	/// </summary>
	/// <remarks>
	/// The gate is node-to-node: beating node A unlocks node B. The requirement is one other node's
	/// id, not an adventure id, so hot-swapping either node's assigned adventure leaves the chain
	/// intact. <c>AdventureManager.IsUnlocked</c> is still the vanilla lock/start hook -- the postfix
	/// finds the current atlas's node for that adventure id and asks this class for its required node.
	/// Lab adventures have a null <c>unlockAchievement</c>, so vanilla never puts them in
	/// <c>GetUnlockedUnseenAdventures</c>; <see cref="AppendUnseenUnlockAdventureIds"/> is the Lab
	/// equivalent, keyed off the per-slot progress sidecar rather than Steam achievements.
	/// </remarks>
	internal static class AtlasUnlockRules
	{
		/// <summary>
		/// True when <paramref name="nodes"/> contains a node launching <paramref name="adventureId"/>.
		/// <paramref name="requiredNodeId"/> is that node's <see cref="AtlasAdventureNodeModel.RequiredNodeId"/>
		/// (empty = always unlocked). Self and blank ids are treated as empty. False when no such node
		/// exists -- callers must leave vanilla's own result alone in that case.
		/// </summary>
		internal static bool TryGetRequiredNodeId(
			IEnumerable<AtlasAdventureNodeModel> nodes,
			string adventureId,
			out string requiredNodeId)
		{
			requiredNodeId = null;
			if (string.IsNullOrEmpty(adventureId) || nodes == null)
			{
				return false;
			}

			foreach (AtlasAdventureNodeModel node in nodes)
			{
				if (node == null || !string.Equals(node.AdventureId, adventureId, StringComparison.Ordinal))
				{
					continue;
				}

				requiredNodeId = NormalizeRequiredNodeId(node);
				return true;
			}

			return false;
		}

		/// <summary>
		/// True when this gated node should play vanilla's atlas unlock cinematic: it has a real
		/// required node that is already beaten, and the unlock has not been marked seen.
		/// Always-unlocked nodes (empty required id) never qualify.
		/// </summary>
		internal static bool IsUnseenUnlock(string requiredNodeId, bool requiredCompleted, bool unlockSeen)
		{
			return !string.IsNullOrEmpty(requiredNodeId) && requiredCompleted && !unlockSeen;
		}

		/// <summary>
		/// Appends adventure ids whose current-atlas node should play the unlock cinematic, skipping
		/// ids already in <paramref name="into"/>. Always-unlocked nodes are never appended.
		/// </summary>
		internal static void AppendUnseenUnlockAdventureIds(
			IEnumerable<AtlasAdventureNodeModel> nodes,
			Func<string, bool> isNodeCompleted,
			Func<string, bool> isUnlockSeen,
			IList<string> into)
		{
			if (nodes == null || isNodeCompleted == null || isUnlockSeen == null || into == null)
			{
				return;
			}

			foreach (AtlasAdventureNodeModel node in nodes)
			{
				if (node == null || string.IsNullOrEmpty(node.AdventureId) || string.IsNullOrEmpty(node.NodeId))
				{
					continue;
				}

				string required = NormalizeRequiredNodeId(node);
				if (!IsUnseenUnlock(required, isNodeCompleted(required), isUnlockSeen(node.NodeId)))
				{
					continue;
				}

				if (ContainsOrdinal(into, node.AdventureId))
				{
					continue;
				}

				into.Add(node.AdventureId);
			}
		}

		/// <summary>
		/// Atlas to show when the atlas scene loads: the last viewed / polaroid-started id when it is
		/// still in <paramref name="cycleOrder"/>, otherwise vanilla. Empty preferred also falls back.
		/// </summary>
		internal static string ResolveReturnAtlasId(string preferred, IList<string> cycleOrder, string vanillaFallback)
		{
			string fallback = string.IsNullOrEmpty(vanillaFallback) ? string.Empty : vanillaFallback;
			if (string.IsNullOrEmpty(preferred) || cycleOrder == null)
			{
				return fallback;
			}

			for (int i = 0; i < cycleOrder.Count; i++)
			{
				if (string.Equals(cycleOrder[i], preferred, StringComparison.Ordinal))
				{
					return preferred;
				}
			}

			return fallback;
		}

		/// <summary>
		/// Atlas to show when the atlas scene loads from a title-screen save load or new game: always
		/// vanilla. Returning from a run still uses <see cref="ResolveReturnAtlasId"/>.
		/// </summary>
		internal static string ResolveSessionStartAtlasId(
			bool saveLoadStart, string lastAtlasId, IList<string> cycleOrder, string vanillaFallback)
		{
			if (saveLoadStart)
			{
				return string.IsNullOrEmpty(vanillaFallback) ? string.Empty : vanillaFallback;
			}

			return ResolveReturnAtlasId(lastAtlasId, cycleOrder, vanillaFallback);
		}

		/// <summary>
		/// True while the unlock-reward card is up. Mid-clip atlas switches force-complete Unlocking
		/// instead of blocking until the padlock animator event fires.
		/// </summary>
		internal static bool ShouldBlockAtlasSwitch(bool rewardWindowOpen)
		{
			return rewardWindowOpen;
		}

		/// <summary>
		/// True when leaving an atlas mid-Unlocking: snap to Unlocked so an off-screen animator
		/// cannot stall. The polaroid itself must stay active on its parked atlas.
		/// </summary>
		internal static bool ShouldForceCompleteUnlockOnSwitch(bool atlasSwitch)
		{
			return atlasSwitch;
		}

		/// <summary>
		/// True when unlock-camera motion belongs on the atlas the player is still viewing. A
		/// mid-unlock switch must not hide that polaroid or yank the camera to the other park.
		/// Empty polaroid atlas means a baked vanilla polaroid.
		/// </summary>
		internal static bool IsUnlockOnCurrentAtlas(string polaroidAtlasId, string currentAtlasId)
		{
			if (string.IsNullOrEmpty(currentAtlasId))
			{
				return false;
			}

			string polaroidAtlas = string.IsNullOrEmpty(polaroidAtlasId)
				? AtlasFileModel.VanillaAtlasId
				: polaroidAtlasId;
			return string.Equals(polaroidAtlas, currentAtlasId, StringComparison.Ordinal);
		}

		/// <summary>
		/// True when a live Lab clone already represents this adventure on <paramref name="atlasId"/>.
		/// Clones parked on other atlases do not count.
		/// </summary>
		internal static bool IsCloneOnAtlas(string cloneAtlasId, string atlasId)
		{
			return !string.IsNullOrEmpty(atlasId)
				&& string.Equals(cloneAtlasId, atlasId, StringComparison.Ordinal);
		}

		/// <summary>
		/// Locked art while still gated; beaten art after a win; unlocked art otherwise, including
		/// during the unseen unlock cinematic so the polaroid does not stay on its locked PNG.
		/// </summary>
		internal static AtlasPolaroidArtState ResolveArtState(bool locked, bool unseenUnlock, bool beaten)
		{
			if (locked && !unseenUnlock)
			{
				return AtlasPolaroidArtState.Locked;
			}

			if (beaten)
			{
				return AtlasPolaroidArtState.Beaten;
			}

			return AtlasPolaroidArtState.Unlocked;
		}

		/// <summary>
		/// Project-relative polaroid PNG for <paramref name="state"/>. Missing locked/beaten files
		/// fall back to <see cref="AtlasAdventureNodeModel.MapSprite"/>.
		/// </summary>
		internal static string ResolveMapSpriteFile(AtlasAdventureNodeModel node, AtlasPolaroidArtState state)
		{
			if (node == null)
			{
				return string.Empty;
			}

			if (state == AtlasPolaroidArtState.Locked && !string.IsNullOrEmpty(node.MapSpriteLocked))
			{
				return node.MapSpriteLocked;
			}

			if (state == AtlasPolaroidArtState.Beaten && !string.IsNullOrEmpty(node.MapSpriteBeaten))
			{
				return node.MapSpriteBeaten;
			}

			return node.MapSprite ?? string.Empty;
		}

		/// <summary>
		/// Project-relative save-slot / unlock-reward PNG. Prefers <see cref="AtlasAdventureNodeModel.SlotSprite"/>,
		/// then the unlocked map sprite, then the brief popup sprite.
		/// </summary>
		internal static string ResolveSlotSpriteFile(AtlasAdventureNodeModel node)
		{
			if (node == null)
			{
				return string.Empty;
			}

			if (!string.IsNullOrEmpty(node.SlotSprite))
			{
				return node.SlotSprite;
			}

			if (!string.IsNullOrEmpty(node.MapSprite))
			{
				return node.MapSprite;
			}

			return node.Sprite ?? string.Empty;
		}

		/// <summary>
		/// First matching node's slot PNG for <paramref name="adventureId"/>, or false when none of
		/// those nodes has a slot/map/brief file name.
		/// </summary>
		internal static bool TryResolveSlotSpriteFile(
			IEnumerable<AtlasAdventureNodeModel> nodes,
			string adventureId,
			out string fileName)
		{
			fileName = null;
			if (string.IsNullOrEmpty(adventureId) || nodes == null)
			{
				return false;
			}

			foreach (AtlasAdventureNodeModel node in nodes)
			{
				if (node == null || !string.Equals(node.AdventureId, adventureId, StringComparison.Ordinal))
				{
					continue;
				}

				string name = ResolveSlotSpriteFile(node);
				if (string.IsNullOrEmpty(name))
				{
					continue;
				}

				fileName = name;
				return true;
			}

			return false;
		}

		/// <summary>
		/// True when a progress sidecar belongs to the live save. Empty live or stored guids never
		/// match -- a missing <c>saveGuid</c> is a pre-bind slot-only file and must not leak onto a
		/// new game in the same slot.
		/// </summary>
		internal static bool SidecarMatchesSave(string storedGuid, string liveGuid)
		{
			return !string.IsNullOrEmpty(storedGuid)
				&& !string.IsNullOrEmpty(liveGuid)
				&& string.Equals(storedGuid, liveGuid, StringComparison.Ordinal);
		}

		/// <summary>Empty, whitespace, and self-requirements collapse to always-unlocked.</summary>
		private static string NormalizeRequiredNodeId(AtlasAdventureNodeModel node)
		{
			string id = node.RequiredNodeId != null ? node.RequiredNodeId.Trim() : string.Empty;
			return string.IsNullOrEmpty(id) || string.Equals(id, node.NodeId, StringComparison.Ordinal)
				? string.Empty
				: id;
		}

		private static bool ContainsOrdinal(IList<string> list, string value)
		{
			for (int i = 0; i < list.Count; i++)
			{
				if (string.Equals(list[i], value, StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}
	}
}
