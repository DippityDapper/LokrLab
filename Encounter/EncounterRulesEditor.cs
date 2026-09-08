using System;
using System.Collections.Generic;
using System.Globalization;
using LokrLab.Shell;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>
	/// Shared spawn-rule list inspector for named variants and individual combatants. Add menu
	/// grays unique or incompatible types; cards start collapsed and remember expand state by
	/// rule id for the lab session.
	/// </summary>
	internal static class EncounterRulesEditor
	{
		private static readonly HashSet<string> expandedIds = new HashSet<string>(StringComparer.Ordinal);
		private static UiContextMenu addMenu;

		/// <summary>Drops the Add menu and expand memory after the lab scene is destroyed.</summary>
		internal static void ResetSession()
		{
			addMenu = null;
			expandedIds.Clear();
		}

		/// <summary>Clears <paramref name="host"/> and draws the current rule list into it.</summary>
		internal static void Rebuild(UiStack host, List<EncounterSpawnRule> rules, Action onChanged)
		{
			if (host == null)
			{
				return;
			}

			host.Clear();
			Draw(host, rules, onChanged);
		}

		/// <summary>Appends the Rules header, Add menu, and collapsible cards onto <paramref name="parent"/>.</summary>
		internal static void Draw(UiStack parent, List<EncounterSpawnRule> rules, Action onChanged)
		{
			if (parent == null)
			{
				return;
			}

			if (rules == null)
			{
				return;
			}

			UiTheme theme = UiTheme.Default;
			EnsureMenu(parent.ContentTransform);
			UiStack header = UiStack.Horizontal(parent.ContentTransform, theme, spacing: 8f, padding: 0f);
			parent.Add(header.FixedHeight(28f));
			header.Add(UiLabel.Create(header.ContentTransform, "Rules", theme, 13).Grow());
			UiButton addButton = UiButton.Create(header.ContentTransform, "Add rule", () =>
			{
				ShowAddMenu(rules, type =>
				{
					HashSet<string> used = UsedIds(rules);
					rules.Add(EncounterSpawnRule.Create(type, used));
					if (onChanged != null)
					{
						onChanged();
					}
				});
			}, theme, primary: false);
			header.Add(addButton.FixedWidth(92f));
			LabHoverInfo.Bind(addButton.GameObject, "encounter.rules.Add");

			for (int i = 0; i < rules.Count; i++)
			{
				EncounterSpawnRule rule = rules[i];
				if (rule == null)
				{
					continue;
				}

				DrawCard(parent, rules, rule, onChanged, theme);
			}
		}

		private static void DrawCard(
			UiStack parent,
			List<EncounterSpawnRule> rules,
			EncounterSpawnRule rule,
			Action onChanged,
			UiTheme theme)
		{
			UiStack card = UiStack.Vertical(parent.ContentTransform, theme, spacing: 4f, padding: 4f);
			parent.Add(card);
			UiStack row = UiStack.Horizontal(card.ContentTransform, theme, spacing: 6f, padding: 0f);
			card.Add(row.FixedHeight(28f));
			bool expanded = expandedIds.Contains(rule.Id);
			string typeLabel = EncounterSpawnRule.DisplayLabel(rule.Type);
			UiButton chevron = UiButton.Create(row.ContentTransform, ChevronLabel(expanded, typeLabel), null, theme, primary: false);
			row.Add(chevron.Grow());
			row.Add(UiButton.Create(row.ContentTransform, "x", () =>
			{
				rules.Remove(rule);
				expandedIds.Remove(rule.Id ?? string.Empty);
				if (onChanged != null)
				{
					onChanged();
				}
			}, theme, primary: false).FixedWidth(28f));

			UiStack body = UiStack.Vertical(card.ContentTransform, theme, spacing: 4f, padding: 0f);
			card.Add(body);
			DrawBody(body, rule, onChanged, theme);
			body.Visible(expanded);
			chevron.OnClick(() =>
			{
				if (!expandedIds.Remove(rule.Id ?? string.Empty))
				{
					expandedIds.Add(rule.Id ?? string.Empty);
				}

				bool next = expandedIds.Contains(rule.Id);
				chevron.Label.text = ChevronLabel(next, typeLabel);
				body.Visible(next);
			});
		}

		private static void DrawBody(UiStack body, EncounterSpawnRule rule, Action onChanged, UiTheme theme)
		{
			if (string.Equals(rule.Type, EncounterSpawnRule.TypeChance, StringComparison.Ordinal))
			{
				AddFloatField(body, theme, "Chance (0-1)", rule.Chance, "encounter.variant.Chance", value =>
				{
					rule.Chance = value;
					if (onChanged != null)
					{
						onChanged();
					}
				});
				return;
			}

			if (string.Equals(rule.Type, EncounterSpawnRule.TypeWeight, StringComparison.Ordinal))
			{
				AddIntField(body, theme, "Weight", rule.Weight, "encounter.variant.Weight", value =>
				{
					rule.Weight = value.HasValue && value.Value > 0 ? value : (int?)null;
					if (onChanged != null)
					{
						onChanged();
					}
				});
				return;
			}

			if (string.Equals(rule.Type, EncounterSpawnRule.TypeQuestContext, StringComparison.Ordinal))
			{
				body.Add(UiLabel.Create(body.ContentTransform, "Quest context (key=value)", theme, 13).FixedHeight(20f));
				UiTextField questField = UiTextField.Create(body.ContentTransform, rule.QuestContext ?? string.Empty, theme);
				body.Add(questField.FixedHeight(28f));
				LabHoverInfo.Bind(questField.GameObject, "encounter.variant.QuestContext");
				questField.OnEndEdit(value =>
				{
					string next = (value ?? string.Empty).Trim();
					if (next == (rule.QuestContext ?? string.Empty))
					{
						return;
					}

					rule.QuestContext = next;
					if (onChanged != null)
					{
						onChanged();
					}
				});
				return;
			}

			if (string.Equals(rule.Type, EncounterSpawnRule.TypeDarkness, StringComparison.Ordinal))
			{
				UiStack darknessRow = UiStack.Horizontal(body.ContentTransform, theme, spacing: 8f, padding: 0f);
				body.Add(darknessRow.FixedHeight(28f));
				darknessRow.Add(UiLabel.Create(darknessRow.ContentTransform, "Darkness", theme, 13).FixedWidth(92f));
				UiTextField minField = UiTextField.Create(darknessRow.ContentTransform,
					rule.DarknessMin.HasValue
						? rule.DarknessMin.Value.ToString(CultureInfo.InvariantCulture)
						: string.Empty, theme);
				darknessRow.Add(minField.Grow());
				UiTextField maxField = UiTextField.Create(darknessRow.ContentTransform,
					rule.DarknessMax.HasValue
						? rule.DarknessMax.Value.ToString(CultureInfo.InvariantCulture)
						: string.Empty, theme);
				darknessRow.Add(maxField.Grow());
				LabHoverInfo.Bind(darknessRow.GameObject, "encounter.variant.Darkness");
				minField.OnEndEdit(text =>
				{
					int? next;
					if (!TryReadOptionalInt(text, rule.DarknessMin, out next))
					{
						return;
					}

					rule.DarknessMin = next;
					if (onChanged != null)
					{
						onChanged();
					}
				});
				maxField.OnEndEdit(text =>
				{
					int? next;
					if (!TryReadOptionalInt(text, rule.DarknessMax, out next))
					{
						return;
					}

					rule.DarknessMax = next;
					if (onChanged != null)
					{
						onChanged();
					}
				});
				return;
			}

			if (string.Equals(rule.Type, EncounterSpawnRule.TypeNotInQuest, StringComparison.Ordinal))
			{
				bool on = !rule.NotInQuest.HasValue || rule.NotInQuest.Value;
				UiToggle toggle = UiToggle.Create(body.ContentTransform, "Only when not in a quest", on, theme);
				toggle.OnValueChanged(value =>
				{
					rule.NotInQuest = value;
					if (onChanged != null)
					{
						onChanged();
					}
				});
				body.Add(toggle.FixedHeight(24f));
				LabHoverInfo.Bind(toggle.GameObject, "encounter.variant.NotInQuest");
			}
		}

		private static void AddFloatField(
			UiStack body,
			UiTheme theme,
			string label,
			float? current,
			string hoverKey,
			Action<float?> assign)
		{
			body.Add(UiLabel.Create(body.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(body.ContentTransform,
				current.HasValue ? current.Value.ToString(CultureInfo.InvariantCulture) : string.Empty, theme);
			body.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
			field.OnEndEdit(text =>
			{
				float? next;
				if (!TryReadOptionalFloat(text, current, out next))
				{
					return;
				}

				assign(next);
			});
		}

		private static void AddIntField(
			UiStack body,
			UiTheme theme,
			string label,
			int? current,
			string hoverKey,
			Action<int?> assign)
		{
			body.Add(UiLabel.Create(body.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(body.ContentTransform,
				current.HasValue ? current.Value.ToString(CultureInfo.InvariantCulture) : string.Empty, theme);
			body.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
			field.OnEndEdit(text =>
			{
				int? next;
				if (!TryReadOptionalInt(text, current, out next))
				{
					return;
				}

				assign(next);
			});
		}

		private static void ShowAddMenu(List<EncounterSpawnRule> rules, Action<string> onPick)
		{
			if (addMenu == null || addMenu.GameObject == null)
			{
				return;
			}

			addMenu.ClearItems();
			for (int i = 0; i < EncounterSpawnRule.AddOrder.Length; i++)
			{
				string type = EncounterSpawnRule.AddOrder[i];
				string picked = type;
				addMenu.AddItem(
					EncounterSpawnRule.DisplayLabel(type),
					() => onPick(picked),
					EncounterSpawnRule.CanAdd(rules, type));
			}

			addMenu.Show(Input.mousePosition);
		}

		private static void EnsureMenu(Transform parent)
		{
			if (addMenu != null && addMenu.GameObject != null)
			{
				return;
			}

			addMenu = UiContextMenu.Create(parent);
		}

		private static HashSet<string> UsedIds(List<EncounterSpawnRule> rules)
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			if (rules == null)
			{
				return used;
			}

			for (int i = 0; i < rules.Count; i++)
			{
				if (rules[i] != null && !string.IsNullOrEmpty(rules[i].Id))
				{
					used.Add(rules[i].Id);
				}
			}

			return used;
		}

		private static string ChevronLabel(bool expanded, string typeLabel)
		{
			return (expanded ? "v " : "> ") + typeLabel;
		}

		private static bool TryReadOptionalFloat(string text, float? current, out float? next)
		{
			string trimmed = (text ?? string.Empty).Trim();
			if (string.IsNullOrEmpty(trimmed))
			{
				next = null;
				return current.HasValue;
			}

			float parsed;
			if (!float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
			{
				next = current;
				return false;
			}

			next = parsed;
			return !current.HasValue || Math.Abs(current.Value - parsed) >= 0.0001f;
		}

		private static bool TryReadOptionalInt(string text, int? current, out int? next)
		{
			string trimmed = (text ?? string.Empty).Trim();
			if (string.IsNullOrEmpty(trimmed))
			{
				next = null;
				return current.HasValue;
			}

			int parsed;
			if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
			{
				next = current;
				return false;
			}

			next = parsed;
			return !current.HasValue || current.Value != parsed;
		}
	}
}
