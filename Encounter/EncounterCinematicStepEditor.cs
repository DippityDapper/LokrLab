using System;
using System.Collections.Generic;
using System.Globalization;
using LokrLab.Shell;
using LokrLab;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Encounter
{
	/// <summary>
	/// Step-tree list editor for one <see cref="EncounterCinematicModel"/>'s <c>Steps</c> (and nested
	/// <c>sequence</c>/<c>parallel</c> <c>Children</c>, drawn recursively with growing indent).
	/// </summary>
	/// <remarks>
	/// Encounter Creator Phase 27. Mirrors <see cref="EncounterRulesEditor"/>'s Add-menu/collapsible-card
	/// shape (same UI primitives, same "cards start collapsed, remember expand state for the lab
	/// session" convention), extended with up/down reorder buttons since step order is meaningful
	/// (unlike the rule list, which has no order dependency) and with recursion for group nodes.
	/// </remarks>
	internal static class EncounterCinematicStepEditor
	{
		private static readonly HashSet<EncounterCinematicStep> expandedSteps =
			new HashSet<EncounterCinematicStep>();

		private static UiContextMenu addMenu;
		private static EncounterCinematicStep pendingPick;
		private static Action pendingPickChanged;

		/// <summary>Drops the Add menu, expand memory, and hex-pick after the lab scene is destroyed.</summary>
		internal static void ResetSession()
		{
			addMenu = null;
			expandedSteps.Clear();
			CancelPick();
		}

		/// <summary>True while the author is picking an absolute dest hex on the Setup board.</summary>
		internal static bool HasPendingPick => pendingPick != null;

		/// <summary>Writes the clicked hex onto the pending absolute move. False when no pick is armed.</summary>
		internal static bool TryApplyPickedHex(int col, int row)
		{
			if (pendingPick == null)
			{
				return false;
			}

			pendingPick.Absolute = true;
			pendingPick.Col = col;
			pendingPick.Row = row;
			Action changed = pendingPickChanged;
			CancelPick();
			if (changed != null)
			{
				changed();
			}

			EncounterCinematicPathGizmo.Refresh();
			LokrLab.Lab.SetStatus("Move dest (" + col + ", " + row + ").");
			return true;
		}

		/// <summary>Appends the root step list (Add-step button plus collapsible cards) onto <paramref name="parent"/>.</summary>
		internal static void Draw(UiStack parent, EncounterSession encounter, List<EncounterCinematicStep> steps, Action onChanged)
		{
			DrawList(parent, encounter, steps, onChanged, 0);
			EncounterCinematicPathGizmo.Refresh();
		}

		private static void DrawList(UiStack parent, EncounterSession encounter, List<EncounterCinematicStep> steps, Action onChanged, int depth)
		{
			if (parent == null || steps == null)
			{
				return;
			}

			UiTheme theme = UiTheme.Default;
			EnsureMenu(parent.ContentTransform);
			UiButton addButton = UiButton.Create(parent.ContentTransform, "Add step", () =>
			{
				ShowAddMenu(kind =>
				{
					steps.Add(new EncounterCinematicStep { Kind = kind });
					if (onChanged != null)
					{
						onChanged();
					}
				});
			}, theme, primary: depth == 0);
			parent.Add(addButton.FixedHeight(26f));
			LabHoverInfo.Bind(addButton.GameObject, "encounter.cinematic.step.Add");

			for (int i = 0; i < steps.Count; i++)
			{
				EncounterCinematicStep step = steps[i];
				if (step == null)
				{
					continue;
				}

				DrawCard(parent, encounter, steps, i, step, onChanged, theme, depth);
			}
		}

		private static void DrawCard(
			UiStack parent,
			EncounterSession encounter,
			List<EncounterCinematicStep> steps,
			int index,
			EncounterCinematicStep step,
			Action onChanged,
			UiTheme theme,
			int depth)
		{
			UiStack card = UiStack.Vertical(parent.ContentTransform, theme, spacing: 4f, padding: 4f + depth * 14f);
			parent.Add(card);
			UiStack row = UiStack.Horizontal(card.ContentTransform, theme, spacing: 4f, padding: 0f);
			card.Add(row.FixedHeight(26f));
			bool isExpanded = expandedSteps.Contains(step);
			UiButton chevron = UiButton.Create(row.ContentTransform, ChevronLabel(isExpanded, step), null, theme, primary: false);
			row.Add(chevron.Grow());
			row.Add(UiButton.Create(row.ContentTransform, "^", () =>
			{
				if (index <= 0)
				{
					return;
				}

				steps[index] = steps[index - 1];
				steps[index - 1] = step;
				if (onChanged != null)
				{
					onChanged();
				}
			}, theme, primary: false).FixedWidth(24f));
			row.Add(UiButton.Create(row.ContentTransform, "v", () =>
			{
				if (index >= steps.Count - 1)
				{
					return;
				}

				steps[index] = steps[index + 1];
				steps[index + 1] = step;
				if (onChanged != null)
				{
					onChanged();
				}
			}, theme, primary: false).FixedWidth(24f));
			row.Add(UiButton.Create(row.ContentTransform, "x", () =>
			{
				steps.Remove(step);
				expandedSteps.Remove(step);
				if (onChanged != null)
				{
					onChanged();
				}
			}, theme, primary: false).FixedWidth(24f));

			UiStack body = UiStack.Vertical(card.ContentTransform, theme, spacing: 4f, padding: 0f);
			card.Add(body);
			DrawBody(body, encounter, step, onChanged, theme, depth);
			body.Visible(isExpanded);
			chevron.OnClick(() =>
			{
				if (!expandedSteps.Remove(step))
				{
					expandedSteps.Add(step);
				}

				bool next = expandedSteps.Contains(step);
				chevron.Label.text = ChevronLabel(next, step);
				body.Visible(next);
			});
		}

		private static void DrawBody(UiStack body, EncounterSession encounter, EncounterCinematicStep step, Action onChanged, UiTheme theme, int depth)
		{
			switch (step.Kind)
			{
				case EncounterCinematicStep.KindMove:
					AddActorFields(body, encounter, theme, step, onChanged);
					AddAbsoluteToggle(body, encounter, theme, step, onChanged);
					if (step.Absolute)
					{
						AddAbsHexFields(body, theme, step, onChanged);
						AddPickHexButton(body, theme, step, onChanged);
					}
					else
					{
						AddDeltaFields(body, theme, step, onChanged);
					}

					AddToggleField(body, theme, "Run (not walk)", step.Running,
						"encounter.cinematic.step.Running", value => { step.Running = value; Changed(onChanged); });
					break;
				case EncounterCinematicStep.KindWait:
					AddFloatField(body, theme, "Seconds", step.Seconds,
						"encounter.cinematic.step.Seconds", value => { step.Seconds = value; Changed(onChanged); });
					break;
				case EncounterCinematicStep.KindAnimate:
					AddActorFields(body, encounter, theme, step, onChanged);
					AddTextField(body, theme, "Clip", step.Clip,
						"encounter.cinematic.step.Clip", value => { step.Clip = value; Changed(onChanged); });
					break;
				case EncounterCinematicStep.KindFace:
					AddActorFields(body, encounter, theme, step, onChanged);
					AddTextField(body, theme, "Face (Left, Right, or another actor id)", step.Face,
						"encounter.cinematic.step.Face", value => { step.Face = value; Changed(onChanged); });
					break;
				case EncounterCinematicStep.KindComment:
					AddActorFields(body, encounter, theme, step, onChanged);
					AddCommentTextField(body, encounter, theme, step, onChanged);
					AddFloatField(body, theme, "Seconds", step.Seconds,
						"encounter.cinematic.step.Seconds", value => { step.Seconds = value; Changed(onChanged); });
					body.Add(UiLabel.Create(body.ContentTransform,
						"Anchors through the actor's vanilla cinematic tag, if any -- hero:N/combatant:<rowId> actors with no tag show an unanchored balloon.",
						theme, 10, TextAnchor.UpperLeft).FixedHeight(28f));
					break;
				case EncounterCinematicStep.KindCamera:
					AddTextField(body, theme, "Target (GoodSide, BadSide, or an actor id)", step.CameraTarget,
						"encounter.cinematic.step.CameraTarget", value => { step.CameraTarget = value; Changed(onChanged); });
					break;
				case EncounterCinematicStep.KindBars:
				case EncounterCinematicStep.KindCurtain:
				case EncounterCinematicStep.KindHud:
					AddToggleField(body, theme, "Visible", step.Visible,
						"encounter.cinematic.step.Visible", value => { step.Visible = value; Changed(onChanged); });
					break;
				case EncounterCinematicStep.KindStartFight:
					body.Add(UiLabel.Create(body.ContentTransform,
						"Unblocks the fight. Legal only inside the encounter's OnStart cinematic -- ignored anywhere else.",
						theme, 11, TextAnchor.UpperLeft).FixedHeight(32f));
					break;
				case EncounterCinematicStep.KindSequence:
					body.Add(UiLabel.Create(body.ContentTransform, "Children play in order, one at a time:",
						theme, 11, TextAnchor.UpperLeft).FixedHeight(20f));
					DrawList(body, encounter, step.Children, onChanged, depth + 1);
					break;
				case EncounterCinematicStep.KindParallel:
					body.Add(UiLabel.Create(body.ContentTransform, "Children all play together:",
						theme, 11, TextAnchor.UpperLeft).FixedHeight(20f));
					DrawList(body, encounter, step.Children, onChanged, depth + 1);
					break;
			}
		}

		private static void Changed(Action onChanged)
		{
			if (onChanged != null)
			{
				onChanged();
			}
		}

		/// <summary>
		/// Kind dropdown plus a context value dropdown (hero slot, combatant id, cinematic tag,
		/// or other-hero index). Trigger and none have no second field.
		/// </summary>
		private static void AddActorFields(
			UiStack body,
			EncounterSession encounter,
			UiTheme theme,
			EncounterCinematicStep step,
			Action onChanged)
		{
			EncounterFileModel file = encounter != null ? encounter.File : null;
			string kind;
			string value;
			EncounterCinematicMoveRules.SplitActor(step.Actor, out kind, out value);
			body.Add(UiLabel.Create(body.ContentTransform, "Actor", theme, 13).FixedHeight(20f));
			List<EncounterCinematicMoveRules.ActorChoice> kinds = EncounterCinematicMoveRules.KindChoices();
			UiDropdown kindField = UiDropdown.Create(body.ContentTransform, ChoiceLabels(kinds), theme);
			kindField.SetValueSilently(EncounterCinematicMoveRules.IndexOfChoice(kinds, kind));
			kindField.OnValueChanged(index =>
			{
				if (index < 0 || index >= kinds.Count)
				{
					return;
				}

				string nextKind = kinds[index].Value;
				if (string.Equals(nextKind, kind, StringComparison.Ordinal))
				{
					return;
				}

				step.Actor = EncounterCinematicMoveRules.JoinActor(
					nextKind, EncounterCinematicMoveRules.DefaultValue(file, nextKind));
				Changed(onChanged);
				EncounterCinematicPathGizmo.Refresh();
			});
			body.Add(kindField.FixedHeight(28f));
			LabHoverInfo.Bind(kindField.GameObject, "encounter.cinematic.step.Actor");
			if (!EncounterCinematicMoveRules.KindNeedsValue(kind))
			{
				return;
			}

			List<EncounterCinematicMoveRules.ActorChoice> values =
				EncounterCinematicMoveRules.ValueChoices(file, kind, value);
			UiDropdown valueField = UiDropdown.Create(body.ContentTransform, ChoiceLabels(values), theme);
			valueField.SetValueSilently(EncounterCinematicMoveRules.IndexOfChoice(values, value));
			valueField.OnValueChanged(index =>
			{
				if (index < 0 || index >= values.Count)
				{
					return;
				}

				string nextValue = values[index].Value;
				if (string.Equals(nextValue, value, StringComparison.Ordinal))
				{
					return;
				}

				step.Actor = EncounterCinematicMoveRules.JoinActor(kind, nextValue);
				Changed(onChanged);
				EncounterCinematicPathGizmo.Refresh();
			});
			body.Add(valueField.FixedHeight(28f));
			LabHoverInfo.Bind(valueField.GameObject, "encounter.cinematic.step.Actor");
		}

		private static string[] ChoiceLabels(List<EncounterCinematicMoveRules.ActorChoice> choices)
		{
			string[] labels = new string[choices.Count];
			for (int i = 0; i < choices.Count; i++)
			{
				labels[i] = choices[i].Label;
			}

			return labels;
		}

		private static void AddAbsoluteToggle(
			UiStack body,
			EncounterSession encounter,
			UiTheme theme,
			EncounterCinematicStep step,
			Action onChanged)
		{
			UiToggle toggle = UiToggle.Create(body.ContentTransform, "Absolute hex", step.Absolute, theme);
			toggle.OnValueChanged(value =>
			{
				if (value == step.Absolute)
				{
					return;
				}

				if (value)
				{
					EncounterCinematicMoveRules.ApplyAbsolute(encounter != null ? encounter.File : null, step);
				}
				else
				{
					EncounterCinematicMoveRules.ApplyRelative(encounter != null ? encounter.File : null, step);
				}

				Changed(onChanged);
				EncounterCinematicPathGizmo.Refresh();
			});
			body.Add(toggle.FixedHeight(24f));
			LabHoverInfo.Bind(toggle.GameObject, "encounter.cinematic.step.Absolute");
		}

		private static void AddAbsHexFields(UiStack body, UiTheme theme, EncounterCinematicStep step, Action onChanged)
		{
			UiStack row = UiStack.Horizontal(body.ContentTransform, theme, spacing: 8f, padding: 0f);
			body.Add(row.FixedHeight(28f));
			row.Add(UiLabel.Create(row.ContentTransform, "col/row", theme, 13).FixedWidth(72f));
			UiTextField colField = UiTextField.Create(row.ContentTransform,
				step.Col.ToString(CultureInfo.InvariantCulture), theme);
			row.Add(colField.Grow());
			UiTextField rowField = UiTextField.Create(row.ContentTransform,
				step.Row.ToString(CultureInfo.InvariantCulture), theme);
			row.Add(rowField.Grow());
			LabHoverInfo.Bind(row.GameObject, "encounter.cinematic.step.AbsHex");
			colField.OnEndEdit(text =>
			{
				int parsed;
				if (int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
					&& parsed != step.Col)
				{
					step.Col = parsed;
					Changed(onChanged);
					EncounterCinematicPathGizmo.Refresh();
				}
			});
			rowField.OnEndEdit(text =>
			{
				int parsed;
				if (int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
					&& parsed != step.Row)
				{
					step.Row = parsed;
					Changed(onChanged);
					EncounterCinematicPathGizmo.Refresh();
				}
			});
		}

		private static void AddPickHexButton(UiStack body, UiTheme theme, EncounterCinematicStep step, Action onChanged)
		{
			string label = pendingPick == step ? "Click a hex..." : "Pick hex on board";
			UiButton button = UiButton.Create(body.ContentTransform, label, () =>
			{
				if (pendingPick == step)
				{
					CancelPick();
					LokrLab.Lab.SetStatus("Cancelled dest pick.");
					Changed(onChanged);
					return;
				}

				pendingPick = step;
				pendingPickChanged = onChanged;
				LokrLab.Lab.SetStatus("Click a Setup hex for this move.");
				Changed(onChanged);
			}, theme, primary: pendingPick == step);
			body.Add(button.FixedHeight(26f));
			LabHoverInfo.Bind(button.GameObject, "encounter.cinematic.step.PickHex");
		}

		/// <summary>Clears a pending dest-hex pick without writing a hex.</summary>
		internal static void CancelPick()
		{
			pendingPick = null;
			pendingPickChanged = null;
		}

		private static void AddDeltaFields(UiStack body, UiTheme theme, EncounterCinematicStep step, Action onChanged)
		{
			UiStack row = UiStack.Horizontal(body.ContentTransform, theme, spacing: 8f, padding: 0f);
			body.Add(row.FixedHeight(28f));
			row.Add(UiLabel.Create(row.ContentTransform, "dCol/dRow", theme, 13).FixedWidth(72f));
			UiTextField colField = UiTextField.Create(row.ContentTransform,
				step.DCol.ToString(CultureInfo.InvariantCulture), theme);
			row.Add(colField.Grow());
			UiTextField rowField = UiTextField.Create(row.ContentTransform,
				step.DRow.ToString(CultureInfo.InvariantCulture), theme);
			row.Add(rowField.Grow());
			LabHoverInfo.Bind(row.GameObject, "encounter.cinematic.step.Delta");
			colField.OnEndEdit(text =>
			{
				int parsed;
				if (int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
					&& parsed != step.DCol)
				{
					step.DCol = parsed;
					Changed(onChanged);
					EncounterCinematicPathGizmo.Refresh();
				}
			});
			rowField.OnEndEdit(text =>
			{
				int parsed;
				if (int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
					&& parsed != step.DRow)
				{
					step.DRow = parsed;
					Changed(onChanged);
					EncounterCinematicPathGizmo.Refresh();
				}
			});
		}

		private static void AddTextField(
			UiStack body,
			UiTheme theme,
			string label,
			string current,
			string hoverKey,
			Action<string> assign)
		{
			body.Add(UiLabel.Create(body.ContentTransform, label, theme, 13, TextAnchor.UpperLeft).FixedHeight(20f));
			UiTextField field = UiTextField.Create(body.ContentTransform, current ?? string.Empty, theme);
			body.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
			field.OnEndEdit(value =>
			{
				string next = (value ?? string.Empty).Trim();
				if (next != (current ?? string.Empty))
				{
					assign(next);
				}
			});
		}

		/// <summary>
		/// The comment step's speech-balloon Text field, with a locale chip. English is the step's
		/// own <see cref="EncounterCinematicStep.Text"/>; every other locale lives in the
		/// encounter's own <c>localizations/&lt;suffix&gt;.txt</c>, keyed off
		/// <see cref="EncounterCinematicStep.CommentId"/> (minted eagerly here, before the field is
		/// even built, so neither <see cref="UiTextField.WithVariants"/>'s load nor commit hook ever
		/// needs to mint one mid-swap).
		/// </summary>
		/// <remarks>
		/// Deliberately marks the session dirty directly (<see cref="LabSaveUx.MarkDirty"/>) rather
		/// than calling <paramref name="onChanged"/> (<c>AfterCinematicsChanged</c>, which rebuilds
		/// this whole step card via <c>RequestRefresh</c>) on every keystroke/locale swap the way
		/// every other field in this editor does. <see cref="UiTextField.WithVariants"/>'s own swap
		/// runs commit then keeps using the same chip/field instance for <c>SetLabel</c>/<c>SetText</c>
		/// -- a commit that destructively rebuilt the card mid-swap would leave those calls touching
		/// an already-destroyed GameObject. Text does not feed any other displayed label
		/// (unlike Actor, which the card's own chevron shows), so skipping the immediate rebuild
		/// costs nothing here.
		/// </remarks>
		private static void AddCommentTextField(UiStack body, EncounterSession encounter, UiTheme theme, EncounterCinematicStep step, Action onChanged)
		{
			if (string.IsNullOrEmpty(step.CommentId))
			{
				step.CommentId = LabSlugIds.MintToken();
				LabSaveUx.MarkDirty();
			}

			body.Add(UiLabel.Create(body.ContentTransform, "Text", theme, 13, TextAnchor.UpperLeft).FixedHeight(20f));
			UiTextField field = UiTextField.Create(body.ContentTransform, step.Text ?? string.Empty, theme);
			body.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, "encounter.cinematic.step.Text");

			string commentKey = LabCatalogRules.EncounterCommentLocKey(step.CommentId);
			field.WithVariants(LabLocFiles.AllSuffixes, LabLocFiles.CurrentDefault,
				suffix => string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal)
					? step.Text ?? string.Empty
					: LabLocFiles.GetLocalizedValue(encounter?.File?.Localizations, suffix, commentKey),
				(suffix, text) => CommitCommentText(encounter, step, suffix, commentKey, text));
			field.OnEndEdit(value => CommitCommentText(encounter, step, field.CurrentVariant, commentKey, value));
		}

		private static void CommitCommentText(EncounterSession encounter, EncounterCinematicStep step, string suffix, string commentKey, string text)
		{
			if (string.Equals(suffix, LabLocFiles.English, StringComparison.Ordinal))
			{
				step.Text = text ?? string.Empty;
				LabSaveUx.MarkDirty();
				return;
			}

			if (encounter?.File == null)
			{
				return;
			}

			LabLocFiles.SetLocalizedValue(encounter.File.Localizations, suffix, commentKey, text);
			LabSaveUx.MarkDirty();
		}

		private static void AddFloatField(
			UiStack body,
			UiTheme theme,
			string label,
			float current,
			string hoverKey,
			Action<float> assign)
		{
			body.Add(UiLabel.Create(body.ContentTransform, label, theme, 13).FixedHeight(20f));
			UiTextField field = UiTextField.Create(body.ContentTransform,
				current.ToString(CultureInfo.InvariantCulture), theme);
			body.Add(field.FixedHeight(28f));
			LabHoverInfo.Bind(field.GameObject, hoverKey);
			field.OnEndEdit(text =>
			{
				float parsed;
				if (float.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
					&& Math.Abs(parsed - current) >= 0.0001f)
				{
					assign(parsed);
				}
			});
		}

		private static void AddToggleField(
			UiStack body,
			UiTheme theme,
			string label,
			bool current,
			string hoverKey,
			Action<bool> assign)
		{
			UiToggle toggle = UiToggle.Create(body.ContentTransform, label, current, theme);
			toggle.OnValueChanged(value =>
			{
				if (value != current)
				{
					assign(value);
				}
			});
			body.Add(toggle.FixedHeight(24f));
			LabHoverInfo.Bind(toggle.GameObject, hoverKey);
		}

		private static void ShowAddMenu(Action<string> onPick)
		{
			if (addMenu == null || addMenu.GameObject == null)
			{
				return;
			}

			addMenu.ClearItems();
			for (int i = 0; i < EncounterCinematicStep.AllKinds.Length; i++)
			{
				string kind = EncounterCinematicStep.AllKinds[i];
				string picked = kind;
				addMenu.AddItem(DisplayLabel(kind), () => onPick(picked), true);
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

		private static string ChevronLabel(bool expanded, EncounterCinematicStep step)
		{
			string label = DisplayLabel(step.Kind);
			if (!string.IsNullOrEmpty(step.Actor) && !EncounterCinematicStep.IsGroupKind(step.Kind))
			{
				label += " (" + step.Actor + ")";
			}

			return (expanded ? "v " : "> ") + label;
		}

		private static string DisplayLabel(string kind)
		{
			if (string.Equals(kind, EncounterCinematicStep.KindStartFight, StringComparison.Ordinal))
			{
				return "Start Fight";
			}

			if (string.IsNullOrEmpty(kind))
			{
				return "?";
			}

			return char.ToUpperInvariant(kind[0]) + kind.Substring(1);
		}
	}
}
