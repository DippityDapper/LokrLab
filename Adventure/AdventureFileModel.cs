using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LokrModAPI.Serialization;

namespace LokrLab.Adventure
{
	/// <summary>One node-id row in <c>adventure.json</c> — vanilla <c>MapQuestAssignerPerNodeList.ConfigNode</c>'s Lab-authored shape, plus optional world position on an authored map.</summary>
	internal sealed class AdventureNodeModel
	{
		/// <summary>Physical node id. On a reused prefab this is a discovered id; on an authored map the Lab mints it.</summary>
		internal string NodeId = string.Empty;

		/// <summary>World X on an authored map. Ignored when <see cref="AdventureFileModel.AuthoredMap"/> is false.</summary>
		internal float X;

		/// <summary>World Y on an authored map. Ignored when <see cref="AdventureFileModel.AuthoredMap"/> is false.</summary>
		internal float Y;

		/// <summary>Named pool this node draws from. Empty falls back to <see cref="AdventureFileModel.DefaultQuestGroup"/>.</summary>
		internal string QuestGroup = string.Empty;

		/// <summary>Vanilla quest id that skips pooling entirely. Empty means use <see cref="QuestGroup"/>.</summary>
		internal string ForcedQuest = string.Empty;

		/// <summary>Extra vanilla quest ids unioned into this node's resolved pool, on top of <see cref="QuestGroup"/>.</summary>
		internal List<string> Quests = new List<string>();

		/// <summary>Setup-board kind flag and assignment-picker filter. Runtime icon still comes from the assigned quest's own <c>kindFlag</c>.</summary>
		internal string Kind = AdventureNodeKindRules.None;
	}

	/// <summary>One interior spline knot on an authored road, in world space between the two endpoints.</summary>
	internal sealed class AdventureRoadPoint
	{
		/// <summary>World X.</summary>
		internal float X;

		/// <summary>World Y.</summary>
		internal float Y;
	}

	/// <summary>One road between two authored node ids, with optional interior spline knots.</summary>
	internal sealed class AdventureRoadModel
	{
		/// <summary>One endpoint node id.</summary>
		internal string From = string.Empty;

		/// <summary>Other endpoint node id.</summary>
		internal string To = string.Empty;

		/// <summary>World-space Hermite knots between <see cref="From"/> and <see cref="To"/>. Empty is a straight road.</summary>
		internal List<AdventureRoadPoint> Points = new List<AdventureRoadPoint>();
	}

	/// <summary>One named quest pool in <c>adventure.json</c> — vanilla <c>MapQuestAssignerPerNodeList.ConfigQuestGroup</c>'s Lab-authored shape.</summary>
	internal sealed class AdventureQuestGroupModel
	{
		/// <summary>Pool name, referenced by <see cref="AdventureNodeModel.QuestGroup"/>.</summary>
		internal string Name = string.Empty;

		/// <summary>Vanilla quest ids in this pool.</summary>
		internal List<string> Quests = new List<string>();
	}

	/// <summary>
	/// One Lab-authored quest definition in <c>adventure.json</c> -- adventure-creator.md Phase 7,
	/// 7a schema lock (2026-08-18/19). Combat only. Built into a real
	/// <c>MapQuestDefinition</c> by <c>AdventureQuestBuilder</c> and injected additively into
	/// <c>LuaMapQuestDefinitionLoader.LoadData</c>'s dictionary -- never claims an unported vanilla
	/// id. Mirrors <c>WolfRoad</c>'s real shape (verified against the decompiled source and the
	/// actual dumped Lua, not guessed): a fixed <c>canAbandonCombat = false</c>, a two-tier
	/// (simple/complex) reward keyed off <c>PartyStars() &gt;= config.starLimit.normal()</c> --
	/// the same difficulty split both real vanilla samples (<c>WolfRoad</c>/<c>VillagePeril</c>)
	/// use, kept rather than flattened away.
	/// </summary>
	internal sealed class AdventureQuestModel
	{
		/// <summary>New quest id. Additive-only -- must not collide with a vanilla id.</summary>
		internal string Id = string.Empty;

		/// <summary>Quest kind. 7a only builds <c>Combat</c>.</summary>
		internal string Kind = "Combat";

		/// <summary>Assigner type-filter tags (vanilla convention: upper-case, e.g. <c>COMBAT</c>).</summary>
		internal List<string> Tags = new List<string> { "COMBAT" };

		/// <summary>
		/// Real vanilla room name to fight in (e.g. <c>combat_wolfRoad</c>). Ignored when
		/// <see cref="LabEncounterId"/> is set -- that case always hosts on the generic empty
		/// arena template instead (Phase 7b).
		/// </summary>
		internal string Encounter = string.Empty;

		/// <summary>
		/// Optional Lab Encounter project id to substitute into this quest's fight (Phase 7b).
		/// When set, the fight hosts on the confirmed-empty <c>fighttesterempty</c> vanilla
		/// template (a real, valid asset-bundle name, unlike a Lab project's own folder id) and
		/// that project's own combatants/decorations replace it -- the same substitution
		/// mechanism vanilla-encounter-edit.md's campaign override already uses, referenced
		/// directly by id instead of by claiming a specific vanilla room name.
		/// </summary>
		internal string LabEncounterId = string.Empty;

		/// <summary>How far away this quest's node reveals early. Matches the <c>MapQuestDefinition</c> class default.</summary>
		internal float RevealDistance = 1f;

		/// <summary>
		/// Optional map-node visual prefab name from the <c>scenario</c> asset bundle (vanilla's
		/// <c>MapQuestDefinition.visual</c>). Not part of 7a's Lab-authoring schema (no Setup field
		/// sets this) -- used only by <see cref="VanillaQuestPorts"/> to reproduce a real vanilla
		/// quest's own node graphic (e.g. <c>WolfRoad</c>'s <c>"MidWolf"</c>) when Phase 7a-ii
		/// replaces that quest's <c>LuaMapQuestDefinitionLoader.LoadData</c> entry. Empty leaves
		/// <c>MapQuestDefinition.visual</c> unset, matching every existing Lab-authored quest's
		/// current (correct) behavior.
		/// </summary>
		internal string Visual = string.Empty;

		/// <summary>Reward tier (<c>low</c>/<c>mid</c>, matching <c>config.rewards.loot.&lt;tier&gt;()</c>) when the party did not clear <c>starLimit.normal</c>.</summary>
		internal string SimpleLootTier = "low";

		/// <summary>Reward tier (<c>low</c>/<c>mid</c>, matching <c>config.rewards.starXp.&lt;tier&gt;()</c>) for the simple case.</summary>
		internal string SimpleXpTier = "low";

		/// <summary>Existing vanilla <c>LootTables</c> id drawn for the simple case. Empty skips the item reward.</summary>
		internal string SimpleItemLootTableId = string.Empty;

		/// <summary>Loot tier for the complex (party cleared <c>starLimit.normal</c>) case.</summary>
		internal string ComplexLootTier = "mid";

		/// <summary>XP tier for the complex case.</summary>
		internal string ComplexXpTier = "mid";

		/// <summary>Loot table id for the complex case.</summary>
		internal string ComplexItemLootTableId = string.Empty;

		/// <summary>
		/// <c>Config</c> dotted key resolving to a <c>Func&lt;bool&gt;</c> coin-flip gate for whether
		/// the item reward actually rolls -- WolfRoad's own quantity-gate, not an unconditional draw.
		/// Note the underlying closure returns a real bool (Lua call sites do <c>and 1 or 0</c>
		/// themselves); resolve it with <c>AdventureQuestBuilder.ResolveBoolConfig</c>, not
		/// <c>ResolveIntConfig</c>, which throws against this key.
		/// </summary>
		internal string ItemChanceKey = "rewards.itemChance.mid";

		/// <summary><c>Config</c> dotted key resolving to a <c>Func&lt;int&gt;</c> darkness amount on leaving combat.</summary>
		internal string LeaveDarknessKey = "rewards.darkness.leave";
	}

	/// <summary>
	/// <c>adventure.json</c> — the Adventure Creator payload. schema v2 (Phase 5):
	/// optional authored node graph (positions + roads with optional curve knots + camera bounds)
	/// with <see cref="MapPrefab"/> kept as host art and optional
	/// <see cref="Background"/> PNG. Schema v1 files parse with
	/// <see cref="AuthoredMap"/> false and still play the reused vanilla prefab.
	/// </summary>
	/// <remarks>
	/// Hand-rolled regex parsing, not <c>SimpleJSON</c> -- matches
	/// <c>EncounterFileModel</c>'s convention so this stays compilable (and
	/// tested) in the Unity-free xUnit project, which links this file directly
	/// and has no game-assembly reference for <c>SimpleJSON</c>.
	/// </remarks>
	internal sealed class AdventureFileModel
	{
		/// <summary>File name inside each adventure folder.</summary>
		internal const string FileName = "adventure.json";

		/// <summary>Current payload schema version. v1 files load as reused-prefab projects; v2 adds authored-map fields.</summary>
		internal const int CurrentSchemaVersion = 2;

		/// <summary>Vanilla's own no-op quest (empty encounters, <c>shouldRun = false</c>). Create sheet default for <see cref="DefaultQuest"/>.</summary>
		internal const string RlDefaultQuest = "rlDefault";

		/// <summary>Payload schema version.</summary>
		internal int SchemaVersion = CurrentSchemaVersion;

		/// <summary>Vanilla map prefab used as host art (connection prefabs + default backdrop). On a v1 file this is also the node layout.</summary>
		internal string MapPrefab = AdventureMapPrefabRules.Forest;

		/// <summary>True when <see cref="Nodes"/> and <see cref="Roads"/> are the physical map, not a scan of <see cref="MapPrefab"/>.</summary>
		internal bool AuthoredMap;

		/// <summary>Authored camera-bounds min X. Unused when <see cref="AuthoredMap"/> is false.</summary>
		internal float MinX;

		/// <summary>Authored camera-bounds min Y. Unused when <see cref="AuthoredMap"/> is false.</summary>
		internal float MinY;

		/// <summary>Authored camera-bounds max X. Unused when <see cref="AuthoredMap"/> is false.</summary>
		internal float MaxX;

		/// <summary>Authored camera-bounds max Y. Unused when <see cref="AuthoredMap"/> is false.</summary>
		internal float MaxY;

		/// <summary>Project-relative PNG name for a custom map backdrop. Empty keeps the host prefab art.</summary>
		internal string Background = string.Empty;

		/// <summary>Atlas polaroid brief title (<c>ADVENTURE_BRIEF_&lt;id&gt;_TITLE</c>, read by <c>UIAdventureBrief.Show</c>). English source; other locales live in this project's own <c>localizations/&lt;suffix&gt;.txt</c> via <see cref="Localizations"/>. Distinct from <see cref="ProjectSession.DisplayName"/>, which is editor-only.</summary>
		internal string BriefTitle = string.Empty;

		/// <summary>Atlas polaroid brief description (<c>ADVENTURE_BRIEF_&lt;id&gt;_DESCRIPTION</c>). Same English/locale split as <see cref="BriefTitle"/>.</summary>
		internal string BriefDescription = string.Empty;

		/// <summary>
		/// Every locale's whole loc-key set for this adventure, keyed by suffix (see
		/// <see cref="LokrLab.LabLocFiles.AllSuffixes"/>). Not part of <c>adventure.json</c>'s own
		/// schema/parse-serialize -- populated by <see cref="LokrLab.LabLocFiles.LoadAll"/> when the
		/// project session opens and written back by <see cref="LokrLab.LabLocFiles.SaveAll"/> at
		/// each real Save, the same split <see cref="LokrAbilityLab.Editor.AbilityFileModel.Localizations"/>
		/// and <see cref="LokrLab.Encounter.EncounterFileModel.Localizations"/> use. Currently holds
		/// <c>ADVENTURE_BRIEF_&lt;id&gt;_TITLE</c>/<c>_DESCRIPTION</c> for every non-English locale.
		/// </summary>
		internal Dictionary<string, Dictionary<string, string>> Localizations = new Dictionary<string, Dictionary<string, string>>();

		/// <summary>Vanilla quest id used when a node's pool is empty after filtering. Required.</summary>
		internal string DefaultQuest = RlDefaultQuest;

		/// <summary>Named pool used when a node has no <see cref="AdventureNodeModel.QuestGroup"/>. Required, may be an empty named group.</summary>
		internal string DefaultQuestGroup = string.Empty;

		/// <summary>Named pool used for emergent interrupts. Required, may be an empty named group. Not exposed in Setup v1 -- <see cref="EmergentInterruptChance"/> stays 0.</summary>
		internal string DefaultEmergentQuestGroup = string.Empty;

		/// <summary>Always 0 in v1 (Adventure Creator Phase 1h/2 lock). Field kept for forward-compat with a later phase.</summary>
		internal float EmergentInterruptChance;

		/// <summary>Optional starting food baseline. A referenced quest's own <c>onReach</c> cinematic may override this (Phase 1e: <c>IntroForest</c>).</summary>
		internal int GuildFood;

		/// <summary>Optional starting loot baseline. Same override caveat as <see cref="GuildFood"/>.</summary>
		internal int GuildLoot;

		/// <summary>Optional starting item ids.</summary>
		internal List<string> Inventory = new List<string>();

		/// <summary>Named quest pools.</summary>
		internal List<AdventureQuestGroupModel> QuestGroups = new List<AdventureQuestGroupModel>();

		/// <summary>One row per physical node id — authored positions when <see cref="AuthoredMap"/>, else a scan of <see cref="MapPrefab"/>.</summary>
		internal List<AdventureNodeModel> Nodes = new List<AdventureNodeModel>();

		/// <summary>Roads between authored node ids, each with optional curve knots. Empty when <see cref="AuthoredMap"/> is false.</summary>
		internal List<AdventureRoadModel> Roads = new List<AdventureRoadModel>();

		/// <summary>Lab-authored quest definitions (Phase 7). Empty in every pre-Phase-7 project.</summary>
		internal List<AdventureQuestModel> Quests = new List<AdventureQuestModel>();

		/// <summary>Node count, for Setup summary text.</summary>
		internal int NodeCount => Nodes != null ? Nodes.Count : 0;

		/// <summary>Quest group count, for Setup summary text.</summary>
		internal int QuestGroupCount => QuestGroups != null ? QuestGroups.Count : 0;

		/// <summary>Lab-authored quest count, for Setup summary text.</summary>
		internal int QuestCount => Quests != null ? Quests.Count : 0;

		/// <summary>
		/// Adds a blank row for every id in <paramref name="discoveredNodeIds"/> not already
		/// present. Never removes or edits an existing row -- Phase 2's "no delete in v1" lock.
		/// Returns how many new rows were added.
		/// </summary>
		internal int MergeDiscoveredNodes(IEnumerable<string> discoveredNodeIds)
		{
			if (discoveredNodeIds == null)
			{
				return 0;
			}

			if (Nodes == null)
			{
				Nodes = new List<AdventureNodeModel>();
			}

			HashSet<string> existing = new HashSet<string>(StringComparer.Ordinal);
			foreach (AdventureNodeModel node in Nodes)
			{
				if (node != null && !string.IsNullOrEmpty(node.NodeId))
				{
					existing.Add(node.NodeId);
				}
			}

			int added = 0;
			foreach (string nodeId in discoveredNodeIds)
			{
				if (string.IsNullOrWhiteSpace(nodeId) || existing.Contains(nodeId))
				{
					continue;
				}

				Nodes.Add(new AdventureNodeModel { NodeId = nodeId });
				existing.Add(nodeId);
				added++;
			}

			return added;
		}

		/// <summary>A brand-new payload: authored map with <c>start</c> and <c>boss</c> linked by one road. Host art defaults to forest.</summary>
		internal static AdventureFileModel CreateEmpty()
		{
			AdventureFileModel file = new AdventureFileModel
			{
				SchemaVersion = CurrentSchemaVersion,
				MapPrefab = AdventureMapPrefabRules.Forest,
				AuthoredMap = true,
				MinX = AdventureMapRules.DefaultMinX,
				MinY = AdventureMapRules.DefaultMinY,
				MaxX = AdventureMapRules.DefaultMaxX,
				MaxY = AdventureMapRules.DefaultMaxY,
				DefaultQuest = RlDefaultQuest,
				DefaultQuestGroup = string.Empty,
				DefaultEmergentQuestGroup = string.Empty,
				EmergentInterruptChance = 0f,
				GuildFood = 0,
				GuildLoot = 0,
				Inventory = new List<string>(),
				QuestGroups = new List<AdventureQuestGroupModel>(),
				Nodes = new List<AdventureNodeModel>
				{
					new AdventureNodeModel { NodeId = AdventureMapRules.StartNodeId, X = 0f, Y = 0f },
					new AdventureNodeModel { NodeId = AdventureMapRules.BossNodeId, X = AdventureMapRules.DefaultBossX, Y = 0f }
				},
				Roads = new List<AdventureRoadModel>
				{
					new AdventureRoadModel { From = AdventureMapRules.StartNodeId, To = AdventureMapRules.BossNodeId }
				}
			};
			return file;
		}

		/// <summary>Loads <c>adventure.json</c> from a folder, or an empty payload when the file is missing or unreadable.</summary>
		internal static AdventureFileModel LoadOrEmpty(string folder)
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
				if (TryParse(File.ReadAllText(path), out AdventureFileModel parsed, out string _))
				{
					return parsed;
				}
			}
			catch (IOException)
			{
			}

			return CreateEmpty();
		}

		/// <summary>Parses <c>adventure.json</c> text. Malformed rows are skipped, not fatal; empty text yields defaults.</summary>
		internal static bool TryParse(string json, out AdventureFileModel model, out string error)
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

				model.MapPrefab = AdventureMapPrefabRules.Normalize(ParseString(json, MapPrefabPattern, AdventureMapPrefabRules.Forest));
				model.AuthoredMap = ParseBool(json, AuthoredMapPattern, false);
			model.Background = ParseString(json, BackgroundPattern, string.Empty);
			model.BriefTitle = ParseString(json, BriefTitlePattern, string.Empty);
			model.BriefDescription = ParseString(json, BriefDescriptionPattern, string.Empty);
			ParseBounds(json, model);
				model.DefaultQuest = NonEmptyOr(ParseString(json, DefaultQuestPattern, RlDefaultQuest), RlDefaultQuest);
				model.DefaultQuestGroup = ParseString(json, DefaultQuestGroupPattern, string.Empty);
				model.DefaultEmergentQuestGroup = ParseString(json, DefaultEmergentQuestGroupPattern, string.Empty);
				model.EmergentInterruptChance = 0f;
				model.GuildFood = ParseInt(json, GuildFoodPattern, 0);
				model.GuildLoot = ParseInt(json, GuildLootPattern, 0);
				model.Inventory = ParseStringArray(json, InventoryArrayPattern);
				model.QuestGroups = new List<AdventureQuestGroupModel>();
				if (!TryParseObjectArray(json, QuestGroupsArrayPattern, ParseQuestGroup, model.QuestGroups, "questGroups", out error))
				{
					return false;
				}

				model.Nodes = new List<AdventureNodeModel>();
				if (!TryParseObjectArray(json, NodesArrayPattern, ParseNode, model.Nodes, "nodes", out error))
				{
					return false;
				}

				model.Roads = new List<AdventureRoadModel>();
				if (!TryParseObjectArray(json, RoadsArrayPattern, ParseRoad, model.Roads, "roads", out error))
				{
					return false;
				}

				model.Quests = new List<AdventureQuestModel>();
				if (!TryParseObjectArray(json, LabQuestsArrayPattern, ParseQuest, model.Quests, "labQuests", out error))
				{
					return false;
				}

				if (model.AuthoredMap)
				{
					AdventureMapRules.ApplyDefaultBoundsIfUnset(model);
				}
			}
			catch (Exception ex)
			{
				error = "Could not parse adventure.json: " + ex.Message;
				return false;
			}

			return true;
		}

		/// <summary>Serializes to <c>adventure.json</c> text.</summary>
		internal string ToJson()
		{
			StringBuilder json = new StringBuilder();
			json.Append("{\n");
			json.Append("  \"schemaVersion\": ").Append(CurrentSchemaVersion).Append(",\n");
			json.Append("  \"mapPrefab\": \"").Append(TextEscaping.JsonEscape(AdventureMapPrefabRules.Normalize(MapPrefab))).Append("\",\n");
			json.Append("  \"authoredMap\": ").Append(AuthoredMap ? "true" : "false").Append(",\n");
			json.Append("  \"background\": \"").Append(TextEscaping.JsonEscape(Background ?? string.Empty)).Append("\",\n");
			json.Append("  \"briefTitle\": \"").Append(TextEscaping.JsonEscape(BriefTitle ?? string.Empty)).Append("\",\n");
			json.Append("  \"briefDescription\": \"").Append(TextEscaping.JsonEscape(BriefDescription ?? string.Empty)).Append("\",\n");
			json.Append("  \"bounds\": { \"minX\": ").Append(WriteFloat(MinX))
				.Append(", \"minY\": ").Append(WriteFloat(MinY))
				.Append(", \"maxX\": ").Append(WriteFloat(MaxX))
				.Append(", \"maxY\": ").Append(WriteFloat(MaxY)).Append(" },\n");
			json.Append("  \"defaultQuest\": \"").Append(TextEscaping.JsonEscape(NonEmptyOr(DefaultQuest, RlDefaultQuest))).Append("\",\n");
			json.Append("  \"defaultQuestGroup\": \"").Append(TextEscaping.JsonEscape(DefaultQuestGroup ?? string.Empty)).Append("\",\n");
			json.Append("  \"defaultEmergentQuestGroup\": \"").Append(TextEscaping.JsonEscape(DefaultEmergentQuestGroup ?? string.Empty)).Append("\",\n");
			json.Append("  \"emergentInterruptChance\": 0,\n");
			json.Append("  \"guild\": { \"food\": ").Append(GuildFood).Append(", \"loot\": ").Append(GuildLoot).Append(" },\n");
			json.Append("  \"inventory\": ").Append(WriteStringList(Inventory)).Append(",\n");
			json.Append("  \"questGroups\": [");
			WriteQuestGroups(json);
			json.Append("],\n");
			json.Append("  \"nodes\": [");
			WriteNodes(json);
			json.Append("],\n");
			json.Append("  \"roads\": [");
			WriteRoads(json);
			json.Append("],\n");
			json.Append("  \"labQuests\": [");
			WriteQuests(json);
			json.Append("]\n");
			json.Append("}");
			return json.ToString();
		}

		/// <summary>Writes <c>adventure.json</c> to the given folder. False on write failure.</summary>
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
		private static readonly Regex MapPrefabPattern = new Regex("\"mapPrefab\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex AuthoredMapPattern = new Regex("\"authoredMap\"\\s*:\\s*(true|false)");
		private static readonly Regex BackgroundPattern = new Regex("\"background\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex BriefTitlePattern = new Regex("\"briefTitle\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex BriefDescriptionPattern = new Regex("\"briefDescription\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex BoundsObjectPattern = new Regex("\"bounds\"\\s*:\\s*\\{");
		private static readonly Regex RoadsArrayPattern = new Regex("\"roads\"\\s*:\\s*\\[");
		private static readonly Regex PointsArrayPattern = new Regex("\"points\"\\s*:\\s*\\[");
		private static readonly Regex ObjectNumberPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
		private static readonly Regex DefaultQuestPattern = new Regex("\"defaultQuest\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex DefaultQuestGroupPattern = new Regex("\"defaultQuestGroup\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex DefaultEmergentQuestGroupPattern = new Regex("\"defaultEmergentQuestGroup\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex GuildFoodPattern = new Regex("\"food\"\\s*:\\s*(-?\\d+)");
		private static readonly Regex GuildLootPattern = new Regex("\"loot\"\\s*:\\s*(-?\\d+)");
		private static readonly Regex InventoryArrayPattern = new Regex("\"inventory\"\\s*:\\s*\\[");
		private static readonly Regex QuestGroupsArrayPattern = new Regex("\"questGroups\"\\s*:\\s*\\[");
		private static readonly Regex NodesArrayPattern = new Regex("\"nodes\"\\s*:\\s*\\[");
		private static readonly Regex QuestsArrayPattern = new Regex("\"quests\"\\s*:\\s*\\[");
		private static readonly Regex LabQuestsArrayPattern = new Regex("\"labQuests\"\\s*:\\s*\\[");
		private static readonly Regex TagsArrayPattern = new Regex("\"tags\"\\s*:\\s*\\[");
		private static readonly Regex RewardsObjectPattern = new Regex("\"rewards\"\\s*:\\s*\\{");
		private static readonly Regex ObjectStringPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex StringArrayItemPattern = new Regex("\"((?:\\\\.|[^\"\\\\])*)\"");

		private static AdventureNodeModel ParseNode(string block)
		{
			string nodeId = string.Empty;
			string questGroup = string.Empty;
			string forcedQuest = string.Empty;
			string kind = AdventureNodeKindRules.None;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "nodeId")
				{
					nodeId = value;
				}
				else if (key == "questGroup")
				{
					questGroup = value;
				}
				else if (key == "forcedQuest")
				{
					forcedQuest = value;
				}
				else if (key == "kind")
				{
					kind = value;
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

			return new AdventureNodeModel
			{
				NodeId = nodeId.Trim(),
				X = x,
				Y = y,
				QuestGroup = questGroup,
				ForcedQuest = forcedQuest,
				Quests = ParseStringArray(block, QuestsArrayPattern),
				Kind = AdventureNodeKindRules.Normalize(kind)
			};
		}

		private static AdventureRoadModel ParseRoad(string block)
		{
			string from = string.Empty;
			string to = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "from")
				{
					from = value;
				}
				else if (key == "to")
				{
					to = value;
				}
			}

			if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
			{
				return null;
			}

			return new AdventureRoadModel
			{
				From = from.Trim(),
				To = to.Trim(),
				Points = ParseRoadPoints(block)
			};
		}

		private static List<AdventureRoadPoint> ParseRoadPoints(string block)
		{
			List<AdventureRoadPoint> points = new List<AdventureRoadPoint>();
			Match array = PointsArrayPattern.Match(block);
			if (!array.Success)
			{
				return points;
			}

			int start = block.IndexOf('[', array.Index);
			int end = FindMatchingBracket(block, start);
			if (start < 0 || end < 0)
			{
				return points;
			}

			foreach (string item in SplitTopObjects(block.Substring(start + 1, end - start - 1)))
			{
				float x = 0f;
				float y = 0f;
				bool hasX = false;
				bool hasY = false;
				foreach (Match match in ObjectNumberPattern.Matches(item))
				{
					string key = match.Groups[1].Value;
					float value = ParseFloatValue(match.Groups[2].Value, 0f);
					if (key == "x")
					{
						x = value;
						hasX = true;
					}
					else if (key == "y")
					{
						y = value;
						hasY = true;
					}
				}

				if (hasX || hasY)
				{
					points.Add(new AdventureRoadPoint { X = x, Y = y });
				}
			}

			return points;
		}

		private static AdventureQuestGroupModel ParseQuestGroup(string block)
		{
			string name = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				if (match.Groups[1].Value == "name")
				{
					name = Unescape(match.Groups[2].Value);
					break;
				}
			}

			if (string.IsNullOrWhiteSpace(name))
			{
				return null;
			}

			return new AdventureQuestGroupModel
			{
				Name = name.Trim(),
				Quests = ParseStringArray(block, QuestsArrayPattern)
			};
		}

		private static AdventureQuestModel ParseQuest(string block)
		{
			string id = string.Empty;
			string kind = "Combat";
			string encounter = string.Empty;
			string labEncounterId = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					id = value;
				}
				else if (key == "kind")
				{
					kind = value;
				}
				else if (key == "encounter")
				{
					encounter = value;
				}
				else if (key == "labEncounterId")
				{
					labEncounterId = value;
				}
			}

			if (string.IsNullOrWhiteSpace(id))
			{
				return null;
			}

			float revealDistance = 1f;
			foreach (Match match in ObjectNumberPattern.Matches(block))
			{
				if (match.Groups[1].Value == "revealDistance")
				{
					revealDistance = ParseFloatValue(match.Groups[2].Value, 1f);
				}
			}

			AdventureQuestModel model = new AdventureQuestModel
			{
				Id = id.Trim(),
				Kind = string.IsNullOrWhiteSpace(kind) ? "Combat" : kind.Trim(),
				Tags = ParseStringArray(block, TagsArrayPattern),
				Encounter = encounter,
				LabEncounterId = labEncounterId,
				RevealDistance = revealDistance
			};
			if (model.Tags.Count == 0)
			{
				model.Tags.Add("COMBAT");
			}

			string rewards = ExtractObjectBody(block, RewardsObjectPattern);
			if (rewards != null)
			{
				model.SimpleLootTier = ReadString(rewards, "simpleLootTier", "low");
				model.SimpleXpTier = ReadString(rewards, "simpleXpTier", "low");
				model.SimpleItemLootTableId = ReadString(rewards, "simpleItemLootTableId", string.Empty);
				model.ComplexLootTier = ReadString(rewards, "complexLootTier", "mid");
				model.ComplexXpTier = ReadString(rewards, "complexXpTier", "mid");
				model.ComplexItemLootTableId = ReadString(rewards, "complexItemLootTableId", string.Empty);
				model.ItemChanceKey = ReadString(rewards, "itemChanceKey", "rewards.itemChance.mid");
				model.LeaveDarknessKey = ReadString(rewards, "leaveDarknessKey", "rewards.darkness.leave");
			}

			return model;
		}

		private static string ReadString(string block, string key, string fallback)
		{
			Match match = new Regex("\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"").Match(block);
			return match.Success ? Unescape(match.Groups[1].Value) : fallback;
		}

		/// <summary>Body text of the first <c>"key": { ... }</c> object matching <paramref name="keyPattern"/>, or null when absent.</summary>
		private static string ExtractObjectBody(string block, Regex keyPattern)
		{
			Match keyMatch = keyPattern.Match(block);
			if (!keyMatch.Success)
			{
				return null;
			}

			int start = block.IndexOf('{', keyMatch.Index);
			int end = FindMatchingBracket(block, start);
			if (start < 0 || end < 0)
			{
				return null;
			}

			return block.Substring(start + 1, end - start - 1);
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
				error = "adventure.json " + name + " array is malformed.";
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

		private static float ParseFloat(string json, Regex pattern, float fallback)
		{
			Match match = pattern.Match(json);
			return match.Success ? ParseFloatValue(match.Groups[1].Value, fallback) : fallback;
		}

		private static bool ParseBool(string json, Regex pattern, bool fallback)
		{
			Match match = pattern.Match(json);
			if (!match.Success)
			{
				return fallback;
			}

			return string.Equals(match.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
		}

		private static void ParseBounds(string json, AdventureFileModel model)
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

		private static float ParseFloatValue(string text, float fallback)
		{
			return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
				? value
				: fallback;
		}

		private static string WriteFloat(float value)
		{
			return value.ToString("0.###", CultureInfo.InvariantCulture);
		}

		private void WriteQuestGroups(StringBuilder json)
		{
			if (QuestGroups == null || QuestGroups.Count == 0)
			{
				return;
			}

			bool first = true;
			for (int i = 0; i < QuestGroups.Count; i++)
			{
				AdventureQuestGroupModel group = QuestGroups[i];
				if (group == null || string.IsNullOrWhiteSpace(group.Name))
				{
					continue;
				}

				if (!first)
				{
					json.Append(",");
				}

				first = false;
				json.Append("\n    { \"name\": \"").Append(TextEscaping.JsonEscape(group.Name))
					.Append("\", \"quests\": ").Append(WriteStringList(group.Quests)).Append(" }");
			}

			json.Append("\n  ");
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
				AdventureNodeModel node = Nodes[i];
				if (node == null || string.IsNullOrWhiteSpace(node.NodeId))
				{
					continue;
				}

				if (!first)
				{
					json.Append(",");
				}

				first = false;
				json.Append("\n    { \"nodeId\": \"").Append(TextEscaping.JsonEscape(node.NodeId)).Append("\"");
				if (AuthoredMap || node.X != 0f || node.Y != 0f)
				{
					json.Append(", \"x\": ").Append(WriteFloat(node.X)).Append(", \"y\": ").Append(WriteFloat(node.Y));
				}

				if (!string.IsNullOrEmpty(node.QuestGroup))
				{
					json.Append(", \"questGroup\": \"").Append(TextEscaping.JsonEscape(node.QuestGroup)).Append("\"");
				}

				if (!string.IsNullOrEmpty(node.ForcedQuest))
				{
					json.Append(", \"forcedQuest\": \"").Append(TextEscaping.JsonEscape(node.ForcedQuest)).Append("\"");
				}

				if (node.Quests != null && node.Quests.Count > 0)
				{
					json.Append(", \"quests\": ").Append(WriteStringList(node.Quests));
				}

				if (!string.IsNullOrEmpty(node.Kind))
				{
					json.Append(", \"kind\": \"").Append(TextEscaping.JsonEscape(node.Kind)).Append("\"");
				}

				json.Append(" }");
			}

			json.Append("\n  ");
		}

		private void WriteRoads(StringBuilder json)
		{
			if (Roads == null || Roads.Count == 0)
			{
				return;
			}

			bool first = true;
			for (int i = 0; i < Roads.Count; i++)
			{
				AdventureRoadModel road = Roads[i];
				if (road == null || string.IsNullOrWhiteSpace(road.From) || string.IsNullOrWhiteSpace(road.To))
				{
					continue;
				}

				if (!first)
				{
					json.Append(",");
				}

				first = false;
				json.Append("\n    { \"from\": \"").Append(TextEscaping.JsonEscape(road.From))
					.Append("\", \"to\": \"").Append(TextEscaping.JsonEscape(road.To)).Append("\"");
				if (road.Points != null && road.Points.Count > 0)
				{
					json.Append(", \"points\": [");
					bool firstPoint = true;
					for (int p = 0; p < road.Points.Count; p++)
					{
						AdventureRoadPoint point = road.Points[p];
						if (point == null)
						{
							continue;
						}

						if (!firstPoint)
						{
							json.Append(", ");
						}

						firstPoint = false;
						json.Append("{ \"x\": ").Append(WriteFloat(point.X))
							.Append(", \"y\": ").Append(WriteFloat(point.Y)).Append(" }");
					}

					json.Append("]");
				}

				json.Append(" }");
			}

			json.Append("\n  ");
		}

		private void WriteQuests(StringBuilder json)
		{
			if (Quests == null || Quests.Count == 0)
			{
				return;
			}

			bool first = true;
			for (int i = 0; i < Quests.Count; i++)
			{
				AdventureQuestModel quest = Quests[i];
				if (quest == null || string.IsNullOrWhiteSpace(quest.Id))
				{
					continue;
				}

				if (!first)
				{
					json.Append(",");
				}

				first = false;
				json.Append("\n    { \"id\": \"").Append(TextEscaping.JsonEscape(quest.Id)).Append("\"")
					.Append(", \"kind\": \"").Append(TextEscaping.JsonEscape(string.IsNullOrWhiteSpace(quest.Kind) ? "Combat" : quest.Kind)).Append("\"")
					.Append(", \"tags\": ").Append(WriteStringList(quest.Tags))
					.Append(", \"encounter\": \"").Append(TextEscaping.JsonEscape(quest.Encounter ?? string.Empty)).Append("\"")
					.Append(", \"labEncounterId\": \"").Append(TextEscaping.JsonEscape(quest.LabEncounterId ?? string.Empty)).Append("\"")
					.Append(", \"revealDistance\": ").Append(WriteFloat(quest.RevealDistance))
					.Append(", \"rewards\": { ")
					.Append("\"simpleLootTier\": \"").Append(TextEscaping.JsonEscape(quest.SimpleLootTier ?? "low")).Append("\", ")
					.Append("\"simpleXpTier\": \"").Append(TextEscaping.JsonEscape(quest.SimpleXpTier ?? "low")).Append("\", ")
					.Append("\"simpleItemLootTableId\": \"").Append(TextEscaping.JsonEscape(quest.SimpleItemLootTableId ?? string.Empty)).Append("\", ")
					.Append("\"complexLootTier\": \"").Append(TextEscaping.JsonEscape(quest.ComplexLootTier ?? "mid")).Append("\", ")
					.Append("\"complexXpTier\": \"").Append(TextEscaping.JsonEscape(quest.ComplexXpTier ?? "mid")).Append("\", ")
					.Append("\"complexItemLootTableId\": \"").Append(TextEscaping.JsonEscape(quest.ComplexItemLootTableId ?? string.Empty)).Append("\", ")
					.Append("\"itemChanceKey\": \"").Append(TextEscaping.JsonEscape(quest.ItemChanceKey ?? "rewards.itemChance.mid")).Append("\", ")
					.Append("\"leaveDarknessKey\": \"").Append(TextEscaping.JsonEscape(quest.LeaveDarknessKey ?? "rewards.darkness.leave")).Append("\"")
					.Append(" } }");
			}

			json.Append("\n  ");
		}

		private static string WriteStringList(List<string> values)
		{
			StringBuilder list = new StringBuilder();
			list.Append("[");
			if (values != null)
			{
				bool first = true;
				for (int i = 0; i < values.Count; i++)
				{
					if (string.IsNullOrEmpty(values[i]))
					{
						continue;
					}

					if (!first)
					{
						list.Append(", ");
					}

					first = false;
					list.Append("\"").Append(TextEscaping.JsonEscape(values[i])).Append("\"");
				}
			}

			list.Append("]");
			return list.ToString();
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
