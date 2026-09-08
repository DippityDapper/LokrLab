# Encounter Lab hover copy

Edit this file (or `Mods/LokrLab/encounter-hover.md`) without a rebuild.
Each `## key` section: first line is the title, the rest is the body.
Overlay keys replace these.

## encounter.create.Name
Create name
Display name on `project.json`. Not the folder id. Sandbox and the Project Browser show this.

## encounter.create.Slug
Create slug
Human stem of the minted folder id under `Mods/LokrLab/LokrEncounterLab/`. Must start with a letter.

## encounter.create.SlugAuto
Slug Auto
Fills slug from Name while on.

## encounter.create.Alias
Create alias
`$alias` key written to this folder's aliases.json. Same rules as Character.

## encounter.create.AliasAuto
Alias Auto
Copies the slug while on.

## encounter.create.IdPreview
Create id preview
Folder id is minted `slug_token`. That id is the Encounter project id, not a unit id.

## encounter.create.Blank
Blank floor
New encounters write `tilesDefault` false. Show board strips the template Tilemap. Unblock hexes, then paint from the Node Tree. Old files without the key keep the host floor.

## encounter.template
Template
`templates` prefab name loaded by the fight embed. Picker is empty-enough hosts only: `fighttesterempty` (open field) and `combat_bridge` (bridge, no enemy spawns). `combat_wip` looks like the default. `combat_blank` is not empty. Sandbox uses the in-memory name (no auto-save).

## encounter.locked
Lock as campaign override
When on and Template names a real vanilla room, this project's combatants and decorations replace that room's shipped composition for a real campaign fight, not just Setup/Sandbox — heroes are repositioned from the real save-backed party, enemies/decorations spawn from this file, and props/floor/camera stay vanilla. Off by default; importing or editing a room never turns this on by itself. Deleting or unlocking the folder reverts to the shipped room on the next fight load.

## encounter.exploration.Enabled
Exploration
When on, Sandbox parks every BadSide combatant (excluded from the initiative bar and turn order) until a pocket aggroes. Off is today's instant fight — every combatant joins initiative immediately. Default off; existing files are unaffected.

## encounter.exploration.DefaultAggroRadius
Default aggro radius (hexes; a combatant's own radius wins if set)
Hex-distance trigger used by any BadSide combatant that doesn't set its own Aggro radius. Default 4. Only matters while Exploration is on.

## encounter.music
Music
WAV played through ModAPI.Audio when Sandbox starts this encounter (copied into music/), or a vanilla MasterAudio track from the Music playlist / HUD music groups. (default) leaves vanilla fight music. Stop music ends both Lab WAV and the vanilla playlist.

## encounter.combatants.Add
Add Combatant
Opens the Variants catalogue. Select a card for Stand preview, then Add or double-click. Adding from a named variant assigns the new row to that variant; adding from Variants or Ungrouped leaves it always-spawn. Empty list is legal to save. Sandbox refuses zero GoodSide.

## encounter.variants.Add
Add Variant
Mints a named spawn-rule group. Combatants nested under it spawn when that variant's chance / quest / darkness / not-in-quest rules pass. Empty rules mean the members always spawn (a named view group).

## encounter.ungrouped
Ungrouped
Always-spawn combatants. Not assigned to a named variant. Select this folder (or Variants / the encounter root) to show the unfiltered Setup board. Select a combatant or decoration to load that row's variant.

## encounter.variant.Name
Variant name
Label in the Node Tree. Does not change the variant id.

## encounter.variant.Chance
Chance (0-1)
Vanilla `variant-chance`. Spawn **fails** when a 0-1 roll is **below** this value — the same comparison vanilla uses, so a higher number skips more often, not less. One independent roll per owner (this unit, or this variant for every member that reaches the rule). Setup never rolls; Sandbox and campaign do. Cannot share an owner with Weight.

## encounter.variant.Weight
Weight
Lab-only. Every owner (a combatant with its own weight, or a variant whose weight rule was reached) that reaches a weight rule shares one pool: total is the sum of those weights, then a roll from 1 to that total picks exactly one winner. A 7 and a 10 make a 17 pool (1-7 first, 8-17 second). File order is variant owners first, then combatant owners. A variant win still spawns every member that reached that variant weight rule. Members that already granted from an earlier unit rule do not join the variant's slice. Setup never rolls; Sandbox and campaign do. Cannot share an owner with Chance.

## encounter.variant.QuestContext
Quest context (key=value)
Vanilla `variant-quest-context`. Campaign matches this against live quest bag values. Sandbox treats the selected variant as the resolved context. Empty means no quest-context gate. May appear more than once on one owner.

## encounter.variant.Darkness
Darkness min / max
Vanilla `variant-darkness-min` / `variant-darkness-max`. Campaign compares the live map darkness (`MapManager.DarknessLevel`, the eye on the map HUD). Sandbox does not simulate a map, so darkness rules pass there. Empty means no band. One darkness rule per owner.

## encounter.variant.NotInQuest
Not in quest
Vanilla `notInQuest`. When on, the rule fails in a live campaign quest fight and passes in the editor. One not-in-quest rule per owner.

## encounter.rules.Add
Add rule
Adds a spawn rule to this variant or combatant. Unique types (chance, weight, darkness, not-in-quest) can only appear once; quest context may repeat. Chance and weight cannot share an owner — the other stays visible but is not clickable. Spawn walks this unit's rules first, then the assigned variant's rules; the first rule that grants wins. An empty unit list falls through to the variant. Empty on both means always spawn. Cards start collapsed.

## encounter.combatant.Variant
Variant
Named spawn-rule group, or Ungrouped (always spawn). Changing this moves the row in the Node Tree. Same-hex members of different variants exclusive-pick at spawn.

## encounter.decoration.Variant
Variant
Named spawn-rule group, or Ungrouped. Decorations stay in the Decorations folder; this only assigns which rules gate them.

## encounter.catalogue.Search
Search
Filters catalogue cards by display name and/or id. Case-insensitive substring.

## encounter.catalogue.Add
Add selected
Appends the highlighted catalogue card. Select a card first. Double-click a card does the same. Drag a card onto a Setup hex to add and place it. A ghost follows the cursor while the card is out of the list. Release off the hole does not add.

## encounter.catalogue.Preview
Preview
Characters and units play the Stand clip (or the first animation). Props show the scenario prefab. One live preview for the selected card, not one exo per row.

## encounter.terrains.Import
Import from stage
Scan another `templates` prefab and add terrains that have hex floor art. Same terrain id from two stages is legal — the tile stamp stores the source template.

## encounter.terrains.Custom
Add custom terrain
Mints a named stub (`custom_N`) for later art. Cannot paint until sprites exist. Import from a stage to stamp floor tiles now.

## encounter.terrain.Name
Terrain name
Display label in the Node Tree. Does not change the vanilla `terrainId`.

## encounter.terrain.Source
Terrain source
`template` is this encounter's host room. `import` is another stage prefab. `custom` is a Lab stub with no floor art yet.

## encounter.terrain.Use
Use for Paint
Selects this terrain and switches Setup to Paint Terrain. Then left-drag on the board.

## encounter.terrain.Remove
Remove Terrain
Drops an import or custom row. Host template rows stay — the next scan puts them back.

## encounter.pockets.Add
Add Pocket
Mints a new pocket id, adds it to the catalog, and selects the new row. Assign combatants and a trigger to it. Aggro, a painted trigger hex, or hitting a parked member all run this pocket's Music / Cinematic.

## encounter.pocket.Rename
Id (rename)
Changes the pocket's id and updates every combatant's Pocket field and every trigger's Pocket field that referenced the old id. Must be a legal, unused slug.

## encounter.pocket.Music
Music
WAV or vanilla MasterAudio track played when this pocket wakes (aggro, trigger hex, or a hit on a parked member). Browse copies a WAV into music/. Vanilla entries come from the Music playlist and HUD music groups. (default) leaves the current track. Stop music ends both. Empty means no music change.

## encounter.pocket.Cinematic
Cinematic
Named cinematic sequence to play when this pocket wakes. (none) means no cinematic on wake.

## encounter.pocket.Remove
Remove Pocket
Drops the catalog row and clears it from every combatant's Pocket field and every trigger's Pocket field (those combatants fall back to waking alone).

## encounter.triggers.Add
Add Trigger
Mints a new trigger id, adds it to the catalog, arms the Trigger tool with it, and selects the new row. Left-drag on the board to paint it.

## encounter.trigger.Rename
Id (rename)
Changes the trigger's id and updates every painted hex and every combatant's Trigger field that referenced the old id. Must be a legal, unused slug.

## encounter.trigger.Pocket
Pocket this trigger wakes
Optional dropdown of catalog pockets. When set, entering the painted region wakes that pocket (the pocket's Music / Cinematic play), the same as aggro or hitting a parked member. Blank means this trigger only wakes combatants that individually set it in their own Trigger field. Music and cinematic are authored on the pocket, not on the trigger.

## encounter.trigger.Paint
Paint
Selects this trigger and switches Setup to the Trigger tool. Left-drag paints, right-drag erases. Shows immediately as the red overlay, even before hovering.

## encounter.trigger.Remove
Remove Trigger
Drops the catalog row, clears every painted hex with this id, and clears it from any combatant's Trigger field (those combatants fall back to their Aggro radius).

## encounter.onStartCinematic
OnStart Cinematic
Named cinematic sequence played right before the fight actually starts, matching vanilla's own OnStart cinematics. Its own `startFight` step is what actually unblocks the fight -- until then the fight stays gated the same way a real vanilla room's authored intro gates it.

## encounter.cinematics.Add
Add Cinematic
Mints a new, empty cinematic sequence. Add steps to it, then reference its id from the encounter's OnStart Cinematic field or from a pocket's Cinematic field.

## encounter.cinematic.Rename
Id (rename)
Changes the cinematic's id and updates the encounter's OnStart Cinematic field and every pocket's Cinematic field that referenced the old id. Must be a legal, unused slug.

## encounter.cinematic.Remove
Remove Cinematic
Drops the catalog row and clears it from the encounter's OnStart Cinematic field and any pocket's Cinematic field (those slots fall back to none).

## encounter.cinematic.step.Add
Add step
Adds a new leaf or group node to this sequence (or, inside a sequence/parallel node, to its own children). Move/wait/animate/face/comment/camera/bars/curtain/hud are leaves; sequence/parallel hold nested children; startFight is legal only in the encounter's OnStart cinematic.

## encounter.cinematic.step.Actor
Actor
Kind picker (Hero, Combatant, Cinematic tag, Trigger, Other heroes) plus a second list when the kind needs a value: Hero 1-4, this encounter's combatant ids, cinematic tags already on combatants/props/decorations, or Other hero 1-3. `trigger` is the GoodSide unit that woke the pocket. `nontrigger:N` is the Nth live party member that is not that trigger unit, so a parallel block can park all four heroes and still send the unknown starter somewhere else. A missing or dead actor makes this step a no-op instead of failing the whole sequence.

## encounter.cinematic.step.Delta
dCol / dRow
Hex offset from the actor's own current position at the moment this step plays -- not a fixed board position. Positive column moves right, positive row moves down, matching this encounter's own board orientation. Hidden when Absolute hex is on.

## encounter.cinematic.step.Absolute
Absolute hex
Walk to a fixed board hex (vanilla `MoveCinematicUnit` to a named marker) instead of a self-relative delta. Relative stays the default. Switching on converts the current delta into that dest hex when the actor has an authored start position. If the actor already stands on the dest when the step plays, the walk is skipped — vanilla would otherwise treat that occupied hex as impassable and step them onto a neighbor.

## encounter.cinematic.step.AbsHex
col / row
Live OffsetCoord of the dest hex for an absolute move. Same space as combatant Col/Row.

## encounter.cinematic.step.PickHex
Pick hex on board
Click a Setup hex to set this absolute move's dest. Click again to cancel. The selected cinematic's moves draw as orange paths on the board.

## encounter.cinematic.step.Running
Run (not walk)
Plays the run animation for this move instead of the walk animation. Purely cosmetic -- both use the same pathing.

## encounter.cinematic.step.Seconds
Seconds
Pause duration (wait) or speech-balloon duration (comment).

## encounter.cinematic.step.Clip
Clip
Animation clip name played instantly on the actor, e.g. Speak, Victory, Fear.

## encounter.cinematic.step.Face
Face
`Left` or `Right` flips the actor's sprite. Any other value is passed through as a raw vanilla cinematic id to face toward.

## encounter.cinematic.step.Text
Text
Speech-balloon text shown for this step's Seconds. English source; the locale chip in the field's bottom-right corner swaps this box to any other language's own translation (empty if none authored yet), stored in this encounter's own `localizations/<suffix>.txt`.

## encounter.cinematic.step.CameraTarget
Camera target
`GoodSide` or `BadSide` follows that whole side. Any other value is treated as an actor id and follows whichever side that actor is currently on -- there is no per-unit camera-follow primitive below that granularity.

## encounter.cinematic.step.Visible
Visible
Target visibility for this step's chrome (letterbox bars, the vanilla click-blocking curtain, or the ingame HUD).

## encounter.combatant.Source
Source
`character` (folder id → definition) or `unit` (vanilla / loaded unit id). Character defaults GoodSide; unit defaults BadSide. Not a live edit of the source project. Hero Spawn Point is a third option — no card to pick, just a GoodSide hex position with no fixed hero; whoever loads the encounter (Sandbox, later Adventures) spawns their character there. Encounter Sandbox Start on a spawn-only file opens a Character pick to fill the first one.

## encounter.combatant.Project
Character project
Read-only `projectId` (folder id = Definitions key). Jump switches session; no split-view. Missing folder: listed, Sandbox errors.

## encounter.combatant.UnitId
Unit id
Vanilla or loaded definition id (`BanditRaider`, …). Not a Character folder id. Unknown ids fail Sandbox spawn for that row.

## encounter.combatant.Side
Side
`GoodSide` (player) or `BadSide` (AI). Wipe: living GoodSide 0 is a loss; else living BadSide 0 is a win. `OwnSide` is not v1. Sandbox refuses zero GoodSide.

## encounter.combatant.Level
Level
1-based hero rank. Walks `nextLevelArchetype` and grants progression skills. Character / hero ranks only; unit rows ignore this in the inspector.

## encounter.combatant.Col
Col
OffsetCoord column on the **live** board (authored + LevelManager pad 8×4, plus Setup grow). Default hosts are 24×24; +W / +H can raise that to 64. Empty with row empty = Sandbox center-offset. Partial col/row warns; Sandbox rejects it. Duplicate hex: inspector warns, Sandbox rejects. `GetHexItem` clamps off-board to the edge — Sandbox rejects instead.

## encounter.combatant.Row
Row
OffsetCoord row on the live board. Same rules as Col. Do not store vanilla world `spawnPos`.

## encounter.combatant.Flipped
Flipped
Facing on the live unit (`isFlipped`). Setup preview updates immediately. Sandbox re-applies after StartFight. Default false. BadSide often wants on so they face the party.

## encounter.combatant.CinematicId
Cinematic id
Vanilla `LevelPieceConfig` `cinematicId`. Room Lua finds this unit by that string. Empty means untagged.

## encounter.combatant.CinematicIds
Cinematic ids
Vanilla `cinematicIds` (pipe-separated). Same lookup as Cinematic id; keep the raw string, do not split it in the inspector.

## encounter.combatant.ForcedStates
Forced states
Pipe-separated unit-state names enabled on spawn (`STUNNED|HIDDEN`). Empty means none. Not applied to hero spawn points.

## encounter.combatant.InitiativeModifier
Initiative modifier
Vanilla `initiativeModifierCircumstance`. Empty uses the game's default 0.

## encounter.spawnpoint.IsLegendSpawn
Legend spawn
Marks this hero slot as the required Legend position. A locked campaign override puts this slot first. Off is a normal party slot.

## encounter.spawnpoint.CinematicId
Cinematic id
Vanilla `cinematicId` on this hero slot. Room Lua can find the hero that spawned here.

## encounter.spawnpoint.CinematicIds
Cinematic ids
Vanilla `cinematicIds` (pipe-separated) on this hero slot.

## encounter.spawnpoint.InitiativeModifier
Initiative modifier
Vanilla `initiativeModifierCircumstance` for the hero that fills this slot. Empty uses the game's default 0.

## encounter.combatant.Pocket
Pocket (blank = wakes alone)
BadSide only, shown while Exploration is on. Dropdown of catalog pockets. Combatants sharing a pocket wake together the instant any one of them aggroes, a trigger hex for that pocket is entered, or a parked member is hit. Blank means this unit is its own solo pocket, keyed by its combatant id. Ignored on GoodSide rows.

## encounter.combatant.AggroRadius
Aggro radius (blank = file default)
BadSide only, shown while Exploration is on. Hex distance at which this unit's pocket wakes when a GoodSide unit gets close. Blank falls back to the encounter's Default aggro radius. A pocket wakes on whichever member's own radius triggers first. Ignored when a Trigger is set.

## encounter.combatant.TriggerId
Trigger (wins over radius when set)
BadSide only, shown while Exploration is on. Individual opt-in: when set, this unit's own pocket wakes when a GoodSide unit steps onto the trigger's painted region, instead of using its radius — independent of the trigger's own Pocket field, so a unit can use a trigger even if that trigger targets a different pocket. "None" uses the radius fields above.

## encounter.combatant.Clear
Clear placement
Clears col and row and despawns the Setup preview unit. Sandbox then uses the center-offset heuristic (GoodSide dir 3, BadSide dir 0, distance 2+slot).

## encounter.combatant.Remove
Remove Combatant
Drops this row from `encounter.json` and despawns the Setup preview unit. Does not delete the Character project or unit definition.

## encounter.setup.Restart
Restart board
Stops and reloads the Setup preview. The hole shows Loading board until the preview is ready. Entering Setup already starts the board after two frames so the tab chrome paints first. Leaving Setup unloads it. Does not call `ReopenAfterFight`. Turns, AI, and fight HUD stay off. Drag a catalogue card onto a hex to add and place. Uses in-memory payload (unsaved edits included).

## encounter.setup.Grid
Grid
Shows or hides the walk overlay. Empty blocked cells stay blank; a unit on a hex still shows the overlay. The mouse hex marker stays so you can still paint and place.

## encounter.setup.Select
Select
Click a combatant or a prop on the board to select it. Does not move anything. Empty space keeps the current pick. Use Edit Unit to place the selection.

## encounter.setup.EditUnit
Edit Unit
Moves the currently selected combatant or prop. Tap a hex to place it. Does not change which unit is selected -- switch to Select (or the Node Tree) to pick another. Combatants need a walkable cell and can grow the board. Snap props sit on a hex center. Free-move props follow the cursor in the hole. Props do not block walk -- use Draw Hex (right-drag) if the hex should be impassable.

## encounter.props.Add
Add Prop
Opens the Props catalogue. Select a deco for preview, then Add or double-click. Place does not block walk. Empty list is legal.

## encounter.prop.Prefab
Prefab
Lowercase `scenario` bundle name. Loaded the same way cinematics load generic prefabs.

## encounter.prop.Snap
Snap to grid
On: tap a hex; the deco sits on that center. Off: tap or drag in the hole; the deco sits under the cursor. Missing key in older files is on.

## encounter.prop.Col
Prop col
Live OffsetCoord column when snap is on. Empty means the prop is listed but not on the board.

## encounter.prop.Row
Prop row
Live OffsetCoord row when snap is on. Empty means the prop is listed but not on the board.

## encounter.prop.X
Prop X
World X when snap is off. Tap or drag in the hole, or type a number.

## encounter.prop.Y
Prop Y
World Y when snap is off. Tap or drag in the hole, or type a number.

## encounter.prop.Flipped
Prop flipped
Mirrors the instantiated prefab on X.

## encounter.prop.CinematicId
Cinematic id
Vanilla `cinematicId` on this prop. Room Lua can find the instantiated deco by that string.

## encounter.prop.CinematicIds
Cinematic ids
Vanilla `cinematicIds` (pipe-separated) on this prop.

## encounter.prop.Rotation
Rotation
Euler degrees applied to the instantiated prefab (`rotX` / `rotY` / `rotZ`). Sub-decorations imported from vanilla carry the child's authored rotation here.

## encounter.prop.Clear
Clear prop placement
Drops hex and world placement. The row stays in the Node Tree.

## encounter.prop.Remove
Remove Prop
Deletes this instance from the encounter. Does not delete the scenario prefab.

## encounter.decorations.Add
Add Decorative Unit
Mints a blank row. No catalogue — type a unit id in the inspector, then set its hex. Ambient units (villagers, farmers) that stand on the board with a real rig and idle animation but never join initiative. Not a Prop (static mesh) and not a Combatant (no side, never counted for win/loss).

## encounter.decoration.UnitId
Unit id
Vanilla or loaded definition id. Empty means the row is listed but does not spawn. Suggestions come from the same lookup as a combatant's unit id.

## encounter.decoration.Col
Decoration col
Live OffsetCoord column. Empty means the row is listed but not on the board.

## encounter.decoration.Row
Decoration row
Live OffsetCoord row. Empty means the row is listed but not on the board.

## encounter.decoration.Flipped
Decoration flipped
Facing on the spawned unit.

## encounter.decoration.CinematicId
Cinematic id
Vanilla `cinematicId`. Room Lua finds this decoration by that string. Empty means untagged.

## encounter.decoration.CinematicIds
Cinematic ids
Vanilla `cinematicIds` (pipe-separated). Same lookup as Cinematic id.

## encounter.decoration.ForcedStates
Forced states
Pipe-separated unit-state names enabled on spawn. Empty means none.

## encounter.decoration.InitiativeModifier
Initiative modifier
Vanilla `initiativeModifierCircumstance`. Empty uses the game's default 0.

## encounter.decoration.Clear
Clear placement
Drops the hex. The row stays in the Node Tree.

## encounter.decoration.Remove
Remove Decoration
Deletes this row from the encounter. Does not despawn a live game unit — only Setup/Sandbox preview instances.

## encounter.setup.DrawHex
Draw Hex
Left-drag paints walkable hexes. Right-drag blocks. Click or drag past the current grid (left) — the hover ghost shows the target hex, and the board grows to that cell in one stroke (cap 64). Occupied hexes refuse paint. Size is derived from walkable hexes; it is not stored.

## encounter.setup.PaintTerrain
Paint Terrain
Select a terrain in the Node Tree, then left-drag on the live board. Right-drag restores the template (or blank floor). Does not grow the board — Draw Hex first.

## encounter.setup.Trigger
Trigger
Select or add a trigger in the Node Tree, then left-drag on the live board to paint the region. Right-drag erases. Shown as a red overlay while this trigger is selected. Does not grow the board — Draw Hex first.

## encounter.setup.Camera
Camera
Drag a world-space rectangle for Sandbox pan bounds. Drag a corner or edge to resize, inside to move. Setup stays unclamped so you can frame the shot. Missing `camera` keeps Sandbox unclamped.

## encounter.camera.View
Use current view
Copies the current Setup hole frustum into Sandbox camera bounds and turns lock zoom on. Show the board first. Clear drops the object so Sandbox stays unclamped.

## encounter.camera.LockZoom
Lock zoom
When on, Sandbox ignores the mouse wheel and holds the authored ortho (clamped so the view still fits the rect).

## encounter.camera.Ortho
Ortho
Optional Sandbox orthographic size. Empty fits the rect to the Sandbox hole aspect. A value larger than the rect is clamped down.

## encounter.setup.Terrain
Terrain
Pick a terrain in the Node Tree Terrains folder. Host rooms scan on open. Import from another stage to stamp that room's hex art.

## sandbox.Level
Sandbox Level
Always Level 1, 2, or 3. Sets the first GoodSide hero (or spawn-fill character) rank for this run. Does not change the combatant's saved Level.

## sandbox.Variant
Sandbox Variant
Which named variant Start sandbox treats as the resolved quest / darkness / not-in-quest context. All variants rolls chance on every named group and lets context gates pass. Seeded from the Node Tree selection; changing the dropdown writes the same selection Setup uses.

## sandbox.Start
Start sandbox
Plays this encounter in the hole (unsaved edits included). Needs a GoodSide combatant, or a placed Hero Spawn Point plus a Character pick. Same Sandbox as Character and Ability. The Level dropdown sets that hero's rank for this run.

## sandbox.Stop
Stop sandbox
Unloads the fight hole. Leaving the workspace also stops.

## encounter.vanilla.Import
Import Vanilla Encounter
Read-only import. Reconstructs a shipped combat room's combatants, props, decorative units, walkable hexes, camera bounds, and CheckCanSpawn gates (named Variants) into a brand-new Lab Encounter project -- vanilla is never touched. Lua is not imported; see the log for the full loss-list report.
