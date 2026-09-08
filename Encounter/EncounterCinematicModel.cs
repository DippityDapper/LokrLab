using System;

namespace LokrLab.Encounter
{
	/// <summary>
	/// One node in a cinematic sequence tree. A leaf (<see cref="Kind"/> is not <see cref="KindSequence"/>
	/// or <see cref="KindParallel"/>) performs one action; a group node holds <see cref="Children"/> played
	/// in order (<see cref="KindSequence"/>) or together (<see cref="KindParallel"/>). Schema v26.
	/// </summary>
	/// <remarks>
	/// Encounter Creator Phase 27–29. Relative moves stay the default
	/// (<see cref="DCol"/>/<see cref="DRow"/> from the actor's live hex). Phase 29 adds optional
	/// absolute <see cref="Col"/>/<see cref="Row"/> when <see cref="Absolute"/> is true — Lab's
	/// stand-in for vanilla <c>MoveCinematicUnit(cinematicId, posId)</c>. <see cref="KindStartFight"/>
	/// is legal only inside an encounter's <c>OnStartCinematic</c> sequence; the compiler ignores it
	/// everywhere else.
	/// </remarks>
	internal sealed class EncounterCinematicStep
	{
		/// <summary>Actor walks a relative delta or, when <see cref="Absolute"/>, to a fixed hex.</summary>
		internal const string KindMove = "move";

		/// <summary>Pause the sequence for <see cref="Seconds"/>.</summary>
		internal const string KindWait = "wait";

		/// <summary>Play an animation clip on <see cref="Actor"/> instantly.</summary>
		internal const string KindAnimate = "animate";

		/// <summary>Flip <see cref="Actor"/> to face <see cref="Face"/> (<c>Left</c>/<c>Right</c>, or another actor id).</summary>
		internal const string KindFace = "face";

		/// <summary>Speech balloon on <see cref="Actor"/> showing <see cref="Text"/> for <see cref="Seconds"/>.</summary>
		internal const string KindComment = "comment";

		/// <summary>Camera follows <see cref="CameraTarget"/> (an actor id, or <c>GoodSide</c>/<c>BadSide</c>).</summary>
		internal const string KindCamera = "camera";

		/// <summary>Letterbox bars visibility (<see cref="Visible"/>).</summary>
		internal const string KindBars = "bars";

		/// <summary>Vanilla <c>ScreenHUD/Curtain</c> visibility (<see cref="Visible"/> true lowers it -- see <c>CinematicHelper.SetCurtain</c>).</summary>
		internal const string KindCurtain = "curtain";

		/// <summary>Ingame HUD visibility (<see cref="Visible"/>).</summary>
		internal const string KindHud = "hud";

		/// <summary>Unblocks the fight (vanilla <c>CinematicHelper.StartFight</c>). Legal only in <c>OnStartCinematic</c>.</summary>
		internal const string KindStartFight = "startFight";

		/// <summary><see cref="Children"/> play in order, one at a time.</summary>
		internal const string KindSequence = "sequence";

		/// <summary><see cref="Children"/> all play together; the node finishes when every child does.</summary>
		internal const string KindParallel = "parallel";

		/// <summary>One of the <c>Kind*</c> constants.</summary>
		internal string Kind = string.Empty;

		/// <summary>Actor id: <c>hero:N</c>, <c>cinematic:&lt;id&gt;</c>, <c>combatant:&lt;rowId&gt;</c>, <c>trigger</c>, or <c>nontrigger:N</c>. Used by move/animate/face/comment.</summary>
		internal string Actor = string.Empty;

		/// <summary>Column delta from the actor's own current hex. <see cref="KindMove"/> only; ignored when <see cref="Absolute"/>.</summary>
		internal int DCol;

		/// <summary>Row delta from the actor's own current hex. <see cref="KindMove"/> only; ignored when <see cref="Absolute"/>.</summary>
		internal int DRow;

		/// <summary>True when <see cref="KindMove"/> walks to <see cref="Col"/>/<see cref="Row"/> instead of a self-relative delta.</summary>
		internal bool Absolute;

		/// <summary>Absolute destination column (live OffsetCoord). <see cref="KindMove"/> when <see cref="Absolute"/>.</summary>
		internal int Col;

		/// <summary>Absolute destination row (live OffsetCoord). <see cref="KindMove"/> when <see cref="Absolute"/>.</summary>
		internal int Row;

		/// <summary>Run instead of walk. <see cref="KindMove"/> only.</summary>
		internal bool Running;

		/// <summary>Duration in seconds. <see cref="KindWait"/>/<see cref="KindComment"/>.</summary>
		internal float Seconds;

		/// <summary>Animation clip name. <see cref="KindAnimate"/> only.</summary>
		internal string Clip = string.Empty;

		/// <summary><c>Left</c>, <c>Right</c>, or another actor id to face toward. <see cref="KindFace"/> only.</summary>
		internal string Face = string.Empty;

		/// <summary>Speech balloon text (English source; other locales live in the encounter's own <c>localizations/&lt;suffix&gt;.txt</c>, keyed off <see cref="CommentId"/>). <see cref="KindComment"/> only.</summary>
		internal string Text = string.Empty;

		/// <summary>
		/// Stable random token identifying this <see cref="KindComment"/> step's own loc line
		/// (<see cref="LokrLab.LabCatalogRules.EncounterCommentLocKey"/>), independent of its
		/// position in the step tree so reordering/nesting never orphans a translation. Minted
		/// lazily by the Setup step editor the first time a comment step is actually drawn; empty
		/// for every other <see cref="Kind"/>.
		/// </summary>
		internal string CommentId = string.Empty;

		/// <summary>Actor id or <c>GoodSide</c>/<c>BadSide</c> group token. <see cref="KindCamera"/> only.</summary>
		internal string CameraTarget = string.Empty;

		/// <summary>Target visibility. <see cref="KindBars"/>/<see cref="KindCurtain"/>/<see cref="KindHud"/>.</summary>
		internal bool Visible;

		/// <summary>Child nodes. <see cref="KindSequence"/>/<see cref="KindParallel"/> only; empty otherwise.</summary>
		internal System.Collections.Generic.List<EncounterCinematicStep> Children =
			new System.Collections.Generic.List<EncounterCinematicStep>();

		/// <summary>All legal <see cref="Kind"/> values, in Setup add-menu order.</summary>
		internal static readonly string[] AllKinds =
		{
			KindMove,
			KindWait,
			KindAnimate,
			KindFace,
			KindComment,
			KindCamera,
			KindBars,
			KindCurtain,
			KindHud,
			KindStartFight,
			KindSequence,
			KindParallel
		};

		/// <summary>True when <paramref name="kind"/> is one of the <c>Kind*</c> constants.</summary>
		internal static bool IsKnownKind(string kind)
		{
			if (string.IsNullOrEmpty(kind))
			{
				return false;
			}

			for (int i = 0; i < AllKinds.Length; i++)
			{
				if (string.Equals(AllKinds[i], kind, StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>True when <see cref="Kind"/> is <see cref="KindSequence"/> or <see cref="KindParallel"/> (carries <see cref="Children"/>, not a leaf action).</summary>
		internal static bool IsGroupKind(string kind)
		{
			return string.Equals(kind, KindSequence, StringComparison.Ordinal)
				|| string.Equals(kind, KindParallel, StringComparison.Ordinal);
		}
	}

	/// <summary>
	/// One named cinematic sequence in <c>encounter.json</c> -- a root, implicitly-sequential list of
	/// <see cref="EncounterCinematicStep"/> nodes. Referenced by id from
	/// <see cref="EncounterFileModel.OnStartCinematic"/> and from a pocket's <see cref="EncounterPocketModel.Cinematic"/>.
	/// Schema v26.
	/// </summary>
	internal sealed class EncounterCinematicModel
	{
		/// <summary>Unique legal slug inside this encounter.</summary>
		internal string Id = string.Empty;

		/// <summary>Root steps, played in order (an implicit top-level <c>sequence</c>).</summary>
		internal System.Collections.Generic.List<EncounterCinematicStep> Steps =
			new System.Collections.Generic.List<EncounterCinematicStep>();
	}
}
