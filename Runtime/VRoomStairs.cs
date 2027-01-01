using System.Collections.Generic;
using UnityEngine;

namespace ITKamianets.Engine.VRoom
{
	/// <summary>The stairs as VRoom saves them. <see cref="StairPlan"/> knows where each step is.</summary>
	public sealed class VRoomStairs
	{
		/// <summary>0 straight, 1 with a turn, 2 there and back.</summary>
		public int Shape;
		/// <summary>The middle of the whole. The angle of the way up is measured from x towards z, in degrees.</summary>
		public float X, Z, Angle, Width;
		public bool Mirror;
		/// <summary>Higher and shorter steps, where the usual ones have no room.</summary>
		public bool Steep;
	}

	/// <summary>A rectangle on the plan that may be turned: its middle line and how wide it is.</summary>
	public class PlanStrip
	{
		public readonly Vector2 From, To;
		public readonly float Width;

		public PlanStrip(Vector2 from, Vector2 to, float width) { From = from; To = to; Width = width; }

		public float Length => (To - From).magnitude;
		public Vector2 Middle => (From + To) / 2f;
		public Vector2 Forward => (To - From).normalized;
		public Vector2 Side => new Vector2(Forward.y, -Forward.x);
		/// <summary>The same as a turn of Unity: degrees clockwise from above, 0 along z.</summary>
		public float Yaw => Mathf.Atan2(Forward.x, Forward.y) * Mathf.Rad2Deg;

		public Vector2[] Corners()
		{
			var half = Side * Width / 2f;
			return new[] { From - half, From + half, To + half, To - half };
		}

		/// <summary>In it, or nearer to it than <paramref name="space"/>.</summary>
		public bool Contains(Vector2 point, float space = 0f)
		{
			var offset = point - Middle;
			return Mathf.Abs(Vector2.Dot(offset, Forward)) < Length / 2f + space && Mathf.Abs(Vector2.Dot(offset, Side)) < Width / 2f + space;
		}
	}

	/// <summary>A flight of steps from <see cref="Low"/> up to <see cref="High"/>, or a landing, which has no steps.</summary>
	public sealed class StairPart : PlanStrip
	{
		public readonly float Low, High;
		/// <summary>How many times a person goes up. The last one is onto the landing or the floor, so there is one tread less.</summary>
		public readonly int Steps;

		public StairPart(Vector2 from, Vector2 to, float width, float low, float high, int steps) : base(from, to, width) { Low = low; High = high; Steps = steps; }

		public bool Landing => Steps == 0;
		public float Rise => Landing ? 0f : (High - Low) / Steps;
		public float Tread => Landing ? 0f : Length / (Steps - 1);
	}

	/// <summary>Where the stairs of a project with two floors are: flights, landings, and the opening in the floor above. Heights are from the ground floor.</summary>
	public sealed class StairPlan
	{
		// The numbers of VRoom: with others the stairs would not end where its opening does.
		const float MostRise = 0.175f, MostSteepRise = 0.2f, Gap = 0.1f, Free = 0.8f;

		/// <summary>From the lowest to the highest.</summary>
		public readonly List<StairPart> Parts = new List<StairPart>();
		/// <summary>What is open in the floor above.</summary>
		public readonly List<PlanStrip> Openings = new List<PlanStrip>();
		/// <summary>The free floor before the first step, and the one above after the last step.</summary>
		public PlanStrip Entry { get; private set; }
		public PlanStrip Exit { get; private set; }
		/// <summary>From the ground floor to the floor above.</summary>
		public readonly float Height;

		StairPlan(float height) => Height = height;

		/// <summary>Null when the project has one floor.</summary>
		public static StairPlan Of(VRoomProject project) => project.Upper == null || project.Stairs == null ? null : Of(project.Stairs, project.Storey);

		public static StairPlan Of(VRoomStairs stairs, float height)
		{
			var plan = new StairPlan(height);
			var steps = Mathf.Clamp(Mathf.CeilToInt(height / (stairs.Steep ? MostSteepRise : MostRise) - 0.001f), 6, 100);
			var rise = height / steps;
			// Two rises and a tread are one step of a person.
			var tread = Mathf.Clamp(0.62f - 2f * rise, 0.25f, 0.3f);
			var (wide, half) = (stairs.Width, stairs.Width / 2f);
			// First x to the right and y up the first flight, which starts at zero.
			var parts = new List<StairPart>();
			var openings = new List<PlanStrip>();
			Vector2 P(float x, float y) => new Vector2(x, y);
			PlanStrip exit;
			if (stairs.Shape == 0)
			{
				var length = (steps - 1) * tread;
				parts.Add(new StairPart(P(0f, 0f), P(0f, length), wide, 0f, height, steps));
				openings.Add(new PlanStrip(P(0f, 0f), P(0f, length), wide));
				exit = new PlanStrip(P(0f, length), P(0f, length + Free), wide);
			}
			else
			{
				var first = (steps + 1) / 2;
				var (one, two, middle) = ((first - 1) * tread, (steps - first - 1) * tread, first * rise);
				parts.Add(new StairPart(P(0f, 0f), P(0f, one), wide, 0f, middle, first));
				if (stairs.Shape == 1)
				{
					parts.Add(new StairPart(P(0f, one), P(0f, one + wide), wide, middle, middle, 0));
					parts.Add(new StairPart(P(half, one + half), P(half + two, one + half), wide, middle, height, steps - first));
					openings.Add(new PlanStrip(P(0f, 0f), P(0f, one + wide), wide));
					openings.Add(new PlanStrip(P(half, one + half), P(half + two, one + half), wide));
					exit = new PlanStrip(P(half + two, one + half), P(half + two + Free, one + half), wide);
				}
				else
				{
					var back = wide + Gap;
					parts.Add(new StairPart(P(back / 2f, one), P(back / 2f, one + wide), wide + back, middle, middle, 0));
					parts.Add(new StairPart(P(back, one), P(back, one - two), wide, middle, height, steps - first));
					openings.Add(new PlanStrip(P(Gap / 2f, 0f), P(Gap / 2f, one + wide), wide + Gap));
					openings.Add(new PlanStrip(P(back, one - two), P(back, one + wide), wide));
					exit = new PlanStrip(P(back, one - two), P(back, one - two - Free), wide);
				}
			}

			var low = parts[0].From;
			var high = low;
			foreach (var part in parts)
				foreach (var corner in part.Corners()) (low, high) = (Vector2.Min(low, corner), Vector2.Max(high, corner));
			var centre = (low + high) / 2f;
			var turn = stairs.Angle * Mathf.Deg2Rad;
			var up = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
			var right = new Vector2(up.y, -up.x) * (stairs.Mirror ? -1f : 1f);
			Vector2 Placed(Vector2 point) => new Vector2(stairs.X, stairs.Z) + right * (point.x - centre.x) + up * (point.y - centre.y);
			PlanStrip Strip(PlanStrip strip) => new PlanStrip(Placed(strip.From), Placed(strip.To), strip.Width);
			foreach (var part in parts) plan.Parts.Add(new StairPart(Placed(part.From), Placed(part.To), part.Width, part.Low, part.High, part.Steps));
			foreach (var opening in openings) plan.Openings.Add(Strip(opening));
			plan.Entry = Strip(new PlanStrip(P(0f, -Free), P(0f, 0f), wide));
			plan.Exit = Strip(exit);
			return plan;
		}

		/// <summary>On the steps or a landing, or nearer to them than <paramref name="space"/>.</summary>
		public bool On(Vector2 point, float space = 0f) => Parts.Exists(part => part.Contains(point, space));

		/// <summary>Over the opening in the floor above, or nearer to it than <paramref name="space"/>.</summary>
		public bool OverOpening(Vector2 point, float space = 0f) => Openings.Exists(opening => opening.Contains(point, space));

		/// <summary>The way up for somebody who walks from point to point: from the floor before the first step to the floor above. Backwards it is the way down.</summary>
		public List<Vector3> Climb()
		{
			var way = new List<Vector3>();
			void Add(Vector2 at, float height)
			{
				var point = new Vector3(at.x, height, at.y);
				if (way.Count == 0 || (way[way.Count - 1] - point).sqrMagnitude > 1e-4f) way.Add(point);
			}
			Add(Entry.Middle, 0f);
			for (var i = 0; i < Parts.Count; i++)
			{
				var part = Parts[i];
				if (part.Landing)
				{
					// To the middle of the landing in the direction of each flight, so nobody cuts the corner.
					Add(Parts[i - 1].To + Parts[i - 1].Forward * part.Length / 2f, part.Low);
					Add(Parts[i + 1].From - Parts[i + 1].Forward * part.Length / 2f, part.Low);
					continue;
				}
				// The feet follow the edges of the steps. That line starts one tread before the first of them.
				Add(part.From - part.Forward * part.Tread, part.Low);
				Add(part.To, part.High);
			}
			Add(Exit.Middle, Height);
			return way;
		}

		/// <summary>What is left of a flat rectangle when the opening is cut out of it, in convex pieces.</summary>
		public List<Vector2[]> Cut(Rect area)
		{
			var left = new List<Vector2[]> { new[] { area.min, new Vector2(area.xMin, area.yMax), area.max, new Vector2(area.xMax, area.yMin) } };
			foreach (var opening in Openings)
			{
				var corners = opening.Corners();
				var next = new List<Vector2[]>();
				foreach (var piece in left)
				{
					var rest = piece;
					// What is outside of an edge stays, what is inside goes on to the next edge. What is inside of all is the hole.
					for (var i = 0; i < 4 && rest.Length > 2; i++)
					{
						var inward = (corners[(i + 2) % 4] - corners[(i + 1) % 4]).normalized;
						var outside = Clip(rest, corners[i], -inward);
						if (outside.Length > 2) next.Add(outside);
						rest = Clip(rest, corners[i], inward);
					}
				}
				left = next;
			}
			return left;
		}

		/// <summary>The part of a convex piece on the side of the line through <paramref name="at"/> that <paramref name="normal"/> points to.</summary>
		static Vector2[] Clip(Vector2[] piece, Vector2 at, Vector2 normal)
		{
			// So near to the line a corner belongs to both sides, or it would get lost between them.
			const float near = 1e-5f;
			var kept = new List<Vector2>();
			for (var i = 0; i < piece.Length; i++)
			{
				var (a, b) = (piece[i], piece[(i + 1) % piece.Length]);
				var (far, next) = (Vector2.Dot(a - at, normal), Vector2.Dot(b - at, normal));
				if (far >= -near) kept.Add(a);
				if ((far > near && next < -near) || (far < -near && next > near)) kept.Add(a + (b - a) * (far / (far - next)));
			}
			// From its own corner: far from zero the products are too big for a small piece.
			var area = 0f;
			for (var i = 1; i + 1 < kept.Count; i++)
			{
				var (a, b) = (kept[i] - kept[0], kept[i + 1] - kept[0]);
				area += a.x * b.y - b.x * a.y;
			}
			return Mathf.Abs(area) < 1e-6f ? new Vector2[0] : kept.ToArray();
		}

		/// <summary>The edges of the whole opening with the direction away from it. At the exit people step off the stairs.</summary>
		public List<(Vector2 A, Vector2 B, Vector2 Outward, bool Exit)> Edges()
		{
			const float bit = 0.05f;
			var edges = new List<(Vector2 A, Vector2 B, Vector2 Outward, bool Exit)>();
			foreach (var opening in Openings)
			{
				var corners = opening.Corners();
				for (var i = 0; i < 4; i++)
				{
					var (a, b) = (corners[i], corners[(i + 1) % 4]);
					var outward = (b - corners[(i + 2) % 4]).normalized;
					var bits = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / bit));
					for (var k = 0; k < bits; k++)
					{
						var (p, q) = (Vector2.Lerp(a, b, k / (float)bits), Vector2.Lerp(a, b, (k + 1f) / bits));
						var beside = (p + q) / 2f + outward * 0.02f;
						if (OverOpening(beside)) continue;
						// The opening may go on along the side of the exit: there is a railing.
						var exit = Exit.Contains(beside) && Vector2.Dot(outward, Exit.Forward) > 0.9f;
						var last = edges.Count - 1;
						if (last >= 0 && edges[last].Exit == exit && edges[last].Outward == outward && (edges[last].B - p).sqrMagnitude < 1e-6f) edges[last] = (edges[last].A, q, outward, exit);
						else edges.Add((p, q, outward, exit));
					}
				}
			}
			return edges;
		}
	}
}
