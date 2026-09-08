using System.Collections.Generic;
using HarmonyLib;
using Ironhide.Legends.Model.Metagame.Adventures;

namespace LokrLab.Adventure.Patches
{
	/// <summary>Additively registers a thin <see cref="AdventureDefinition"/> for every Lab-authored adventure so the id is a known, always-unlocked adventure.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 1c / 3b. Postfixes
	/// <see cref="AdventureManager.Init"/>, which runs once per game session and replaces
	/// <c>adventuresConfig</c> wholesale from <c>Balance/Adventures/AdventuresConfig</c> --
	/// appending here (rather than patching <c>AdventureDefinitionConfig.Parse</c> itself) keeps this
	/// patch untangled from the JSON-parsing path and its required <c>tutorial</c> key invariant.
	///
	/// Both <c>adventures</c> (list) and <c>adventuresById</c> (dictionary) get the new entry --
	/// <c>AdventureManager.IsUnlocked</c> reads the id straight out of <c>adventuresById</c> with no
	/// null guard on the lookup result, so an id present only in the list would NRE the first time
	/// anything checks whether it's unlocked.
	///
	/// <c>unlockAchievement</c> stays null: <c>IsUnlocked</c> treats a null/blank achievement as
	/// always-unlocked (on a non-demo build, which is the only build this mod targets), matching
	/// Adventure Creator's locked v1 scope -- no achievement-gating system for Lab content.
	/// </remarks>
	[HarmonyPatch(typeof(AdventureManager), nameof(AdventureManager.Init))]
	internal static class AdventureDefinitionInjectPatch
	{
		private static void Postfix(AdventureManager __instance)
		{
			AdventureDefinitionConfig config = __instance.AdventuresConfig;
			if (config == null)
			{
				return;
			}

			if (config.adventures == null)
			{
				config.adventures = new List<AdventureDefinition>();
			}

			if (config.adventuresById == null)
			{
				config.adventuresById = new Dictionary<string, AdventureDefinition>();
			}

			foreach (AdventureCampaignRegistry.Entry entry in AdventureCampaignRegistry.ScanAll())
			{
				if (config.adventuresById.ContainsKey(entry.Id))
				{
					continue;
				}

				AdventureDefinition definition = new AdventureDefinition
				{
					id = entry.Id,
					unlockAchievement = null,
					isTutorial = false,
					victoryAchievements = new List<string>()
				};

				config.adventures.Add(definition);
				config.adventuresById.Add(entry.Id, definition);
			}
		}
	}
}
