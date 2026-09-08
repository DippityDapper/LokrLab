namespace LokrLab.Adventure
{
	/// <summary>
	/// Unity-free keep-vs-move classification for one atlas-scene subtree when building
	/// <c>__lokrVanillaAtlasRoot</c>. Polaroids stay under <c>CanvasTable</c>; HUD windows stay as a
	/// unit; camera/EventSystem parents are walked so table children can still move.
	/// </summary>
	/// <remarks>
	/// 0.12.237 treated a <c>GraphicRaycaster</c> as HUD infrastructure and refused to walk into that
	/// node. The atlas scene's polaroids and table live under a World Space / Screen Space Camera
	/// canvas that also has a raycaster, so nothing was moved (<c>moved 0</c>) -- vanilla Forest and
	/// table stayed up on Owner atlases. Raycasters are not a keep-signal; <c>IUIWindow</c> and Overlay
	/// canvases are (those subtrees are HUD and must not be split). 0.12.238 moved <c>CanvasTable</c>
	/// with the vanilla root; <c>UIMainMenu</c> Finds that name on every brief open/close. 0.12.239
	/// extracted polaroid children from the kept canvas; each nested World Space canvas became Screen
	/// Space Overlay (in-game dump: 200x300 at z=90 became 1920x1080 at 960,540), stacking vanilla
	/// adventures at screen center and covering the brief. 0.12.254 skips named table-art under HUD
	/// or <c>UISimpleModalDialog</c>: Settings Exit/Main Menu confirm uses a child named
	/// <c>Background (1)</c>, the same name as the table fill, and SweepNamedTableArt was moving it
	/// under the deactivated vanilla root.
	/// </remarks>
	internal static class AtlasVanillaRootRules
	{
		/// <summary>True when this node itself must stay up for every atlas.</summary>
		internal static bool IsInfrastructure(
			bool isSyntheticRoot,
			bool hasCamera,
			bool hasEventSystem,
			bool hasMetagame,
			bool hasHudWindow,
			bool hasOverlayCanvas)
		{
			return isSyntheticRoot
				|| hasCamera
				|| hasEventSystem
				|| hasMetagame
				|| hasHudWindow
				|| hasOverlayCanvas;
		}

		/// <summary>
		/// True when this node's children are HUD and must not be classified individually
		/// (<c>UIMainMenu</c> / Overlay canvas). Camera and EventSystem return false so table
		/// children under them can still move.
		/// </summary>
		internal static bool KeepEntireSubtree(bool hasHudWindow, bool hasOverlayCanvas, bool hasModalDialog = false)
		{
			return hasHudWindow || hasOverlayCanvas || hasModalDialog;
		}

		/// <summary>
		/// True when a named table-art node sits under HUD or a confirm modal, so
		/// <c>SweepNamedTableArt</c> must not reparent it. Table <c>Background (1)</c> under Camera
		/// has neither ancestor.
		/// </summary>
		internal static bool ShouldSkipNamedArtSweep(bool hasHudOrModalAncestor)
		{
			return hasHudOrModalAncestor;
		}

		/// <summary>
		/// Vanilla <c>UIMainMenu.OpenWindow</c>/<c>CloseWindow</c> uses <c>GameObject.Find("CanvasTable")</c>
		/// then <c>GetComponent&lt;CanvasGroup&gt;()</c> with no null check. Find cannot see inactive
		/// objects, so this canvas must stay an active scene object.
		/// </summary>
		internal const string CanvasTableName = "CanvasTable";

		/// <summary>True for the World Space canvas vanilla HUD windows look up by name.</summary>
		internal static bool IsCanvasTable(string name)
		{
			return name == CanvasTableName;
		}

		/// <summary>
		/// Screen Space Camera table fills that follow the live camera. An Owner view disables their
		/// <c>Canvas</c> only -- never <c>SetActive</c>, which froze world-space exo decorations.
		/// </summary>
		internal static bool IsVanillaScreenSpaceTableChrome(string name)
		{
			return name == "Background (2)" || name == "CanvasWorldBlock";
		}

		/// <summary>
		/// Vanilla table decorations that live under Camera (or as siblings of polaroids), not on
		/// <c>AdventurePolaroid</c> itself -- Background (1), windmills, and the per-adventure
		/// landscape canvases. These stay visible on Owner atlases unless they are moved.
		/// </summary>
		internal static bool IsVanillaTableArt(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return false;
			}

			if (name == "Background (1)" || name.StartsWith("AtlasWindMill"))
			{
				return true;
			}

			return name == "ForestAdventure"
				|| name == "MountainAdventure"
				|| name == "WastelandAdventure"
				|| name == "SilveroakAdventure";
		}

		/// <summary>
		/// Forest template landscape collage cloned with a Lab polaroid. Unlock FX canvases
		/// (<c>AdventureLocked</c> / <c>AdventureUnlocking</c>) stay up so the padlock cinematic can
		/// draw; <c>AdventureUnlocked</c> is Forest leftover art and is treated as landscape. Polaroid
		/// <c>Content</c> stays up -- the gold arrow (<c>Enabled</c>) lives under it.
		/// </summary>
		internal static bool IsForestPhotoNode(string name)
		{
			return name == "ForestAdventure" || name == "AdventureUnlocked";
		}

		/// <summary>
		/// Padlock cinematic canvases (not the adventure PNG). Never reparent these under the vanilla
		/// atlas root -- deactivating that root hid the lock overlay on Owner atlases and aborted the
		/// Unlocking animator mid-clip so it looped on return.
		/// </summary>
		internal static bool IsPolaroidUnlockFxName(string name)
		{
			return name == "AdventureLocked" || name == "AdventureUnlocking";
		}

		/// <summary>
		/// True for the gold pointing arrow / in-run highlight GameObject names on a Forest polaroid
		/// (<c>Enabled</c> is <c>enabledAdventureImage</c> / <c>Asst_SelectAdventure01</c>).
		/// </summary>
		internal static bool IsPolaroidOverlayName(string name)
		{
			return name == "Enabled" || name == "EnabledSelected";
		}

		/// <summary>True for vanilla's gold-arrow sprite so a stamp pass never overwrites it by name.</summary>
		internal static bool IsPolaroidOverlaySpriteName(string spriteName)
		{
			return !string.IsNullOrEmpty(spriteName)
				&& spriteName.StartsWith("Asst_SelectAdventure", System.StringComparison.Ordinal);
		}

		/// <summary>
		/// Whether to reparent this whole subtree under the vanilla atlas root.
		/// Polaroids stay put so their nested World Space canvases keep a parent canvas.
		/// Infrastructure stays; remaining art moves.
		/// </summary>
		internal static bool ShouldMoveWhole(bool isPolaroid, bool isInfrastructure, bool hasArt)
		{
			if (isPolaroid)
			{
				return false;
			}

			if (isInfrastructure)
			{
				return false;
			}

			return hasArt;
		}
	}
}
