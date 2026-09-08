using System;
using System.Collections.Generic;
using System.Globalization;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>Unity-side <see cref="EncounterSpawnEval"/> factories for Setup, Sandbox, and campaign.</summary>
	internal static class EncounterSpawnContext
	{
		/// <summary>Setup board: no chance roll. Empty selected id shows every row.</summary>
		internal static EncounterSpawnEval Setup(string selectedVariantId)
		{
			return new EncounterSpawnEval
			{
				SetupPreview = true,
				SelectedVariantId = selectedVariantId ?? string.Empty
			};
		}

		/// <summary>Sandbox Play: rolls vanilla chance and the weighted pool; selected variant stands in for quest/darkness/not-in-quest.</summary>
		internal static EncounterSpawnEval Sandbox(string selectedVariantId)
		{
			return new EncounterSpawnEval
			{
				SelectedVariantId = selectedVariantId ?? string.Empty,
				RollChance = true,
				NextRoll = () => UnityEngine.Random.value,
				NextWeightRoll = total => total < 1 ? 1 : UnityEngine.Random.Range(1, total + 1)
			};
		}

		/// <summary>Campaign override: rolls vanilla chance and the weighted pool, and reads live quest / darkness when available.</summary>
		/// <remarks>
		/// Vanilla <c>EncounterDefinition.CheckCanSpawn</c> reads
		/// <c>EncounterManager.QuestStatus.context.GetObject(key)</c>, not a string dictionary on
		/// MapQuestStatus. A missing bag drops every quest-gated row (Woods Crossroads instant
		/// victory). See docs/issues/unresolved/campaign-override-quest-gated-enemies-missing.md.
		/// </remarks>
		internal static EncounterSpawnEval Campaign()
		{
			Dictionary<string, string> questValues = TryReadQuestValues();
			if (questValues == null)
			{
				LokrLabPlugin.Log.LogWarning(
					"EncounterSpawnContext: no live quest context bag -- quest-gated variants will not spawn.");
			}

			return new EncounterSpawnEval
			{
				LiveQuest = true,
				InQuest = TryReadInQuest(),
				RollChance = true,
				NextRoll = () => UnityEngine.Random.value,
				NextWeightRoll = total => total < 1 ? 1 : UnityEngine.Random.Range(1, total + 1),
				QuestValues = questValues,
				Darkness = TryReadDarkness()
			};
		}

		private static int TryReadDarkness()
		{
			try
			{
				if (!MetagameManager.IsInstanceValid || MetagameManager.instance == null)
				{
					return 0;
				}

				IMapManager map = MetagameManager.instance.MapManager;
				return map != null ? map.DarknessLevel : 0;
			}
			catch (Exception)
			{
				return 0;
			}
		}

		private static bool TryReadInQuest()
		{
			try
			{
				if (!MetagameManager.IsInstanceValid || MetagameManager.instance == null
					|| MetagameManager.instance.EncounterManager == null)
				{
					return true;
				}

				return MetagameManager.instance.EncounterManager.IsInQuest;
			}
			catch (Exception)
			{
				return true;
			}
		}

		private static Dictionary<string, string> TryReadQuestValues()
		{
			try
			{
				if (!MetagameManager.IsInstanceValid || MetagameManager.instance == null
					|| MetagameManager.instance.EncounterManager == null)
				{
					return null;
				}

				MapQuestStatus status = MetagameManager.instance.EncounterManager.QuestStatus;
				if (status == null)
				{
					return null;
				}

				return ReadContextBag(status.context);
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>
		/// Copies <see cref="SerializableAbilityContext"/> into string pairs. Int/float items
		/// stringify so <c>variant=1</c> still matches a SetInt bag (vanilla casts GetObject to
		/// string and would throw on an int).
		/// </summary>
		private static Dictionary<string, string> ReadContextBag(SerializableAbilityContext ctx)
		{
			if (ctx == null)
			{
				return null;
			}

			Dictionary<string, string> bag = new Dictionary<string, string>(StringComparer.Ordinal);
			if (ctx.datas != null)
			{
				foreach (KeyValuePair<string, SerializableAbilityContext.SerializableAbilityContextItem> pair in ctx.datas)
				{
					if (string.IsNullOrEmpty(pair.Key))
					{
						continue;
					}

					AddBagValue(bag, pair.Key, ctx.GetObject(pair.Key));
				}
			}

			if (bag.Count == 0 && ctx.serializableItems != null)
			{
				for (int i = 0; i < ctx.serializableItems.Count; i++)
				{
					SerializableAbilityContext.SerializableAbilityContextItem item = ctx.serializableItems[i];
					if (item == null || string.IsNullOrEmpty(item.name))
					{
						continue;
					}

					AddBagValue(bag, item.name, item.AsString());
				}
			}

			return bag;
		}

		private static void AddBagValue(Dictionary<string, string> bag, string key, object raw)
		{
			if (raw == null)
			{
				return;
			}

			bag[key] = Convert.ToString(raw, CultureInfo.InvariantCulture);
		}
	}
}
