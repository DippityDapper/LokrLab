using System;
using System.Collections.Generic;
using System.Globalization;

namespace LokrLab.Encounter
{
	/// <summary>
	/// How a fight or preview decides which variant-assigned rows spawn. Setup never rolls;
	/// Sandbox uses the selected variant as quest-context stand-in and still rolls vanilla chance
	/// and the weighted pool; campaign uses live quest / darkness.
	/// </summary>
	internal sealed class EncounterSpawnEval
	{
		/// <summary>True for the Setup board: no chance roll, no live quest. Empty <see cref="SelectedVariantId"/> shows every row.</summary>
		internal bool SetupPreview;

		/// <summary>Named variant the author has selected, or empty for Ungrouped / Variants / root.</summary>
		internal string SelectedVariantId = string.Empty;

		/// <summary>When true, each variant with a chance gate is rolled (Sandbox and campaign).</summary>
		internal bool RollChance;

		/// <summary>Deterministic 0-1 rolls keyed by variant id. Missing keys fall back to <see cref="NextRoll"/>.</summary>
		internal Dictionary<string, float> ChanceRolls;

		/// <summary>0-1 roll when <see cref="ChanceRolls"/> has no entry. Null plus <see cref="RollChance"/> treats the roll as 1 (always pass).</summary>
		internal Func<float> NextRoll { get; set; }

		/// <summary>1-based roll against the weighted pool total. Missing falls back to <see cref="NextWeightRoll"/>.</summary>
		internal int? WeightRoll;

		/// <summary>Given the pool total, returns a 1-based roll in 1..total. Null plus no <see cref="WeightRoll"/> uses 1 (the first slice).</summary>
		internal Func<int, int> NextWeightRoll { get; set; }

		/// <summary>True after <see cref="EncounterVariantRules.ResolveWeightedWinner"/> has rolled once for this eval.</summary>
		internal bool WeightedWinnerResolved;

		/// <summary>The one weighted-pool winner owner key for this eval. Empty means the pool had no eligible owner. Keys are <c>variant:{id}</c> or <c>combatant:{id}</c>.</summary>
		internal string WeightedWinnerId = string.Empty;

		/// <summary>When true, darkness / not-in-quest / quest-context use the live fields below instead of the selected variant.</summary>
		internal bool LiveQuest;

		/// <summary>True while a campaign quest fight is running. Vanilla <c>notInQuest</c> fails when this is true.</summary>
		internal bool InQuest;

		/// <summary>Live map darkness level. Compared to a variant's min/max when set.</summary>
		internal int Darkness;

		/// <summary>Live quest bag (key to value). Null means quest-context gates cannot match.</summary>
		internal Dictionary<string, string> QuestValues;
	}

	/// <summary>
	/// Named-variant spawn rules (Encounter Creator Phase 25) plus v19 same-hex group migration.
	/// Ungrouped rows always spawn. Assigned rows walk unit rules then that unit's variant rules;
	/// the first rule that grants wins. Empty unit list falls through to the variant; empty on both
	/// means always spawn. Weighted owners that reach a weight rule share one 1-based pool;
	/// exactly one of them wins.
	/// </summary>
	internal static class EncounterVariantRules
	{
		/// <summary>Implicit always-spawn tree child. Not stored in <c>encounter.json</c>.</summary>
		internal const string UngroupedId = "ungrouped";

		/// <summary>Owner-key prefix for a named variant's weight / chance cache entries.</summary>
		internal const string VariantOwnerPrefix = "variant:";

		/// <summary>Owner-key prefix for a combatant's own weight / chance cache entries.</summary>
		internal const string CombatantOwnerPrefix = "combatant:";

		/// <summary>True when this combatant should be considered for spawn or Setup preview before exclusive-pick.</summary>
		internal static bool ShouldAppear(
			EncounterFileModel file,
			EncounterCombatantModel combatant,
			EncounterSpawnEval eval)
		{
			if (combatant == null || eval == null)
			{
				return true;
			}

			if (eval.SetupPreview)
			{
				return VisibleInSetup(combatant.VariantId, eval.SelectedVariantId);
			}

			return WalkGrants(
				EncounterSpawnRule.Effective(combatant),
				VariantRules(file, combatant.VariantId),
				CombatantOwnerKey(combatant.Id),
				combatant.VariantId,
				eval,
				file);
		}

		/// <summary>True when this variant-assigned decoration should be considered for spawn or Setup preview before exclusive-pick.</summary>
		internal static bool ShouldAppear(EncounterFileModel file, string variantId, EncounterSpawnEval eval)
		{
			if (eval == null)
			{
				return true;
			}

			if (eval.SetupPreview)
			{
				return VisibleInSetup(variantId, eval.SelectedVariantId);
			}

			if (string.IsNullOrEmpty(variantId))
			{
				return true;
			}

			return WalkGrants(
				null,
				VariantRules(file, variantId),
				VariantOwnerKey(variantId),
				variantId,
				eval,
				file);
		}

		/// <summary>
		/// Setup board filter: empty selection shows every row; a named variant shows Ungrouped
		/// plus that variant's members. Not a spawn filter.
		/// </summary>
		internal static bool VisibleInSetup(string variantId, string selectedVariantId)
		{
			if (string.IsNullOrEmpty(selectedVariantId)
				|| string.Equals(selectedVariantId, UngroupedId, StringComparison.Ordinal))
			{
				return true;
			}

			return string.IsNullOrEmpty(variantId)
				|| string.Equals(variantId, selectedVariantId, StringComparison.Ordinal);
		}

		/// <summary>Combatant ids that should spawn after rules and exclusive-pick.</summary>
		internal static HashSet<string> ResolveCombatantIds(EncounterFileModel file, EncounterSpawnEval eval)
		{
			HashSet<string> appearing = new HashSet<string>(StringComparer.Ordinal);
			if (file == null || file.Combatants == null)
			{
				return appearing;
			}

			List<EncounterCombatantModel> rows = new List<EncounterCombatantModel>();
			for (int i = 0; i < file.Combatants.Count; i++)
			{
				EncounterCombatantModel combatant = file.Combatants[i];
				if (combatant == null || string.IsNullOrEmpty(combatant.Id)
					|| string.Equals(combatant.Source, EncounterFileModel.SourceSpawn, StringComparison.Ordinal)
					|| !ShouldAppear(file, combatant, eval))
				{
					continue;
				}

				appearing.Add(combatant.Id);
				rows.Add(combatant);
			}

			if (eval == null || (eval.SetupPreview && string.IsNullOrEmpty(eval.SelectedVariantId)))
			{
				return appearing;
			}

			ApplyExclusivePick(rows, appearing, eval.SelectedVariantId);
			return appearing;
		}

		/// <summary>Decoration ids that should spawn after rules and exclusive-pick.</summary>
		internal static HashSet<string> ResolveDecorationIds(EncounterFileModel file, EncounterSpawnEval eval)
		{
			HashSet<string> appearing = new HashSet<string>(StringComparer.Ordinal);
			if (file == null || file.Decorations == null)
			{
				return appearing;
			}

			List<EncounterDecorationModel> rows = new List<EncounterDecorationModel>();
			for (int i = 0; i < file.Decorations.Count; i++)
			{
				EncounterDecorationModel decoration = file.Decorations[i];
				if (decoration == null || string.IsNullOrEmpty(decoration.Id)
					|| !ShouldAppear(file, decoration.VariantId, eval))
				{
					continue;
				}

				appearing.Add(decoration.Id);
				rows.Add(decoration);
			}

			if (eval == null || (eval.SetupPreview && string.IsNullOrEmpty(eval.SelectedVariantId)))
			{
				return appearing;
			}

			Dictionary<string, List<string>> buckets = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			for (int i = 0; i < rows.Count; i++)
			{
				EncounterDecorationModel decoration = rows[i];
				if (!EncounterDecorationRules.HasPlacement(decoration))
				{
					continue;
				}

				string key = HexKey(decoration.Col.Value, decoration.Row.Value);
				List<string> members;
				if (!buckets.TryGetValue(key, out members))
				{
					members = new List<string>();
					buckets[key] = members;
				}

				members.Add(decoration.Id);
			}

			KeepOnePerHex(buckets, appearing, file, eval != null ? eval.SelectedVariantId : null);
			return appearing;
		}

		/// <summary>True when walking this variant's rules under <paramref name="eval"/> grants (no unit list). Weight without a file cannot resolve the pool and does not grant while rolling.</summary>
		internal static bool PassesRules(EncounterVariantModel variant, EncounterSpawnEval eval)
		{
			if (variant == null)
			{
				return true;
			}

			return WalkGrants(
				null,
				EncounterSpawnRule.Effective(variant),
				VariantOwnerKey(variant.Id),
				variant.Id,
				eval,
				file: null);
		}

		/// <summary>True when this variant joins the shared weighted pool (weight greater than 0).</summary>
		internal static bool HasWeight(EncounterVariantModel variant)
		{
			return EncounterSpawnRule.HasWeight(
				EncounterSpawnRule.Find(EncounterSpawnRule.Effective(variant), EncounterSpawnRule.TypeWeight));
		}

		/// <summary>Pool owner key for a named variant.</summary>
		internal static string VariantOwnerKey(string variantId)
		{
			return VariantOwnerPrefix + (variantId ?? string.Empty);
		}

		/// <summary>Pool owner key for a combatant's own weight or chance rule.</summary>
		internal static string CombatantOwnerKey(string combatantId)
		{
			return CombatantOwnerPrefix + (combatantId ?? string.Empty);
		}

		/// <summary>
		/// Owner key of the one weighted member that wins under <paramref name="eval"/>, or empty when
		/// nobody reached a weight rule. Variant owners are pooled in file order, then combatant
		/// owners. Roll is 1..total inclusive. Cached on <paramref name="eval"/> so every combatant
		/// and decoration in one fight shares the same winner.
		/// </summary>
		internal static string ResolveWeightedWinner(EncounterFileModel file, EncounterSpawnEval eval)
		{
			if (eval != null && eval.WeightedWinnerResolved)
			{
				return eval.WeightedWinnerId ?? string.Empty;
			}

			if (file == null || eval == null || !eval.RollChance)
			{
				if (eval != null)
				{
					eval.WeightedWinnerResolved = true;
					eval.WeightedWinnerId = string.Empty;
				}

				return string.Empty;
			}

			Dictionary<string, int> reached = new Dictionary<string, int>(StringComparer.Ordinal);
			CollectReachedWeights(file, eval, reached);
			List<EncounterWeightShare> pool = new List<EncounterWeightShare>();
			if (file.Variants != null)
			{
				for (int i = 0; i < file.Variants.Count; i++)
				{
					EncounterVariantModel variant = file.Variants[i];
					if (variant == null || string.IsNullOrEmpty(variant.Id))
					{
						continue;
					}

					int weight;
					if (reached.TryGetValue(VariantOwnerKey(variant.Id), out weight) && weight > 0)
					{
						pool.Add(new EncounterWeightShare { OwnerKey = VariantOwnerKey(variant.Id), Weight = weight });
					}
				}
			}

			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant == null || string.IsNullOrEmpty(combatant.Id))
					{
						continue;
					}

					int weight;
					if (reached.TryGetValue(CombatantOwnerKey(combatant.Id), out weight) && weight > 0)
					{
						pool.Add(new EncounterWeightShare { OwnerKey = CombatantOwnerKey(combatant.Id), Weight = weight });
					}
				}
			}

			int total = 0;
			for (int i = 0; i < pool.Count; i++)
			{
				total += pool[i].Weight;
			}

			if (pool.Count == 0 || total < 1)
			{
				eval.WeightedWinnerResolved = true;
				eval.WeightedWinnerId = string.Empty;
				return string.Empty;
			}

			int roll;
			if (eval.WeightRoll.HasValue)
			{
				roll = eval.WeightRoll.Value;
			}
			else if (eval.NextWeightRoll != null)
			{
				roll = eval.NextWeightRoll(total);
			}
			else
			{
				roll = 1;
			}

			eval.WeightedWinnerId = PickWeightedOwnerKey(pool, roll);
			eval.WeightedWinnerResolved = true;
			return eval.WeightedWinnerId;
		}

		/// <summary>
		/// Walks <paramref name="pool"/> in order, assigning each variant a contiguous 1-based
		/// slice equal to its weight. A 7 then a 10 means 1-7 and 8-17.
		/// </summary>
		internal static string PickWeightedId(IReadOnlyList<EncounterVariantModel> pool, int roll)
		{
			if (pool == null || pool.Count == 0)
			{
				return string.Empty;
			}

			List<EncounterWeightShare> shares = new List<EncounterWeightShare>();
			for (int i = 0; i < pool.Count; i++)
			{
				EncounterVariantModel variant = pool[i];
				if (variant == null || !HasWeight(variant))
				{
					continue;
				}

				shares.Add(new EncounterWeightShare
				{
					OwnerKey = variant.Id ?? string.Empty,
					Weight = WeightOf(variant)
				});
			}

			return PickWeightedOwnerKey(shares, roll);
		}

		/// <summary>
		/// Walks <paramref name="pool"/> in order, assigning each owner a contiguous 1-based slice
		/// equal to its weight. A 7 then a 10 means 1-7 and 8-17.
		/// </summary>
		internal static string PickWeightedOwnerKey(IReadOnlyList<EncounterWeightShare> pool, int roll)
		{
			if (pool == null || pool.Count == 0)
			{
				return string.Empty;
			}

			int total = 0;
			for (int i = 0; i < pool.Count; i++)
			{
				if (pool[i] != null && pool[i].Weight > 0)
				{
					total += pool[i].Weight;
				}
			}

			if (total < 1)
			{
				return string.Empty;
			}

			if (roll < 1)
			{
				roll = 1;
			}

			if (roll > total)
			{
				roll = total;
			}

			int cursor = 0;
			for (int i = 0; i < pool.Count; i++)
			{
				EncounterWeightShare share = pool[i];
				if (share == null || share.Weight < 1)
				{
					continue;
				}

				cursor += share.Weight;
				if (roll <= cursor)
				{
					return share.OwnerKey ?? string.Empty;
				}
			}

			EncounterWeightShare last = pool[pool.Count - 1];
			return last != null ? last.OwnerKey ?? string.Empty : string.Empty;
		}

		/// <summary>The variant with this id, or null.</summary>
		internal static EncounterVariantModel FindVariant(EncounterFileModel file, string variantId)
		{
			if (file == null || file.Variants == null || string.IsNullOrEmpty(variantId))
			{
				return null;
			}

			for (int i = 0; i < file.Variants.Count; i++)
			{
				EncounterVariantModel variant = file.Variants[i];
				if (variant != null && string.Equals(variant.Id, variantId, StringComparison.Ordinal))
				{
					return variant;
				}
			}

			return null;
		}

		/// <summary>Stable key for identical CheckCanSpawn gate tuples (import grouping).</summary>
		internal static string GateKey(
			bool? notInQuest,
			float? chance,
			int? darknessMin,
			int? darknessMax,
			string questContext)
		{
			return (notInQuest.HasValue ? (notInQuest.Value ? "1" : "0") : "") + "|"
				+ (chance.HasValue ? chance.Value.ToString("G9", CultureInfo.InvariantCulture) : "") + "|"
				+ (darknessMin.HasValue ? darknessMin.Value.ToString(CultureInfo.InvariantCulture) : "") + "|"
				+ (darknessMax.HasValue ? darknessMax.Value.ToString(CultureInfo.InvariantCulture) : "") + "|"
				+ (questContext ?? string.Empty);
		}

		/// <summary>True when this gate tuple has any CheckCanSpawn axis set.</summary>
		internal static bool IsGated(
			bool? notInQuest,
			float? chance,
			int? darknessMin,
			int? darknessMax,
			string questContext)
		{
			return notInQuest.HasValue || chance.HasValue || darknessMin.HasValue || darknessMax.HasValue
				|| !string.IsNullOrEmpty(questContext);
		}

		/// <summary>Display name for an imported gate tuple.</summary>
		internal static string NameForGate(
			bool? notInQuest,
			float? chance,
			int? darknessMin,
			int? darknessMax,
			string questContext)
		{
			List<string> parts = new List<string>();
			if (!string.IsNullOrEmpty(questContext))
			{
				parts.Add(questContext);
			}

			if (chance.HasValue)
			{
				parts.Add("chance " + chance.Value.ToString("0.###", CultureInfo.InvariantCulture));
			}

			if (darknessMin.HasValue || darknessMax.HasValue)
			{
				string min = darknessMin.HasValue ? darknessMin.Value.ToString(CultureInfo.InvariantCulture) : "*";
				string max = darknessMax.HasValue ? darknessMax.Value.ToString(CultureInfo.InvariantCulture) : "*";
				parts.Add("darkness " + min + "-" + max);
			}

			if (notInQuest.HasValue)
			{
				parts.Add(notInQuest.Value ? "not in quest" : "in quest");
			}

			return parts.Count > 0 ? string.Join(", ", parts) : "variant";
		}

		/// <summary>
		/// Turns leftover v19 <c>variantGroups</c> into named variants with empty rules. Members
		/// keep their assignment. Existing <see cref="EncounterFileModel.Variants"/> win when an
		/// id already exists. Clears <c>VariantGroups</c> after.
		/// </summary>
		internal static void MigrateLegacyGroups(EncounterFileModel file)
		{
			if (file == null)
			{
				return;
			}

			if (file.Variants == null)
			{
				file.Variants = new List<EncounterVariantModel>();
			}

			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < file.Variants.Count; i++)
			{
				EncounterVariantModel existing = file.Variants[i];
				if (existing != null && !string.IsNullOrEmpty(existing.Id))
				{
					used.Add(existing.Id);
				}
			}

			if (file.VariantGroups != null)
			{
				for (int i = 0; i < file.VariantGroups.Count; i++)
				{
					EncounterVariantGroupModel group = file.VariantGroups[i];
					if (group == null || string.IsNullOrEmpty(group.Id) || FindVariant(file, group.Id) != null)
					{
						continue;
					}

					used.Add(group.Id);
					file.Variants.Add(new EncounterVariantModel
					{
						Id = group.Id,
						Name = group.Id
					});
				}
			}

			file.VariantGroups = new List<EncounterVariantGroupModel>();
			CopyLegacyAssignment(file);
		}

		/// <summary>True when both ids name the same assigned variant. Empty (ungrouped) never matches.</summary>
		internal static bool SameVariant(string leftId, string rightId)
		{
			return !string.IsNullOrEmpty(leftId)
				&& string.Equals(leftId, rightId, StringComparison.Ordinal);
		}

		private static bool WalkGrants(
			IList<EncounterSpawnRule> unitRules,
			IList<EncounterSpawnRule> variantRules,
			string unitOwnerKey,
			string variantId,
			EncounterSpawnEval eval,
			EncounterFileModel file)
		{
			bool any = HasAny(unitRules) || HasAny(variantRules);
			if (!any)
			{
				return true;
			}

			if (WalkList(unitRules, unitOwnerKey, variantId, eval, file, probeWeight: false) == WalkResult.Grant)
			{
				return true;
			}

			return WalkList(
				variantRules,
				VariantOwnerKey(variantId),
				variantId,
				eval,
				file,
				probeWeight: false) == WalkResult.Grant;
		}

		private static List<EncounterSpawnRule> VariantRules(EncounterFileModel file, string variantId)
		{
			EncounterVariantModel variant = FindVariant(file, variantId);
			return variant == null ? new List<EncounterSpawnRule>() : EncounterSpawnRule.Effective(variant);
		}

		private static bool HasAny(IList<EncounterSpawnRule> rules)
		{
			if (rules == null || rules.Count == 0)
			{
				return false;
			}

			for (int i = 0; i < rules.Count; i++)
			{
				if (rules[i] != null && EncounterSpawnRule.IsKnownType(rules[i].Type))
				{
					return true;
				}
			}

			return false;
		}

		private enum WalkResult
		{
			None,
			Grant,
			ReachedWeight
		}

		private static WalkResult WalkList(
			IList<EncounterSpawnRule> rules,
			string ownerKey,
			string contextVariantId,
			EncounterSpawnEval eval,
			EncounterFileModel file,
			bool probeWeight)
		{
			if (rules == null)
			{
				return WalkResult.None;
			}

			for (int i = 0; i < rules.Count; i++)
			{
				EncounterSpawnRule rule = rules[i];
				if (rule == null || !EncounterSpawnRule.IsKnownType(rule.Type))
				{
					continue;
				}

				if (probeWeight && EncounterSpawnRule.HasWeight(rule))
				{
					return WalkResult.ReachedWeight;
				}

				if (RuleGrants(rule, ownerKey, contextVariantId, eval, file))
				{
					return WalkResult.Grant;
				}
			}

			return WalkResult.None;
		}

		private static bool RuleGrants(
			EncounterSpawnRule rule,
			string ownerKey,
			string contextVariantId,
			EncounterSpawnEval eval,
			EncounterFileModel file)
		{
			if (eval == null)
			{
				return false;
			}

			if (string.Equals(rule.Type, EncounterSpawnRule.TypeChance, StringComparison.Ordinal))
			{
				if (!eval.RollChance || !rule.Chance.HasValue)
				{
					return true;
				}

				return ReadRoll(eval, ownerKey) >= rule.Chance.Value;
			}

			if (string.Equals(rule.Type, EncounterSpawnRule.TypeWeight, StringComparison.Ordinal))
			{
				if (!EncounterSpawnRule.HasWeight(rule))
				{
					return false;
				}

				if (!eval.RollChance)
				{
					return true;
				}

				return string.Equals(ResolveWeightedWinner(file, eval), ownerKey, StringComparison.Ordinal);
			}

			if (eval.LiveQuest)
			{
				return PassesLiveRule(rule, eval);
			}

			if (string.IsNullOrEmpty(eval.SelectedVariantId))
			{
				return true;
			}

			return string.Equals(contextVariantId, eval.SelectedVariantId, StringComparison.Ordinal);
		}

		private static void CollectReachedWeights(
			EncounterFileModel file,
			EncounterSpawnEval eval,
			Dictionary<string, int> reached)
		{
			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant == null
						|| string.IsNullOrEmpty(combatant.Id)
						|| string.Equals(combatant.Source, EncounterFileModel.SourceSpawn, StringComparison.Ordinal))
					{
						continue;
					}

					List<EncounterSpawnRule> unitRules = EncounterSpawnRule.Effective(combatant);
					WalkResult unitResult = WalkList(
						unitRules,
						CombatantOwnerKey(combatant.Id),
						combatant.VariantId,
						eval,
						file: null,
						probeWeight: true);
					if (unitResult == WalkResult.Grant)
					{
						continue;
					}

					if (unitResult == WalkResult.ReachedWeight)
					{
						RememberWeight(reached, CombatantOwnerKey(combatant.Id), FirstWeight(unitRules));
						continue;
					}

					List<EncounterSpawnRule> variantRules = VariantRules(file, combatant.VariantId);
					if (WalkList(
						variantRules,
						VariantOwnerKey(combatant.VariantId),
						combatant.VariantId,
						eval,
						file: null,
						probeWeight: true) == WalkResult.ReachedWeight)
					{
						RememberWeight(reached, VariantOwnerKey(combatant.VariantId), FirstWeight(variantRules));
					}
				}
			}

			if (file.Decorations == null)
			{
				return;
			}

			for (int i = 0; i < file.Decorations.Count; i++)
			{
				EncounterDecorationModel decoration = file.Decorations[i];
				if (decoration == null || string.IsNullOrEmpty(decoration.VariantId))
				{
					continue;
				}

				List<EncounterSpawnRule> variantRules = VariantRules(file, decoration.VariantId);
				if (WalkList(
					variantRules,
					VariantOwnerKey(decoration.VariantId),
					decoration.VariantId,
					eval,
					file: null,
					probeWeight: true) == WalkResult.ReachedWeight)
				{
					RememberWeight(reached, VariantOwnerKey(decoration.VariantId), FirstWeight(variantRules));
				}
			}
		}

		private static void RememberWeight(Dictionary<string, int> reached, string ownerKey, int weight)
		{
			if (reached == null || string.IsNullOrEmpty(ownerKey) || weight < 1 || reached.ContainsKey(ownerKey))
			{
				return;
			}

			reached[ownerKey] = weight;
		}

		private static int FirstWeight(IList<EncounterSpawnRule> rules)
		{
			if (rules == null)
			{
				return 0;
			}

			for (int i = 0; i < rules.Count; i++)
			{
				if (EncounterSpawnRule.HasWeight(rules[i]))
				{
					return rules[i].Weight.Value;
				}
			}

			return 0;
		}

		private static int WeightOf(EncounterVariantModel variant)
		{
			EncounterSpawnRule rule = EncounterSpawnRule.Find(
				EncounterSpawnRule.Effective(variant), EncounterSpawnRule.TypeWeight);
			return rule != null && rule.Weight.HasValue ? rule.Weight.Value : 0;
		}

		private static bool PassesLiveRule(EncounterSpawnRule rule, EncounterSpawnEval eval)
		{
			if (string.Equals(rule.Type, EncounterSpawnRule.TypeNotInQuest, StringComparison.Ordinal))
			{
				bool notInQuest = !rule.NotInQuest.HasValue || rule.NotInQuest.Value;
				return !(notInQuest && eval.InQuest);
			}

			if (string.Equals(rule.Type, EncounterSpawnRule.TypeDarkness, StringComparison.Ordinal))
			{
				if (rule.DarknessMin.HasValue && eval.Darkness < rule.DarknessMin.Value)
				{
					return false;
				}

				if (rule.DarknessMax.HasValue && eval.Darkness > rule.DarknessMax.Value)
				{
					return false;
				}

				return true;
			}

			if (!string.Equals(rule.Type, EncounterSpawnRule.TypeQuestContext, StringComparison.Ordinal)
				|| string.IsNullOrEmpty(rule.QuestContext))
			{
				return false;
			}

			string key;
			string value;
			if (!TrySplitQuestContext(rule.QuestContext, out key, out value))
			{
				return false;
			}

			bool negate = value.StartsWith("!", StringComparison.Ordinal);
			if (negate)
			{
				value = value.Substring(1);
			}

			string live = null;
			if (eval.QuestValues != null)
			{
				eval.QuestValues.TryGetValue(key, out live);
			}

			bool match = string.Equals(live, value, StringComparison.Ordinal);
			return negate ? !match : match;
		}

		private static float ReadRoll(EncounterSpawnEval eval, string ownerKey)
		{
			float roll;
			if (eval.ChanceRolls != null)
			{
				if (eval.ChanceRolls.TryGetValue(ownerKey ?? string.Empty, out roll))
				{
					return roll;
				}

				string suffix = OwnerSuffix(ownerKey);
				if (!string.IsNullOrEmpty(suffix) && eval.ChanceRolls.TryGetValue(suffix, out roll))
				{
					return roll;
				}
			}

			if (eval.NextRoll != null)
			{
				return eval.NextRoll();
			}

			return 1f;
		}

		private static string OwnerSuffix(string ownerKey)
		{
			if (string.IsNullOrEmpty(ownerKey))
			{
				return string.Empty;
			}

			if (ownerKey.StartsWith(VariantOwnerPrefix, StringComparison.Ordinal))
			{
				return ownerKey.Substring(VariantOwnerPrefix.Length);
			}

			if (ownerKey.StartsWith(CombatantOwnerPrefix, StringComparison.Ordinal))
			{
				return ownerKey.Substring(CombatantOwnerPrefix.Length);
			}

			return string.Empty;
		}

		private static void ApplyExclusivePick(
			List<EncounterCombatantModel> rows,
			HashSet<string> appearing,
			string selectedVariantId)
		{
			Dictionary<string, List<string>> buckets = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			for (int i = 0; i < rows.Count; i++)
			{
				EncounterCombatantModel combatant = rows[i];
				if (!EncounterPlacementRules.HasPlacement(combatant) || !appearing.Contains(combatant.Id))
				{
					continue;
				}

				string key = HexKey(combatant.Col.Value, combatant.Row.Value);
				List<string> members;
				if (!buckets.TryGetValue(key, out members))
				{
					members = new List<string>();
					buckets[key] = members;
				}

				members.Add(combatant.Id);
			}

			KeepOnePerHex(buckets, appearing, rows, selectedVariantId);
		}

		private static void KeepOnePerHex(
			Dictionary<string, List<string>> buckets,
			HashSet<string> appearing,
			List<EncounterCombatantModel> rows,
			string selectedVariantId)
		{
			Dictionary<string, string> variantById = new Dictionary<string, string>(StringComparer.Ordinal);
			for (int i = 0; i < rows.Count; i++)
			{
				if (rows[i] != null && !string.IsNullOrEmpty(rows[i].Id))
				{
					variantById[rows[i].Id] = rows[i].VariantId ?? string.Empty;
				}
			}

			KeepOnePerHex(buckets, appearing, variantById, selectedVariantId);
		}

		private static void KeepOnePerHex(
			Dictionary<string, List<string>> buckets,
			HashSet<string> appearing,
			EncounterFileModel file,
			string selectedVariantId)
		{
			Dictionary<string, string> variantById = new Dictionary<string, string>(StringComparer.Ordinal);
			if (file != null && file.Decorations != null)
			{
				for (int i = 0; i < file.Decorations.Count; i++)
				{
					EncounterDecorationModel decoration = file.Decorations[i];
					if (decoration != null && !string.IsNullOrEmpty(decoration.Id))
					{
						variantById[decoration.Id] = decoration.VariantId ?? string.Empty;
					}
				}
			}

			KeepOnePerHex(buckets, appearing, variantById, selectedVariantId);
		}

		private static void KeepOnePerHex(
			Dictionary<string, List<string>> buckets,
			HashSet<string> appearing,
			Dictionary<string, string> variantById,
			string selectedVariantId)
		{
			foreach (KeyValuePair<string, List<string>> pair in buckets)
			{
				List<string> members = pair.Value;
				if (members.Count < 2)
				{
					continue;
				}

				string keep = members[0];
				if (!string.IsNullOrEmpty(selectedVariantId))
				{
					for (int i = 0; i < members.Count; i++)
					{
						string variantId;
						if (variantById.TryGetValue(members[i], out variantId)
							&& string.Equals(variantId, selectedVariantId, StringComparison.Ordinal))
						{
							keep = members[i];
							break;
						}
					}
				}

				for (int i = 0; i < members.Count; i++)
				{
					if (!string.Equals(members[i], keep, StringComparison.Ordinal))
					{
						appearing.Remove(members[i]);
					}
				}
			}
		}

		private static void CopyLegacyAssignment(EncounterFileModel file)
		{
			if (file.Combatants != null)
			{
				for (int i = 0; i < file.Combatants.Count; i++)
				{
					EncounterCombatantModel combatant = file.Combatants[i];
					if (combatant != null && string.IsNullOrEmpty(combatant.VariantId)
						&& !string.IsNullOrEmpty(combatant.VariantGroupId))
					{
						combatant.VariantId = combatant.VariantGroupId;
					}
				}
			}

			if (file.Decorations != null)
			{
				for (int i = 0; i < file.Decorations.Count; i++)
				{
					EncounterDecorationModel decoration = file.Decorations[i];
					if (decoration != null && string.IsNullOrEmpty(decoration.VariantId)
						&& !string.IsNullOrEmpty(decoration.VariantGroupId))
					{
						decoration.VariantId = decoration.VariantGroupId;
					}
				}
			}
		}

		/// <summary>Splits a vanilla <c>key=value</c> quest-context string. False when the shape is empty or missing <c>=</c>.</summary>
		internal static bool TrySplitQuestContext(string raw, out string key, out string value)
		{
			key = string.Empty;
			value = string.Empty;
			if (string.IsNullOrEmpty(raw))
			{
				return false;
			}

			int split = raw.IndexOf('=');
			if (split <= 0 || split + 1 >= raw.Length)
			{
				return false;
			}

			key = raw.Substring(0, split);
			value = raw.Substring(split + 1);
			return true;
		}

		private static string HexKey(int col, int row)
		{
			return col.ToString(CultureInfo.InvariantCulture) + "," + row.ToString(CultureInfo.InvariantCulture);
		}
	}

	/// <summary>One owner in the shared weighted spawn pool (variant or combatant).</summary>
	internal sealed class EncounterWeightShare
	{
		/// <summary>Pool key: <c>variant:{id}</c> or <c>combatant:{id}</c>, or a raw variant id for <see cref="EncounterVariantRules.PickWeightedId"/>.</summary>
		internal string OwnerKey = string.Empty;

		/// <summary>1-based slice width. Ignored when less than 1.</summary>
		internal int Weight;
	}
}
