using System.Collections.Generic;
using System.IO;
using DG.Tweening;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.View.Map.Screens;
using LokrLab.Encounter;
using LokrModAPI;
using LokrModAPI.Diagnostics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Live scene mutation for the atlas screen: reparents vanilla's own world content (table,
	/// decorations stay where the scene authored them. Owner content parks in world space and the
	/// camera jumps per <see cref="Populate"/> call. Nothing on vanilla is disabled or reparented.
	/// Shared by the initial scene-load population (vanilla) and the switch-arrow overlay (any atlas),
	/// so both paths spawn/clean up clones identically. atlas-creator.md Phase 4.
	/// </summary>
	/// <remarks>
	/// Earlier revisions suppressed vanilla art with a per-component <c>Renderer</c>/<c>Image</c>
	/// enabled-flag sweep re-applied every <c>LateUpdate</c> -- it fought vanilla's own animators
	/// (which kept re-enabling hidden renderers), and a Screen Space Overlay/Camera misclassification
	/// dimmed real HUD buttons and broke polaroid clicks (the sweep grew to include hundreds of
	/// unrelated components). This version reparents whole subtrees into a synthetic
	/// <c>__lokrVanillaAtlasRoot</c> once, then just <c>SetActive</c>s one root per atlas: a GameObject
	/// under an inactive parent cannot run <c>Update</c>/animator logic at all, so nothing can silently
	/// re-enable itself. 0.12.236 still moved the atlas HUD (<c>UIMainMenu</c>, an <c>IUIWindow</c> on a
	/// Screen Space Camera canvas) because it has Images and was not Overlay; deactivating that root
	/// hid SELECT PARTY / ENCYCLOPEDIA and made polaroid taps NRE in <c>UIMainMenu.CloseWindow</c>
	/// while opening the brief. 0.12.237 then treated a parent <c>GraphicRaycaster</c> as HUD and
	/// refused to walk into it, so nothing was moved (<c>moved 0</c>) -- vanilla Forest and table
	/// stayed on Owner atlases. Classification now keeps <c>IUIWindow</c> / Overlay canvases as whole
	/// subtrees, walks past camera/EventSystem parents, and hides baked polaroids on Owner atlases
	/// even when they were not reparented. 0.12.238 moved CanvasTable with that root; vanilla
	/// UIMainMenu.CloseWindow GameObject.Find("CanvasTable") NREs on inactive objects, which also
	/// made the adventure brief unclickable. 0.12.239 kept CanvasTable but reparented polaroid
	/// children onto the vanilla root; each nested World Space canvas became Screen Space Overlay
	/// (dump: 200x300 at z=90 became 1920x1080 at 960,540), stacking vanilla adventures at screen
	/// center and covering the brief with a fullscreen Lab clone. Polaroids stay under CanvasTable;
	/// Owner atlases hide the baked ones with SetActive and clone siblings so World Space is kept.
	/// <c>CameraAtlasController.collider2d</c> and <c>leanZoom</c> are both public fields (confirmed
	/// against the decompiled source), so pan bounds/zoom are set directly with no reflection needed.
	/// Vanilla's table is world art at about (-8.5, -3.1) -- not the collider transform, which stays
	/// where it is and is only ever resized/repositioned for camera-bounds math.
	/// 0.12.272 does not reparent or SetActive vanilla. Owner content parks at
	/// <see cref="AtlasMapRules.ResolveWorldOffsetX"/>; the camera and pan collider jump.
	/// 0.12.273 disables only Screen Space Camera table fills (<c>Background (2)</c>,
	/// <c>CanvasWorldBlock</c>) on Owner -- those follow the camera and dim the Lab backdrop.
	/// 0.12.274 keeps polaroids and Owner backdrops parked across switches. Force-complete still
	/// finishes Unlocking so an off-screen clip cannot stall, but it no longer hides or destroys
	/// that polaroid (CurrentAtlasId has already changed, which left adventures unselectable).
	/// </remarks>
	internal static class AtlasRuntimePopulator
	{
		private const string InjectedPrefix = "AdventurePolaroid_Lab_";
		private const string BackdropName = "__lokrAtlasBackdrop";
		private const string VanillaRootName = "__lokrVanillaAtlasRoot";
		private const string OwnerRootPrefix = "__lokrAtlasRoot_";

		private static AdventurePolaroid template;
		private static List<AdventurePolaroid> baked;
		private static bool capturedCamera;
		private static Vector2 originalColliderOffset;
		private static Vector2 originalColliderSize;
		private static Vector3 originalCameraPosition;
		private static GameObject vanillaRoot;
		private static bool vanillaRootBuilt;
		private static GameObject ownerRoot;
		private static GameObject labBackdrop;

		/// <summary>
		/// Populates the currently-loaded atlas scene for <paramref name="atlasId"/>: vanilla shows its
		/// own baked polaroids plus any Extension contributions; any other id (a real Owner atlas)
		/// parks Owner clones and the backdrop at that atlas's world offset. Vanilla objects stay as
		/// the scene authored them.
		/// </summary>
		/// <param name="atlasSwitch">
		/// True when the player used the cycle arrows. Mid-Unlocking polaroids are force-completed so
		/// the padlock clip cannot pause and loop on the next visit. The camera then jumps to that
		/// atlas's world park so vanilla decorations stay live.
		/// </param>
		internal static void Populate(string atlasId, bool atlasSwitch = false)
		{
			if (!EnsureSceneRefs())
			{
				LokrLabPlugin.Log.LogWarning("Atlas: no AdventurePolaroid in scene; skip populate.");
				return;
			}

			EnsureOwnerRoot();
			if (AtlasUnlockRules.ShouldForceCompleteUnlockOnSwitch(atlasSwitch))
			{
				ForceCompleteUnlockingPolaroids();
			}

			bool isVanilla = string.Equals(atlasId, AtlasFileModel.VanillaAtlasId, System.StringComparison.Ordinal);
			ownerRoot.SetActive(true);
			ownerRoot.name = OwnerRootPrefix + (isVanilla ? "none" : atlasId);
			SetVanillaScreenSpaceTableChrome(isVanilla);
			ApplyCameraBounds(atlasId, isVanilla);
			ApplyAtlasMusic(atlasId, isVanilla);

			List<AtlasCampaignRegistry.ResolvedNode> nodes = AtlasCampaignRegistry.ResolveNodes(atlasId, out List<string> warnings);
			foreach (string warning in warnings)
			{
				LokrLabPlugin.Log.LogWarning(warning);
			}

			HashSet<string> present = new HashSet<string>();
			if (isVanilla)
			{
				foreach (AdventurePolaroid polaroid in baked)
				{
					if (polaroid != null && !string.IsNullOrEmpty(polaroid.adventureId))
					{
						present.Add(polaroid.adventureId);
					}
				}
			}

			AdventurePolaroid[] liveClones = Object.FindObjectsOfType<AdventurePolaroid>(true);
			if (liveClones != null)
			{
				foreach (AdventurePolaroid live in liveClones)
				{
					if (live == null
						|| !live.gameObject.name.StartsWith(InjectedPrefix, System.StringComparison.Ordinal)
						|| string.IsNullOrEmpty(live.adventureId))
					{
						continue;
					}

					AtlasPolaroidTag tag = live.GetComponent<AtlasPolaroidTag>();
					string cloneAtlas = tag != null ? tag.AtlasId : null;
					if (AtlasUnlockRules.IsCloneOnAtlas(cloneAtlas, atlasId))
					{
						present.Add(live.adventureId);
					}
				}
			}

			foreach (AtlasCampaignRegistry.ResolvedNode resolved in nodes)
			{
				AtlasAdventureNodeModel node = resolved.Node;
				if (string.IsNullOrEmpty(node.AdventureId) || present.Contains(node.AdventureId))
				{
					continue;
				}

				try
				{
					SpawnClone(node, resolved.SourceFolder);
				}
				catch (System.Exception ex)
				{
					LokrLabPlugin.Log.LogWarning("Atlas: spawn failed for " + node.AdventureId + ": " + ex.Message);
				}
			}

			DumpSceneIfEnabled(atlasId);
		}

		/// <summary>
		/// Writes a timestamped scene tree after populate so atlas research does not depend on F-keys.
		/// </summary>
		private static void DumpSceneIfEnabled(string atlasId)
		{
			if (ModAPI.Config == null || !ModAPI.Config.DumpSceneHierarchies.Value)
			{
				return;
			}

			LokrLabPlugin.Log.LogInfo("Atlas: writing scene dump after populate id=" + atlasId);
			SceneHierarchyDumper.Dump(SceneManager.GetActiveScene(), ModAPI.Config.SceneDumpPath.Value);
		}

		/// <summary>
		/// Turns vanilla's camera-locked table fills on or off. Those canvases follow the live
		/// camera, so an Owner park still shows them unless their <c>Canvas</c> is disabled.
		/// GameObjects stay active -- world-space exo decorations are not in this name set.
		/// </summary>
		private static void SetVanillaScreenSpaceTableChrome(bool show)
		{
			Transform[] all = Object.FindObjectsOfType<Transform>(true);
			if (all == null)
			{
				return;
			}

			for (int i = 0; i < all.Length; i++)
			{
				Transform node = all[i];
				if (node == null || !AtlasVanillaRootRules.IsVanillaScreenSpaceTableChrome(node.name))
				{
					continue;
				}

				Canvas canvas = node.GetComponent<Canvas>();
				if (canvas != null)
				{
					canvas.enabled = show;
				}
			}
		}

		private static bool EnsureSceneRefs()
		{
			if (template == null)
			{
				AdventurePolaroid[] found = Object.FindObjectsOfType<AdventurePolaroid>();
				if (found == null || found.Length == 0)
				{
					return false;
				}

				baked = new List<AdventurePolaroid>();
				foreach (AdventurePolaroid polaroid in found)
				{
					if (polaroid != null && !polaroid.gameObject.name.StartsWith(InjectedPrefix, System.StringComparison.Ordinal))
					{
						baked.Add(polaroid);
					}
				}

				template = baked.Count > 0 ? baked[0] : found[0];
			}

			return template != null;
		}

		private static void EnsureOwnerRoot()
		{
			if (ownerRoot == null)
			{
				ownerRoot = new GameObject(OwnerRootPrefix + "none");
			}
		}

		/// <summary>Destroys every clone/backdrop from a previous Owner atlas so the root starts empty for the next one.</summary>
		private static void ClearOwnerRootChildren()
		{
			if (ownerRoot == null)
			{
				return;
			}

			for (int i = ownerRoot.transform.childCount - 1; i >= 0; i--)
			{
				Object.Destroy(ownerRoot.transform.GetChild(i).gameObject);
			}

			labBackdrop = null;
		}

		/// <summary>
		/// Destroys Lab-injected polaroid clones left under CanvasTable from a previous Populate.
		/// </summary>
		private static void ClearLabClones()
		{
			AdventurePolaroid[] found = Object.FindObjectsOfType<AdventurePolaroid>(true);
			if (found == null)
			{
				return;
			}

			foreach (AdventurePolaroid polaroid in found)
			{
				if (polaroid == null
					|| !polaroid.gameObject.name.StartsWith(InjectedPrefix, System.StringComparison.Ordinal))
				{
					continue;
				}

				Object.Destroy(polaroid.gameObject);
			}
		}

		/// <summary>
		/// Arms the newly-active atlas's own music cue (atlas-creator.md Phase 5), or releases
		/// control back to vanilla's own atlas playlist for the vanilla atlas or an Owner atlas with
		/// no authored cue. Only an Owner atlas can carry a cue -- an Extension has no identity of
		/// its own to look one up on.
		/// </summary>
		private static void ApplyAtlasMusic(string atlasId, bool isVanilla)
		{
			if (!isVanilla
				&& AtlasCampaignRegistry.TryFind(atlasId, out AtlasCampaignRegistry.Entry entry)
				&& entry.File != null && entry.File.Mode == AtlasMode.Owner)
			{
				EncounterMusic.ArmAtlas(entry.Folder, entry.File.Music);
			}
			else
			{
				EncounterMusic.ArmAtlas(null, null);
			}
		}

		/// <summary>Writes pan bounds and (for Owner atlases) the Lab backdrop without moving the collider transform.</summary>
		/// <remarks>
		/// Vanilla Awake sets <c>Zoom = ZoomMax</c> so the table fills the view. Owner backdrops are
		/// larger, so ZoomMax is farther out; resting zoom uses the same mid-range
		/// <see cref="AtlasMapRules.ResolveRestingZoom"/> that <c>CenterOnPolaroidWithTween</c> targets.
		/// </remarks>
		private static void ApplyCameraBounds(string atlasId, bool isVanilla)
		{
			CameraAtlasController camera = Object.FindObjectOfType<CameraAtlasController>();
			if (camera == null || camera.collider2d == null)
			{
				return;
			}

			if (!capturedCamera)
			{
				originalColliderOffset = camera.collider2d.offset;
				originalColliderSize = camera.collider2d.size;
				originalCameraPosition = camera.transform.position;
				capturedCamera = true;
			}

			camera.transform.DOKill(false);

			if (isVanilla)
			{
				camera.collider2d.offset = originalColliderOffset;
				camera.collider2d.size = originalColliderSize;
				camera.SetMaxMinOrthosizeCamera();
				if (camera.leanZoom != null)
				{
					camera.leanZoom.Zoom = camera.leanZoom.ZoomMax;
				}

				camera.transform.position = originalCameraPosition;
				return;
			}

			if (!AtlasCampaignRegistry.TryFind(atlasId, out AtlasCampaignRegistry.Entry entry) || entry.File.Mode != AtlasMode.Owner)
			{
				return;
			}

			float parkX = AtlasMapRules.ResolveWorldOffsetX(atlasId, AtlasRuntime.CycleOrder());
			float minX = entry.File.MinX;
			float minY = entry.File.MinY;
			float maxX = entry.File.MaxX;
			float maxY = entry.File.MaxY;
			Vector2 center = new Vector2((minX + maxX) * 0.5f + parkX, (minY + maxY) * 0.5f);
			Vector2 size = new Vector2(Mathf.Max(maxX - minX, 0.01f), Mathf.Max(maxY - minY, 0.01f));
			camera.collider2d.offset = center - (Vector2)camera.collider2d.transform.position;
			camera.collider2d.size = size;
			camera.SetMaxMinOrthosizeCamera();
			if (camera.leanZoom != null)
			{
				camera.leanZoom.Zoom = AtlasMapRules.ResolveRestingZoom(
					camera.leanZoom.ZoomMax, camera.leanZoom.ZoomMin);
			}

			camera.transform.position = new Vector3(center.x, center.y, camera.transform.position.z);
			Sprite background = LoadOwnerBackground(entry);
			ShowLabBackdrop(atlasId, camera, background, center, size);
			if (background == null && !string.IsNullOrEmpty(entry.File.Background))
			{
				LokrLabPlugin.Log.LogWarning("Atlas: Owner background missing at "
					+ Path.Combine(entry.Folder, entry.File.Background));
			}
		}

		/// <summary>Loads <paramref name="entry"/>'s Owner backdrop PNG, or null when unset/missing.</summary>
		private static Sprite LoadOwnerBackground(AtlasCampaignRegistry.Entry entry)
		{
			if (string.IsNullOrEmpty(entry.File.Background) || string.IsNullOrEmpty(entry.Folder))
			{
				return null;
			}

			string path = Path.Combine(entry.Folder, entry.File.Background);
			return File.Exists(path) ? ModAPI.Assets.LoadSprite(path) : null;
		}

		/// <summary>Instantiates a polaroid clone as a sibling of the vanilla template so its nested World Space canvas keeps a parent canvas.</summary>
		/// <remarks>
		/// Parenting under the Owner root (a scene object with no Canvas) turns the clone into Screen
		/// Space Overlay -- in-game 0.12.240 dump: template World Space 200x300 at z=90 became Overlay
		/// 1920x1080 at (960,540) and stole every brief click.
		/// </remarks>
		private static void SpawnClone(AtlasAdventureNodeModel node, string sourceFolder)
		{
			bool templateWasActive = template.gameObject.activeSelf;
			template.gameObject.SetActive(false);
			Transform cloneParent = template.transform.parent;
			if (cloneParent == null)
			{
				LokrLabPlugin.Log.LogWarning("Atlas: polaroid template has no parent; refusing clone so it cannot become Overlay.");
				template.gameObject.SetActive(templateWasActive);
				return;
			}

			GameObject clone = Object.Instantiate(template.gameObject, cloneParent);
			template.gameObject.SetActive(templateWasActive);
			clone.SetActive(false);
			clone.name = InjectedPrefix + node.AdventureId;
			AdventurePolaroid polaroidComponent = clone.GetComponent<AdventurePolaroid>();
			if (polaroidComponent == null)
			{
				Object.Destroy(clone);
				return;
			}

			polaroidComponent.adventureId = node.AdventureId;
			polaroidComponent.isTutorialAdventure = false;
			AtlasPolaroidTag tag = clone.GetComponent<AtlasPolaroidTag>();
			if (tag == null)
			{
				tag = clone.AddComponent<AtlasPolaroidTag>();
			}

			tag.NodeId = node.NodeId;
			tag.AtlasId = AtlasRuntime.CurrentAtlasId;
			Vector3 templatePosition = template.transform.position;
			float parkX = AtlasMapRules.ResolveWorldOffsetX(AtlasRuntime.CurrentAtlasId, AtlasRuntime.CycleOrder());
			clone.transform.position = new Vector3(node.X + parkX, node.Y, templatePosition.z);
			AttachUnlockFxIfMissing(clone);
			DisableLandscapeAnimators(clone);
			HideForestTemplateArt(clone);
			clone.SetActive(true);
			DisableLandscapeAnimators(clone);
			HideForestTemplateArt(clone);
			BindPhotoSprite(clone, tag, sourceFolder, ResolveCloneMapSprite(node, polaroidComponent));
		}

		/// <summary>
		/// Picks locked / unlocked / beaten polaroid art from the node's authored PNGs using live
		/// <c>IsLocked</c>, the unseen-unlock cinematic, and this node's completion flag.
		/// </summary>
		private static string ResolveCloneMapSprite(AtlasAdventureNodeModel node, AdventurePolaroid polaroid)
		{
			if (node == null)
			{
				return string.Empty;
			}

			int slot = SaveGameManager.GetActiveSlot();
			string atlasId = AtlasRuntime.CurrentAtlasId;
			bool locked = polaroid != null && polaroid.IsLocked;
			bool beaten = AdventureProgressStore.IsNodeCompleted(slot, atlasId, node.NodeId);
			bool unseen = false;
			if (AtlasUnlockRules.TryGetRequiredNodeId(new[] { node }, node.AdventureId, out string required)
				&& !string.IsNullOrEmpty(required))
			{
				unseen = AtlasUnlockRules.IsUnseenUnlock(
					required,
					AdventureProgressStore.IsNodeCompleted(slot, atlasId, required),
					AdventureProgressStore.IsUnlockSeen(slot, atlasId, node.NodeId));
			}

			return AtlasUnlockRules.ResolveMapSpriteFile(
				node,
				AtlasUnlockRules.ResolveArtState(locked, unseen, beaten));
		}

		/// <summary>Loads <paramref name="spriteFileName"/> and stamps it onto every Forest photo graphic on the clone.</summary>
		private static void BindPhotoSprite(GameObject clone, AtlasPolaroidTag tag, string sourceFolder, string spriteFileName)
		{
			if (clone == null || string.IsNullOrEmpty(sourceFolder) || string.IsNullOrEmpty(spriteFileName))
			{
				return;
			}

			string path = Path.Combine(sourceFolder, spriteFileName);
			if (!File.Exists(path))
			{
				LokrLabPlugin.Log.LogWarning("Atlas: Map sprite missing at " + path);
				return;
			}

			Sprite sprite = ModAPI.Assets.LoadSprite(path);
			if (sprite == null)
			{
				LokrLabPlugin.Log.LogWarning("Atlas: Map sprite failed to load at " + path);
				return;
			}

			sprite.name = spriteFileName;
			if (tag != null)
			{
				tag.BindMapSprite(sprite);
			}
			else
			{
				ApplyBoundMapSprite(clone, sprite);
			}
		}

		/// <summary>
		/// Hides the Forest template's landscape collage. Polaroid <c>Content</c> stays active so the
		/// gold arrow (<c>Enabled</c>) can render; only non-overlay children of Content are turned off.
		/// <c>AdventureLocked</c> / <c>AdventureUnlocking</c> stay up (unstamped) for the padlock cinematic.
		/// </summary>
		internal static void HideForestTemplateArt(GameObject clone)
		{
			if (clone == null)
			{
				return;
			}

			List<Transform> children = new List<Transform>();
			foreach (Transform child in clone.transform)
			{
				children.Add(child);
			}

			foreach (Transform child in children)
			{
				if (AtlasVanillaRootRules.IsForestPhotoNode(child.name))
				{
					child.gameObject.SetActive(false);
					continue;
				}

				if (child.name == "Content")
				{
					HideNonOverlayChildren(child);
				}
			}
		}

		/// <summary>
		/// Leaves gold-arrow / in-run overlay children of Content active and in front; hides Forest
		/// landscape siblings under the same folder.
		/// </summary>
		private static void HideNonOverlayChildren(Transform content)
		{
			if (content == null)
			{
				return;
			}

			List<Transform> children = new List<Transform>();
			foreach (Transform child in content)
			{
				children.Add(child);
			}

			foreach (Transform child in children)
			{
				if (AtlasVanillaRootRules.IsPolaroidOverlayName(child.name))
				{
					child.gameObject.SetActive(true);
					child.SetAsLastSibling();
					continue;
				}

				child.gameObject.SetActive(false);
			}
		}

		/// <summary>
		/// Stops landscape Animators under Forest photo nodes only. The polaroid root Animator stays
		/// enabled so Locked / Unlocking / Unlocked / in-run (gold arrow) states still play.
		/// </summary>
		private static void DisableLandscapeAnimators(GameObject clone)
		{
			if (clone == null)
			{
				return;
			}

			foreach (Transform child in clone.transform)
			{
				if (child == null || !AtlasVanillaRootRules.IsForestPhotoNode(child.name))
				{
					continue;
				}

				Behaviour[] behaviours = child.GetComponentsInChildren<Behaviour>(true);
				foreach (Behaviour behaviour in behaviours)
				{
					if (behaviour != null && behaviour.GetType().Name == "Animator")
					{
						behaviour.enabled = false;
					}
				}
			}
		}

		/// <summary>
		/// Overwrites every photo graphic on the Forest clone (Images, RawImages, SpriteRenderers)
		/// so the gold arrow, in-run, and lock overlays are never touched.
		/// </summary>
		/// <remarks>
		/// Replaces sprites in place rather than layering a Lab overlay GameObject -- a polaroid tap
		/// is driven by <c>AdventurePolaroid.OnPressOnTable</c>/its own <c>Collider2D</c>. The Forest
		/// template's Unlocked animator assigns the vanilla landscape after OnEnable, so
		/// <see cref="AtlasPolaroidTag"/> re-stamps this from LateUpdate while leaving the polaroid
		/// Animator enabled for the gold arrow and Unlocking cinematic.
		/// <see cref="Image.preserveAspect"/> matches Atlas Setup's board markers so a non-landscape
		/// PNG is not stretched to Forest's photo rect.
		/// </remarks>
		internal static void ApplyBoundMapSprite(GameObject clone, Sprite sprite)
		{
			if (clone == null || sprite == null)
			{
				return;
			}

			AdventurePolaroid polaroid = clone.GetComponent<AdventurePolaroid>();
			int applied = 0;
			Image[] images = clone.GetComponentsInChildren<Image>(true);
			foreach (Image image in images)
			{
				if (image == null || IsKeptHudImage(polaroid, image))
				{
					continue;
				}

				image.sprite = sprite;
				image.color = Color.white;
				image.enabled = true;
				image.preserveAspect = true;
				applied++;
			}

			RawImage[] rawImages = clone.GetComponentsInChildren<RawImage>(true);
			foreach (RawImage rawImage in rawImages)
			{
				if (rawImage == null
					|| AtlasVanillaRootRules.IsPolaroidOverlayName(rawImage.gameObject.name)
					|| HasUnlockFxAncestor(rawImage.transform))
				{
					continue;
				}

				rawImage.texture = sprite.texture;
				rawImage.color = Color.white;
				rawImage.enabled = true;
				applied++;
			}

			BringUnlockFxForward(clone);
			BringGoldArrowForward(clone, polaroid);

			if (applied == 0)
			{
				LokrLabPlugin.Log.LogWarning("Atlas: no photo graphic found on " + clone.name + " for map sprite.");
			}
		}

		/// <summary>
		/// True for the gold pointing arrow, in-run overlay, lock overlay, or anything named/sprited
		/// like vanilla's <c>Asst_SelectAdventure</c> HUD -- never overwritten with the map PNG.
		/// </summary>
		private static bool IsKeptHudImage(AdventurePolaroid polaroid, Image image)
		{
			if (image == null)
			{
				return true;
			}

			if (AtlasVanillaRootRules.IsPolaroidOverlayName(image.gameObject.name)
				|| AtlasVanillaRootRules.IsPolaroidUnlockFxName(image.gameObject.name)
				|| HasUnlockFxAncestor(image.transform))
			{
				return true;
			}

			if (image.sprite != null && AtlasVanillaRootRules.IsPolaroidOverlaySpriteName(image.sprite.name))
			{
				return true;
			}

			return polaroid != null
				&& (image == polaroid.inARunImage || image == polaroid.enabledAdventureImage || image == polaroid.lockedImage);
		}

		/// <summary>
		/// Puts lock/unlock FX canvases in front of stamped photo Images so the padlock cinematic is
		/// not buried under the Lab map PNG.
		/// </summary>
		private static void BringUnlockFxForward(GameObject clone)
		{
			if (clone == null)
			{
				return;
			}

			List<Transform> children = new List<Transform>();
			foreach (Transform child in clone.transform)
			{
				children.Add(child);
			}

			foreach (Transform child in children)
			{
				if (child != null && AtlasVanillaRootRules.IsPolaroidUnlockFxName(child.name))
				{
					child.SetAsLastSibling();
				}
			}
		}

		/// <summary>
		/// True when <paramref name="node"/> sits under <c>AdventureLocked</c> / <c>AdventureUnlocking</c>
		/// so a stamp pass cannot overwrite the padlock sprite.
		/// </summary>
		private static bool HasUnlockFxAncestor(Transform node)
		{
			Transform current = node;
			while (current != null)
			{
				if (AtlasVanillaRootRules.IsPolaroidUnlockFxName(current.name))
				{
					return true;
				}

				current = current.parent;
			}

			return false;
		}

		/// <summary>
		/// Puts the gold-arrow Graphics last among Content children so they sit on the Lab map PNG
		/// without raising Content above the unlock FX canvases.
		/// </summary>
		private static void BringGoldArrowForward(GameObject clone, AdventurePolaroid polaroid)
		{
			if (clone == null)
			{
				return;
			}

			Image overlay = polaroid != null ? polaroid.enabledAdventureImage : null;
			if (overlay != null)
			{
				overlay.transform.SetAsLastSibling();
			}

			Transform content = clone.transform.Find("Content");
			if (content == null)
			{
				return;
			}

			Image[] images = content.GetComponentsInChildren<Image>(true);
			foreach (Image image in images)
			{
				if (image != null && AtlasVanillaRootRules.IsPolaroidOverlayName(image.gameObject.name))
				{
					image.transform.SetAsLastSibling();
				}
			}
		}

		/// <summary>World Z of polaroids / table art, slightly behind them along the camera forward axis so the backdrop is not clipped at the camera plane.</summary>
		private static float ResolveWorldArtZ(CameraAtlasController camera)
		{
			float polaroidZ = template != null ? template.transform.position.z : 0f;
			if (camera == null)
			{
				return polaroidZ;
			}

			return polaroidZ + camera.transform.forward.z * 0.35f;
		}

		/// <summary>Spawns a dedicated backdrop under the Owner root at the authored bounds, at polaroid depth.</summary>
		private static void ShowLabBackdrop(
			string atlasId, CameraAtlasController camera, Sprite background, Vector2 center, Vector2 size)
		{
			if (background == null)
			{
				return;
			}

			string name = BackdropName + "_" + atlasId;
			if (ownerRoot != null)
			{
				Transform existing = ownerRoot.transform.Find(name);
				if (existing != null)
				{
					labBackdrop = existing.gameObject;
					return;
				}
			}

			float z = ResolveWorldArtZ(camera);
			labBackdrop = new GameObject(name);
			labBackdrop.layer = template != null ? template.gameObject.layer : 0;
			labBackdrop.transform.SetParent(ownerRoot.transform, worldPositionStays: false);
			SpriteRenderer renderer = labBackdrop.AddComponent<SpriteRenderer>();
			renderer.sprite = background;
			renderer.sortingOrder = -20;
			labBackdrop.transform.position = new Vector3(center.x, center.y, z);
			labBackdrop.transform.rotation = Quaternion.identity;
			labBackdrop.transform.localScale = Vector3.one;
			Vector3 spriteSize = background.bounds.size;
			if (spriteSize.x >= 0.0001f && spriteSize.y >= 0.0001f)
			{
				float uniform = AdventureMapRules.UniformFitScale(size.x, size.y, spriteSize.x, spriteSize.y);
				labBackdrop.transform.localScale = new Vector3(uniform, uniform, 1f);
			}
		}

		/// <summary>
		/// One-time (per scene load) move of every vanilla-only world subtree -- table, decorations --
		/// under a single container, so switching atlases is one <c>SetActive</c> instead of a
		/// per-component enabled-flag fight against vanilla's own animators and clips. Polaroids stay
		/// under CanvasTable so nested World Space canvases keep a parent canvas.
		/// </summary>
		private static void EnsureVanillaRoot()
		{
			if (vanillaRootBuilt)
			{
				return;
			}

			vanillaRootBuilt = true;
			if (vanillaRoot == null)
			{
				vanillaRoot = new GameObject(VanillaRootName);
			}

			List<Transform> moveList = new List<Transform>();
			foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
			{
				if (root == vanillaRoot || root == ownerRoot)
				{
					continue;
				}

				ClassifyForVanillaRoot(root.transform, moveList);
			}

			SweepNamedTableArt(moveList);

			foreach (Transform candidate in moveList)
			{
				candidate.SetParent(vanillaRoot.transform, worldPositionStays: true);
			}
		}

		/// <summary>Picks up Camera decorations the walk missed, skipping HUD and Settings-confirm fills that share table-art names.</summary>
		private static void SweepNamedTableArt(List<Transform> moveList)
		{
			Transform[] all = Object.FindObjectsOfType<Transform>(true);
			if (all == null)
			{
				return;
			}

			foreach (Transform node in all)
			{
				if (node == null || moveList.Contains(node))
				{
					continue;
				}

				if (vanillaRoot != null && node.root == vanillaRoot.transform)
				{
					continue;
				}

				bool namedArt = AtlasVanillaRootRules.IsVanillaTableArt(node.name);
				if (AtlasVanillaRootRules.IsPolaroidUnlockFxName(node.name))
				{
					continue;
				}

				bool loosePhoto = node.name == "AdventureUnlocked"
					&& node.GetComponentInParent<AdventurePolaroid>() == null;
				if (!namedArt && !loosePhoto)
				{
					continue;
				}

				bool hasHudOrModalAncestor = node.GetComponentInParent<IUIWindow>() != null
					|| node.GetComponentInParent<UIManager>() != null
					|| node.GetComponentInParent<UISimpleModalDialog>() != null;
				if (AtlasVanillaRootRules.ShouldSkipNamedArtSweep(hasHudOrModalAncestor))
				{
					continue;
				}

				moveList.Add(node);
			}
		}

		/// <summary>
		/// Hides baked vanilla polaroids on an Owner atlas even when they were not reparented (a parent
		/// canvas can keep them out of <c>vanillaRoot</c>). Restores them on vanilla.
		/// </summary>
		private static void SetBakedPolaroidsActive(bool active)
		{
			if (baked == null)
			{
				return;
			}

			foreach (AdventurePolaroid polaroid in baked)
			{
				if (polaroid == null)
				{
					continue;
				}

				if (vanillaRoot != null && polaroid.transform.root == vanillaRoot.transform)
				{
					continue;
				}

				polaroid.gameObject.SetActive(active);
			}
		}

		/// <summary>
		/// Snaps every <c>IsUnlocking</c> polaroid to Unlocked and hides padlock canvases. The
		/// polaroid stays active on its parked atlas so it can still be selected after a swap.
		/// </summary>
		internal static void ForceCompleteUnlockingPolaroids()
		{
			AdventurePolaroid[] polaroids = Object.FindObjectsOfType<AdventurePolaroid>(true);
			if (polaroids != null)
			{
				for (int i = 0; i < polaroids.Length; i++)
				{
					AdventurePolaroid polaroid = polaroids[i];
					if (polaroid == null || !polaroid.IsUnlocking)
					{
						continue;
					}

					bool wasActive = polaroid.gameObject.activeSelf;
					if (!wasActive)
					{
						polaroid.gameObject.SetActive(true);
					}

					polaroid.SetUnlockedState();
					HideUnlockFx(polaroid.transform);
					if (polaroid.enabledAdventureImage != null)
					{
						polaroid.enabledAdventureImage.enabled = !polaroid.IsLocked;
					}

					polaroid.FinishedUnlocking();
				}
			}

			HideLooseUnlockFx();
		}

		/// <summary>Deactivates padlock cinematic canvases under <paramref name="root"/>.</summary>
		private static void HideUnlockFx(Transform root)
		{
			if (root == null)
			{
				return;
			}

			Transform[] nodes = root.GetComponentsInChildren<Transform>(true);
			if (nodes == null)
			{
				return;
			}

			for (int i = 0; i < nodes.Length; i++)
			{
				Transform node = nodes[i];
				if (node != null && AtlasVanillaRootRules.IsPolaroidUnlockFxName(node.name))
				{
					node.gameObject.SetActive(false);
				}
			}
		}

		/// <summary>Hides padlock canvases that are not parented under a polaroid (scene-level leftovers).</summary>
		private static void HideLooseUnlockFx()
		{
			Transform[] all = Object.FindObjectsOfType<Transform>(true);
			if (all == null)
			{
				return;
			}

			for (int i = 0; i < all.Length; i++)
			{
				Transform node = all[i];
				if (node == null || !AtlasVanillaRootRules.IsPolaroidUnlockFxName(node.name))
				{
					continue;
				}

				if (node.GetComponentInParent<AdventurePolaroid>() != null)
				{
					continue;
				}

				node.gameObject.SetActive(false);
			}
		}

		/// <summary>
		/// After padlock Unlocking finishes: restore Owner camera zoom only when the player is
		/// still on that polaroid's atlas. Parked polaroids on other atlases stay active.
		/// </summary>
		internal static void OnPolaroidFinishedUnlocking(AdventurePolaroid polaroid)
		{
			string polaroidAtlas = AtlasFileModel.VanillaAtlasId;
			if (polaroid != null)
			{
				AtlasPolaroidTag tag = polaroid.GetComponent<AtlasPolaroidTag>();
				if (tag != null && !string.IsNullOrEmpty(tag.AtlasId))
				{
					polaroidAtlas = tag.AtlasId;
				}
			}

			if (!AtlasUnlockRules.IsUnlockOnCurrentAtlas(polaroidAtlas, AtlasRuntime.CurrentAtlasId))
			{
				return;
			}

			if (AnyPolaroidUnlocking())
			{
				return;
			}

			RestoreOwnerCameraAfterUnlock();
		}

		/// <summary>
		/// Returns Owner zoom and pan to the pre-unlock rest pose. Does not rebuild the backdrop.
		/// </summary>
		private static void RestoreOwnerCameraAfterUnlock()
		{
			string atlasId = AtlasRuntime.CurrentAtlasId;
			if (string.Equals(atlasId, AtlasFileModel.VanillaAtlasId, System.StringComparison.Ordinal))
			{
				return;
			}

			if (!AtlasCampaignRegistry.TryFind(atlasId, out AtlasCampaignRegistry.Entry entry)
				|| entry.File.Mode != AtlasMode.Owner)
			{
				return;
			}

			CameraAtlasController camera = Object.FindObjectOfType<CameraAtlasController>();
			if (camera == null)
			{
				return;
			}

			camera.transform.DOKill(false);
			if (camera.leanZoom != null)
			{
				camera.leanZoom.Zoom = AtlasMapRules.ResolveRestingZoom(
					camera.leanZoom.ZoomMax, camera.leanZoom.ZoomMin);
			}

			float parkX = AtlasMapRules.ResolveWorldOffsetX(atlasId, AtlasRuntime.CycleOrder());
			float minX = entry.File.MinX;
			float minY = entry.File.MinY;
			float maxX = entry.File.MaxX;
			float maxY = entry.File.MaxY;
			Vector2 center = new Vector2((minX + maxX) * 0.5f + parkX, (minY + maxY) * 0.5f);
			camera.transform.position = new Vector3(center.x, center.y, camera.transform.position.z);
		}

		/// <summary>True when any polaroid still has <c>IsUnlocking</c> (include inactive so a parked clip is counted).</summary>
		private static bool AnyPolaroidUnlocking()
		{
			AdventurePolaroid[] polaroids = Object.FindObjectsOfType<AdventurePolaroid>(true);
			if (polaroids == null)
			{
				return false;
			}

			for (int i = 0; i < polaroids.Length; i++)
			{
				if (polaroids[i] != null && polaroids[i].IsUnlocking)
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Copies scene-level padlock canvases onto a Lab clone when the Forest template did not
		/// parent them (they would otherwise live only on vanilla's own polaroid and vanish under
		/// <c>__lokrVanillaAtlasRoot</c>).
		/// </summary>
		private static void AttachUnlockFxIfMissing(GameObject clone)
		{
			if (clone == null)
			{
				return;
			}

			string[] names = { "AdventureLocked", "AdventureUnlocking" };
			for (int i = 0; i < names.Length; i++)
			{
				string fxName = names[i];
				if (clone.transform.Find(fxName) != null)
				{
					continue;
				}

				Transform source = FindUnlockFxSource(fxName);
				if (source == null)
				{
					continue;
				}

				GameObject copy = Object.Instantiate(source.gameObject, clone.transform);
				copy.name = fxName;
			}
		}

		/// <summary>First scene padlock canvas of <paramref name="fxName"/> that is not already on a Lab clone.</summary>
		private static Transform FindUnlockFxSource(string fxName)
		{
			Transform[] all = Object.FindObjectsOfType<Transform>(true);
			if (all == null)
			{
				return null;
			}

			for (int i = 0; i < all.Length; i++)
			{
				Transform node = all[i];
				if (node == null || node.name != fxName)
				{
					continue;
				}

				AdventurePolaroid parent = node.GetComponentInParent<AdventurePolaroid>();
				if (parent != null
					&& parent.gameObject.name.StartsWith(InjectedPrefix, System.StringComparison.Ordinal))
				{
					continue;
				}

				return node;
			}

			return null;
		}

		/// <summary>
		/// Recursively finds vanilla-atlas art. Polaroids stay under CanvasTable. HUD windows and Overlay
		/// canvases stay as a unit. Camera / EventSystem / metagame nodes stay but their children are
		/// still classified -- a <c>GraphicRaycaster</c> on a parent canvas is not a keep-signal.
		/// </summary>
		private static void ClassifyForVanillaRoot(Transform node, List<Transform> moveList)
		{
			bool isPolaroid = node.GetComponent<AdventurePolaroid>() != null;
			bool hasHudWindow = HasHudWindow(node.gameObject);
			bool hasOverlay = HasOverlayCanvas(node.gameObject);
			bool isInfrastructure = IsProtectedNode(node.gameObject, hasHudWindow, hasOverlay);
			if (isPolaroid)
			{
				return;
			}

			if (AtlasVanillaRootRules.IsCanvasTable(node.name))
			{
				return;
			}

			if (AtlasVanillaRootRules.IsVanillaTableArt(node.name))
			{
				moveList.Add(node);
				return;
			}

			if (AtlasVanillaRootRules.IsPolaroidUnlockFxName(node.name))
			{
				return;
			}

			if (node.name == "AdventureUnlocked"
				&& node.GetComponentInParent<AdventurePolaroid>() == null)
			{
				moveList.Add(node);
				return;
			}

			if (AtlasVanillaRootRules.KeepEntireSubtree(hasHudWindow, hasOverlay))
			{
				return;
			}

			if (isInfrastructure || ContainsProtectedDescendant(node))
			{
				List<Transform> children = new List<Transform>();
				foreach (Transform child in node)
				{
					children.Add(child);
				}

				foreach (Transform child in children)
				{
					ClassifyForVanillaRoot(child, moveList);
				}

				return;
			}

			if (HasArtContent(node))
			{
				moveList.Add(node);
			}
		}

		/// <summary>Cameras, EventSystem, metagame session, HUD windows, and Overlay canvases stay up for every atlas.</summary>
		private static bool IsProtectedNode(GameObject go, bool hasHudWindow, bool hasOverlay)
		{
			if (go == null)
			{
				return true;
			}

			return AtlasVanillaRootRules.IsInfrastructure(
				isSyntheticRoot: go == vanillaRoot || go == ownerRoot || go.name == "AtlasSwitchCanvas",
				hasCamera: go.GetComponent<Camera>() != null,
				hasEventSystem: go.GetComponent<EventSystem>() != null,
				hasMetagame: go.GetComponent<FullMetagameSessionData>() != null,
				hasHudWindow: hasHudWindow,
				hasOverlayCanvas: hasOverlay);
		}

		/// <summary><c>IUIWindow</c> (SELECT PARTY / brief / options), atlas <c>UIManager</c>, or Settings confirm.</summary>
		private static bool HasHudWindow(GameObject go)
		{
			return go.GetComponent<IUIWindow>() != null
				|| go.GetComponent<UIManager>() != null
				|| go.GetComponent<UISimpleModalDialog>() != null;
		}

		/// <summary>Screen Space Overlay canvas -- switch arrows, SRDebugger, overlay HUD.</summary>
		private static bool HasOverlayCanvas(GameObject go)
		{
			Canvas canvas = go.GetComponent<Canvas>();
			return canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay;
		}

		/// <summary>True when something under (not on) <paramref name="node"/> is HUD/camera infrastructure, so this node must be split.</summary>
		private static bool ContainsProtectedDescendant(Transform node)
		{
			foreach (Transform child in node)
			{
				if (SubtreeHasInfrastructure(child))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>True when this child or anything under it is HUD/camera/EventSystem infrastructure (polaroids are table art, not HUD).</summary>
		private static bool SubtreeHasInfrastructure(Transform node)
		{
			if (node.GetComponent<AdventurePolaroid>() != null)
			{
				return false;
			}

			bool hasHudWindow = HasHudWindow(node.gameObject);
			bool hasOverlay = HasOverlayCanvas(node.gameObject);
			if (IsProtectedNode(node.gameObject, hasHudWindow, hasOverlay))
			{
				return true;
			}

			foreach (Transform child in node)
			{
				if (SubtreeHasInfrastructure(child))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>True when this subtree has a world <c>Renderer</c> or UI <c>Image</c> anywhere -- the signal that it is real art worth moving, not an empty logic-only node.</summary>
		private static bool HasArtContent(Transform node)
		{
			return node.GetComponentInChildren<Renderer>(true) != null
				|| node.GetComponentInChildren<Image>(true) != null;
		}

		/// <summary>Drops cached scene references. Call on every fresh atlas scene load so a stale reference from a previous visit is never reused.</summary>
		internal static void ResetSceneCache()
		{
			vanillaRoot = null;
			vanillaRootBuilt = false;
			ownerRoot = null;
			labBackdrop = null;
			template = null;
			baked = null;
			capturedCamera = false;
			originalColliderOffset = Vector2.zero;
			originalColliderSize = Vector2.zero;
			originalCameraPosition = Vector3.zero;
		}
	}
}
