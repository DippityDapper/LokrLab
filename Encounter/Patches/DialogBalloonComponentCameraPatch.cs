using System;
using System.Reflection;
using HarmonyLib;
using Ironhide.Legends.View.Game.Dialogs;
using LokrCharacterLab;
using UnityEngine;

namespace LokrLab.Encounter.Patches
{
	/// <summary>Re-points a freshly-instantiated <see cref="DialogBalloonComponent"/>'s private camera cache onto the embed hole camera.</summary>
	/// <remarks>
	/// See <c>docs/issues/unresolved/cinematic-comment-balloon-not-visible.md</c>. Applied because
	/// <c>DialogBalloonComponent.Awake</c> caches <c>Camera.main</c> once, and <c>LateUpdate</c> uses
	/// only that cached camera for <c>RectTransformUtility.WorldToScreenPoint</c> every frame -- a
	/// separate reference from the balloon's own <c>Canvas.worldCamera</c> (confirmed already
	/// correct). A Lab-embedded fight's additively-loaded scene can have more than one GameObject
	/// tagged "MainCamera" (the same class of bug <c>EmbeddedSceneCameraBasePatch</c> works around
	/// elsewhere), so <c>Camera.main</c> can resolve to the wrong one. This reassigns the private
	/// <c>mainCamera</c> field onto <see cref="EncounterCamera.ResolveHoleCamera"/> whenever a
	/// Lab-embedded fight is active; confirmed harmless but did not resolve the balloon's invisible
	/// position on its own -- kept as a real, low-risk defensive fix pending further investigation of
	/// the issue above.
	/// </remarks>
	[HarmonyPatch(typeof(DialogBalloonComponent), "Awake")]
	internal static class DialogBalloonComponentCameraPatch
	{
		private static readonly FieldInfo MainCameraField =
			AccessTools.Field(typeof(DialogBalloonComponent), "mainCamera");

		private static void Postfix(DialogBalloonComponent __instance)
		{
			try
			{
				if (!EmbeddedFightHost.IsActive || MainCameraField == null)
				{
					return;
				}

				Camera holeCamera = EncounterCamera.ResolveHoleCamera();
				if (holeCamera == null)
				{
					return;
				}

				MainCameraField.SetValue(__instance, holeCamera);
			}
			catch (Exception)
			{
				// Best-effort; leave the vanilla Camera.main cache untouched on any failure.
			}
		}
	}
}
