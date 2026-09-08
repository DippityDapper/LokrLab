using System;
using System.Collections.Generic;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Utils;
using Ironhide.Legends.View.Game.Dialogs;
using Ironhide.Legends.View.Game.Units;
using Ironhide.Localization;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>
	/// Plays Lab-authored cinematic sequences by compiling their self-relative step tree into a real
	/// vanilla <see cref="Cinematic"/> (built from <see cref="CinematicHelper"/> primitives) and
	/// running it through the same <see cref="CinematicManagerComponent"/> vanilla itself uses.
	/// </summary>
	/// <remarks>
	/// Encounter Creator Phase 27. Mirrors <see cref="EncounterMusic"/>'s Arm/Tick/Play/Reset shape
	/// and trigger-region wiring exactly, with an independent <c>fired</c> set -- a trigger firing
	/// its music cue does not consume its cinematic cue, and vice versa (see
	/// <see cref="EncounterCinematicRules"/>'s remarks). Phase 29 compiles optional absolute hex
	/// destinations, a snapshotted <c>trigger</c> actor, and <c>nontrigger:N</c> for the rest of
	/// the live party; relative deltas stay the default. A move whose dest is the actor's current
	/// hex skips <c>MoveCinematicUnitF</c> (vanilla snaps an occupied dest to a neighbor).
	/// Does not reimplement any vanilla primitive:
	/// every leaf compiles to a real <c>CinematicHelper</c> call or a
	/// <see cref="CinematicItemWithDelegate"/> wrapping one, exactly as the "what the player should
	/// call" list in the "Relative snapshots" research lock
	/// (docs/roadmaps/started/encounter-creator.md) specifies. A missing/dead resolved actor makes
	/// the affected leaf a no-op (vanilla's own <c>MoveCinematicUnitF</c>/<c>FindCinematicUnit</c>
	/// already degrade this way; leaves this class writes itself, like <c>animate</c>/<c>face</c>,
	/// guard the same way explicitly).
	/// </remarks>
	internal static class EncounterCinematic
	{
		private static EncounterFileModel file;
		private static HashSet<string> fired;
		private static bool onStartPlayed;
		private static UnitGroup? cinematicFollowGroup;
		private static string cinematicFollowActorId;
		private static string pendingPocketCinematicId;

		/// <summary>Arms this armed fight's cinematic catalog. Does not play <c>OnStartCinematic</c> -- see <see cref="PlayOnStart"/>.</summary>
		internal static void Arm(EncounterFileModel armedFile)
		{
			ClearWatches();
			file = armedFile;
			fired = new HashSet<string>(StringComparer.Ordinal);
		}

		/// <summary>Clears all armed state, including the shared actor registry. Call whenever the corresponding <see cref="EncounterMusic.Reset"/> call happens.</summary>
		internal static void Reset()
		{
			ClearWatches();
			EncounterCinematicActors.Clear();
		}

		private static void ClearWatches()
		{
			file = null;
			fired = null;
			onStartPlayed = false;
			cinematicFollowGroup = null;
			cinematicFollowActorId = null;
			pendingPocketCinematicId = null;
		}

		/// <summary>Plays a pocket wake cinematic that was deferred until no unit is mid-action.</summary>
		/// <remarks>
		/// Hit-wake calls <see cref="PlayForPocket"/> from inside <c>Unit.DoHit</c>, while the
		/// attacker's attack animation is still running. Starting a cinematic then freezes that
		/// animation and soft-locks the fight. Same idle gate as the old trigger-hex Tick:
		/// <see cref="Unit.IsStuffHappening"/>, plus an already-running cinematic.
		/// See docs/issues/resolved/hit-wake-cinematic-freezes-attack-animation.md.
		/// </remarks>
		internal static void Tick(Stage stage)
		{
			TickCameraFollow(stage);
			if (string.IsNullOrEmpty(pendingPocketCinematicId) || file == null)
			{
				return;
			}

			if (BoardBusy(stage))
			{
				return;
			}

			string cinematicId = pendingPocketCinematicId;
			pendingPocketCinematicId = null;
			Play(stage, cinematicId, isOnStart: false, onStartFightLeaf: null);
		}

		/// <summary>Plays this pocket's wake cinematic, or queues it until the board is idle.</summary>
		internal static void PlayForPocket(Stage stage, string pocketKey)
		{
			if (file == null || string.IsNullOrEmpty(pocketKey))
			{
				return;
			}

			EncounterPocketRules.MarkTriggersFired(file.Triggers, pocketKey, fired);
			string cinematicId = EncounterPocketRules.CinematicCue(file, pocketKey);
			if (cinematicId == null)
			{
				return;
			}

			if (BoardBusy(stage))
			{
				pendingPocketCinematicId = cinematicId;
				return;
			}

			Play(stage, cinematicId, isOnStart: false, onStartFightLeaf: null);
		}

		/// <summary>True when a unit is mid-move/attack or a cinematic is already running.</summary>
		private static bool BoardBusy(Stage stage)
		{
			if (stage != null && stage.units != null)
			{
				for (int i = 0; i < stage.units.Count; i++)
				{
					Unit unit = stage.units[i];
					if (unit != null && unit.IsStuffHappening)
					{
						return true;
					}
				}
			}

			return MonoSingleton<CinematicManagerComponent>.IsInstanceValid
				&& MonoSingleton<CinematicManagerComponent>.Instance.isCinematicRunning;
		}

		/// <summary>True after <see cref="Arm"/> and until <see cref="Reset"/> — a Lab Encounter is supplying this fight's cinematic catalog.</summary>
		internal static bool IsArmed => file != null;

		/// <summary>True when this armed fight names an <c>OnStartCinematic</c> that has not played yet this fight.</summary>
		internal static bool HasPendingOnStart()
		{
			return file != null && EncounterCinematicRules.HasCue(file.OnStartCinematic) && !onStartPlayed;
		}

		/// <summary>
		/// Plays the armed <c>OnStartCinematic</c>. <paramref name="realStartFight"/> is invoked by the
		/// compiled <c>startFight</c> leaf (legal only here) once the sequence reaches it -- callers
		/// gate the real <c>Stage.StartFight()</c> on this so vanilla's own "cinematic unblocks the
		/// fight" shape is reproduced exactly. No-op (does not mark played) when nothing is pending.
		/// </summary>
		internal static void PlayOnStart(Stage stage, Action realStartFight)
		{
			if (!HasPendingOnStart())
			{
				return;
			}

			onStartPlayed = true;
			Play(stage, file.OnStartCinematic, isOnStart: true, onStartFightLeaf: realStartFight);
		}

		private static void Play(Stage stage, string cinematicId, bool isOnStart, Action onStartFightLeaf)
		{
			EncounterCinematicModel model = file != null ? EncounterCinematicRules.Find(file.Cinematics, cinematicId) : null;
			if (model == null)
			{
				LokrLabPlugin.Log.LogWarning("EncounterCinematic: unknown sequence '" + cinematicId + "'.");
				return;
			}

			string problem = EncounterCinematicRules.ValidateForContext(model, isOnStart);
			if (problem != null)
			{
				LokrLabPlugin.Log.LogWarning("EncounterCinematic: '" + cinematicId + "' " + problem);
				return;
			}

			if (!MonoSingleton<CinematicManagerComponent>.IsInstanceValid)
			{
				LokrLabPlugin.Log.LogWarning(
					"EncounterCinematic: no CinematicManagerComponent -- cannot play '" + cinematicId + "'.");
				return;
			}

			try
			{
				// CinematicManagerComponent.Start() only enables canvasHUDBars when
				// LevelManager.runCinematics was true at scene load -- never the case for a
				// Lab-embedded fight -- so it stays inactive for that scene instance's lifetime and
				// every "bars" step's tween coroutine fails silently (confirmed in-game 2026-08-21:
				// "Coroutine couldn't be started because the game object 'CanvasHUDBars' is
				// inactive!" on every run). Forcing it active here before playing is harmless for a
				// real vanilla room too, where it is already active.
				GameObject barsRoot = MonoSingleton<CinematicManagerComponent>.Instance.canvasHUDBars;
				if (barsRoot != null && !barsRoot.activeSelf)
				{
					barsRoot.SetActive(true);
				}

				ForceCameraAdjust(gameplayAdjust: false, cinematicAdjust: true);

				CinematicHelper helper = new CinematicHelper();
				List<CinematicItem> compiled = CompileSteps(helper, stage, model.Steps, isOnStart, onStartFightLeaf);
				// Belt-and-suspenders trailing restore, appended to every compiled sequence
				// regardless of what the author's own steps did: guarantees the ability bar and
				// letterbox bars end up back in their normal gameplay state even if vanilla's own
				// automatic EndCinematicHud (called by RunCinematicCoroutine after this whole
				// sequence finishes) doesn't reliably do so for a Lab-embedded fight -- confirmed
				// in-game 2026-08-21 (Sandbox) and 2026-08-22 (Adventure Play): a trigger cinematic
				// left only the initiative bar visible, with no end-turn/ability access. Root cause
				// found by reading vanilla's own decompiled CinematicHelper/PowerBarsVisibility:
				// CinematicHelper.SetIngameHudVisibility only flips PowerBarsVisibility.isActive --
				// it never calls ShowHud/ShowPowerBarButtons at all, so it cannot by itself undo a
				// hidingHUD flag stuck true from an earlier hide whose tween's OnComplete never ran
				// (the same class of race already fixed for PowerBarsVisibility.Init via
				// SandboxFightControls.EnsureFightHud, which forces hidingHUD = false and calls
				// ShowHud/ShowPowerBarButtons directly, bypassing that gate entirely). Reusing that
				// same helper here instead of guessing at a second patch keeps one authority for
				// "make the fight HUD definitely visible" and applies uniformly to Sandbox,
				// Adventure Play, and a real campaign fight alike.
				// Idempotent (a no-op) when the sequence's own authored steps already restored these.
				compiled.Add(helper.SetIngameHudVisibility(true));
				compiled.Add(helper.SetCinematicBarsVisibility(false));
				compiled.Add(helper.SetCurtain(true));
				compiled.Add(new CinematicItemWithDelegate((manager, item) =>
				{
					ForceCameraAdjust(gameplayAdjust: true, cinematicAdjust: false);
					SetCameraFollowTarget(null);
					SandboxFightControls.EnsureFightHud(stage);
					item.isDone = true;
				}));
				Cinematic cinematic = helper.Cinematic(compiled);
				cinematic.name = model.Id;
				MonoSingleton<CinematicManagerComponent>.Instance.RunCinematic(cinematic);
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("EncounterCinematic: '" + cinematicId + "' failed to play: " + ex);
			}
		}

		private static List<CinematicItem> CompileSteps(
			CinematicHelper helper,
			Stage stage,
			List<EncounterCinematicStep> steps,
			bool isOnStart,
			Action onStartFightLeaf)
		{
			List<CinematicItem> items = new List<CinematicItem>();
			if (steps == null)
			{
				return items;
			}

			for (int i = 0; i < steps.Count; i++)
			{
				CinematicItem item = CompileStep(helper, stage, steps[i], isOnStart, onStartFightLeaf);
				if (item != null)
				{
					items.Add(item);
				}
			}

			return items;
		}

		private static CinematicItem CompileStep(
			CinematicHelper helper,
			Stage stage,
			EncounterCinematicStep step,
			bool isOnStart,
			Action onStartFightLeaf)
		{
			if (step == null || !EncounterCinematicStep.IsKnownKind(step.Kind))
			{
				return null;
			}

			switch (step.Kind)
			{
				case EncounterCinematicStep.KindMove:
					return CompileMove(helper, stage, step);
				case EncounterCinematicStep.KindWait:
					return helper.Sleep(step.Seconds);
				case EncounterCinematicStep.KindAnimate:
					return CompileAnimate(helper, step);
				case EncounterCinematicStep.KindFace:
					return CompileFace(helper, step);
				case EncounterCinematicStep.KindComment:
					return CompileComment(helper, step);
				case EncounterCinematicStep.KindCamera:
					return CompileCamera(helper, step);
				case EncounterCinematicStep.KindBars:
					return helper.SetCinematicBarsVisibility(step.Visible);
				case EncounterCinematicStep.KindCurtain:
					return helper.SetCurtain(step.Visible);
				case EncounterCinematicStep.KindHud:
					return helper.SetIngameHudVisibility(step.Visible);
				case EncounterCinematicStep.KindStartFight:
					return CompileStartFight(isOnStart, onStartFightLeaf);
				case EncounterCinematicStep.KindSequence:
					return helper.Sequence(CompileSteps(helper, stage, step.Children, isOnStart, onStartFightLeaf));
				case EncounterCinematicStep.KindParallel:
					return helper.Parallel(CompileSteps(helper, stage, step.Children, isOnStart, onStartFightLeaf));
				default:
					return null;
			}
		}

		private static CinematicItem CompileMove(CinematicHelper helper, Stage stage, EncounterCinematicStep step)
		{
			string actorId = step.Actor;
			int dCol = step.DCol;
			int dRow = step.DRow;
			bool absolute = step.Absolute;
			int col = step.Col;
			int row = step.Row;
			bool running = step.Running;
			Unit snapshot = null;
			if (EncounterCinematicMoveRules.IsTrigger(actorId)
				|| EncounterCinematicMoveRules.IsNonTrigger(actorId))
			{
				snapshot = EncounterCinematicActors.Resolve(actorId);
			}

			Func<UnitViewComponent> unitProvider = () =>
			{
				Unit unit = snapshot ?? EncounterCinematicActors.Resolve(actorId);
				if (unit == null || unit.unitView == null)
				{
					return null;
				}

				if (ShouldSkipMove(unit, absolute, dCol, dRow, col, row))
				{
					return null;
				}

				return unit.unitView;
			};
			Func<Vector3> posProvider = () =>
			{
				Unit unit = snapshot ?? EncounterCinematicActors.Resolve(actorId);
				Vector3 fallback = unit != null && unit.unitView != null
					? unit.unitView.transform.position
					: Vector3.zero;
				if (absolute)
				{
					return EncounterCinematicActors.OffsetWorld(stage, col, row, fallback);
				}

				return EncounterCinematicActors.RelativeWorld(stage, unit, dCol, dRow);
			};
			return helper.MoveCinematicUnitF(unitProvider, posProvider, () => running);
		}

		/// <summary>
		/// True when the dest is the unit's current hex. Vanilla <c>MoveCinematicUnitF</c> treats
		/// that occupied dest as impassable and walks to a neighbor; skip the walk instead.
		/// </summary>
		private static bool ShouldSkipMove(Unit unit, bool absolute, int dCol, int dRow, int destCol, int destRow)
		{
			int currentCol = 0;
			int currentRow = 0;
			if (absolute && !EncounterCinematicActors.TryCurrentOffset(unit, out currentCol, out currentRow))
			{
				return false;
			}

			return EncounterCinematicMoveRules.DestIsCurrent(
				absolute, dCol, dRow, destCol, destRow, currentCol, currentRow);
		}

		private static CinematicItem CompileAnimate(CinematicHelper helper, EncounterCinematicStep step)
		{
			string actorId = step.Actor;
			string clip = step.Clip ?? string.Empty;
			return new CinematicItemWithDelegate((manager, item) =>
			{
				Unit unit = EncounterCinematicActors.Resolve(actorId);
				if (unit != null && unit.unitView != null && !string.IsNullOrEmpty(clip))
				{
					try
					{
						helper.PlayInstantAnimation(unit.unitView, clip);
					}
					catch (Exception ex)
					{
						LokrLabPlugin.Log.LogWarning("EncounterCinematic: animate '" + clip + "' failed: " + ex);
					}
				}

				item.isDone = true;
			});
		}

		private static CinematicItem CompileFace(CinematicHelper helper, EncounterCinematicStep step)
		{
			string actorId = step.Actor;
			string face = step.Face ?? string.Empty;
			Func<List<UnitViewComponent>> unitsProvider = () =>
			{
				List<UnitViewComponent> list = new List<UnitViewComponent>();
				Unit unit = EncounterCinematicActors.Resolve(actorId);
				if (unit != null && unit.unitView != null)
				{
					list.Add(unit.unitView);
				}

				return list;
			};

			// "Left"/"Right" matches vanilla's own LookAt literal directions. Anything else is
			// passed through as a raw target token (a vanilla cinematicId to face toward) -- a
			// known v1 simplification, since resolving "another Lab actor id" through LookAt's own
			// string-keyed lookup only works when that actor also carries a vanilla cinematic tag.
			return helper.LookAt(unitsProvider, () => face);
		}

		/// <summary>Compiles a <c>comment</c> step into vanilla's <see cref="CinematicHelper.ShowComment"/>.</summary>
		/// <remarks>
		/// Bug fixed 2026-08-21 (confirmed in-game): <c>ShowComment</c> resolves its anchor through
		/// vanilla's own <c>FindCinematicUnit(cinematicId)</c> -- a raw string lookup against
		/// <c>CinematicIdsManagerComponent</c> -- not our <c>hero:N</c>/<c>combatant:rowId</c> resolver.
		/// A <c>cinematic:</c> actor already carries that tag; any other actor kind does not, so
		/// <c>ShowComment</c> silently showed nothing at all (just a "Could not find
		/// cinematicEntity"/"...cinematicUnit" warning pair, no balloon) rather than the merely
		/// "unanchored" degradation originally assumed. The id provider now lazily tags the resolved
		/// unit's own GameObject with its actor id the first time this step actually runs, so
		/// <c>FindCinematicUnit</c> finds it under that same string. Units without a
		/// <c>CinematicIdsComponent</c> already attached still degrade harmlessly (best-effort tag).
		///
		/// A related bug (also fixed, but not sufficient on its own -- see
		/// <c>docs/issues/unresolved/cinematic-comment-balloon-not-visible.md</c>): <c>ShowComment</c>
		/// gets its <c>DialogViewConfig tracking</c> via an unchecked
		/// <c>CinematicIdsManagerComponent.Find(cinematicId).GetComponent&lt;DialogViewConfig&gt;()</c>,
		/// and a Lab-spawned unit tagged only via <c>AddCinematicIds</c> above never had one, leaving
		/// <c>tracking</c> null (a silent no-op in <c>DialogBalloonComponent.LateUpdate</c>). Also
		/// adds a <c>DialogViewConfigComponent</c> (<c>attachName = "Head"</c>, matching the socket
		/// every vanilla rig frame carries per <c>CombatPlaybackRequirements</c>) to the same
		/// GameObject when missing, right after tagging it. The balloon is still not visible even
		/// with both fixes applied; the issue above tracks further investigation.
		/// </remarks>
		private static CinematicItem CompileComment(CinematicHelper helper, EncounterCinematicStep step)
		{
			string actorId = step.Actor ?? string.Empty;
			string cinematicIdArgument = actorId;
			if (cinematicIdArgument.StartsWith(EncounterCinematicActors.CinematicPrefix, StringComparison.Ordinal))
			{
				cinematicIdArgument = cinematicIdArgument.Substring(EncounterCinematicActors.CinematicPrefix.Length);
			}

			bool tagAttempted = false;
			Func<string> idProvider = () =>
			{
				if (!tagAttempted && !string.IsNullOrEmpty(actorId)
					&& !actorId.StartsWith(EncounterCinematicActors.CinematicPrefix, StringComparison.Ordinal))
				{
					tagAttempted = true;
					try
					{
						Unit unit = EncounterCinematicActors.Resolve(actorId);
						if (unit != null && unit.unitView != null)
						{
							helper.AddCinematicIds(unit.unitView.gameObject, new List<string> { actorId });

							DialogViewConfigComponent viewConfig = unit.unitView.gameObject.GetComponent<DialogViewConfigComponent>();
							if (viewConfig == null)
							{
								viewConfig = unit.unitView.gameObject.AddComponent<DialogViewConfigComponent>();
								viewConfig.attachName = "Head";
								viewConfig.commentColor = Color.white;
							}
						}
					}
					catch (Exception)
					{
						// Best-effort: no CinematicIdsComponent on this unit to tag -- ShowComment
						// just shows an unanchored balloon instead.
					}
				}

				return cinematicIdArgument;
			};
			return helper.ShowComment(idProvider, () => ResolveCommentText(step), step.Seconds);
		}

		/// <summary>
		/// Resolves a comment step's speech-balloon text for the game's current language: a real
		/// translation from <see cref="LabCatalogRules.EncounterCommentLocKey"/> if the runtime loc
		/// table has one for this step's own <see cref="EncounterCinematicStep.CommentId"/>, else
		/// the step's own English <see cref="EncounterCinematicStep.Text"/>. Resolved lazily (called
		/// from <c>ShowComment</c>'s own <c>Func&lt;string&gt;</c> provider, not baked in at compile
		/// time) so a language switch mid-session still shows the right text next time this
		/// cinematic plays.
		/// </summary>
		private static string ResolveCommentText(EncounterCinematicStep step)
		{
			if (!string.IsNullOrEmpty(step.CommentId) && LocalizationManager.instance != null)
			{
				string localized = LocalizationManager.instance.TryLocalizeString(LabCatalogRules.EncounterCommentLocKey(step.CommentId));
				if (!string.IsNullOrEmpty(localized))
				{
					return localized;
				}
			}

			return step.Text ?? string.Empty;
		}

		/// <summary>
		/// A cinematic camera step never uses vanilla's own <c>CinematicHelper.CameraFollowGroup</c> /
		/// <c>CameraBase.KeepTargetsOnCamera</c> path -- see <c>docs/issues/resolved/sandbox-encounter-camera-autofocus-wrong.md</c>:
		/// that math is fullscreen-<c>CameraWindow</c>-based and lands in the wrong place inside the
		/// Lab embed hole (already forced off for regular per-turn autofocus via
		/// <see cref="LokrLab.Encounter.EncounterCamera.SuppressFightAutofocus"/>/<c>EmbeddedFightKeepTargetsOnCameraPatch</c>,
		/// which would otherwise swallow a cinematic's follow request too). Instead this sets a
		/// static follow target that <see cref="TickCameraFollow"/> drives every frame using the same
		/// hole-aware camera math <c>EmbeddedFightCameraPatches</c> already uses for drag/zoom.
		/// </summary>
		private static CinematicItem CompileCamera(CinematicHelper helper, EncounterCinematicStep step)
		{
			string target = step.CameraTarget ?? string.Empty;

			return new CinematicItemWithDelegate((manager, item) =>
			{
				SetCameraFollowTarget(target);
				item.isDone = true;
			});
		}

		/// <summary>Sets the hole-aware follow target that <see cref="TickCameraFollow"/> reads every frame. Null/empty clears it.</summary>
		private static void SetCameraFollowTarget(string target)
		{
			cinematicFollowActorId = null;
			cinematicFollowGroup = null;

			if (string.IsNullOrEmpty(target))
			{
				return;
			}

			if (string.Equals(target, EncounterFileModel.BadSide, StringComparison.Ordinal))
			{
				cinematicFollowGroup = UnitGroup.BadSide;
			}
			else if (string.Equals(target, EncounterFileModel.GoodSide, StringComparison.Ordinal))
			{
				cinematicFollowGroup = UnitGroup.GoodSide;
			}
			else
			{
				cinematicFollowActorId = target;
			}
		}

		/// <summary>
		/// Every-frame hole-aware camera follow for the active cinematic's <c>camera</c> target (see
		/// <see cref="CompileCamera"/>'s remarks for why this bypasses vanilla's own follow math). A
		/// no-op when no cinematic camera step has run yet, or after <see cref="Play"/>'s trailing
		/// restore clears the target.
		/// </summary>
		private static void TickCameraFollow(Stage stage)
		{
			if (cinematicFollowGroup == null && string.IsNullOrEmpty(cinematicFollowActorId))
			{
				return;
			}

			if (!MonoSingleton<CameraBase>.IsInstanceValid || stage == null || stage.units == null)
			{
				return;
			}

			Vector3? target = ComputeCameraFollowTarget(stage);
			if (target == null)
			{
				return;
			}

			CameraBase cameraBase = MonoSingleton<CameraBase>.Instance;
			Vector3 current = cameraBase.transform.position;
			Vector3 desired = new Vector3(target.Value.x, target.Value.y, current.z);
			Vector3 next = Vector3.Lerp(current, desired, Mathf.Clamp01(Time.deltaTime * CameraFollowLerpSpeed));
			cameraBase.transform.position = next;

			Camera hole = EncounterCamera.ResolveHoleCamera();
			if (hole != null && hole.transform != cameraBase.transform)
			{
				Vector3 holePosition = hole.transform.position;
				hole.transform.position = new Vector3(next.x, next.y, holePosition.z);
			}

			EncounterCamera.ClampPlayPosition(cameraBase, hole);
		}

		private const float CameraFollowLerpSpeed = 4f;

		private static Vector3? ComputeCameraFollowTarget(Stage stage)
		{
			if (!string.IsNullOrEmpty(cinematicFollowActorId))
			{
				Unit unit = EncounterCinematicActors.Resolve(cinematicFollowActorId);
				return unit != null && unit.unitView != null ? unit.unitView.transform.position : (Vector3?)null;
			}

			UnitGroup group = cinematicFollowGroup.Value;
			Vector3 sum = Vector3.zero;
			int count = 0;
			for (int i = 0; i < stage.units.Count; i++)
			{
				Unit unit = stage.units[i];
				if (unit == null || unit.unitGroup != group || unit.unitView == null
					|| unit.states == null || unit.states.IsOn("DEAD"))
				{
					continue;
				}

				sum += unit.unitView.transform.position;
				count++;
			}

			return count > 0 ? (Vector3?)(sum / count) : null;
		}

		/// <summary>
		/// Forces <see cref="CameraBase"/>'s sibling <c>gameplayCamera</c>/<c>cinematicCamera</c>
		/// <c>CameraAdjust</c> flags directly, as a Lab-side safety net alongside the compiled
		/// sequence rather than trusting <c>CinematicManagerComponent.StartCinematicHud</c>/
		/// <c>EndCinematicHud</c> alone.
		/// </summary>
		/// <remarks>
		/// Fixes the confirmed 2026-08-21 "camera does not follow, pan/zoom still works during
		/// cinematics" report: <c>StartCinematicHud</c> documents doing exactly this same toggle, but
		/// a Lab-embedded fight scene can hold a stale or duplicate <see cref="CameraBase"/>
		/// reference (the same class of bug <c>EmbeddedSceneCameraBasePatch</c> already works around
		/// for <c>Camera.main</c> alone, leaving <c>gameplayCamera</c>/<c>cinematicCamera</c>
		/// untouched) such that the toggle either never reaches the live instance the player actually
		/// sees, or reaches it too late. This bypasses that entirely by reading
		/// <see cref="MonoSingleton{T}.Instance"/> fresh at the moment our own cinematic starts and
		/// ends, in addition to (not instead of) vanilla's own call.
		/// </remarks>
		private static void ForceCameraAdjust(bool gameplayAdjust, bool cinematicAdjust)
		{
			if (!MonoSingleton<CameraBase>.IsInstanceValid)
			{
				return;
			}

			CameraBase cameraBase = MonoSingleton<CameraBase>.Instance;
			if (cameraBase.gameplayCamera != null)
			{
				cameraBase.gameplayCamera.CameraAdjust = gameplayAdjust;
			}

			if (cameraBase.cinematicCamera != null)
			{
				cameraBase.cinematicCamera.CameraAdjust = cinematicAdjust;
			}
		}

		private static CinematicItem CompileStartFight(bool isOnStart, Action onStartFightLeaf)
		{
			if (!isOnStart || onStartFightLeaf == null)
			{
				// Legal only inside OnStartCinematic; every other context ignores it (a no-op leaf)
				// per the schema note -- a trigger cinematic must never unblock the fight.
				return new CinematicItemWithDelegate((manager, item) => { item.isDone = true; });
			}

			return new CinematicItemWithDelegate((manager, item) =>
			{
				try
				{
					onStartFightLeaf();
				}
				catch (Exception ex)
				{
					LokrLabPlugin.Log.LogWarning("EncounterCinematic: startFight callback failed: " + ex.Message);
				}

				item.isDone = true;
			});
		}
	}
}
