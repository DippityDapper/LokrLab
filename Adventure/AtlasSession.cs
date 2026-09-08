using System.IO;
using LokrLab.Shell;
using LokrLabApi;

namespace LokrLab.Adventure
{
	/// <summary>One Atlas project session -- folder plus the in-memory <c>atlas.json</c> model (atlas-creator.md Phase 3).</summary>
	public sealed class AtlasSession : ProjectSession
	{
		/// <summary>In-memory payload. Edits land here until File → Save.</summary>
		internal AtlasFileModel File { get; set; }

		/// <summary>Builds a session for the given atlas folder, creating files when missing.</summary>
		internal static AtlasSession Create(string folder)
		{
			if (string.IsNullOrEmpty(folder))
			{
				return null;
			}

			Directory.CreateDirectory(folder);
			string id = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			string display = ProjectMarker.TryReadDisplayName(folder) ?? id;
			AtlasFileModel file = AtlasFileModel.LoadOrEmpty(folder);
			file.Localizations = LabLocFiles.LoadAll(folder);
			if (AtlasBackground.MigrateProjectArt(folder, file))
			{
				file.TryWrite(folder);
			}
			if (!System.IO.File.Exists(AtlasLabPaths.AtlasFile(folder)))
			{
				file.TryWrite(folder);
			}

			return new AtlasSession
			{
				ProjectTypeId = LokrLabApi.LokrLabApi.AtlasTypeId,
				Id = id,
				FolderPath = folder,
				DisplayName = display,
				IsDirty = false,
				File = file
			};
		}

		/// <summary>Writes <c>project.json</c> and <c>atlas.json</c>. Returns false when the payload write fails.</summary>
		internal bool TrySave()
		{
			if (string.IsNullOrEmpty(FolderPath) || File == null)
			{
				return false;
			}

			ProjectMarker.Write(FolderPath, LokrLabApi.LokrLabApi.AtlasTypeId, DisplayName);
			AtlasBackground.MigrateProjectArt(FolderPath, File);
			if (!File.TryWrite(FolderPath))
			{
				return false;
			}

			AtlasBriefRules.SyncEnglishBriefs(File);
			LabLocFiles.SaveAll(FolderPath, File.Localizations);

			IsDirty = false;
			return true;
		}
	}
}
