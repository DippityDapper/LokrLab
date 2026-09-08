using System;
using System.ComponentModel;
using HarmonyLib;
using SRDebugger.Internal;
using SRDebugger.Services.Implementation;

namespace LokrLab.Adventure.Patches
{
	/// <summary>
	/// Registers a dev-only "Reward Tier" cheat in SRDebugger Options (Ctrl+Shift+F3) so a tester
	/// can force <see cref="AdventureQuestBuilder"/>'s simple/complex reward branch without needing
	/// to actually level a real party past <c>starLimit.normal</c> -- adventure-creator.md Stage 0's
	/// reward-tier play-test needs both branches exercised, and <c>PartyStars</c> is real hero
	/// progression, not something safe to fake by mutating save data mid-test.
	/// </summary>
	/// <remarks>
	/// Mirrors <c>LokrPatch.Patches.VanillaCheatsPatch</c>'s own registration pattern (postfix on
	/// <see cref="OptionsServiceImpl"/>'s constructor, since <c>SRDebugService</c>'s ctor can NRE
	/// and get discarded/rebuilt after boot -- tracking the instance, not a one-shot flag, is what
	/// survives that). Kept local to LokrLab rather than folded into LokrPatch's own cheat
	/// container, since <c>AdventureQuestBuilder.DebugForceComplex</c> is Adventure-Creator-only
	/// state and LokrPatch has no dependency on LokrLab.
	/// </remarks>
	internal static class AdventureRewardTierCheatsPatch
	{
		private static readonly AdventureRewardTierCheatOptions CheatOptions = new AdventureRewardTierCheatOptions();
		private static OptionsServiceImpl registeredInstance;

		[HarmonyPatch(typeof(OptionsServiceImpl), MethodType.Constructor)]
		private static class OptionsCtorPatch
		{
			private static void Postfix(OptionsServiceImpl __instance)
			{
				RegisterWith(__instance);
			}
		}

		private static void RegisterWith(OptionsServiceImpl target)
		{
			if (target == null || ReferenceEquals(target, registeredInstance))
			{
				return;
			}

			registeredInstance = target;

			try
			{
				target.AddContainer(CheatOptions);
				LokrLabPlugin.Log.LogInfo("Registered AdventureCheats (Reward Tier override) in SRDebugger Options.");
			}
			catch (Exception ex)
			{
				LokrLabPlugin.Log.LogWarning("AdventureCheats registration: " + ex.Message);
			}
		}
	}

	/// <summary>Test-only tri-state: which reward branch <see cref="AdventureQuestBuilder"/> should treat every quest as.</summary>
	internal enum RewardTierOverride
	{
		/// <summary>Use the real <c>PartyStars() &gt;= starLimit.normal()</c> check (default).</summary>
		Auto,

		/// <summary>Force every Lab-authored quest's reward roll onto its simple/weak-party tier.</summary>
		ForceSimple,

		/// <summary>Force every Lab-authored quest's reward roll onto its complex/strong-party tier.</summary>
		ForceComplex
	}

	/// <summary>SRDebugger Options bag exposing <see cref="AdventureQuestBuilder.DebugForceComplex"/> as a dropdown.</summary>
	internal sealed class AdventureRewardTierCheatOptions
	{
		[Category("AdventureCheats")]
		public RewardTierOverride RewardTier
		{
			get
			{
				if (!AdventureQuestBuilder.DebugForceComplex.HasValue)
				{
					return RewardTierOverride.Auto;
				}

				return AdventureQuestBuilder.DebugForceComplex.Value
					? RewardTierOverride.ForceComplex
					: RewardTierOverride.ForceSimple;
			}
			set
			{
				AdventureQuestBuilder.DebugForceComplex = value switch
				{
					RewardTierOverride.ForceSimple => false,
					RewardTierOverride.ForceComplex => true,
					_ => (bool?)null
				};
			}
		}
	}
}
