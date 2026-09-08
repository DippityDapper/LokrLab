using System;
using System.Collections.Generic;

namespace LokrLab.Encounter
{
	/// <summary>
	/// One spawn rule on a named variant or a combatant. Schema v22 stores these in a <c>rules</c>
	/// array; leftover v21 flat chance / weight / quest / darkness / not-in-quest keys migrate on
	/// load. Quest context may repeat on one owner; chance, weight, darkness, and not-in-quest
	/// may not; chance and weight cannot share an owner.
	/// </summary>
	internal sealed class EncounterSpawnRule
	{
		/// <summary>Vanilla <c>variant-chance</c>: spawn fails when a 0-1 roll is below <see cref="Chance"/>.</summary>
		internal const string TypeChance = "chance";

		/// <summary>Lab-only weighted pool share. Grants only when this owner wins the once-per-fight roll.</summary>
		internal const string TypeWeight = "weight";

		/// <summary>Vanilla <c>variant-quest-context</c> <c>key=value</c> gate. May appear more than once on one owner.</summary>
		internal const string TypeQuestContext = "questContext";

		/// <summary>Vanilla <c>variant-darkness-min</c> / <c>variant-darkness-max</c> campaign-map band.</summary>
		internal const string TypeDarkness = "darkness";

		/// <summary>Vanilla <c>notInQuest</c>. True fails in a live campaign quest fight.</summary>
		internal const string TypeNotInQuest = "notInQuest";

		/// <summary>Add-menu order. Unique types gray out once present; chance and weight gray each other.</summary>
		internal static readonly string[] AddOrder =
		{
			TypeChance,
			TypeWeight,
			TypeQuestContext,
			TypeDarkness,
			TypeNotInQuest
		};

		/// <summary>Unique legal slug inside this owner's rule list.</summary>
		internal string Id = string.Empty;

		/// <summary>One of the <c>Type*</c> constants.</summary>
		internal string Type = string.Empty;

		/// <summary>Payload for <see cref="TypeChance"/>. Null means the rule grants without rolling.</summary>
		internal float? Chance;

		/// <summary>Payload for <see cref="TypeWeight"/>. Null or 0 means the rule never grants.</summary>
		internal int? Weight;

		/// <summary>Payload for <see cref="TypeQuestContext"/>. Raw <c>key=value</c>, or empty.</summary>
		internal string QuestContext = string.Empty;

		/// <summary>Payload for <see cref="TypeDarkness"/>. Null means no min bound.</summary>
		internal int? DarknessMin;

		/// <summary>Payload for <see cref="TypeDarkness"/>. Null means no max bound.</summary>
		internal int? DarknessMax;

		/// <summary>Payload for <see cref="TypeNotInQuest"/>. Null is treated as true when the type is not-in-quest.</summary>
		internal bool? NotInQuest;

		/// <summary>True when this type may appear more than once on one owner.</summary>
		internal static bool AllowsMultiple(string type)
		{
			return string.Equals(type, TypeQuestContext, StringComparison.Ordinal);
		}

		/// <summary>True when the two types cannot share an owner (chance versus weight).</summary>
		internal static bool Incompatible(string leftType, string rightType)
		{
			return (string.Equals(leftType, TypeChance, StringComparison.Ordinal)
					&& string.Equals(rightType, TypeWeight, StringComparison.Ordinal))
				|| (string.Equals(leftType, TypeWeight, StringComparison.Ordinal)
					&& string.Equals(rightType, TypeChance, StringComparison.Ordinal));
		}

		/// <summary>True when the Add menu should leave this type clickable on <paramref name="rules"/>.</summary>
		internal static bool CanAdd(IReadOnlyList<EncounterSpawnRule> rules, string type)
		{
			if (string.IsNullOrEmpty(type) || !IsKnownType(type))
			{
				return false;
			}

			if (rules == null || rules.Count == 0)
			{
				return true;
			}

			for (int i = 0; i < rules.Count; i++)
			{
				EncounterSpawnRule rule = rules[i];
				if (rule == null || string.IsNullOrEmpty(rule.Type))
				{
					continue;
				}

				if (Incompatible(rule.Type, type))
				{
					return false;
				}

				if (!AllowsMultiple(type) && string.Equals(rule.Type, type, StringComparison.Ordinal))
				{
					return false;
				}
			}

			return true;
		}

		/// <summary>Inspector / Add-menu label for a type token.</summary>
		internal static string DisplayLabel(string type)
		{
			if (string.Equals(type, TypeChance, StringComparison.Ordinal))
			{
				return "Chance";
			}

			if (string.Equals(type, TypeWeight, StringComparison.Ordinal))
			{
				return "Weight";
			}

			if (string.Equals(type, TypeQuestContext, StringComparison.Ordinal))
			{
				return "Quest context";
			}

			if (string.Equals(type, TypeDarkness, StringComparison.Ordinal))
			{
				return "Darkness";
			}

			if (string.Equals(type, TypeNotInQuest, StringComparison.Ordinal))
			{
				return "Not in quest";
			}

			return type ?? string.Empty;
		}

		/// <summary>True when <paramref name="type"/> is a stored spawn-rule token.</summary>
		internal static bool IsKnownType(string type)
		{
			return string.Equals(type, TypeChance, StringComparison.Ordinal)
				|| string.Equals(type, TypeWeight, StringComparison.Ordinal)
				|| string.Equals(type, TypeQuestContext, StringComparison.Ordinal)
				|| string.Equals(type, TypeDarkness, StringComparison.Ordinal)
				|| string.Equals(type, TypeNotInQuest, StringComparison.Ordinal);
		}

		/// <summary>True when this rule joins the weighted pool (weight greater than 0).</summary>
		internal static bool HasWeight(EncounterSpawnRule rule)
		{
			return rule != null
				&& string.Equals(rule.Type, TypeWeight, StringComparison.Ordinal)
				&& rule.Weight.HasValue
				&& rule.Weight.Value > 0;
		}

		/// <summary>First rule of this type, or null.</summary>
		internal static EncounterSpawnRule Find(IReadOnlyList<EncounterSpawnRule> rules, string type)
		{
			if (rules == null || string.IsNullOrEmpty(type))
			{
				return null;
			}

			for (int i = 0; i < rules.Count; i++)
			{
				EncounterSpawnRule rule = rules[i];
				if (rule != null && string.Equals(rule.Type, type, StringComparison.Ordinal))
				{
					return rule;
				}
			}

			return null;
		}

		/// <summary>
		/// Rules that spawn eval and ToJson should use. Non-empty <see cref="EncounterVariantModel.Rules"/>
		/// win; otherwise leftover flat v21 fields become a list (chance is skipped when weight is set,
		/// matching v21).
		/// </summary>
		internal static List<EncounterSpawnRule> Effective(EncounterVariantModel variant)
		{
			if (variant == null)
			{
				return new List<EncounterSpawnRule>();
			}

			if (variant.Rules != null && variant.Rules.Count > 0)
			{
				return variant.Rules;
			}

			return FromFlat(
				variant.Chance,
				variant.Weight,
				variant.QuestContext,
				variant.DarknessMin,
				variant.DarknessMax,
				variant.NotInQuest);
		}

		/// <summary>Combatant rules, or an empty list. Combatants have no leftover flat spawn fields.</summary>
		internal static List<EncounterSpawnRule> Effective(EncounterCombatantModel combatant)
		{
			if (combatant == null || combatant.Rules == null)
			{
				return new List<EncounterSpawnRule>();
			}

			return combatant.Rules;
		}

		/// <summary>
		/// Builds rules from leftover v21 flat keys. Order is not-in-quest, quest context, darkness,
		/// then chance or weight (weight wins when both are set, matching v21).
		/// </summary>
		internal static List<EncounterSpawnRule> FromFlat(
			float? chance,
			int? weight,
			string questContext,
			int? darknessMin,
			int? darknessMax,
			bool? notInQuest)
		{
			List<EncounterSpawnRule> rules = new List<EncounterSpawnRule>();
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			if (notInQuest.HasValue)
			{
				rules.Add(Create(TypeNotInQuest, used, rule => rule.NotInQuest = notInQuest));
			}

			if (!string.IsNullOrEmpty(questContext))
			{
				rules.Add(Create(TypeQuestContext, used, rule => rule.QuestContext = questContext));
			}

			if (darknessMin.HasValue || darknessMax.HasValue)
			{
				rules.Add(Create(TypeDarkness, used, rule =>
				{
					rule.DarknessMin = darknessMin;
					rule.DarknessMax = darknessMax;
				}));
			}

			bool hasWeight = weight.HasValue && weight.Value > 0;
			if (hasWeight)
			{
				rules.Add(Create(TypeWeight, used, rule => rule.Weight = weight));
			}
			else if (chance.HasValue)
			{
				rules.Add(Create(TypeChance, used, rule => rule.Chance = chance));
			}

			return rules;
		}

		/// <summary>Copies leftover flat fields into <c>rules</c> when that list is empty, then clears the flats.</summary>
		internal static void MigrateOwner(
			List<EncounterSpawnRule> rules,
			ref float? chance,
			ref int? weight,
			ref string questContext,
			ref int? darknessMin,
			ref int? darknessMax,
			ref bool? notInQuest)
		{
			if (rules == null)
			{
				return;
			}

			if (rules.Count == 0)
			{
				List<EncounterSpawnRule> migrated = FromFlat(
					chance, weight, questContext, darknessMin, darknessMax, notInQuest);
				for (int i = 0; i < migrated.Count; i++)
				{
					rules.Add(migrated[i]);
				}
			}

			chance = null;
			weight = null;
			questContext = string.Empty;
			darknessMin = null;
			darknessMax = null;
			notInQuest = null;
		}

		/// <summary>Migrates every variant and combatant on <paramref name="file"/> after parse.</summary>
		internal static void MigrateFile(EncounterFileModel file)
		{
			if (file == null)
			{
				return;
			}

			if (file.Variants != null)
			{
				for (int i = 0; i < file.Variants.Count; i++)
				{
					EncounterVariantModel variant = file.Variants[i];
					if (variant == null)
					{
						continue;
					}

					if (variant.Rules == null)
					{
						variant.Rules = new List<EncounterSpawnRule>();
					}

					MigrateOwner(
						variant.Rules,
						ref variant.Chance,
						ref variant.Weight,
						ref variant.QuestContext,
						ref variant.DarknessMin,
						ref variant.DarknessMax,
						ref variant.NotInQuest);
				}
			}

			if (file.Combatants == null)
			{
				return;
			}

			for (int i = 0; i < file.Combatants.Count; i++)
			{
				EncounterCombatantModel combatant = file.Combatants[i];
				if (combatant != null && combatant.Rules == null)
				{
					combatant.Rules = new List<EncounterSpawnRule>();
				}
			}
		}

		/// <summary>A new rule of <paramref name="type"/> with a unique <c>rule_*</c> id and type defaults.</summary>
		internal static EncounterSpawnRule Create(string type, ICollection<string> usedIds)
		{
			return Create(type, usedIds, null);
		}

		private static EncounterSpawnRule Create(
			string type,
			ICollection<string> usedIds,
			Action<EncounterSpawnRule> assign)
		{
			EncounterSpawnRule rule = new EncounterSpawnRule
			{
				Id = EncounterFileModel.MintCombatantId(IdStem(type), usedIds),
				Type = type ?? string.Empty
			};
			if (usedIds != null)
			{
				usedIds.Add(rule.Id);
			}

			if (string.Equals(type, TypeChance, StringComparison.Ordinal))
			{
				rule.Chance = 0.5f;
			}
			else if (string.Equals(type, TypeWeight, StringComparison.Ordinal))
			{
				rule.Weight = 1;
			}
			else if (string.Equals(type, TypeNotInQuest, StringComparison.Ordinal))
			{
				rule.NotInQuest = true;
			}

			if (assign != null)
			{
				assign(rule);
			}

			return rule;
		}

		private static string IdStem(string type)
		{
			if (string.Equals(type, TypeQuestContext, StringComparison.Ordinal))
			{
				return "rule_questcontext";
			}

			if (string.Equals(type, TypeNotInQuest, StringComparison.Ordinal))
			{
				return "rule_notinquest";
			}

			if (string.Equals(type, TypeDarkness, StringComparison.Ordinal))
			{
				return "rule_darkness";
			}

			if (string.Equals(type, TypeWeight, StringComparison.Ordinal))
			{
				return "rule_weight";
			}

			return "rule_chance";
		}
	}
}
