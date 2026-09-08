using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LokrModAPI.Serialization;

namespace LokrLab.Encounter
{
	/// <summary>One combatant row in <c>encounter.json</c>.</summary>
	internal sealed class EncounterCombatantModel
	{
		/// <summary>Unique legal slug inside this encounter.</summary>
		internal string Id = string.Empty;

		/// <summary><c>GoodSide</c> or <c>BadSide</c>.</summary>
		internal string Side = EncounterFileModel.GoodSide;

		/// <summary><c>character</c> or <c>unit</c>.</summary>
		internal string Source = EncounterFileModel.SourceUnit;

		/// <summary>Character folder id when <see cref="Source"/> is <c>character</c>.</summary>
		internal string ProjectId = string.Empty;

		/// <summary>Vanilla or loaded unit id when <see cref="Source"/> is <c>unit</c>.</summary>
		internal string UnitId = string.Empty;

		/// <summary>1-based hero rank. Default 1. Character / hero ranks only.</summary>
		internal int Level = 1;

		/// <summary>Optional board column. Null means Play uses the center-offset heuristic.</summary>
		internal int? Col;

		/// <summary>Optional board row. Null means Play uses the center-offset heuristic.</summary>
		internal int? Row;

		/// <summary>Facing. Default false.</summary>
		internal bool Flipped;

		/// <summary>Exploration wake-together group. BadSide only. Empty means solo (keyed by <see cref="Id"/>).</summary>
		internal string Pocket = string.Empty;

		/// <summary>Per-unit aggro radius override. BadSide only. Null falls back to the file default.</summary>
		internal int? AggroRadius;

		/// <summary>Painted trigger region id this unit wakes on. BadSide only. Wins over <see cref="AggroRadius"/> when set and the region has cells.</summary>
		internal string TriggerId = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>cinematicId</c> value, if any. Raw string, not parsed -- reapplied via <c>ConfigureCinematicIds</c> at spawn time so room Lua can find this unit by id.</summary>
		internal string CinematicId = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>cinematicIds</c> value, if any -- raw pipe-separated string, matching vanilla's own storage.</summary>
		internal string CinematicIds = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>forcedStates</c> value, if any -- raw pipe-separated unit-state names (e.g. "STUNNED|HIDDEN"), reapplied via <c>Unit.states.Enable</c> at spawn time. <c>source="unit"</c> only -- vanilla's own <c>CreateUnit</c> reads this, <c>InitializeMetaGameUnit</c> (heroes) never does.</summary>
		internal string ForcedStates = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>initiativeModifierCircumstance</c> value, if any. Null means vanilla's own default (0). Reapplied via <c>Unit.stats.SetStatValue</c> for both heroes and enemies, matching vanilla.</summary>
		internal float? InitiativeModifierCircumstance;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>isLegendSpawn</c> value. <c>source="spawn"</c> hero slots only -- vanilla moves the flagged slot to the front of the list before assigning party units (<c>EncounterDefinition.InitializeMetaGameUnits</c>).</summary>
		internal bool IsLegendSpawn;

		/// <summary>Id of the <see cref="EncounterVariantModel"/> this row belongs to, or empty when ungrouped (always spawn). Encounter Creator Phase 25.</summary>
		internal string VariantId = string.Empty;

		/// <summary>v19 <c>variantGroupId</c> read for migration onto <see cref="VariantId"/>. Not written.</summary>
		internal string VariantGroupId = string.Empty;

		/// <summary>
		/// Per-unit spawn rules walked before the assigned variant's rules. Empty falls through to
		/// the variant. Schema v22.
		/// </summary>
		internal List<EncounterSpawnRule> Rules = new List<EncounterSpawnRule>();
	}

	/// <summary>One sparse painted trigger-region hex in <c>encounter.json</c>.</summary>
	internal sealed class EncounterHexTrigger
	{
		/// <summary>Board column.</summary>
		internal int Col;

		/// <summary>Board row.</summary>
		internal int Row;

		/// <summary>Trigger id this hex belongs to.</summary>
		internal string TriggerId = string.Empty;
	}

	/// <summary>One first-class exploration pocket in the Encounter Node Tree. Schema v25.</summary>
	internal sealed class EncounterPocketModel
	{
		/// <summary>Stable id. Combatants' <c>Pocket</c> and triggers' <c>PocketKey</c> reference this.</summary>
		internal string Id = string.Empty;

		/// <summary>Lab music cue played when this pocket wakes (aggro, trigger hex, or a hit on a parked member). Empty means no music change on wake.</summary>
		internal string Music = string.Empty;

		/// <summary>Cinematic played when this pocket wakes. Empty means no cinematic on wake.</summary>
		internal string Cinematic = string.Empty;
	}

	/// <summary>One trigger in the Encounter Node Tree catalog.</summary>
	internal sealed class EncounterTriggerModel
	{
		/// <summary>Stable id. Referenced by painted cells and by combatants' <c>TriggerId</c>.</summary>
		internal string Id = string.Empty;

		/// <summary>Pocket this trigger wakes as a whole when entered. Empty means it wakes no pocket by itself — only combatants that individually set this trigger.</summary>
		internal string PocketKey = string.Empty;

		/// <summary>Lab music cue leftover from schema v24. Parsed on load, copied onto the pocket, then cleared. Not authored on triggers.</summary>
		internal string Music = string.Empty;

		/// <summary>Cinematic leftover from schema v24. Parsed on load, copied onto the pocket, then cleared. Not authored on triggers.</summary>
		internal string Cinematic = string.Empty;
	}

	/// <summary>One sparse walkability override in <c>encounter.json</c>.</summary>
	internal sealed class EncounterHexOverride
	{
		/// <summary>Board column.</summary>
		internal int Col;

		/// <summary>Board row.</summary>
		internal int Row;

		/// <summary>Authored passable flag. Overrides the template cell.</summary>
		internal bool Walkable;
	}

	/// <summary>One sparse floor-tile override in <c>encounter.json</c>.</summary>
	internal sealed class EncounterHexTile
	{
		/// <summary>Board column.</summary>
		internal int Col;

		/// <summary>Board row.</summary>
		internal int Row;

		/// <summary>Vanilla <c>HexaTile.terrainId</c> cloned onto the template Tilemap.</summary>
		internal int TerrainId;

		/// <summary>Source-stage prefab when this stamp is not from the host template.</summary>
		internal string Template = string.Empty;
	}

	/// <summary>One terrain in the Encounter Node Tree catalog.</summary>
	internal sealed class EncounterTerrainModel
	{
		/// <summary>Vanilla or minted <c>HexaTile.terrainId</c>.</summary>
		internal int TerrainId;

		/// <summary>Display name from TerrainData, or the custom label.</summary>
		internal string Name = string.Empty;

		/// <summary><c>template</c>, <c>import</c>, or <c>custom</c>.</summary>
		internal string Source = EncounterFileModel.TerrainSourceTemplate;

		/// <summary>templates prefab that owns the TerrainData. Empty for custom.</summary>
		internal string Template = string.Empty;
	}

	/// <summary>Authored Play camera AABB and zoom lock in <c>encounter.json</c>.</summary>
	internal sealed class EncounterCameraModel
	{
		/// <summary>World-space left edge.</summary>
		internal float MinX;

		/// <summary>World-space bottom edge.</summary>
		internal float MinY;

		/// <summary>World-space right edge.</summary>
		internal float MaxX;

		/// <summary>World-space top edge.</summary>
		internal float MaxY;

		/// <summary>When true, Play refuses wheel zoom.</summary>
		internal bool LockZoom = true;

		/// <summary>Optional fixed ortho. Null means fit the rect to the Play hole.</summary>
		internal float? OrthoSize;
	}

	/// <summary>One placed scenario deco in <c>encounter.json</c>.</summary>
	internal sealed class EncounterPropModel
	{
		/// <summary>Unique legal slug inside this encounter.</summary>
		internal string Id = string.Empty;

		/// <summary>Lowercase <c>scenario</c> prefab name passed to LoadAsset.</summary>
		internal string PrefabName = string.Empty;

		/// <summary>When true, place snaps to a hex center. Missing key loads as true.</summary>
		internal bool Snap = true;

		/// <summary>Optional board column. Null means the prop is listed but not on the board.</summary>
		internal int? Col;

		/// <summary>Optional board row. Null means the prop is listed but not on the board.</summary>
		internal int? Row;

		/// <summary>World X when <see cref="Snap"/> is false. Null until free-placed.</summary>
		internal float? X;

		/// <summary>World Y when <see cref="Snap"/> is false. Null until free-placed.</summary>
		internal float? Y;

		/// <summary>Facing. Default false.</summary>
		internal bool Flipped;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>cinematicId</c> value, if any. Raw string, not parsed -- reapplied via <c>ConfigureCinematicIds</c> at spawn time so room Lua can find this prop by id.</summary>
		internal string CinematicId = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>cinematicIds</c> value, if any -- raw pipe-separated string, matching vanilla's own storage.</summary>
		internal string CinematicIds = string.Empty;

		/// <summary>X-axis Euler rotation in degrees, from a vanilla <c>TemplateObjectDataChild.rotation</c> import. Zero (unwritten) for props authored directly in the Lab or imported as a top-level <c>TemplateObjectData</c>, since neither carries a rotation field.</summary>
		internal float RotX;

		/// <summary>Y-axis Euler rotation in degrees. See <see cref="RotX"/>.</summary>
		internal float RotY;

		/// <summary>Z-axis Euler rotation in degrees -- the only axis likely to matter for 2D sprite art, but all three are captured for fidelity since vanilla's own <c>EncounterEntitiesGenerator.InstantiateObject</c> applies the full Vector3 via <c>localEulerAngles</c>.</summary>
		internal float RotZ;
	}

	/// <summary>One decorative (non-combat) unit in <c>encounter.json</c>.</summary>
	/// <remarks>
	/// Spawns with the same rig/animations as a real combatant (via <c>SandboxRoster.SpawnAt</c>),
	/// but flagged <c>NON_TARGETABLE</c> / <c>NOT_IN_INITIATIVE_BAR</c> / <c>IS_CINEMATIC</c> and
	/// <c>UnitGroup.CinematicSide</c>, mirroring vanilla's own <c>EncounterDefinition.CreateUnit</c>
	/// for <c>spawnDataCinematicUnits</c> entries -- ambient NPCs (villagers, farmers) that stand
	/// on the board but never join the fight. Distinct from <see cref="EncounterPropModel"/> (a
	/// static mesh with no rig) and from <see cref="EncounterCombatantModel"/> (joins initiative,
	/// counted for win/loss).
	/// </remarks>
	internal sealed class EncounterDecorationModel
	{
		/// <summary>Unique legal slug inside this encounter.</summary>
		internal string Id = string.Empty;

		/// <summary>Vanilla or loaded unit id. Empty means the row is listed but does not spawn.</summary>
		internal string UnitId = string.Empty;

		/// <summary>Optional board column. Null means the row is listed but not on the board.</summary>
		internal int? Col;

		/// <summary>Optional board row. Null means the row is listed but not on the board.</summary>
		internal int? Row;

		/// <summary>Facing. Default false.</summary>
		internal bool Flipped;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>cinematicId</c> value, if any. Raw string, not parsed -- reapplied via <c>ConfigureCinematicIds</c> at spawn time so room Lua can find this decoration by id.</summary>
		internal string CinematicId = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>cinematicIds</c> value, if any -- raw pipe-separated string, matching vanilla's own storage.</summary>
		internal string CinematicIds = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>forcedStates</c> value, if any -- raw pipe-separated unit-state names, reapplied via <c>Unit.states.Enable</c> at spawn time. Decorations go through vanilla's own <c>CreateUnit</c> the same as enemies, so this applies here too.</summary>
		internal string ForcedStates = string.Empty;

		/// <summary>Vanilla <c>LevelPieceConfig</c> <c>initiativeModifierCircumstance</c> value, if any. Null means vanilla's own default (0).</summary>
		internal float? InitiativeModifierCircumstance;

		/// <summary>Id of the <see cref="EncounterVariantModel"/> this row belongs to, or empty when ungrouped (always spawn). Encounter Creator Phase 25.</summary>
		internal string VariantId = string.Empty;

		/// <summary>v19 <c>variantGroupId</c> read for migration onto <see cref="VariantId"/>. Not written.</summary>
		internal string VariantGroupId = string.Empty;
	}

	/// <summary>
	/// One named spawn-rule variant in <c>encounter.json</c> (Encounter Creator Phase 25). Empty
	/// rules mean the assigned units always spawn (a named view group). Schema v22 stores
	/// <see cref="Rules"/>; leftover v21 flat chance / weight / quest / darkness / not-in-quest
	/// keys migrate on load. Spawn walks each unit's rules, then this list; the first rule that
	/// grants wins.
	/// </summary>
	internal sealed class EncounterVariantModel
	{
		/// <summary>Unique legal slug inside this encounter.</summary>
		internal string Id = string.Empty;

		/// <summary>Inspector / tree label. Defaults to <see cref="Id"/>.</summary>
		internal string Name = string.Empty;

		/// <summary>Ordered spawn rules for this variant. Empty means always spawn (after unit rules).</summary>
		internal List<EncounterSpawnRule> Rules = new List<EncounterSpawnRule>();

		/// <summary>Leftover v21 <c>chance</c>. Load migrates into <see cref="Rules"/>; ToJson does not write this key.</summary>
		internal float? Chance;

		/// <summary>Leftover v21 <c>weight</c>. Load migrates into <see cref="Rules"/>; ToJson does not write this key.</summary>
		internal int? Weight;

		/// <summary>Leftover v21 <c>questContext</c>. Load migrates into <see cref="Rules"/>; ToJson does not write this key.</summary>
		internal string QuestContext = string.Empty;

		/// <summary>Leftover v21 <c>darknessMin</c>. Load migrates into <see cref="Rules"/>; ToJson does not write this key.</summary>
		internal int? DarknessMin;

		/// <summary>Leftover v21 <c>darknessMax</c>. Load migrates into <see cref="Rules"/>; ToJson does not write this key.</summary>
		internal int? DarknessMax;

		/// <summary>Leftover v21 <c>notInQuest</c>. Load migrates into <see cref="Rules"/>; ToJson does not write this key.</summary>
		internal bool? NotInQuest;
	}

	/// <summary>
	/// v19 same-hex alternate group. Parsed for migration onto <see cref="EncounterVariantModel"/>;
	/// new files do not write this shape.
	/// </summary>
	internal sealed class EncounterVariantGroupModel
	{
		/// <summary>Unique legal slug inside this encounter.</summary>
		internal string Id = string.Empty;

		/// <summary>Ids of every combatant/decoration row in this group, in detection order. Stored as a pipe-separated string, matching this schema's existing multi-value convention (<c>CinematicIds</c>, <c>ForcedStates</c>).</summary>
		internal List<string> MemberIds = new List<string>();

		/// <summary>Id of the one member that actually spawns. Must be one of <see cref="MemberIds"/>.</summary>
		internal string ActiveId = string.Empty;
	}

	/// <summary>Typed <c>encounter.json</c> payload. Unity-free so xUnit can round-trip it.</summary>
	/// <remarks>
	/// Display name stays on <c>project.json</c>. Schema v2 adds sparse walkability overrides.
	/// Live board size is derived from walkable hexes (overrides + placements). Leftover
	/// v3 <c>width</c> / <c>height</c> expand into walkable overrides and are not rewritten.
	/// New files set <c>walkableDefault</c> false (blank blocked canvas). Missing key
	/// means true so v1/v2 files keep the template. Schema v4 adds sparse floor tiles.
	/// Schema v5 adds the terrain catalog (host / import / custom). Schema v6 adds
	/// <c>tilesDefault</c>: new files write false (strip the template floor). Missing
	/// key means true so v1–v5 files keep the template Tilemap. Schema v7 adds
	/// <c>props</c>. Schema v8 adds optional <c>camera</c> (Play bounds + lock
	/// zoom). Schema v9 adds per-prop <c>snap</c> (default true) and free-move
	/// <c>x</c> / <c>y</c>. Schema v10 adds <c>exploration</c> (default false)
	/// and <c>defaultAggroRadius</c>, plus per-combatant <c>pocket</c> and
	/// <c>aggroRadius</c> (BadSide only). Schema v12 adds the trigger
	/// catalog <c>triggers</c> (id + optional <c>pocketKey</c> — entering the
	/// region wakes that whole pocket) and sparse painted <c>triggerCells</c>
	/// (col/row/triggerId), plus per-combatant <c>triggerId</c> (BadSide
	/// only) so one unit can opt into a trigger even outside its target
	/// pocket. Missing keys on v1–v10 files mean no painted regions
	/// (radius-only, unchanged behavior). v11 (same-day, never confirmed
	/// in-game) used <c>triggers</c> for painted cells directly with no
	/// catalog or pocket targeting; that shape does not migrate. Schema
	/// v13 adds combatant source <c>spawn</c> — a GoodSide hex position
	/// with no fixed Character/unit, filled at load time by whoever
	/// spawns into the encounter (Sandbox, later Adventures). v1–v12
	/// files still load (no spawn rows existed before). Schema v14 adds
	/// <c>decorations</c> — ambient, non-combat units (rig + animation,
	/// but never join initiative), separate from both <see cref="Props"/>
	/// (static mesh) and <see cref="Combatants"/> (joins the fight).
	/// Missing key on v1–v13 files means no decorations. Schema v23 adds
	/// encounter-level and per-trigger <c>music</c> (a WAV under
	/// <c>music/</c>, or <c>stop</c>); missing keys mean no Lab cue.
	/// Schema v24 adds the <c>cinematics</c> catalog (named, self-relative
	/// step-tree sequences -- Encounter Creator Phase 27), encounter-level
	/// <c>onStartCinematic</c>, and per-trigger <c>cinematic</c>; missing
	/// keys mean no authored cinematics. Schema v25 adds the <c>pockets</c>
		/// catalog (first-class wake groups with music / cinematic start cues);
		/// missing keys are synthesized from combatant <c>pocket</c> tags and
		/// trigger <c>pocketKey</c>s on load. Schema v26 adds optional absolute
		/// cinematic <c>move</c> targets (<c>absolute</c> + <c>col</c>/<c>row</c>)
		/// and the <c>trigger</c> actor id; missing keys keep Phase 27 relative
		/// deltas.
		/// </remarks>
	internal sealed class EncounterFileModel
	{
		/// <summary>Payload filename inside an encounter folder.</summary>
		internal const string FileName = "encounter.json";

		/// <summary>Current authored schema.</summary>
		internal const int CurrentSchemaVersion = 26;

		/// <summary>Fallback per-unit aggro radius (hexes) when neither the combatant nor the file overrides it.</summary>
		internal const int DefaultAggroRadiusValue = 4;

		/// <summary>v1 default arena prefab.</summary>
		internal const string DefaultTemplate = "fighttesterempty";

		/// <summary>Player / friendly side token.</summary>
		internal const string GoodSide = "GoodSide";

		/// <summary>Enemy side token.</summary>
		internal const string BadSide = "BadSide";

		/// <summary>Combatant sourced from a Character project.</summary>
		internal const string SourceCharacter = "character";

		/// <summary>Combatant sourced from a unit definition id.</summary>
		internal const string SourceUnit = "unit";

		/// <summary>Authored hex position with no fixed hero. GoodSide only. Filled by whoever loads the encounter (Sandbox, later Adventures).</summary>
		internal const string SourceSpawn = "spawn";

		/// <summary>Terrain that comes from this encounter's host template.</summary>
		internal const string TerrainSourceTemplate = "template";

		/// <summary>Terrain imported from another stage prefab.</summary>
		internal const string TerrainSourceImport = "import";

		/// <summary>Lab-authored terrain row. Floor art is later.</summary>
		internal const string TerrainSourceCustom = "custom";

		private static readonly Regex SchemaPattern = new Regex("\"schemaVersion\"\\s*:\\s*(\\d+)");
		private static readonly Regex TemplatePattern = new Regex("\"template\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex WidthPattern = new Regex("\"width\"\\s*:\\s*(-?\\d+)");
		private static readonly Regex HeightPattern = new Regex("\"height\"\\s*:\\s*(-?\\d+)");
		private static readonly Regex WalkableDefaultPattern = new Regex("\"walkableDefault\"\\s*:\\s*(true|false)");
		private static readonly Regex LockedPattern = new Regex("\"locked\"\\s*:\\s*(true|false)");
		private static readonly Regex TilesDefaultPattern = new Regex("\"tilesDefault\"\\s*:\\s*(true|false)");
		private static readonly Regex ExplorationPattern = new Regex("\"exploration\"\\s*:\\s*(true|false)");
		private static readonly Regex DefaultAggroRadiusPattern = new Regex("\"defaultAggroRadius\"\\s*:\\s*(-?\\d+)");
		private static readonly Regex MusicPattern = new Regex("\"music\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex OnStartCinematicPattern = new Regex("\"onStartCinematic\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex CombatantsPattern = new Regex("\"combatants\"\\s*:\\s*\\[");
		private static readonly Regex OverridesPattern = new Regex("\"overrides\"\\s*:\\s*\\[");
		private static readonly Regex TilesPattern = new Regex("\"tiles\"\\s*:\\s*\\[");
		private static readonly Regex TerrainsPattern = new Regex("\"terrains\"\\s*:\\s*\\[");
		private static readonly Regex PropsPattern = new Regex("\"props\"\\s*:\\s*\\[");
		private static readonly Regex DecorationsPattern = new Regex("\"decorations\"\\s*:\\s*\\[");
		private static readonly Regex TriggersPattern = new Regex("\"triggers\"\\s*:\\s*\\[");
		private static readonly Regex PocketsPattern = new Regex("\"pockets\"\\s*:\\s*\\[");
		private static readonly Regex TriggerCellsPattern = new Regex("\"triggerCells\"\\s*:\\s*\\[");
		private static readonly Regex CinematicsPattern = new Regex("\"cinematics\"\\s*:\\s*\\[");
		private static readonly Regex StepsPattern = new Regex("\"steps\"\\s*:\\s*\\[");
		private static readonly Regex ChildrenPattern = new Regex("\"children\"\\s*:\\s*\\[");
		private static readonly Regex VariantGroupsPattern = new Regex("\"variantGroups\"\\s*:\\s*\\[");
		private static readonly Regex VariantsPattern = new Regex("\"variants\"\\s*:\\s*\\[");
		private static readonly Regex RulesPattern = new Regex("\"rules\"\\s*:\\s*\\[");
		private static readonly Regex CameraPattern = new Regex("\"camera\"\\s*:\\s*\\{");
		private static readonly Regex ObjectStringPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
		private static readonly Regex ObjectIntPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*(-?\\d+)");
		private static readonly Regex ObjectFloatPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
		private static readonly Regex ObjectBoolPattern = new Regex("\"([A-Za-z][A-Za-z0-9_]*)\"\\s*:\\s*(true|false)");
		private static readonly Regex LegalIdPattern = new Regex("^[a-z][a-z0-9_]*$");

		/// <summary>File schema version. v26 adds optional absolute cinematic <c>move</c> targets and the <c>trigger</c> actor (Encounter Creator Phase 29). v25 adds the <c>pockets</c> catalog (Encounter Creator Phase 28). v24 adds the <c>cinematics</c> catalog, encounter-level <c>onStartCinematic</c>, and per-trigger <c>cinematic</c> (Encounter Creator Phase 27). v23 adds encounter-level and per-trigger <c>music</c> (WAV under <c>music/</c>, or <c>stop</c>). v22 stores spawn rules as a <c>rules</c> list on variants and combatants (first-match; unit list then variant list). Leftover v21 flat chance / weight / quest / darkness / not-in-quest keys migrate on load. v21 added optional <c>weight</c> on named variants. v20 added <c>variants</c> plus optional <c>variantId</c> on combatants and decorations, on top of v19's <c>variantGroups</c> / <c>variantGroupId</c> (migrated on load). v19 added same-hex quest-variant groups. v18 added <c>rotX</c> / <c>rotY</c> / <c>rotZ</c> on props. v17 added <c>forcedStates</c> / <c>initiativeModifierCircumstance</c> / <c>isLegendSpawn</c>. v16 added cinematic ids. v1–v25 still load.</summary>
		internal int SchemaVersion = CurrentSchemaVersion;

		/// <summary>Arena prefab name loaded by the fight embed.</summary>
		internal string Template = DefaultTemplate;

		/// <summary>
		/// When true and <see cref="Template"/> names a real vanilla template, this project's
		/// combatants/decorations replace the shipped room's own spawn composition for a real
		/// campaign fight (not just Setup/Sandbox). Default false — importing or editing a room
		/// never opts it into overriding the campaign by itself; this is a separate, explicit
		/// claim. See docs/roadmaps/started/vanilla-encounter-edit.md Phase 5.
		/// </summary>
		internal bool Locked;

		/// <summary>Legacy live width from 0.12.53. Normalized into walkable overrides.</summary>
		internal int? Width;

		/// <summary>Legacy live height from 0.12.53. Normalized into walkable overrides.</summary>
		internal int? Height;

		/// <summary>When false, cells with no override are impassable. New encounters start false.</summary>
		internal bool WalkableDefault;

		/// <summary>When false, the template floor is stripped. New encounters start false.</summary>
		internal bool TilesDefault;

		/// <summary>When true, Play parks BadSide combatants until a pocket aggroes. Default false (today's instant fight).</summary>
		internal bool Exploration;

		/// <summary>Hex-distance aggro radius used by BadSide combatants that don't set their own. Default 4.</summary>
		internal int DefaultAggroRadius = DefaultAggroRadiusValue;

		/// <summary>Lab music cue at fight start: a project-relative WAV under <c>music/</c>, a vanilla MasterAudio track, <c>stop</c>, or empty for vanilla.</summary>
		internal string Music = string.Empty;

		/// <summary><see cref="EncounterCinematicModel.Id"/> to play right before the fight actually starts, or empty for none. Schema v24.</summary>
		internal string OnStartCinematic = string.Empty;

		/// <summary>Authored combatants. Empty is legal to save.</summary>
		internal List<EncounterCombatantModel> Combatants = new List<EncounterCombatantModel>();

		/// <summary>Sparse walkability overrides. Empty means the template cells stand.</summary>
		internal List<EncounterHexOverride> Overrides = new List<EncounterHexOverride>();

		/// <summary>Sparse floor-tile overrides. Empty plus <see cref="TilesDefault"/> true means the template Tilemap stands.</summary>
		internal List<EncounterHexTile> Tiles = new List<EncounterHexTile>();

		/// <summary>Terrain catalog for the Node Tree. Empty means scan the host template.</summary>
		internal List<EncounterTerrainModel> Terrains = new List<EncounterTerrainModel>();

		/// <summary>Authored scenario deco instances. Empty is legal.</summary>
		internal List<EncounterPropModel> Props = new List<EncounterPropModel>();

		/// <summary>Authored ambient non-combat units. Empty is legal.</summary>
		internal List<EncounterDecorationModel> Decorations = new List<EncounterDecorationModel>();

		/// <summary>Trigger catalog for the Node Tree. Empty means no triggers.</summary>
		internal List<EncounterTriggerModel> Triggers = new List<EncounterTriggerModel>();

		/// <summary>First-class exploration pockets. Empty means no named pockets (solo combatants still wake by their own id). Schema v25.</summary>
		internal List<EncounterPocketModel> Pockets = new List<EncounterPocketModel>();

		/// <summary>Sparse painted trigger-region hexes. Empty means no painted regions.</summary>
		internal List<EncounterHexTrigger> TriggerCells = new List<EncounterHexTrigger>();

		/// <summary>Named cinematic sequences for the Node Tree. Empty means no authored cinematics. Schema v24.</summary>
		internal List<EncounterCinematicModel> Cinematics = new List<EncounterCinematicModel>();

		/// <summary>
		/// Every locale's whole loc-key set for this encounter, keyed by suffix (see
		/// <see cref="LokrLab.LabLocFiles.AllSuffixes"/>). Not part of <c>encounter.json</c>'s own
		/// schema/parse-serialize -- populated by <see cref="EncounterLocalization.Load"/> when the
		/// project session opens and written back by <see cref="EncounterLocalization.Save"/> at
		/// each real Save, the same split <see cref="LokrAbilityLab.Editor.AbilityFileModel.Localizations"/>
		/// uses. Currently holds one key per cinematic <c>comment</c> step
		/// (<see cref="LabCatalogRules.EncounterCommentLocKey"/>), keyed off that step's own
		/// <see cref="EncounterCinematicStep.CommentId"/>.
		/// </summary>
		internal Dictionary<string, Dictionary<string, string>> Localizations = new Dictionary<string, Dictionary<string, string>>();

		/// <summary>Named spawn-rule variants. Empty means every combatant/decoration is ungrouped and always spawns.</summary>
		internal List<EncounterVariantModel> Variants = new List<EncounterVariantModel>();

		/// <summary>v19 same-hex groups. Parsed then migrated onto <see cref="Variants"/>; not written.</summary>
		internal List<EncounterVariantGroupModel> VariantGroups = new List<EncounterVariantGroupModel>();

		/// <summary>Play camera AABB. Null means the embed stays unclamped.</summary>
		internal EncounterCameraModel Camera;

		/// <summary>Empty payload on <see cref="DefaultTemplate"/> with a blocked, tile-less canvas.</summary>
		internal static EncounterFileModel CreateEmpty()
		{
			return new EncounterFileModel
			{
				WalkableDefault = false,
				TilesDefault = false,
				Exploration = false,
				DefaultAggroRadius = DefaultAggroRadiusValue
			};
		}

		/// <summary>True when <paramref name="side"/> is a v1 legal side.</summary>
		internal static bool IsLegalSide(string side)
		{
			return string.Equals(side, GoodSide, StringComparison.Ordinal)
				|| string.Equals(side, BadSide, StringComparison.Ordinal);
		}

		/// <summary>True when <paramref name="source"/> is a legal combatant source.</summary>
		internal static bool IsLegalSource(string source)
		{
			return string.Equals(source, SourceCharacter, StringComparison.Ordinal)
				|| string.Equals(source, SourceUnit, StringComparison.Ordinal)
				|| string.Equals(source, SourceSpawn, StringComparison.Ordinal);
		}

		/// <summary>True when <paramref name="source"/> is a v5 legal terrain source.</summary>
		internal static bool IsLegalTerrainSource(string source)
		{
			return string.Equals(source, TerrainSourceTemplate, StringComparison.Ordinal)
				|| string.Equals(source, TerrainSourceImport, StringComparison.Ordinal)
				|| string.Equals(source, TerrainSourceCustom, StringComparison.Ordinal);
		}

		/// <summary>Validates one combatant. Returns an error, or null when the row is legal.</summary>
		internal static string ValidateCombatant(EncounterCombatantModel combatant, ICollection<string> usedIds)
		{
			if (combatant == null)
			{
				return "Combatant is missing.";
			}

			if (string.IsNullOrEmpty(combatant.Id) || !LegalIdPattern.IsMatch(combatant.Id))
			{
				return "Combatant id must be a legal slug.";
			}

			if (usedIds != null && usedIds.Contains(combatant.Id))
			{
				return "Combatant id '" + combatant.Id + "' is already used.";
			}

			if (!IsLegalSide(combatant.Side))
			{
				return "Combatant side must be GoodSide or BadSide.";
			}

			if (!IsLegalSource(combatant.Source))
			{
				return "Combatant source must be character, unit, or spawn.";
			}

			if (string.Equals(combatant.Source, SourceCharacter, StringComparison.Ordinal)
				&& string.IsNullOrEmpty(combatant.ProjectId))
			{
				return "Character combatant needs a projectId.";
			}

			if (string.Equals(combatant.Source, SourceUnit, StringComparison.Ordinal)
				&& string.IsNullOrEmpty(combatant.UnitId))
			{
				return "Unit combatant needs a unitId.";
			}

			if (string.Equals(combatant.Source, SourceSpawn, StringComparison.Ordinal)
				&& !string.Equals(combatant.Side, GoodSide, StringComparison.Ordinal))
			{
				return "Hero spawn points must be GoodSide.";
			}

			if (combatant.Level < 1)
			{
				return "Combatant level must be 1 or higher.";
			}

			return null;
		}

		/// <summary>Validates one prop. Returns an error, or null when the row is legal.</summary>
		internal static string ValidateProp(EncounterPropModel prop, ICollection<string> usedIds)
		{
			if (prop == null)
			{
				return "Prop is missing.";
			}

			if (string.IsNullOrEmpty(prop.Id) || !LegalIdPattern.IsMatch(prop.Id))
			{
				return "Prop id must be a legal slug.";
			}

			if (usedIds != null && usedIds.Contains(prop.Id))
			{
				return "Prop id '" + prop.Id + "' is already used.";
			}

			if (string.IsNullOrEmpty(prop.PrefabName))
			{
				return "Prop needs a prefabName.";
			}

			return null;
		}

		/// <summary>Validates one decoration. Returns an error, or null when the row is legal.</summary>
		/// <remarks>An empty <c>UnitId</c> is legal (a freshly-minted row with nothing typed yet) — <see cref="EncounterDecorations"/> just skips spawning it.</remarks>
		internal static string ValidateDecoration(EncounterDecorationModel decoration, ICollection<string> usedIds)
		{
			if (decoration == null)
			{
				return "Decoration is missing.";
			}

			if (string.IsNullOrEmpty(decoration.Id) || !LegalIdPattern.IsMatch(decoration.Id))
			{
				return "Decoration id must be a legal slug.";
			}

			if (usedIds != null && usedIds.Contains(decoration.Id))
			{
				return "Decoration id '" + decoration.Id + "' is already used.";
			}

			return null;
		}

		/// <summary>Parses <c>encounter.json</c> text. Invalid combatant rows are skipped.</summary>
		internal static bool TryParse(string json, out EncounterFileModel model, out string error)
		{
			model = CreateEmpty();
			error = null;
			if (string.IsNullOrWhiteSpace(json))
			{
				error = "Empty encounter.json.";
				return false;
			}

			Match schema = SchemaPattern.Match(json);
			if (schema.Success)
			{
				int version;
				if (int.TryParse(schema.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out version))
				{
					model.SchemaVersion = version;
				}
			}

			Match template = TemplatePattern.Match(json);
			if (template.Success)
			{
				string name = Unescape(template.Groups[1].Value);
				if (!string.IsNullOrEmpty(name))
				{
					model.Template = name;
				}
			}

			TryParseOptionalSize(json, WidthPattern, out model.Width);
			TryParseOptionalSize(json, HeightPattern, out model.Height);
			Match walkableDefault = WalkableDefaultPattern.Match(json);
			model.WalkableDefault = !walkableDefault.Success
				|| string.Equals(walkableDefault.Groups[1].Value, "true", StringComparison.Ordinal);
			Match tilesDefault = TilesDefaultPattern.Match(json);
			model.TilesDefault = !tilesDefault.Success
				|| string.Equals(tilesDefault.Groups[1].Value, "true", StringComparison.Ordinal);
			Match locked = LockedPattern.Match(json);
			model.Locked = locked.Success
				&& string.Equals(locked.Groups[1].Value, "true", StringComparison.Ordinal);
			Match exploration = ExplorationPattern.Match(json);
			model.Exploration = exploration.Success
				&& string.Equals(exploration.Groups[1].Value, "true", StringComparison.Ordinal);
			Match defaultAggroRadius = DefaultAggroRadiusPattern.Match(json);
			int parsedAggroRadius;
			model.DefaultAggroRadius = defaultAggroRadius.Success
				&& int.TryParse(defaultAggroRadius.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedAggroRadius)
				&& parsedAggroRadius > 0
				? parsedAggroRadius
				: DefaultAggroRadiusValue;
			Match music = MusicPattern.Match(json);
			model.Music = music.Success ? Unescape(music.Groups[1].Value) : string.Empty;
			Match onStartCinematic = OnStartCinematicPattern.Match(json);
			model.OnStartCinematic = onStartCinematic.Success ? Unescape(onStartCinematic.Groups[1].Value) : string.Empty;
			EncounterGrowRules.Normalize(model);

			if (!TryParseObjectArray(json, OverridesPattern, ParseOverride, model.Overrides, "overrides", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, TilesPattern, ParseTile, model.Tiles, "tiles", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, TerrainsPattern, ParseTerrain, model.Terrains, "terrains", out error))
			{
				return false;
			}

			List<EncounterPropModel> props = new List<EncounterPropModel>();
			if (!TryParseObjectArray(json, PropsPattern, ParseProp, props, "props", out error))
			{
				return false;
			}

			List<EncounterDecorationModel> decorations = new List<EncounterDecorationModel>();
			if (!TryParseObjectArray(json, DecorationsPattern, ParseDecoration, decorations, "decorations", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, TriggersPattern, ParseTriggerModel, model.Triggers, "triggers", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, PocketsPattern, ParsePocketModel, model.Pockets, "pockets", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, TriggerCellsPattern, ParseTriggerCell, model.TriggerCells, "triggerCells", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, CinematicsPattern, ParseCinematicModel, model.Cinematics, "cinematics", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, VariantGroupsPattern, ParseVariantGroup, model.VariantGroups, "variantGroups", out error))
			{
				return false;
			}

			if (!TryParseObjectArray(json, VariantsPattern, ParseVariant, model.Variants, "variants", out error))
			{
				return false;
			}

			model.Camera = ParseCamera(json);

			List<EncounterCombatantModel> combatants = new List<EncounterCombatantModel>();
			if (!TryParseObjectArray(json, CombatantsPattern, ParseCombatant, combatants, "combatants", out error))
			{
				return false;
			}

			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < props.Count; i++)
			{
				EncounterPropModel prop = props[i];
				if (ValidateProp(prop, used) != null)
				{
					continue;
				}

				used.Add(prop.Id);
				model.Props.Add(prop);
			}

			for (int i = 0; i < combatants.Count; i++)
			{
				EncounterCombatantModel combatant = combatants[i];
				if (ValidateCombatant(combatant, used) != null)
				{
					continue;
				}

				used.Add(combatant.Id);
				model.Combatants.Add(combatant);
			}

			for (int i = 0; i < decorations.Count; i++)
			{
				EncounterDecorationModel decoration = decorations[i];
				if (ValidateDecoration(decoration, used) != null)
				{
					continue;
				}

				used.Add(decoration.Id);
				model.Decorations.Add(decoration);
			}

			EncounterVariantRules.MigrateLegacyGroups(model);
			EncounterSpawnRule.MigrateFile(model);
			EncounterPocketRules.EnsureFromLegacy(model);

			return true;
		}

		/// <summary>Writes current-schema JSON (older files still load; v11 trigger cells do not migrate). Size is not stored.</summary>
		internal string ToJson()
		{
			EncounterGrowRules.Normalize(this);
			EncounterPocketRules.EnsureFromLegacy(this);
			StringBuilder json = new StringBuilder();
			json.Append("{\n");
			json.Append("  \"schemaVersion\": ").Append(CurrentSchemaVersion).Append(",\n");
			json.Append("  \"template\": \"").Append(TextEscaping.JsonEscape(
				string.IsNullOrEmpty(Template) ? DefaultTemplate : Template)).Append("\",\n");
			json.Append("  \"walkableDefault\": ").Append(WalkableDefault ? "true" : "false").Append(",\n");
			json.Append("  \"tilesDefault\": ").Append(TilesDefault ? "true" : "false").Append(",\n");
			json.Append("  \"locked\": ").Append(Locked ? "true" : "false").Append(",\n");
			json.Append("  \"exploration\": ").Append(Exploration ? "true" : "false").Append(",\n");
			json.Append("  \"defaultAggroRadius\": ").Append(
				DefaultAggroRadius > 0 ? DefaultAggroRadius : DefaultAggroRadiusValue).Append(",\n");
			json.Append("  \"music\": \"").Append(TextEscaping.JsonEscape(Music ?? string.Empty)).Append("\",\n");
			json.Append("  \"onStartCinematic\": \"").Append(TextEscaping.JsonEscape(OnStartCinematic ?? string.Empty)).Append("\",\n");
			json.Append("  \"overrides\": [");
			if (Overrides != null && Overrides.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Overrides.Count; i++)
				{
					AppendOverride(json, Overrides[i]);
					if (i + 1 < Overrides.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"tiles\": [");
			if (Tiles != null && Tiles.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Tiles.Count; i++)
				{
					AppendTile(json, Tiles[i]);
					if (i + 1 < Tiles.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"terrains\": [");
			if (Terrains != null && Terrains.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Terrains.Count; i++)
				{
					AppendTerrain(json, Terrains[i]);
					if (i + 1 < Terrains.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"props\": [");
			if (Props != null && Props.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Props.Count; i++)
				{
					AppendProp(json, Props[i]);
					if (i + 1 < Props.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"decorations\": [");
			if (Decorations != null && Decorations.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Decorations.Count; i++)
				{
					AppendDecoration(json, Decorations[i]);
					if (i + 1 < Decorations.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"pockets\": [");
			if (Pockets != null && Pockets.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Pockets.Count; i++)
				{
					AppendPocketModel(json, Pockets[i]);
					if (i + 1 < Pockets.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"triggers\": [");
			if (Triggers != null && Triggers.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Triggers.Count; i++)
				{
					AppendTriggerModel(json, Triggers[i]);
					if (i + 1 < Triggers.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"triggerCells\": [");
			if (TriggerCells != null && TriggerCells.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < TriggerCells.Count; i++)
				{
					AppendTriggerCell(json, TriggerCells[i]);
					if (i + 1 < TriggerCells.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"cinematics\": [");
			if (Cinematics != null && Cinematics.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Cinematics.Count; i++)
				{
					AppendCinematicModel(json, Cinematics[i], "    ");
					if (i + 1 < Cinematics.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			if (EncounterCameraRules.HasBounds(Camera))
			{
				EncounterCameraRules.Normalize(Camera);
				AppendCamera(json, Camera);
				json.Append(",\n");
			}

			json.Append("  \"combatants\": [");
			if (Combatants != null && Combatants.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Combatants.Count; i++)
				{
					AppendCombatant(json, Combatants[i]);
					if (i + 1 < Combatants.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("],\n");
			json.Append("  \"variants\": [");
			if (Variants != null && Variants.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < Variants.Count; i++)
				{
					AppendVariant(json, Variants[i]);
					if (i + 1 < Variants.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append("  ");
			}

			json.Append("]\n}\n");
			return json.ToString();
		}

		/// <summary>Reads <c>encounter.json</c> from a folder, or an empty model when missing or unreadable.</summary>
		internal static EncounterFileModel LoadOrEmpty(string folder)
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
				EncounterFileModel parsed;
				string error;
				if (TryParse(File.ReadAllText(path), out parsed, out error))
				{
					return parsed;
				}
			}
			catch (IOException)
			{
			}

			return CreateEmpty();
		}

		/// <summary>Writes <c>encounter.json</c>. Returns false when the folder or write fails.</summary>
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

		/// <summary>Ids already used in <see cref="Combatants"/>, <see cref="Props"/>, <see cref="Decorations"/>, and <see cref="Variants"/>.</summary>
		internal HashSet<string> UsedIds()
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			if (Combatants != null)
			{
				for (int i = 0; i < Combatants.Count; i++)
				{
					if (Combatants[i] != null && !string.IsNullOrEmpty(Combatants[i].Id))
					{
						used.Add(Combatants[i].Id);
					}
				}
			}

			if (Props != null)
			{
				for (int i = 0; i < Props.Count; i++)
				{
					if (Props[i] != null && !string.IsNullOrEmpty(Props[i].Id))
					{
						used.Add(Props[i].Id);
					}
				}
			}

			if (Decorations != null)
			{
				for (int i = 0; i < Decorations.Count; i++)
				{
					if (Decorations[i] != null && !string.IsNullOrEmpty(Decorations[i].Id))
					{
						used.Add(Decorations[i].Id);
					}
				}
			}

			if (Variants != null)
			{
				for (int i = 0; i < Variants.Count; i++)
				{
					if (Variants[i] != null && !string.IsNullOrEmpty(Variants[i].Id))
					{
						used.Add(Variants[i].Id);
					}
				}
			}

			return used;
		}

		/// <summary>Mints <c>stem_1</c>, <c>stem_2</c>, … that is unused and a legal slug.</summary>
		internal static string MintCombatantId(string stem, ICollection<string> usedIds)
		{
			string legal = LegalizeStem(stem);
			int n = 1;
			string id;
			do
			{
				id = legal + "_" + n.ToString(CultureInfo.InvariantCulture);
				n++;
			}
			while (usedIds != null && usedIds.Contains(id));

			return id;
		}

		/// <summary>Living GoodSide count for Play validation and the Setup summary.</summary>
		internal int CountSide(string side)
		{
			int count = 0;
			if (Combatants == null)
			{
				return 0;
			}

			for (int i = 0; i < Combatants.Count; i++)
			{
				if (string.Equals(Combatants[i].Side, side, StringComparison.Ordinal))
				{
					count++;
				}
			}

			return count;
		}

		/// <summary>Reads an optional positive root size. Invalid or missing stays null.</summary>
		private static void TryParseOptionalSize(string json, Regex pattern, out int? value)
		{
			value = null;
			Match match = pattern.Match(json);
			if (!match.Success)
			{
				return;
			}

			int parsed;
			if (!int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
				|| parsed < 1)
			{
				return;
			}

			value = parsed;
		}

		private static bool TryParseObjectArray<T>(
			string json,
			Regex pattern,
			Func<string, T> parse,
			List<T> dest,
			string name,
			out string error)
		{
			error = null;
			Match array = pattern.Match(json);
			if (!array.Success)
			{
				return true;
			}

			int start = json.IndexOf('[', array.Index);
			int end = FindMatchingBracket(json, start);
			if (start < 0 || end < 0)
			{
				error = "encounter.json " + name + " array is malformed.";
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

		private static EncounterHexOverride ParseOverride(string block)
		{
			int? col = null;
			int? row = null;
			bool walkable = false;
			bool hasWalkable = false;
			foreach (Match match in ObjectIntPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "col")
				{
					col = value;
				}
				else if (key == "row")
				{
					row = value;
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(block))
			{
				if (match.Groups[1].Value == "walkable")
				{
					walkable = match.Groups[2].Value == "true";
					hasWalkable = true;
				}
			}

			if (!col.HasValue || !row.HasValue || !hasWalkable)
			{
				return null;
			}

			return new EncounterHexOverride
			{
				Col = col.Value,
				Row = row.Value,
				Walkable = walkable
			};
		}

		private static void AppendOverride(StringBuilder json, EncounterHexOverride hex)
		{
			if (hex == null)
			{
				return;
			}

			json.Append("    { \"col\": ").Append(hex.Col)
				.Append(", \"row\": ").Append(hex.Row)
				.Append(", \"walkable\": ").Append(hex.Walkable ? "true" : "false")
				.Append(" }");
		}

		private static EncounterHexTrigger ParseTriggerCell(string block)
		{
			int? col = null;
			int? row = null;
			string triggerId = string.Empty;
			foreach (Match match in ObjectIntPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "col")
				{
					col = value;
				}
				else if (key == "row")
				{
					row = value;
				}
			}

			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				if (match.Groups[1].Value == "triggerId")
				{
					triggerId = Unescape(match.Groups[2].Value);
				}
			}

			if (!col.HasValue || !row.HasValue || string.IsNullOrEmpty(triggerId))
			{
				return null;
			}

			return new EncounterHexTrigger
			{
				Col = col.Value,
				Row = row.Value,
				TriggerId = triggerId
			};
		}

		private static void AppendTriggerCell(StringBuilder json, EncounterHexTrigger trigger)
		{
			if (trigger == null)
			{
				return;
			}

			json.Append("    { \"col\": ").Append(trigger.Col)
				.Append(", \"row\": ").Append(trigger.Row)
				.Append(", \"triggerId\": \"").Append(TextEscaping.JsonEscape(trigger.TriggerId ?? string.Empty)).Append('"')
				.Append(" }");
		}

		private static EncounterPocketModel ParsePocketModel(string block)
		{
			string id = string.Empty;
			string music = string.Empty;
			string cinematic = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					id = value;
				}
				else if (key == "music")
				{
					music = value;
				}
				else if (key == "cinematic")
				{
					cinematic = value;
				}
			}

			if (string.IsNullOrEmpty(id))
			{
				return null;
			}

			return new EncounterPocketModel
			{
				Id = id,
				Music = music ?? string.Empty,
				Cinematic = cinematic ?? string.Empty
			};
		}

		private static void AppendPocketModel(StringBuilder json, EncounterPocketModel pocket)
		{
			if (pocket == null)
			{
				return;
			}

			json.Append("    { \"id\": \"").Append(TextEscaping.JsonEscape(pocket.Id ?? string.Empty)).Append('"');
			if (!string.IsNullOrEmpty(pocket.Music))
			{
				json.Append(", \"music\": \"").Append(TextEscaping.JsonEscape(pocket.Music)).Append('"');
			}

			if (!string.IsNullOrEmpty(pocket.Cinematic))
			{
				json.Append(", \"cinematic\": \"").Append(TextEscaping.JsonEscape(pocket.Cinematic)).Append('"');
			}

			json.Append(" }");
		}

		private static EncounterTriggerModel ParseTriggerModel(string block)
		{
			string id = string.Empty;
			string pocketKey = string.Empty;
			string music = string.Empty;
			string cinematic = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					id = value;
				}
				else if (key == "pocketKey")
				{
					pocketKey = value;
				}
				else if (key == "music")
				{
					music = value;
				}
				else if (key == "cinematic")
				{
					cinematic = value;
				}
			}

			if (string.IsNullOrEmpty(id))
			{
				return null;
			}

			return new EncounterTriggerModel
			{
				Id = id,
				PocketKey = pocketKey ?? string.Empty,
				Music = music ?? string.Empty,
				Cinematic = cinematic ?? string.Empty
			};
		}

		private static EncounterVariantModel ParseVariant(string block)
		{
			EncounterVariantModel variant = new EncounterVariantModel();
			string scalars = ExtractRules(block, variant.Rules);
			foreach (Match match in ObjectStringPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					variant.Id = value;
				}
				else if (key == "name")
				{
					variant.Name = value;
				}
				else if (key == "questContext")
				{
					variant.QuestContext = value;
				}
			}

			foreach (Match match in ObjectFloatPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				float value;
				if (!float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "chance")
				{
					variant.Chance = value;
				}
			}

			foreach (Match match in ObjectIntPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "darknessMin")
				{
					variant.DarknessMin = value;
				}
				else if (key == "darknessMax")
				{
					variant.DarknessMax = value;
				}
				else if (key == "weight" && value > 0)
				{
					variant.Weight = value;
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				bool value = match.Groups[2].Value == "true";
				if (key == "notInQuest")
				{
					variant.NotInQuest = value;
				}
			}

			if (string.IsNullOrEmpty(variant.Id))
			{
				return null;
			}

			if (string.IsNullOrEmpty(variant.Name))
			{
				variant.Name = variant.Id;
			}

			return variant;
		}

		private static void AppendVariant(StringBuilder json, EncounterVariantModel variant)
		{
			if (variant == null)
			{
				return;
			}

			json.Append("    {\n      \"id\": \"").Append(TextEscaping.JsonEscape(variant.Id ?? string.Empty)).Append('"');
			if (!string.IsNullOrEmpty(variant.Name) && !string.Equals(variant.Name, variant.Id, StringComparison.Ordinal))
			{
				json.Append(",\n      \"name\": \"").Append(TextEscaping.JsonEscape(variant.Name)).Append('"');
			}

			AppendRules(json, EncounterSpawnRule.Effective(variant), "      ");
			json.Append("\n    }");
		}

		private static EncounterVariantGroupModel ParseVariantGroup(string block)
		{
			string id = string.Empty;
			string activeId = string.Empty;
			string memberIds = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					id = value;
				}
				else if (key == "activeId")
				{
					activeId = value;
				}
				else if (key == "memberIds")
				{
					memberIds = value;
				}
			}

			if (string.IsNullOrEmpty(id))
			{
				return null;
			}

			EncounterVariantGroupModel group = new EncounterVariantGroupModel
			{
				Id = id,
				ActiveId = activeId ?? string.Empty
			};
			if (!string.IsNullOrEmpty(memberIds))
			{
				string[] split = memberIds.Split('|');
				for (int i = 0; i < split.Length; i++)
				{
					if (!string.IsNullOrEmpty(split[i]))
					{
						group.MemberIds.Add(split[i]);
					}
				}
			}

			return group;
		}

		private static void AppendVariantGroup(StringBuilder json, EncounterVariantGroupModel group)
		{
			if (group == null)
			{
				return;
			}

			json.Append("    { \"id\": \"").Append(TextEscaping.JsonEscape(group.Id ?? string.Empty)).Append('"')
				.Append(", \"activeId\": \"").Append(TextEscaping.JsonEscape(group.ActiveId ?? string.Empty)).Append('"')
				.Append(", \"memberIds\": \"").Append(TextEscaping.JsonEscape(
					group.MemberIds != null ? string.Join("|", group.MemberIds) : string.Empty)).Append('"')
				.Append(" }");
		}

		private static void AppendTriggerModel(StringBuilder json, EncounterTriggerModel trigger)
		{
			if (trigger == null)
			{
				return;
			}

			json.Append("    { \"id\": \"").Append(TextEscaping.JsonEscape(trigger.Id ?? string.Empty)).Append('"');
			if (!string.IsNullOrEmpty(trigger.PocketKey))
			{
				json.Append(", \"pocketKey\": \"").Append(TextEscaping.JsonEscape(trigger.PocketKey)).Append('"');
			}

			json.Append(" }");
		}

		private static EncounterHexTile ParseTile(string block)
		{
			int? col = null;
			int? row = null;
			int? terrainId = null;
			string template = string.Empty;
			foreach (Match match in ObjectIntPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "col")
				{
					col = value;
				}
				else if (key == "row")
				{
					row = value;
				}
				else if (key == "terrainId")
				{
					terrainId = value;
				}
			}

			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				if (match.Groups[1].Value == "template")
				{
					template = Unescape(match.Groups[2].Value);
				}
			}

			if (!col.HasValue || !row.HasValue || !terrainId.HasValue)
			{
				return null;
			}

			return new EncounterHexTile
			{
				Col = col.Value,
				Row = row.Value,
				TerrainId = terrainId.Value,
				Template = template ?? string.Empty
			};
		}

		private static void AppendTile(StringBuilder json, EncounterHexTile tile)
		{
			if (tile == null)
			{
				return;
			}

			json.Append("    { \"col\": ").Append(tile.Col)
				.Append(", \"row\": ").Append(tile.Row)
				.Append(", \"terrainId\": ").Append(tile.TerrainId);
			if (!string.IsNullOrEmpty(tile.Template))
			{
				json.Append(", \"template\": \"").Append(TextEscaping.JsonEscape(tile.Template)).Append('"');
			}

			json.Append(" }");
		}

		private static EncounterTerrainModel ParseTerrain(string block)
		{
			int? terrainId = null;
			string name = string.Empty;
			string source = TerrainSourceTemplate;
			string template = string.Empty;
			foreach (Match match in ObjectIntPattern.Matches(block))
			{
				if (match.Groups[1].Value != "terrainId")
				{
					continue;
				}

				int value;
				if (int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					terrainId = value;
				}
			}

			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "name")
				{
					name = value;
				}
				else if (key == "source")
				{
					source = value;
				}
				else if (key == "template")
				{
					template = value;
				}
			}

			if (!terrainId.HasValue || !IsLegalTerrainSource(source))
			{
				return null;
			}

			return new EncounterTerrainModel
			{
				TerrainId = terrainId.Value,
				Name = name ?? string.Empty,
				Source = source,
				Template = template ?? string.Empty
			};
		}

		private static void AppendTerrain(StringBuilder json, EncounterTerrainModel terrain)
		{
			if (terrain == null)
			{
				return;
			}

			json.Append("    { \"terrainId\": ").Append(terrain.TerrainId)
				.Append(", \"name\": \"").Append(TextEscaping.JsonEscape(terrain.Name ?? string.Empty)).Append('"')
				.Append(", \"source\": \"").Append(TextEscaping.JsonEscape(
					string.IsNullOrEmpty(terrain.Source) ? TerrainSourceTemplate : terrain.Source)).Append('"')
				.Append(", \"template\": \"").Append(TextEscaping.JsonEscape(terrain.Template ?? string.Empty)).Append('"')
				.Append(" }");
		}

		private static EncounterPropModel ParseProp(string block)
		{
			EncounterPropModel prop = new EncounterPropModel();
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					prop.Id = value;
				}
				else if (key == "prefabName")
				{
					prop.PrefabName = value;
				}
				else if (key == "cinematicId")
				{
					prop.CinematicId = value;
				}
				else if (key == "cinematicIds")
				{
					prop.CinematicIds = value;
				}
			}

			foreach (Match match in ObjectIntPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "col")
				{
					prop.Col = value;
				}
				else if (key == "row")
				{
					prop.Row = value;
				}
			}

			foreach (Match match in ObjectFloatPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				float value;
				if (!float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "x")
				{
					prop.X = value;
				}
				else if (key == "y")
				{
					prop.Y = value;
				}
				else if (key == "rotX")
				{
					prop.RotX = value;
				}
				else if (key == "rotY")
				{
					prop.RotY = value;
				}
				else if (key == "rotZ")
				{
					prop.RotZ = value;
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				bool value = match.Groups[2].Value == "true";
				if (key == "flipped")
				{
					prop.Flipped = value;
				}
				else if (key == "snap")
				{
					prop.Snap = value;
				}
			}

			return prop;
		}

		private static void AppendProp(StringBuilder json, EncounterPropModel prop)
		{
			if (prop == null)
			{
				return;
			}

			json.Append("    { \"id\": \"").Append(TextEscaping.JsonEscape(prop.Id ?? string.Empty)).Append('"')
				.Append(", \"prefabName\": \"").Append(TextEscaping.JsonEscape(prop.PrefabName ?? string.Empty)).Append('"')
				.Append(", \"snap\": ").Append(prop.Snap ? "true" : "false");
			if (prop.Col.HasValue)
			{
				json.Append(", \"col\": ").Append(prop.Col.Value);
			}

			if (prop.Row.HasValue)
			{
				json.Append(", \"row\": ").Append(prop.Row.Value);
			}

			if (prop.X.HasValue)
			{
				json.Append(", \"x\": ").Append(FormatFloat(prop.X.Value));
			}

			if (prop.Y.HasValue)
			{
				json.Append(", \"y\": ").Append(FormatFloat(prop.Y.Value));
			}

			json.Append(", \"flipped\": ").Append(prop.Flipped ? "true" : "false");
			if (!string.IsNullOrEmpty(prop.CinematicId))
			{
				json.Append(", \"cinematicId\": \"").Append(TextEscaping.JsonEscape(prop.CinematicId)).Append('"');
			}

			if (!string.IsNullOrEmpty(prop.CinematicIds))
			{
				json.Append(", \"cinematicIds\": \"").Append(TextEscaping.JsonEscape(prop.CinematicIds)).Append('"');
			}

			if (prop.RotX != 0f)
			{
				json.Append(", \"rotX\": ").Append(FormatFloat(prop.RotX));
			}

			if (prop.RotY != 0f)
			{
				json.Append(", \"rotY\": ").Append(FormatFloat(prop.RotY));
			}

			if (prop.RotZ != 0f)
			{
				json.Append(", \"rotZ\": ").Append(FormatFloat(prop.RotZ));
			}

			json.Append(" }");
		}

		private static EncounterDecorationModel ParseDecoration(string block)
		{
			EncounterDecorationModel decoration = new EncounterDecorationModel();
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					decoration.Id = value;
				}
				else if (key == "unitId")
				{
					decoration.UnitId = value;
				}
				else if (key == "cinematicId")
				{
					decoration.CinematicId = value;
				}
				else if (key == "cinematicIds")
				{
					decoration.CinematicIds = value;
				}
				else if (key == "forcedStates")
				{
					decoration.ForcedStates = value;
				}
				else if (key == "variantId")
				{
					decoration.VariantId = value;
				}
				else if (key == "variantGroupId")
				{
					decoration.VariantGroupId = value;
				}
			}

			foreach (Match match in ObjectIntPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "col")
				{
					decoration.Col = value;
				}
				else if (key == "row")
				{
					decoration.Row = value;
				}
			}

			foreach (Match match in ObjectFloatPattern.Matches(block))
			{
				if (match.Groups[1].Value == "initiativeModifierCircumstance")
				{
					float value;
					if (float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
					{
						decoration.InitiativeModifierCircumstance = value;
					}
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(block))
			{
				if (match.Groups[1].Value == "flipped")
				{
					decoration.Flipped = match.Groups[2].Value == "true";
				}
			}

			return decoration;
		}

		private static void AppendDecoration(StringBuilder json, EncounterDecorationModel decoration)
		{
			if (decoration == null)
			{
				return;
			}

			json.Append("    { \"id\": \"").Append(TextEscaping.JsonEscape(decoration.Id ?? string.Empty)).Append('"')
				.Append(", \"unitId\": \"").Append(TextEscaping.JsonEscape(decoration.UnitId ?? string.Empty)).Append('"');
			if (decoration.Col.HasValue)
			{
				json.Append(", \"col\": ").Append(decoration.Col.Value);
			}

			if (decoration.Row.HasValue)
			{
				json.Append(", \"row\": ").Append(decoration.Row.Value);
			}

			json.Append(", \"flipped\": ").Append(decoration.Flipped ? "true" : "false");
			if (!string.IsNullOrEmpty(decoration.CinematicId))
			{
				json.Append(", \"cinematicId\": \"").Append(TextEscaping.JsonEscape(decoration.CinematicId)).Append('"');
			}

			if (!string.IsNullOrEmpty(decoration.CinematicIds))
			{
				json.Append(", \"cinematicIds\": \"").Append(TextEscaping.JsonEscape(decoration.CinematicIds)).Append('"');
			}

			if (!string.IsNullOrEmpty(decoration.ForcedStates))
			{
				json.Append(", \"forcedStates\": \"").Append(TextEscaping.JsonEscape(decoration.ForcedStates)).Append('"');
			}

			if (decoration.InitiativeModifierCircumstance.HasValue)
			{
				json.Append(", \"initiativeModifierCircumstance\": ").Append(FormatFloat(decoration.InitiativeModifierCircumstance.Value));
			}

			if (!string.IsNullOrEmpty(decoration.VariantId))
			{
				json.Append(", \"variantId\": \"").Append(TextEscaping.JsonEscape(decoration.VariantId)).Append('"');
			}

			json.Append(" }");
		}

		private static EncounterCombatantModel ParseCombatant(string block)
		{
			EncounterCombatantModel combatant = new EncounterCombatantModel();
			string scalars = ExtractRules(block, combatant.Rules);
			foreach (Match match in ObjectStringPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					combatant.Id = value;
				}
				else if (key == "side")
				{
					combatant.Side = value;
				}
				else if (key == "source")
				{
					combatant.Source = value;
				}
				else if (key == "projectId")
				{
					combatant.ProjectId = value;
				}
				else if (key == "unitId")
				{
					combatant.UnitId = value;
				}
				else if (key == "pocket")
				{
					combatant.Pocket = value;
				}
				else if (key == "triggerId")
				{
					combatant.TriggerId = value;
				}
				else if (key == "cinematicId")
				{
					combatant.CinematicId = value;
				}
				else if (key == "cinematicIds")
				{
					combatant.CinematicIds = value;
				}
				else if (key == "forcedStates")
				{
					combatant.ForcedStates = value;
				}
				else if (key == "variantId")
				{
					combatant.VariantId = value;
				}
				else if (key == "variantGroupId")
				{
					combatant.VariantGroupId = value;
				}
			}

			foreach (Match match in ObjectIntPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "level")
				{
					combatant.Level = value;
				}
				else if (key == "col")
				{
					combatant.Col = value;
				}
				else if (key == "row")
				{
					combatant.Row = value;
				}
				else if (key == "aggroRadius")
				{
					combatant.AggroRadius = value;
				}
			}

			foreach (Match match in ObjectFloatPattern.Matches(scalars))
			{
				if (match.Groups[1].Value != "initiativeModifierCircumstance")
				{
					continue;
				}

				float value;
				if (float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
				{
					combatant.InitiativeModifierCircumstance = value;
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(scalars))
			{
				if (match.Groups[1].Value == "flipped")
				{
					combatant.Flipped = match.Groups[2].Value == "true";
				}
				else if (match.Groups[1].Value == "isLegendSpawn")
				{
					combatant.IsLegendSpawn = match.Groups[2].Value == "true";
				}
			}

			return combatant;
		}

		private static void AppendCombatant(StringBuilder json, EncounterCombatantModel combatant)
		{
			if (combatant == null)
			{
				return;
			}

			json.Append("    {\n");
			json.Append("      \"id\": \"").Append(TextEscaping.JsonEscape(combatant.Id ?? string.Empty)).Append("\",\n");
			json.Append("      \"side\": \"").Append(TextEscaping.JsonEscape(combatant.Side ?? string.Empty)).Append("\",\n");
			json.Append("      \"source\": \"").Append(TextEscaping.JsonEscape(combatant.Source ?? string.Empty)).Append("\",\n");
			if (string.Equals(combatant.Source, SourceCharacter, StringComparison.Ordinal))
			{
				json.Append("      \"projectId\": \"").Append(TextEscaping.JsonEscape(combatant.ProjectId ?? string.Empty)).Append("\",\n");
			}
			else if (string.Equals(combatant.Source, SourceUnit, StringComparison.Ordinal))
			{
				json.Append("      \"unitId\": \"").Append(TextEscaping.JsonEscape(combatant.UnitId ?? string.Empty)).Append("\",\n");
			}

			json.Append("      \"level\": ").Append(combatant.Level < 1 ? 1 : combatant.Level);
			if (combatant.Col.HasValue)
			{
				json.Append(",\n      \"col\": ").Append(combatant.Col.Value);
			}

			if (combatant.Row.HasValue)
			{
				json.Append(",\n      \"row\": ").Append(combatant.Row.Value);
			}

			json.Append(",\n      \"flipped\": ").Append(combatant.Flipped ? "true" : "false");
			bool isBadSide = string.Equals(combatant.Side, BadSide, StringComparison.Ordinal);
			if (isBadSide && !string.IsNullOrEmpty(combatant.Pocket))
			{
				json.Append(",\n      \"pocket\": \"").Append(TextEscaping.JsonEscape(combatant.Pocket)).Append('"');
			}

			if (isBadSide && combatant.AggroRadius.HasValue)
			{
				json.Append(",\n      \"aggroRadius\": ").Append(combatant.AggroRadius.Value);
			}

			if (isBadSide && !string.IsNullOrEmpty(combatant.TriggerId))
			{
				json.Append(",\n      \"triggerId\": \"").Append(TextEscaping.JsonEscape(combatant.TriggerId)).Append('"');
			}

			if (!string.IsNullOrEmpty(combatant.CinematicId))
			{
				json.Append(",\n      \"cinematicId\": \"").Append(TextEscaping.JsonEscape(combatant.CinematicId)).Append('"');
			}

			if (!string.IsNullOrEmpty(combatant.CinematicIds))
			{
				json.Append(",\n      \"cinematicIds\": \"").Append(TextEscaping.JsonEscape(combatant.CinematicIds)).Append('"');
			}

			if (!string.IsNullOrEmpty(combatant.ForcedStates))
			{
				json.Append(",\n      \"forcedStates\": \"").Append(TextEscaping.JsonEscape(combatant.ForcedStates)).Append('"');
			}

			if (combatant.InitiativeModifierCircumstance.HasValue)
			{
				json.Append(",\n      \"initiativeModifierCircumstance\": ").Append(FormatFloat(combatant.InitiativeModifierCircumstance.Value));
			}

			if (combatant.IsLegendSpawn)
			{
				json.Append(",\n      \"isLegendSpawn\": true");
			}

			if (!string.IsNullOrEmpty(combatant.VariantId))
			{
				json.Append(",\n      \"variantId\": \"").Append(TextEscaping.JsonEscape(combatant.VariantId)).Append('"');
			}

			AppendRules(json, EncounterSpawnRule.Effective(combatant), "      ");
			json.Append("\n    }");
		}

		private static EncounterCameraModel ParseCamera(string json)
		{
			Match start = CameraPattern.Match(json);
			if (!start.Success)
			{
				return null;
			}

			int open = json.IndexOf('{', start.Index);
			int close = FindMatchingBracket(json, open);
			if (open < 0 || close < 0)
			{
				return null;
			}

			string block = json.Substring(open, close - open + 1);
			EncounterCameraModel camera = new EncounterCameraModel();
			bool hasMinX = false;
			bool hasMinY = false;
			bool hasMaxX = false;
			bool hasMaxY = false;
			foreach (Match match in ObjectFloatPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				float value;
				if (!float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "minX")
				{
					camera.MinX = value;
					hasMinX = true;
				}
				else if (key == "minY")
				{
					camera.MinY = value;
					hasMinY = true;
				}
				else if (key == "maxX")
				{
					camera.MaxX = value;
					hasMaxX = true;
				}
				else if (key == "maxY")
				{
					camera.MaxY = value;
					hasMaxY = true;
				}
				else if (key == "orthoSize")
				{
					camera.OrthoSize = value;
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(block))
			{
				if (match.Groups[1].Value == "lockZoom")
				{
					camera.LockZoom = match.Groups[2].Value == "true";
				}
			}

			if (!hasMinX || !hasMinY || !hasMaxX || !hasMaxY)
			{
				return null;
			}

			EncounterCameraRules.Normalize(camera);
			return EncounterCameraRules.HasBounds(camera) ? camera : null;
		}

		private static void AppendCamera(StringBuilder json, EncounterCameraModel camera)
		{
			json.Append("  \"camera\": {\n");
			json.Append("    \"minX\": ").Append(FormatFloat(camera.MinX)).Append(",\n");
			json.Append("    \"minY\": ").Append(FormatFloat(camera.MinY)).Append(",\n");
			json.Append("    \"maxX\": ").Append(FormatFloat(camera.MaxX)).Append(",\n");
			json.Append("    \"maxY\": ").Append(FormatFloat(camera.MaxY)).Append(",\n");
			json.Append("    \"lockZoom\": ").Append(camera.LockZoom ? "true" : "false");
			if (camera.OrthoSize.HasValue)
			{
				json.Append(",\n    \"orthoSize\": ").Append(FormatFloat(camera.OrthoSize.Value));
			}

			json.Append("\n  }");
		}

		private static string FormatFloat(float value)
		{
			return value.ToString("0.###", CultureInfo.InvariantCulture);
		}

		/// <summary>Parses a nested <c>rules</c> array out of an object block so leftover scalar keys cannot leak from rule payloads.</summary>
		private static string ExtractRules(string block, List<EncounterSpawnRule> dest)
		{
			if (dest == null)
			{
				return block ?? string.Empty;
			}

			dest.Clear();
			if (string.IsNullOrEmpty(block))
			{
				return string.Empty;
			}

			Match array = RulesPattern.Match(block);
			if (!array.Success)
			{
				return block;
			}

			int start = block.IndexOf('[', array.Index);
			int end = FindMatchingBracket(block, start);
			if (start < 0 || end < 0)
			{
				return block;
			}

			foreach (string item in SplitTopObjects(block.Substring(start + 1, end - start - 1)))
			{
				EncounterSpawnRule rule = ParseSpawnRule(item);
				if (rule != null)
				{
					dest.Add(rule);
				}
			}

			return block.Remove(array.Index, end - array.Index + 1);
		}

		private static EncounterSpawnRule ParseSpawnRule(string block)
		{
			string id = string.Empty;
			string type = string.Empty;
			string questContext = string.Empty;
			float? chance = null;
			int? weight = null;
			int? darknessMin = null;
			int? darknessMax = null;
			bool? notInQuest = null;
			foreach (Match match in ObjectStringPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "id")
				{
					id = value;
				}
				else if (key == "type")
				{
					type = value;
				}
				else if (key == "questContext")
				{
					questContext = value;
				}
			}

			if (!EncounterSpawnRule.IsKnownType(type))
			{
				return null;
			}

			foreach (Match match in ObjectFloatPattern.Matches(block))
			{
				if (match.Groups[1].Value != "chance")
				{
					continue;
				}

				float value;
				if (float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
				{
					chance = value;
				}
			}

			foreach (Match match in ObjectIntPattern.Matches(block))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "weight" && value > 0)
				{
					weight = value;
				}
				else if (key == "darknessMin")
				{
					darknessMin = value;
				}
				else if (key == "darknessMax")
				{
					darknessMax = value;
				}
				else if (key == "chance" && !chance.HasValue)
				{
					chance = value;
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(block))
			{
				if (match.Groups[1].Value == "notInQuest")
				{
					notInQuest = match.Groups[2].Value == "true";
				}
			}

			if (string.IsNullOrEmpty(id) || !LegalIdPattern.IsMatch(id))
			{
				id = MintCombatantId(type, null);
			}

			EncounterSpawnRule rule = new EncounterSpawnRule
			{
				Id = id,
				Type = type
			};
			if (string.Equals(type, EncounterSpawnRule.TypeChance, StringComparison.Ordinal))
			{
				rule.Chance = chance;
			}
			else if (string.Equals(type, EncounterSpawnRule.TypeWeight, StringComparison.Ordinal))
			{
				rule.Weight = weight;
			}
			else if (string.Equals(type, EncounterSpawnRule.TypeQuestContext, StringComparison.Ordinal))
			{
				rule.QuestContext = questContext ?? string.Empty;
			}
			else if (string.Equals(type, EncounterSpawnRule.TypeDarkness, StringComparison.Ordinal))
			{
				rule.DarknessMin = darknessMin;
				rule.DarknessMax = darknessMax;
			}
			else if (string.Equals(type, EncounterSpawnRule.TypeNotInQuest, StringComparison.Ordinal))
			{
				rule.NotInQuest = notInQuest ?? true;
			}

			return rule;
		}

		private static void AppendRules(StringBuilder json, List<EncounterSpawnRule> rules, string indent)
		{
			if (json == null || rules == null || rules.Count == 0)
			{
				return;
			}

			json.Append(",\n").Append(indent).Append("\"rules\": [\n");
			int written = 0;
			for (int i = 0; i < rules.Count; i++)
			{
				EncounterSpawnRule rule = rules[i];
				if (rule == null || !EncounterSpawnRule.IsKnownType(rule.Type))
				{
					continue;
				}

				if (written > 0)
				{
					json.Append(",\n");
				}

				AppendSpawnRule(json, rule, indent + "  ");
				written++;
			}

			json.Append('\n').Append(indent).Append(']');
		}

		private static void AppendSpawnRule(StringBuilder json, EncounterSpawnRule rule, string indent)
		{
			json.Append(indent).Append("{ \"id\": \"").Append(TextEscaping.JsonEscape(rule.Id ?? string.Empty)).Append('"');
			json.Append(", \"type\": \"").Append(TextEscaping.JsonEscape(rule.Type ?? string.Empty)).Append('"');
			if (string.Equals(rule.Type, EncounterSpawnRule.TypeChance, StringComparison.Ordinal) && rule.Chance.HasValue)
			{
				json.Append(", \"chance\": ").Append(FormatFloat(rule.Chance.Value));
			}
			else if (string.Equals(rule.Type, EncounterSpawnRule.TypeWeight, StringComparison.Ordinal)
				&& rule.Weight.HasValue && rule.Weight.Value > 0)
			{
				json.Append(", \"weight\": ").Append(rule.Weight.Value);
			}
			else if (string.Equals(rule.Type, EncounterSpawnRule.TypeQuestContext, StringComparison.Ordinal)
				&& !string.IsNullOrEmpty(rule.QuestContext))
			{
				json.Append(", \"questContext\": \"").Append(TextEscaping.JsonEscape(rule.QuestContext)).Append('"');
			}
			else if (string.Equals(rule.Type, EncounterSpawnRule.TypeDarkness, StringComparison.Ordinal))
			{
				if (rule.DarknessMin.HasValue)
				{
					json.Append(", \"darknessMin\": ").Append(rule.DarknessMin.Value);
				}

				if (rule.DarknessMax.HasValue)
				{
					json.Append(", \"darknessMax\": ").Append(rule.DarknessMax.Value);
				}
			}
			else if (string.Equals(rule.Type, EncounterSpawnRule.TypeNotInQuest, StringComparison.Ordinal))
			{
				bool value = !rule.NotInQuest.HasValue || rule.NotInQuest.Value;
				json.Append(", \"notInQuest\": ").Append(value ? "true" : "false");
			}

			json.Append(" }");
		}

		private static EncounterCinematicModel ParseCinematicModel(string block)
		{
			EncounterCinematicModel model = new EncounterCinematicModel();
			string scalars = ExtractSteps(block, model.Steps);
			foreach (Match match in ObjectStringPattern.Matches(scalars))
			{
				if (match.Groups[1].Value == "id")
				{
					model.Id = Unescape(match.Groups[2].Value);
				}
			}

			if (string.IsNullOrEmpty(model.Id))
			{
				return null;
			}

			return model;
		}

		private static void AppendCinematicModel(StringBuilder json, EncounterCinematicModel model, string indent)
		{
			if (model == null)
			{
				return;
			}

			json.Append(indent).Append("{ \"id\": \"").Append(TextEscaping.JsonEscape(model.Id ?? string.Empty)).Append('"');
			AppendSteps(json, model.Steps, indent + "  ");
			json.Append('\n').Append(indent).Append('}');
		}

		private static void AppendSteps(StringBuilder json, List<EncounterCinematicStep> steps, string indent)
		{
			json.Append(",\n").Append(indent).Append("\"steps\": [");
			if (steps != null && steps.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < steps.Count; i++)
				{
					AppendCinematicStep(json, steps[i], indent + "  ");
					if (i + 1 < steps.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append(indent);
			}

			json.Append(']');
		}

		/// <summary>Parses a nested <c>steps</c> array out of a cinematic-model block, matching <see cref="ExtractRules"/>'s pattern so leftover keys cannot leak.</summary>
		private static string ExtractSteps(string block, List<EncounterCinematicStep> dest)
		{
			return ExtractStepNodes(block, StepsPattern, dest);
		}

		/// <summary>Parses a nested <c>children</c> array out of a cinematic-step block. Recurses through <see cref="ParseCinematicStep"/> for arbitrary tree depth.</summary>
		private static string ExtractChildren(string block, List<EncounterCinematicStep> dest)
		{
			return ExtractStepNodes(block, ChildrenPattern, dest);
		}

		private static string ExtractStepNodes(string block, Regex pattern, List<EncounterCinematicStep> dest)
		{
			if (dest == null)
			{
				return block ?? string.Empty;
			}

			dest.Clear();
			if (string.IsNullOrEmpty(block))
			{
				return string.Empty;
			}

			Match array = pattern.Match(block);
			if (!array.Success)
			{
				return block;
			}

			int start = block.IndexOf('[', array.Index);
			int end = FindMatchingBracket(block, start);
			if (start < 0 || end < 0)
			{
				return block;
			}

			foreach (string item in SplitTopObjects(block.Substring(start + 1, end - start - 1)))
			{
				EncounterCinematicStep step = ParseCinematicStep(item);
				if (step != null)
				{
					dest.Add(step);
				}
			}

			return block.Remove(array.Index, end - array.Index + 1);
		}

		private static EncounterCinematicStep ParseCinematicStep(string block)
		{
			EncounterCinematicStep step = new EncounterCinematicStep();
			string scalars = ExtractChildren(block, step.Children);

			string kind = string.Empty;
			foreach (Match match in ObjectStringPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				string value = Unescape(match.Groups[2].Value);
				if (key == "kind")
				{
					kind = value;
				}
				else if (key == "actor")
				{
					step.Actor = value;
				}
				else if (key == "clip")
				{
					step.Clip = value;
				}
				else if (key == "face")
				{
					step.Face = value;
				}
				else if (key == "text")
				{
					step.Text = value;
				}
				else if (key == "commentId")
				{
					step.CommentId = value;
				}
				else if (key == "cameraTarget")
				{
					step.CameraTarget = value;
				}
			}

			if (!EncounterCinematicStep.IsKnownKind(kind))
			{
				return null;
			}

			step.Kind = kind;

			foreach (Match match in ObjectIntPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				int value;
				if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					continue;
				}

				if (key == "dCol")
				{
					step.DCol = value;
				}
				else if (key == "dRow")
				{
					step.DRow = value;
				}
				else if (key == "col")
				{
					step.Col = value;
				}
				else if (key == "row")
				{
					step.Row = value;
				}
			}

			foreach (Match match in ObjectFloatPattern.Matches(scalars))
			{
				if (match.Groups[1].Value != "seconds")
				{
					continue;
				}

				float value;
				if (float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
				{
					step.Seconds = value;
				}
			}

			foreach (Match match in ObjectBoolPattern.Matches(scalars))
			{
				string key = match.Groups[1].Value;
				bool value = match.Groups[2].Value == "true";
				if (key == "running")
				{
					step.Running = value;
				}
				else if (key == "absolute")
				{
					step.Absolute = value;
				}
				else if (key == "visible")
				{
					step.Visible = value;
				}
			}

			if (!EncounterCinematicStep.IsGroupKind(step.Kind))
			{
				step.Children.Clear();
			}

			return step;
		}

		private static void AppendCinematicStep(StringBuilder json, EncounterCinematicStep step, string indent)
		{
			if (step == null || !EncounterCinematicStep.IsKnownKind(step.Kind))
			{
				return;
			}

			json.Append(indent).Append("{ \"kind\": \"").Append(TextEscaping.JsonEscape(step.Kind)).Append('"');
			if (!string.IsNullOrEmpty(step.Actor))
			{
				json.Append(", \"actor\": \"").Append(TextEscaping.JsonEscape(step.Actor)).Append('"');
			}

			if (string.Equals(step.Kind, EncounterCinematicStep.KindMove, StringComparison.Ordinal))
			{
				if (step.Absolute)
				{
					json.Append(", \"absolute\": true");
					json.Append(", \"col\": ").Append(step.Col);
					json.Append(", \"row\": ").Append(step.Row);
				}
				else
				{
					json.Append(", \"dCol\": ").Append(step.DCol);
					json.Append(", \"dRow\": ").Append(step.DRow);
				}

				if (step.Running)
				{
					json.Append(", \"running\": true");
				}
			}
			else if (string.Equals(step.Kind, EncounterCinematicStep.KindWait, StringComparison.Ordinal)
				|| string.Equals(step.Kind, EncounterCinematicStep.KindComment, StringComparison.Ordinal))
			{
				json.Append(", \"seconds\": ").Append(FormatFloat(step.Seconds));
			}

			if (string.Equals(step.Kind, EncounterCinematicStep.KindAnimate, StringComparison.Ordinal)
				&& !string.IsNullOrEmpty(step.Clip))
			{
				json.Append(", \"clip\": \"").Append(TextEscaping.JsonEscape(step.Clip)).Append('"');
			}

			if (string.Equals(step.Kind, EncounterCinematicStep.KindFace, StringComparison.Ordinal)
				&& !string.IsNullOrEmpty(step.Face))
			{
				json.Append(", \"face\": \"").Append(TextEscaping.JsonEscape(step.Face)).Append('"');
			}

			if (string.Equals(step.Kind, EncounterCinematicStep.KindComment, StringComparison.Ordinal))
			{
				if (!string.IsNullOrEmpty(step.Text))
				{
					json.Append(", \"text\": \"").Append(TextEscaping.JsonEscape(step.Text)).Append('"');
				}

				if (!string.IsNullOrEmpty(step.CommentId))
				{
					json.Append(", \"commentId\": \"").Append(TextEscaping.JsonEscape(step.CommentId)).Append('"');
				}
			}

			if (string.Equals(step.Kind, EncounterCinematicStep.KindCamera, StringComparison.Ordinal)
				&& !string.IsNullOrEmpty(step.CameraTarget))
			{
				json.Append(", \"cameraTarget\": \"").Append(TextEscaping.JsonEscape(step.CameraTarget)).Append('"');
			}

			if (string.Equals(step.Kind, EncounterCinematicStep.KindBars, StringComparison.Ordinal)
				|| string.Equals(step.Kind, EncounterCinematicStep.KindCurtain, StringComparison.Ordinal)
				|| string.Equals(step.Kind, EncounterCinematicStep.KindHud, StringComparison.Ordinal))
			{
				json.Append(", \"visible\": ").Append(step.Visible ? "true" : "false");
			}

			if (EncounterCinematicStep.IsGroupKind(step.Kind))
			{
				AppendChildren(json, step.Children, indent + "  ");
			}

			json.Append(" }");
		}

		private static void AppendChildren(StringBuilder json, List<EncounterCinematicStep> children, string indent)
		{
			json.Append(",\n").Append(indent).Append("\"children\": [");
			if (children != null && children.Count > 0)
			{
				json.Append('\n');
				for (int i = 0; i < children.Count; i++)
				{
					AppendCinematicStep(json, children[i], indent + "  ");
					if (i + 1 < children.Count)
					{
						json.Append(',');
					}

					json.Append('\n');
				}

				json.Append(indent);
			}

			json.Append(']');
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

		private static string LegalizeStem(string stem)
		{
			if (string.IsNullOrEmpty(stem))
			{
				return "combatant";
			}

			StringBuilder text = new StringBuilder();
			foreach (char raw in stem.Trim().ToLowerInvariant())
			{
				if ((raw >= 'a' && raw <= 'z') || (raw >= '0' && raw <= '9') || raw == '_')
				{
					text.Append(raw);
				}
				else if (text.Length > 0 && text[text.Length - 1] != '_')
				{
					text.Append('_');
				}
			}

			while (text.Length > 0 && text[0] == '_')
			{
				text.Remove(0, 1);
			}

			while (text.Length > 0 && text[text.Length - 1] == '_')
			{
				text.Length--;
			}

			if (text.Length == 0)
			{
				return "combatant";
			}

			if (text[0] < 'a' || text[0] > 'z')
			{
				text.Insert(0, 'c');
			}

			return text.ToString();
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
