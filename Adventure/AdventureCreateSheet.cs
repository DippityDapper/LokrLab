using System.Collections.Generic;
using LokrCharacterLoader;
using LokrLab.Shell;
using SimpleUI;
using UnityEngine;

namespace LokrLab.Adventure
{
	/// <summary>Values collected before minting a new Adventure folder id.</summary>
	internal sealed class AdventureCreateRequest
	{
		/// <summary>Display name written to project.json.</summary>
		internal string Name = string.Empty;

		/// <summary>Human stem of the minted folder id.</summary>
		internal string Slug = string.Empty;

		/// <summary>Self-alias key written to aliases.json.</summary>
		internal string Alias = string.Empty;
	}

	/// <summary>Adventure New Project sheet: name, slug, alias, Auto. Map prefab is chosen in Setup, not here (matches Encounter's Template field).</summary>
	internal static class AdventureCreateSheet
	{
		/// <summary>Last committed create form. Consumed by CreateNew, then cleared.</summary>
		internal static AdventureCreateRequest Pending;

		private static UiTextField nameField;
		private static UiTextField slugField;
		private static UiTextField aliasField;

		/// <summary>Builds the adventure init fields under the shell's New Project wizard.</summary>
		internal static void Build(Transform parent)
		{
			Pending = null;
			nameField = null;
			slugField = null;
			aliasField = null;
			if (parent == null)
			{
				return;
			}

			LokrLab.LabSlugCreateFields.Build(parent, "Name", "adventure", out nameField, out slugField, out aliasField, out _, out _, out _, "adventure.create");
			UiTheme theme = UiTheme.Default;
			UiLabel note = UiLabel.Create(parent, "Starts with start and boss linked by one road. Place more nodes on the Setup board and assign vanilla quest ids.",
				theme, 11, TextAnchor.UpperLeft);
			note.FixedHeight(36f);
			LabHoverInfo.Bind(note.GameObject, "adventure.create.Blank");
		}

		/// <summary>Validates the form and stores <see cref="Pending"/>. Returns an error, or null to create.</summary>
		internal static string Commit()
		{
			string error = LokrLab.LabSlugCreateFields.Validate(nameField, slugField, aliasField, "adventure", out string name, out string slug, out string alias);
			if (error != null)
			{
				return error;
			}

			Pending = new AdventureCreateRequest
			{
				Name = name,
				Slug = slug,
				Alias = alias
			};
			return null;
		}

		/// <summary>Takes and clears the committed request.</summary>
		internal static AdventureCreateRequest TakePending()
		{
			AdventureCreateRequest request = Pending;
			Pending = null;
			return request;
		}

		/// <summary>Writes the self-alias when the create sheet supplied one.</summary>
		internal static void WriteAlias(string folder, string id, string alias)
		{
			if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(alias))
			{
				return;
			}

			Dictionary<string, string> map = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
			{
				[alias] = id
			};
			LabAliases.Save(folder, map);
		}
	}
}
