using System;
using System.Collections.Generic;

namespace LokrLab.Adventure
{
	/// <summary>One sampled or authored 2D point used while evaluating a road spline.</summary>
	internal struct AdventureRoadKnot
	{
		/// <summary>World X.</summary>
		internal float X;

		/// <summary>World Y.</summary>
		internal float Y;

		/// <summary>Builds a knot at <paramref name="x"/>, <paramref name="y"/>.</summary>
		internal AdventureRoadKnot(float x, float y)
		{
			X = x;
			Y = y;
		}
	}

	/// <summary>Unity-free Hermite road sampling and Setup hit-tests, matching vanilla <c>Spline2D</c> curvature 0.5.</summary>
	/// <remarks>
	/// docs/roadmaps/started/adventure-creator.md Phase 5 leftover. Empty
	/// <see cref="AdventureRoadModel.Points"/> stays the existing five-point lerp so
	/// already-shipped straight roads do not change travel. Interior points are world-space
	/// knots between the two endpoints; Play feeds them to <c>Spline2DComponent</c> and a
	/// sampled <c>cachedPath</c>. Intermediates stay empty — these handles bend the road,
	/// they are not extra quest nodes.
	/// </remarks>
	internal static class AdventureRoadCurve
	{
		/// <summary>Vanilla <c>Spline2D.Curvature</c> default.</summary>
		internal const float Curvature = 0.5f;

		/// <summary>Hermite samples per knot segment when a road has interior points.</summary>
		internal const int SamplesPerSegment = 8;

		/// <summary>World-space click radius for a curve handle. Grown by <see cref="HandlePixelSize"/> when zoomed out.</summary>
		internal const float HandleHitRadius = 0.35f;

		/// <summary>World-space floor for a road click. Grown by <see cref="RoadHitRadiusAt"/> when zoomed out so a thin stroke stays hittable.</summary>
		internal const float RoadHitRadius = 0.85f;

		/// <summary>Setup-board handle size in world units, before the pixel floor.</summary>
		internal const float HandleWorldSize = 0.225f;

		/// <summary>Setup-board road stroke in hole pixels.</summary>
		/// <remarks>
		/// 0.12.167 restored the original 5px line after a 14px click-floor experiment. 0.12.168
		/// bumps it to 8px so the path reads a bit stronger without going back to the fat stroke.
		/// </remarks>
		internal const float RoadMinPixelThickness = 8f;

		/// <summary>Extra pixels beyond half the drawn width that still count as a road click.</summary>
		internal const float RoadHitPixelPadding = 10f;

		/// <summary>Setup-board handle never draws smaller than this many pixels.</summary>
		internal const float HandleMinPixelSize = 8f;

		/// <summary>Drawn road width in hole pixels. Fixed so zoom does not fatten the stroke.</summary>
		internal static float RoadPixelThickness(float viewScale)
		{
			return RoadMinPixelThickness;
		}

		/// <summary>World-space road click radius at <paramref name="viewScale"/>. Wider than the drawn stroke so roads stay easy to click.</summary>
		internal static float RoadHitRadiusAt(float viewScale)
		{
			float scale = PositiveScale(viewScale);
			float fromPixels = (RoadPixelThickness(scale) * 0.5f + RoadHitPixelPadding) / scale;
			return fromPixels > RoadHitRadius ? fromPixels : RoadHitRadius;
		}

		/// <summary>Drawn handle size in hole pixels at <paramref name="viewScale"/>.</summary>
		internal static float HandlePixelSize(float viewScale)
		{
			float scaled = HandleWorldSize * PositiveScale(viewScale);
			return scaled > HandleMinPixelSize ? scaled : HandleMinPixelSize;
		}

		/// <summary>World-space handle click radius at <paramref name="viewScale"/>.</summary>
		internal static float HandleHitRadiusAt(float viewScale)
		{
			float scale = PositiveScale(viewScale);
			float fromPixels = HandlePixelSize(scale) * 0.6f / scale;
			return fromPixels > HandleHitRadius ? fromPixels : HandleHitRadius;
		}

		/// <summary>True when <paramref name="road"/> stores at least one interior knot.</summary>
		internal static bool HasInteriorPoints(AdventureRoadModel road)
		{
			return road != null && road.Points != null && road.Points.Count > 0;
		}

		/// <summary>Endpoint nodes plus interior knots, in From-to-To order. False when either end is missing.</summary>
		internal static bool TryCollectKnots(
			AdventureFileModel file, AdventureRoadModel road, List<AdventureRoadKnot> dest)
		{
			if (dest == null || road == null)
			{
				return false;
			}

			dest.Clear();
			AdventureNodeModel from = AdventureMapRules.FindNode(file, road.From);
			AdventureNodeModel to = AdventureMapRules.FindNode(file, road.To);
			if (from == null || to == null)
			{
				return false;
			}

			dest.Add(new AdventureRoadKnot(from.X, from.Y));
			if (road.Points != null)
			{
				for (int i = 0; i < road.Points.Count; i++)
				{
					AdventureRoadPoint point = road.Points[i];
					if (point != null)
					{
						dest.Add(new AdventureRoadKnot(point.X, point.Y));
					}
				}
			}

			dest.Add(new AdventureRoadKnot(to.X, to.Y));
			return dest.Count >= 2;
		}

		/// <summary>Samples <paramref name="road"/> into <paramref name="dest"/>. Straight roads keep the five-point lerp.</summary>
		internal static bool TrySample(
			AdventureFileModel file, AdventureRoadModel road, List<AdventureRoadKnot> dest)
		{
			if (dest == null)
			{
				return false;
			}

			dest.Clear();
			List<AdventureRoadKnot> knots = new List<AdventureRoadKnot>();
			if (!TryCollectKnots(file, road, knots))
			{
				return false;
			}

			if (!HasInteriorPoints(road) || knots.Count == 2)
			{
				SampleStraight(knots[0], knots[1], dest);
				return dest.Count > 0;
			}

			SampleHermite(knots, dest);
			return dest.Count > 0;
		}

		/// <summary>Nearest interior handle within <see cref="HandleHitRadius"/>, or false.</summary>
		internal static bool TryHitHandle(
			AdventureFileModel file, float worldX, float worldY,
			out AdventureRoadModel road, out int pointIndex)
		{
			return TryHitHandle(file, worldX, worldY, HandleHitRadius, out road, out pointIndex);
		}

		/// <summary>Nearest interior handle within <paramref name="radius"/> world units, or false.</summary>
		internal static bool TryHitHandle(
			AdventureFileModel file, float worldX, float worldY, float radius,
			out AdventureRoadModel road, out int pointIndex)
		{
			road = null;
			pointIndex = -1;
			if (file == null || file.Roads == null)
			{
				return false;
			}

			if (radius <= 0f)
			{
				radius = HandleHitRadius;
			}

			float best = radius * radius;
			for (int i = 0; i < file.Roads.Count; i++)
			{
				AdventureRoadModel row = file.Roads[i];
				if (row == null || row.Points == null)
				{
					continue;
				}

				for (int p = 0; p < row.Points.Count; p++)
				{
					AdventureRoadPoint point = row.Points[p];
					if (point == null)
					{
						continue;
					}

					float dist = DistanceSq(point.X, point.Y, worldX, worldY);
					if (dist <= best)
					{
						best = dist;
						road = row;
						pointIndex = p;
					}
				}
			}

			return road != null && pointIndex >= 0;
		}

		/// <summary>Nearest sampled road within <see cref="RoadHitRadius"/>, or false.</summary>
		internal static bool TryHitRoad(
			AdventureFileModel file, float worldX, float worldY, out AdventureRoadModel road)
		{
			return TryHitRoad(file, worldX, worldY, RoadHitRadius, out road);
		}

		/// <summary>Nearest sampled road within <paramref name="radius"/> world units, or false.</summary>
		internal static bool TryHitRoad(
			AdventureFileModel file, float worldX, float worldY, float radius, out AdventureRoadModel road)
		{
			road = null;
			if (file == null || file.Roads == null)
			{
				return false;
			}

			if (radius <= 0f)
			{
				radius = RoadHitRadius;
			}

			float best = radius * radius;
			List<AdventureRoadKnot> samples = new List<AdventureRoadKnot>();
			for (int i = 0; i < file.Roads.Count; i++)
			{
				AdventureRoadModel row = file.Roads[i];
				if (!TrySample(file, row, samples))
				{
					continue;
				}

				float dist = DistanceToPolylineSq(samples, worldX, worldY, out _, out _);
				if (dist <= best)
				{
					best = dist;
					road = row;
				}
			}

			return road != null;
		}

		/// <summary>Inserts an interior knot on the closest Hermite segment and returns its index, or -1.</summary>
		internal static int InsertPoint(AdventureFileModel file, AdventureRoadModel road, float worldX, float worldY)
		{
			List<AdventureRoadKnot> knots = new List<AdventureRoadKnot>();
			if (!TryCollectKnots(file, road, knots))
			{
				return -1;
			}

			EnsurePoints(road);
			int segment = ClosestKnotSegment(file, road, worldX, worldY, out float snapX, out float snapY);
			if (segment < 0)
			{
				return -1;
			}

			if (NearKnot(knots, snapX, snapY, HandleHitRadius))
			{
				return -1;
			}

			int index = segment;
			if (index < 0)
			{
				index = 0;
			}

			if (index > road.Points.Count)
			{
				index = road.Points.Count;
			}

			road.Points.Insert(index, new AdventureRoadPoint { X = snapX, Y = snapY });
			return index;
		}

		/// <summary>Removes interior knot <paramref name="pointIndex"/>. False when the index is out of range.</summary>
		internal static bool RemovePoint(AdventureRoadModel road, int pointIndex)
		{
			if (road == null || road.Points == null || pointIndex < 0 || pointIndex >= road.Points.Count)
			{
				return false;
			}

			road.Points.RemoveAt(pointIndex);
			return true;
		}

		/// <summary>Moves interior knot <paramref name="pointIndex"/> to world <paramref name="x"/>, <paramref name="y"/>.</summary>
		internal static bool MovePoint(AdventureRoadModel road, int pointIndex, float x, float y)
		{
			if (road == null || road.Points == null || pointIndex < 0 || pointIndex >= road.Points.Count
				|| road.Points[pointIndex] == null)
			{
				return false;
			}

			road.Points[pointIndex].X = x;
			road.Points[pointIndex].Y = y;
			return true;
		}

		/// <summary>Squared distance from a point to the sampled polyline, or <see cref="float.MaxValue"/>.</summary>
		internal static float DistanceToPolylineSq(
			List<AdventureRoadKnot> samples, float x, float y, out float closestX, out float closestY)
		{
			closestX = x;
			closestY = y;
			if (samples == null || samples.Count == 0)
			{
				return float.MaxValue;
			}

			if (samples.Count == 1)
			{
				closestX = samples[0].X;
				closestY = samples[0].Y;
				return DistanceSq(x, y, closestX, closestY);
			}

			float best = float.MaxValue;
			for (int i = 0; i < samples.Count - 1; i++)
			{
				float dist = DistanceToSegmentSq(
					x, y, samples[i].X, samples[i].Y, samples[i + 1].X, samples[i + 1].Y, out float cx, out float cy);
				if (dist < best)
				{
					best = dist;
					closestX = cx;
					closestY = cy;
				}
			}

			return best;
		}

		private static void EnsurePoints(AdventureRoadModel road)
		{
			if (road.Points == null)
			{
				road.Points = new List<AdventureRoadPoint>();
			}
		}

		private static void SampleStraight(AdventureRoadKnot from, AdventureRoadKnot to, List<AdventureRoadKnot> dest)
		{
			int count = AdventureMapRules.StraightPathPointCount;
			for (int i = 0; i < count; i++)
			{
				float t = AdventureMapRules.StraightPathT(i);
				dest.Add(new AdventureRoadKnot(
					from.X + (to.X - from.X) * t,
					from.Y + (to.Y - from.Y) * t));
			}
		}

		private static void SampleHermite(List<AdventureRoadKnot> knots, List<AdventureRoadKnot> dest)
		{
			int last = knots.Count - 1;
			for (int segment = 0; segment < last; segment++)
			{
				AdventureRoadKnot p0 = knots[segment];
				AdventureRoadKnot p1 = knots[segment + 1];
				AdventureRoadKnot t0 = Tangent(knots, segment);
				AdventureRoadKnot t1 = Tangent(knots, segment + 1);
				int start = segment == 0 ? 0 : 1;
				for (int s = start; s <= SamplesPerSegment; s++)
				{
					float t = s / (float)SamplesPerSegment;
					dest.Add(Hermite(p0, t0, p1, t1, t));
				}
			}
		}

		private static AdventureRoadKnot Tangent(List<AdventureRoadKnot> knots, int index)
		{
			AdventureRoadKnot prev = index > 0 ? knots[index - 1] : knots[index];
			AdventureRoadKnot next = index < knots.Count - 1 ? knots[index + 1] : knots[index];
			return new AdventureRoadKnot(
				Curvature * (next.X - prev.X),
				Curvature * (next.Y - prev.Y));
		}

		private static AdventureRoadKnot Hermite(
			AdventureRoadKnot p0, AdventureRoadKnot t0, AdventureRoadKnot p1, AdventureRoadKnot t1, float t)
		{
			float t2 = t * t;
			float t3 = t2 * t;
			float h00 = 2f * t3 - 3f * t2 + 1f;
			float h10 = t3 - 2f * t2 + t;
			float h01 = -2f * t3 + 3f * t2;
			float h11 = t3 - t2;
			return new AdventureRoadKnot(
				h00 * p0.X + h10 * t0.X + h01 * p1.X + h11 * t1.X,
				h00 * p0.Y + h10 * t0.Y + h01 * p1.Y + h11 * t1.Y);
		}

		private static int ClosestKnotSegment(
			AdventureFileModel file, AdventureRoadModel road, float worldX, float worldY,
			out float snapX, out float snapY)
		{
			snapX = worldX;
			snapY = worldY;
			List<AdventureRoadKnot> knots = new List<AdventureRoadKnot>();
			if (!TryCollectKnots(file, road, knots) || knots.Count < 2)
			{
				return -1;
			}

			float best = float.MaxValue;
			int bestSegment = 0;
			List<AdventureRoadKnot> segmentSamples = new List<AdventureRoadKnot>();
			int last = knots.Count - 1;
			for (int segment = 0; segment < last; segment++)
			{
				segmentSamples.Clear();
				if (knots.Count == 2)
				{
					SampleStraight(knots[0], knots[1], segmentSamples);
				}
				else
				{
					SampleSegment(knots, segment, segmentSamples);
				}

				float dist = DistanceToPolylineSq(segmentSamples, worldX, worldY, out float cx, out float cy);
				if (dist < best)
				{
					best = dist;
					bestSegment = segment;
					snapX = cx;
					snapY = cy;
				}
			}

			return bestSegment;
		}

		private static void SampleSegment(
			List<AdventureRoadKnot> knots, int segment, List<AdventureRoadKnot> dest)
		{
			AdventureRoadKnot p0 = knots[segment];
			AdventureRoadKnot p1 = knots[segment + 1];
			AdventureRoadKnot t0 = Tangent(knots, segment);
			AdventureRoadKnot t1 = Tangent(knots, segment + 1);
			for (int s = 0; s <= SamplesPerSegment; s++)
			{
				float t = s / (float)SamplesPerSegment;
				dest.Add(Hermite(p0, t0, p1, t1, t));
			}
		}

		private static bool NearKnot(List<AdventureRoadKnot> knots, float x, float y, float radius)
		{
			float limit = radius * radius;
			for (int i = 0; i < knots.Count; i++)
			{
				if (DistanceSq(knots[i].X, knots[i].Y, x, y) <= limit)
				{
					return true;
				}
			}

			return false;
		}

		private static float DistanceToSegmentSq(
			float px, float py, float ax, float ay, float bx, float by, out float cx, out float cy)
		{
			float dx = bx - ax;
			float dy = by - ay;
			float lengthSq = dx * dx + dy * dy;
			if (lengthSq < 0.0000001f)
			{
				cx = ax;
				cy = ay;
				return DistanceSq(px, py, ax, ay);
			}

			float t = ((px - ax) * dx + (py - ay) * dy) / lengthSq;
			if (t < 0f)
			{
				t = 0f;
			}
			else if (t > 1f)
			{
				t = 1f;
			}

			cx = ax + dx * t;
			cy = ay + dy * t;
			return DistanceSq(px, py, cx, cy);
		}

		private static float DistanceSq(float ax, float ay, float bx, float by)
		{
			float dx = ax - bx;
			float dy = ay - by;
			return dx * dx + dy * dy;
		}

		private static float PositiveScale(float viewScale)
		{
			return viewScale > 0.0001f ? viewScale : 1f;
		}
	}
}
