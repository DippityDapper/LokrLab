using System.IO;
using LokrLab.Shell;
using LokrLabApi;

namespace LokrLab.Adventure
{
	/// <summary>One Adventure project session -- folder plus the in-memory <c>adventure.json</c> model.</summary>
	public sealed class AdventureSession : ProjectSession
	{
		/// <summary>In-memory payload. Edits land here until File → Save.</summary>
		internal AdventureFileModel File { get; set; }

		/// <summary>Builds a session for the given adventure folder, creating files when missing.</summary>
		internal static AdventureSession Create(string folder)
		{
			if (string.IsNullOrEmpty(folder))
			{
				return null;
			}

			Directory.CreateDirectory(folder);
			string id = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			string display = ProjectMarker.TryReadDisplayName(folder) ?? id;
			AdventureFileModel file = AdventureFileModel.LoadOrEmpty(folder);
			file.Localizations = LabLocFiles.LoadAll(folder);
			if (file.AuthoredMap)
			{
				AdventureMapRules.EnsureAuthoredDefaults(file);
			}

			if (!System.IO.File.Exists(AdventureLabPaths.AdventureFile(folder)))
			{
				file.TryWrite(folder);
			}

			return new AdventureSession
			{
				ProjectTypeId = LokrLabApi.LokrLabApi.AdventureTypeId,
				Id = id,
				FolderPath = folder,
				DisplayName = display,
				IsDirty = false,
				File = file
			};
		}

		/// <summary>Writes <c>project.json</c> and <c>adventure.json</c>. Returns false when the payload write fails.</summary>
		internal bool TrySave()
		{
			if (string.IsNullOrEmpty(FolderPath) || File == null)
			{
				return false;
			}

			ProjectMarker.Write(FolderPath, LokrLabApi.LokrLabApi.AdventureTypeId, DisplayName);
			if (!File.TryWrite(FolderPath))
			{
				return false;
			}

			LabLocFiles.SaveAll(FolderPath, File.Localizations);

			IsDirty = false;
			return true;
		}
	}
}
