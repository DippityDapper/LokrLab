using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LokrModAPI.Serialization;

namespace LokrLab.Adventure
{
	/// <summary>Whether an Atlas project owns a real atlas identity, or only contributes nodes onto an existing one.</summary>
	/// <remarks>See atlas-creator.md's "Already decided" table for the full rationale.</remarks>
	internal enum AtlasMode
	{
		/// <summary>A real atlas identity (its own <see cref="AtlasFileModel.Background"/>/bounds/<see cref="AtlasFileModel.DisplayOrder"/>) plus its own core node set. Identity is this project's own folder id.</summary>
		Owner = 0,

		/// <summary>No identity of its own -- only contributes <see cref="AtlasFileModel.Nodes"/> onto <see cref="AtlasFileModel.TargetAtlasId"/>, which may be the reserved id <see cref="AtlasFileModel.VanillaAtlasId"/> or another Owner atlas's own folder id.</summary>
		Extension = 1
	}

	/// <summary>
	/// One reusable Adventure Node marker in <c>atlas.json</c> -- atlas-creator.md's "Already decided"
	/// table. Position, sprite, brief title/description, target adventure, and unlock requirements all live here (not on the
	/// adventure itself), so the same adventure can look different -- and be gated differently -- on
	/// different atlases, and a node's assigned adventure can be hot-swapped without touching its
	/// placement or art.
	/// </summary>
	internal sealed class AtlasAdventureNodeModel
	{
		/// <summary>Minted once, stable across edits (drag, sprite change, re-assignment).</summary>
		internal string NodeId = string.Empty;

		/// <summary>World X, same space as the owning/target atlas's own camera bounds.</summary>
		internal float X;

		/// <summary>World Y.</summary>
		internal float Y;

		/// <summary>Project-relative PNG for the adventure-details popup (<c>DataHelper.LoadMapPreview</c> / <c>UIAdventureBrief</c>). Empty keeps vanilla's <c>Asst_MapPreview_</c> lookup. Canonical file is <c>nodes/&lt;nodeId&gt;/brief.png</c>.</summary>
		/// <remarks>Never applied to the atlas table polaroid or to <c>enabledAdventureImage</c> (that field is the gold pointing arrow).</remarks>
		internal string Sprite = string.Empty;

		/// <summary>Project-relative PNG for this node's polaroid when unlocked and not yet beaten. Empty keeps the cloned Forest photo until set. Locked/beaten states fall back here when their own files are unset. Canonical file is <c>nodes/&lt;nodeId&gt;/map.png</c>.</summary>
		internal string MapSprite = string.Empty;

		/// <summary>Project-relative PNG for this node's polaroid while still locked. Empty uses <see cref="MapSprite"/>. Canonical file is <c>nodes/&lt;nodeId&gt;/map_locked.png</c>.</summary>
		internal string MapSpriteLocked = string.Empty;

		/// <summary>Project-relative PNG for this node's polaroid after the node has been beaten. Empty uses <see cref="MapSprite"/>. Canonical file is <c>nodes/&lt;nodeId&gt;/map_beaten.png</c>.</summary>
		internal string MapSpriteBeaten = string.Empty;

		/// <summary>Project-relative PNG for the main-menu save slot and unlock-reward card (<c>DataHelper.LoadMapSlot</c> / <c>LoadMapUnlock</c>). Empty falls back to <see cref="MapSprite"/> then <see cref="Sprite"/>. Canonical file is <c>nodes/&lt;nodeId&gt;/slot.png</c>.</summary>
		internal string SlotSprite = string.Empty;

		/// <summary>Lab adventure id this node currently launches. Empty means a placeholder -- no polaroid is spawned and it is excluded from collision checks until filled in.</summary>
		internal string AdventureId = string.Empty;

		/// <summary>
		/// English adventure-brief title for this polaroid (<c>ADVENTURE_BRIEF_&lt;adventureId&gt;_TITLE</c>,
		/// read by <c>UIAdventureBrief.Show</c>). Other locales live on the atlas project's own
		/// <see cref="AtlasFileModel.Localizations"/>. Empty leaves the linked adventure's (or vanilla's) text alone.
		/// </summary>
		internal string BriefTitle = string.Empty;

		/// <summary>
		/// English adventure-brief description for this polaroid (<c>ADVENTURE_BRIEF_&lt;adventureId&gt;_DESCRIPTION</c>,
		/// read by <c>UIAdventureBrief.Show</c>). Same locale split as <see cref="BriefTitle"/>.
		/// </summary>
		internal string BriefDescription = string.Empty;

		/// <summary>
		/// The one other atlas node that must be beaten before this polaroid unlocks. Empty means
		/// always unlocked. Hot-swapping either node's <see cref="AdventureId"/> does not retarget
		/// the gate (atlas-creator.md Phase 1).
		/// </summary>
		internal string RequiredNodeId = string.Empty;
	}

	/// <summary>
	/// <c>atlas.json</c> -- the Atlas Creator payload (atlas-creator.md Phase 2). schema v1: a mode
	/// flag, Owner-only identity fields (background/bounds/display order), an Extension-only target
	/// atlas id, and a shared node list either mode can populate.
	/// </summary>
	/// <remarks>
	/// Hand-rolled regex parsing, not <c>SimpleJSON</c> -- matches <c>AdventureFileModel</c>'s/
	/// <c>EncounterFileModel</c>'s convention so this stays compilable (and tested) in the Unity-free
	/// xUnit project.
	/// </remarks>
	internal sealed class AtlasFileModel
	{
		/// <summary>File name inside each atlas folder.</summary>
		internal const string FileName = "atlas.json";

		/// <summary>Current payload schema version.</summary>
		internal const int CurrentSchemaVersion = 1;

		/// <summary>Reserved <see cref="TargetAtlasId"/> meaning the real vanilla atlas -- needs no project on disk of its own.</summary>
		internal const string VanillaAtlasId = "vanilla";

		/// <summary>Payload schema version.</summary>
		internal int SchemaVersion = CurrentSchemaVersion;

		/// <summary>Owner or Extension. See <see cref="AtlasMode"/>.</summary>
		internal AtlasMode Mode = AtlasMode.Owner;

		/// <summary>Extension only: <see cref="VanillaAtlasId"/> or another Owner atlas's own folder id. Ignored in Owner mode (an Owner's own identity is its folder id).</summary>
		internal string TargetAtlasId = VanillaAtlasId;

		/// <summary>Owner only: project-relative PNG name for this atlas's own backdrop.</summary>
		internal string Background = string.Empty;

		/// <summary>
		/// Owner only: this atlas's own music cue -- a project-relative WAV path (<c>music/*.wav</c>),
		/// a vanilla MasterAudio track token, <see cref="LokrLab.Encounter.EncounterMusicRules.StopId"/>,
		/// or empty. Empty leaves whatever vanilla's own atlas playlist would otherwise play alone.
		/// Same cue-value shape as <see cref="LokrLab.Encounter.EncounterFileModel.Music"/> (atlas-creator.md
		/// Phase 5) -- applied by <see cref="AtlasRuntimePopulator.Populate"/> through
		/// <see cref="LokrLab.Encounter.EncounterMusic.ArmAtlas"/> whenever this atlas becomes active.
		/// </summary>
		internal string Music = string.Empty;

		/// <summary>Owner only: camera-bounds min X.</summary>
		internal float MinX;

		/// <summary>Owner only: camera-bounds min Y.</summary>
		internal float MinY;

		/// <summary>Owner only: camera-bounds max X.</summary>
		internal float MaxX;

		/// <summary>Owner only: camera-bounds max Y.</summary>
		internal float MaxY;

		/// <summary>Owner only: position in the screen-anchored switch-arrow cycle (Phase 4). Lower shows first.</summary>
		internal int DisplayOrder;

		/// <summary>This project's own Adventure Node markers -- an Owner's core set, or an Extension's contributions onto <see cref="TargetAtlasId"/>.</summary>
		internal List<AtlasAdventureNodeModel> Nodes = new List<AtlasAdventureNodeModel>();

		/// <summary>
		/// Every locale's loc-key set for this atlas, keyed by suffix (see
		/// <see cref="LokrLab.LabLocFiles.AllSuffixes"/>). Not part of <c>atlas.json</c> --
		/// populated by <see cref="LokrLab.LabLocFiles.LoadAll"/> when the session opens and
		/// written back by <see cref="LokrLab.LabLocFiles.SaveAll"/> at each real Save. Holds
		/// <c>ADVENTURE_BRIEF_&lt;id&gt;_TITLE</c>/<c>_DESCRIPTION</c> for each node that authored a brief.
		/// </summary>
		internal Dictionary<string, Dictionary<string, string>> Localizations = new Dictionary<string, Dictionary<string, string>>();

		/// <summary>Node count, for Setup summary text.</summary>
		internal int NodeCount => Nodes != null ? Nodes.Count : 0;

		/// <summary>A brand-new payload: Owner mode, no nodes yet, a default camera-bounds box.</summary>
		internal static AtlasFileModel CreateEmpty()
		{
			return new AtlasFileModel
			{
				SchemaVersion = CurrentSchemaVersion,
				Mode = AtlasMode.Owner,
				TargetAtlasId = VanillaAtlasId,
				Background = string.Empty,
				Music = string.Empty,
				MinX = -10f,
				MinY = -6f,
				MaxX = 10f,
				MaxY = 6f,
				DisplayOrder = 0,
				Nodes = new List<AtlasAdventureNodeModel>()
			};
		}

		/// <summary>Loads <c>atlas.json</c> from a folder, or an empty payload when the file is missing or unreadable.</summary>
		internal static AtlasFileModel LoadOrEmpty(string folder)
		{
			if (string.IsNullOrEmpty(folder))
			{
				return CreateEmpty();
			}

			string path = Path.Combine(folder, FileName);
			if (!File.Exists(path))
			{
				return CreateEmpty();
			}

			try
			{
				if (TryParse(File.ReadAllText(path), out AtlasFileModel parsed, out string _))
				{
					return parsed;
				}
			}
			catch (IOException)
			{
			}

			return CreateEmpty();
		}

		/// <summary>Parses <c>atlas.json</c> text. Malformed rows are skipped, not fatal; empty text yields defaults.</summary>
		internal static bool TryParse(string json, out AtlasFileModel model, out string error)
		{
			model = CreateEmpty();
			error = null;
			if (string.IsNullOrEmpty(json))
			{
				return true;
			}

			try
			{
				model.SchemaVersion = ParseInt(json, SchemaPattern, CurrentSchemaVersion);
				if (model.SchemaVersion <= 0)
				{
					model.SchemaVersion = CurrentSchemaVersion;
				}

				model.Mode = string.Equals(ParseString(json, ModePattern, "owner"), "extension", StringComparison.OrdinalIgnoreCase)
					? AtlasMode.Extension
					: AtlasMode.Owner;
				model.TargetAtlasId = NonEmptyOr(ParseString(json, TargetAtlasIdPattern, VanillaAtlasId), VanillaAtlasId);
				model.Background = ParseString(json, BackgroundPattern, string.Empty);
				model.Music = ParseString(json, MusicPattern, string.Empty);
				model.DisplayOrder = ParseInt(json, DisplayOrderPattern, 0);
				ParseBounds(json, model);

				model.Nodes = new List<AtlasAdventureNodeModel>();
				if (!TryParseObjectArray(json, NodesArrayPattern, ParseNode, model.Nodes, "nodes", out error))
				{
					return false;
				}
			}
			catch (Exception ex)
			{
				error = "Could not parse atlas.json: " + ex.Message;
				return false;
			}

			return true;
		}

		/// <summary>Serializes to <c>atlas.json</c> text.</summary>
		internal string ToJson()
		{
			StringBuilder json = new StringBuilder();
			json.Append("{\n");
			json.Append("  \"schemaVersion\": ").Append(CurrentSchemaVersion).Append(",\n");
			json.Append("  \"mode\": \"").Append(Mode == AtlasMode.Extension ? "extension" : "owner").Append("\",\n");
			json.Append("  \"targetAtlasId\": \"").Append(TextEscaping.JsonEscape(NonEmptyOr(TargetAtlasId, VanillaAtlasId))).Append("\",\n");
			json.Append("  \"background\": \"").Append(TextEscaping.JsonEscape(Background ?? string.Empty)).Append("\",\n");
			json.Append("  \"music\": \"").Append(TextEscaping.JsonEscape(Music ?? string.Empty)).Append("\",\n");
			json.Append("  \"displayOrder\": ").Append(DisplayOrder).Append(",\n");
			json.Append("  \"bounds\": { \"minX\": ").Append(WriteFloat(MinX))
				.Append(", \"minY\": ").Append(WriteFloat(MinY))
				.Append(", \"maxX\": ").Append(WriteFloat(MaxX))
				.Append(", \"maxY\": ").Append(WriteFloat(MaxY)).Append(" },\n");
			json.Append("  \"nodes\": [");
			WriteNodes(json);
			json.Append("]\n");
			json.Append("}");
			return json.ToString();
		}

		/// <summary>Writes <c>atlas.json</c> to the given folder. False on write failure.</summary>
		internal bool TryWrite(string folder)
		{
			if (string.IsNullOrEmpty(folder))
			{
				return false;
			}

			try
			{
				Directory.CreateDirectory(folder);
				File.WriteAllText(Path.Combine(folder, FileName), ToJson());
				return true;
			}
			catch (IOException)
			{
				return false;
			}
		}

		private static readonly Regex SchemaPattern = new Regex("\"schemaVersion\"\\s*:\\s*(\\d+)");
		private static readonly Regex ModePattern = new Regex("\"mode\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex TargetAtlasIdPattern = new Regex("\"targetAtlasId\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex BackgroundPattern = new Regex("\"background\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex MusicPattern = new Regex("\"music\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex DisplayOrderPattern = new Regex("\"displayOrder\"\\s*:\\s*(-?\\d+)");
		private static readonly Regex BoundsObjectPattern = new Regex("\"bounds\"\\s*:\\s*\\{");
		private static readonly Regex NodesArrayPattern = new Regex("\"nodes\"\\s*:\\s*\\[");
		private static readonly Regex RequiredNodeIdsArrayPattern = new Regex("\"requiredNodeIds\"\\s*:\\s*\\[");
		private static readonly Regex StringArrayItemPattern = new Regex("\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex ObjectNumberPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
		private static readonly Regex ObjectStringPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");

		private static AtlasAdventureNodeModel ParseNode(string block)
		{
			string nodeId = string.Empty;
			string sprite = string.Empty;
			string mapSprite = string.Empty;
			string mapSpriteLocked = string.Empty;
			string mapSpriteBeaten = string.Empty;
			string slotSprite = string.Empty;
			string adventureId = string.Empty;
			string briefTitle = string.Empty;
			string briefDescription = string.Empty;
			string requiredNodeId = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "nodeId")
				{
					nodeId = value;
				}
				else if (key == "sprite")
				{
					sprite = value;
				}
				else if (key == "mapSprite")
				{
					mapSprite = value;
				}
				else if (key == "mapSpriteLocked")
				{
					mapSpriteLocked = value;
				}
				else if (key == "mapSpriteBeaten")
				{
					mapSpriteBeaten = value;
				}
				else if (key == "slotSprite")
				{
					slotSprite = value;
				}
				else if (key == "adventureId")
				{
					adventureId = value;
				}
				else if (key == "briefTitle")
				{
					briefTitle = value;
				}
				else if (key == "briefDescription")
				{
					briefDescription = value;
				}
				else if (key == "requiredNodeId")
				{
					requiredNodeId = value;
				}
			}

			if (string.IsNullOrWhiteSpace(nodeId))
			{
				return null;
			}

			float x = 0f;
			float y = 0f;
			foreach (Match match in ObjectNumberPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				if (key == "x")
				{
					x = ParseFloatValue(match.Groups[2].Value, 0f);
				}
				else if (key == "y")
				{
					y = ParseFloatValue(match.Groups[2].Value, 0f);
				}
			}

			if (string.IsNullOrWhiteSpace(requiredNodeId))
			{
				List<string> legacy = ParseStringArray(block, RequiredNodeIdsArrayPattern);
				for (int i = 0; i < legacy.Count; i++)
				{
					if (!string.IsNullOrWhiteSpace(legacy[i]))
					{
						requiredNodeId = legacy[i].Trim();
						break;
					}
				}
			}

			return new AtlasAdventureNodeModel
			{
				NodeId = nodeId.Trim(),
				X = x,
				Y = y,
				Sprite = sprite,
				MapSprite = mapSprite,
				MapSpriteLocked = mapSpriteLocked,
				MapSpriteBeaten = mapSpriteBeaten,
				SlotSprite = slotSprite,
				AdventureId = adventureId,
				BriefTitle = briefTitle,
				BriefDescription = briefDescription,
				RequiredNodeId = requiredNodeId != null ? requiredNodeId.Trim() : string.Empty
			};
		}

		private static bool TryParseObjectArray<T>(
			string json,
			Regex arrayPattern,
			Func<string, T> parse,
			List<T> dest,
			string name,
			out string error) where T : class
		{
			error = null;
			Match array = arrayPattern.Match(json);
			if (!array.Success)
			{
				return true;
			}

			int start = json.IndexOf('[', array.Index);
			int end = FindMatchingBracket(json, start);
			if (start < 0 || end < 0)
			{
				error = "atlas.json " + name + " array is malformed.";
				return false;
			}

			foreach (string block in SplitTopObjects(json.Substring(start + 1, end - start - 1)))
			{
				T item = parse(block);
				if (item != null)
				{
					dest.Add(item);
				}
			}

			return true;
		}

		private void WriteNodes(StringBuilder json)
		{
			if (Nodes == null || Nodes.Count == 0)
			{
				return;
			}

			bool first = true;
			for (int i = 0; i < Nodes.Count; i++)
			{
				AtlasAdventureNodeModel node = Nodes[i];
				if (node == null || string.IsNullOrWhiteSpace(node.NodeId))
				{
					continue;
				}

				if (!first)
				{
					json.Append(",");
				}

				first = false;
				json.Append("\n    { \"nodeId\": \"").Append(TextEscaping.JsonEscape(node.NodeId)).Append("\"")
					.Append(", \"x\": ").Append(WriteFloat(node.X))
					.Append(", \"y\": ").Append(WriteFloat(node.Y));
				if (!string.IsNullOrEmpty(node.Sprite))
				{
					json.Append(", \"sprite\": \"").Append(TextEscaping.JsonEscape(node.Sprite)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.MapSprite))
				{
					json.Append(", \"mapSprite\": \"").Append(TextEscaping.JsonEscape(node.MapSprite)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.MapSpriteLocked))
				{
					json.Append(", \"mapSpriteLocked\": \"").Append(TextEscaping.JsonEscape(node.MapSpriteLocked)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.MapSpriteBeaten))
				{
					json.Append(", \"mapSpriteBeaten\": \"").Append(TextEscaping.JsonEscape(node.MapSpriteBeaten)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.SlotSprite))
				{
					json.Append(", \"slotSprite\": \"").Append(TextEscaping.JsonEscape(node.SlotSprite)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.AdventureId))
				{
					json.Append(", \"adventureId\": \"").Append(TextEscaping.JsonEscape(node.AdventureId)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.BriefTitle))
				{
					json.Append(", \"briefTitle\": \"").Append(TextEscaping.JsonEscape(node.BriefTitle)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.BriefDescription))
				{
					json.Append(", \"briefDescription\": \"").Append(TextEscaping.JsonEscape(node.BriefDescription)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.RequiredNodeId))
				{
					json.Append(", \"requiredNodeId\": \"").Append(TextEscaping.JsonEscape(node.RequiredNodeId)).Append("\"");
				}

				json.Append(" }");
			}

			json.Append("\n  ");
		}

		private static void ParseBounds(string json, AtlasFileModel model)
		{
			Match match = BoundsObjectPattern.Match(json);
			if (!match.Success)
			{
				return;
			}

			int start = json.IndexOf('{', match.Index);
			int end = FindMatchingBracket(json, start);
			if (start < 0 || end < 0)
			{
				return;
			}

			string block = json.Substring(start, end - start + 1);
			foreach (Match number in ObjectNumberPattern.Matches(block))
			{
				string key = number.Groups[1].Value;
				float value = ParseFloatValue(number.Groups[2].Value, 0f);
				if (key == "minX")
				{
					model.MinX = value;
				}
				else if (key == "minY")
				{
					model.MinY = value;
				}
				else if (key == "maxX")
				{
					model.MaxX = value;
				}
				else if (key == "maxY")
				{
					model.MaxY = value;
				}
			}
		}

		private static string ParseString(string json, Regex pattern, string fallback)
		{
			Match match = pattern.Match(json);
			return match.Success ? Unescape(match.Groups[1].Value) : fallback;
		}

		private static int ParseInt(string json, Regex pattern, int fallback)
		{
			Match match = pattern.Match(json);
			if (!match.Success)
			{
				return fallback;
			}

			return int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
				? value
				: fallback;
		}

		private static float ParseFloatValue(string text, float fallback)
		{
			return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
				? value
				: fallback;
		}

		private static List<string> ParseStringArray(string json, Regex arrayPattern)
		{
			List<string> result = new List<string>();
			Match array = arrayPattern.Match(json);
			if (!array.Success)
			{
				return result;
			}

			int start = json.IndexOf('[', array.Index);
			int end = FindMatchingBracket(json, start);
			if (start < 0 || end < 0)
			{
				return result;
			}

			string body = json.Substring(start + 1, end - start - 1);
			foreach (Match match in StringArrayItemPattern.Matches(body))
			{
				string value = Unescape(match.Groups[1].Value);
				if (!string.IsNullOrEmpty(value))
				{
					result.Add(value);
				}
			}

			return result;
		}

		private static string WriteFloat(float value)
		{
			return value.ToString("0.###", CultureInfo.InvariantCulture);
		}

		private static string NonEmptyOr(string value, string fallback)
		{
			return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
		}

		private static int FindMatchingBracket(string text, int openIndex)
		{
			if (openIndex < 0 || openIndex >= text.Length)
			{
				return -1;
			}

			char open = text[openIndex];
			char close;
			if (open == '[')
			{
				close = ']';
			}
			else if (open == '{')
			{
				close = '}';
			}
			else
			{
				return -1;
			}

			int depth = 0;
			bool inString = false;
			bool escape = false;
			for (int i = openIndex; i < text.Length; i++)
			{
				char c = text[i];
				if (inString)
				{
					if (escape)
					{
						escape = false;
					}
					else if (c == '\\')
					{
						escape = true;
					}
					else if (c == '"')
					{
						inString = false;
					}

					continue;
				}

				if (c == '"')
				{
					inString = true;
				}
				else if (c == open)
				{
					depth++;
				}
				else if (c == close)
				{
					depth--;
					if (depth == 0)
					{
						return i;
					}
				}
			}

			return -1;
		}

		private static List<string> SplitTopObjects(string arrayBody)
		{
			List<string> blocks = new List<string>();
			int depth = 0;
			int start = -1;
			bool inString = false;
			bool escape = false;
			for (int i = 0; i < arrayBody.Length; i++)
			{
				char c = arrayBody[i];
				if (inString)
				{
					if (escape)
					{
						escape = false;
					}
					else if (c == '\\')
					{
						escape = true;
					}
					else if (c == '"')
					{
						inString = false;
					}

					continue;
				}

				if (c == '"')
				{
					inString = true;
				}
				else if (c == '{')
				{
					if (depth == 0)
					{
						start = i;
					}

					depth++;
				}
				else if (c == '}')
				{
					depth--;
					if (depth == 0 && start >= 0)
					{
						blocks.Add(arrayBody.Substring(start, i - start + 1));
						start = -1;
					}
				}
			}

			return blocks;
		}

		private static string Unescape(string value)
		{
			if (string.IsNullOrEmpty(value) || value.IndexOf('\\') < 0)
			{
				return value ?? string.Empty;
			}

			StringBuilder text = new StringBuilder(value.Length);
			bool escape = false;
			for (int i = 0; i < value.Length; i++)
			{
				char c = value[i];
				if (!escape)
				{
					if (c == '\\')
					{
						escape = true;
					}
					else
					{
						text.Append(c);
					}

					continue;
				}

				escape = false;
				if (c == 'n')
				{
					text.Append('\n');
				}
				else if (c == 'r')
				{
					text.Append('\r');
				}
				else if (c == 't')
				{
					text.Append('\t');
				}
				else
				{
					text.Append(c);
				}
			}

			return text.ToString();
		}
	}
}
