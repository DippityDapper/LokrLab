using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>
	/// Pure, unit-tested collision policy for a merged set of <see cref="AtlasAdventureNodeModel"/>s
	/// targeting the same atlas -- atlas-creator.md's "Already decided" table. Runs uniformly over the
	/// whole merged set (an Owner atlas's own core nodes plus every matching Extension's nodes), with
	/// no special-casing of which side contributed a node -- simpler, and equally safe even for an
	/// Owner author's own placement mistakes.
	/// </summary>
	internal static class AtlasCollisionRules
	{
		/// <summary>
		/// World-space distance below which two nodes are considered visually overlapping. Not tied to
		/// any specific art asset's real pixel size (no per-atlas art scale is fixed yet) -- a
		/// deliberately generous default that a later Setup-board pass can expose as configurable once
		/// real polaroid art sizes are known.
		/// </summary>
		internal const float DefaultCollisionRadius = 1.5f;

		/// <summary>
		/// Filters <paramref name="nodes"/> down to a collision-free set: blank-<c>AdventureId</c>
		/// placeholders pass through untouched (excluded from collision checks entirely, per the
		/// "hot swap" design), and among the rest, a deterministic alphabetical-by-<c>AdventureId</c>
		/// winner is kept for each overlapping cluster while every other member is skipped and
		/// reported in <paramref name="warnings"/>.
		/// </summary>
		internal static List<AtlasAdventureNodeModel> ResolveCollisions(
			IEnumerable<AtlasAdventureNodeModel> nodes,
			out List<string> warnings,
			float collisionRadius = DefaultCollisionRadius)
		{
			warnings = new List<string>();
			List<AtlasAdventureNodeModel> result = new List<AtlasAdventureNodeModel>();
			if (nodes == null)
			{
				return result;
			}

			List<AtlasAdventureNodeModel> placeholders = new List<AtlasAdventureNodeModel>();
			List<AtlasAdventureNodeModel> candidates = new List<AtlasAdventureNodeModel>();
			foreach (AtlasAdventureNodeModel node in nodes)
			{
				if (node == null)
				{
					continue;
				}

				if (string.IsNullOrEmpty(node.AdventureId))
				{
					placeholders.Add(node);
				}
				else
				{
					candidates.Add(node);
				}
			}

			// Deterministic tiebreak order: lower AdventureId always wins regardless of input order.
			candidates.Sort((a, b) => string.CompareOrdinal(a.AdventureId, b.AdventureId));

			List<AtlasAdventureNodeModel> kept = new List<AtlasAdventureNodeModel>();
			foreach (AtlasAdventureNodeModel candidate in candidates)
			{
				AtlasAdventureNodeModel collidesWith = null;
				foreach (AtlasAdventureNodeModel existing in kept)
				{
					if (Distance(candidate, existing) < collisionRadius)
					{
						collidesWith = existing;
						break;
					}
				}

				if (collidesWith != null)
				{
					warnings.Add("Atlas node collision: '" + candidate.AdventureId
						+ "' skipped -- overlaps '" + collidesWith.AdventureId
						+ "' (kept, alphabetically first).");
				}
				else
				{
					kept.Add(candidate);
				}
			}

			result.AddRange(placeholders);
			result.AddRange(kept);
			return result;
		}

		private static float Distance(AtlasAdventureNodeModel a, AtlasAdventureNodeModel b)
		{
			float dx = a.X - b.X;
			float dy = a.Y - b.Y;
			return (float)Math.Sqrt(dx * dx + dy * dy);
		}
	}
}
