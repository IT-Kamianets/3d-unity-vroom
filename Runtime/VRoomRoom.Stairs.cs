using System.Collections.Generic;
using UnityEngine;

namespace ITKamianets.Engine.VRoom
{
	/// <summary>The stairs of a room with two floors, and the opening over them with its railing.</summary>
	public sealed partial class VRoomRoom
	{
		const float RailHeight = 0.9f, FenceHeight = 0.95f;
		/// <summary>As high as nobody climbs over.</summary>
		const float Guard = 1f;
		const float Thin = 0.04f;

		Material Rail => Painted("Rail", new Color(0.2f, 0.21f, 0.25f), 0.5f);

		static Vector3 Up(Vector2 at, float y) => new Vector3(at.x, y, at.y);

		bool NearWall(Vector2 point, float space)
		{
			foreach (var wall in Project.Walls)
				if (VRoomGeometry.Distance(point, VRoomGeometry.Start(wall), VRoomGeometry.End(wall)) < wall.Thickness / 2f + space) return true;
			return false;
		}

		// ---- On the ground floor ----

		void BuildStairs()
		{
			var body = Painted("Steps", new Color(0.93f, 0.91f, 0.86f), 0.2f);
			var wood = Painted("Treads", new Color(0.6f, 0.42f, 0.27f), 0.35f);
			var shapes = new Shapes();
			var blocks = Child(transform, "StairBlocks").transform;
			for (var i = 0; i < Stairs.Parts.Count; i++)
			{
				var part = Stairs.Parts[i];
				if (part.Landing) Landing(shapes, body, wood, blocks, part, Stairs.Parts[i - 1], Stairs.Parts[i + 1]);
				else Flight(shapes, body, wood, blocks, part);
			}
			// Nobody goes under the last steps from behind.
			var last = Stairs.Parts[Stairs.Parts.Count - 1];
			var top = last.High - VRoomProject.SlabThickness - Thin;
			Block(blocks, Up(last.To - last.Forward * Thin, top / 2f), new Vector3(last.Width, top, Thin), last.Yaw);
			shapes.Make(Child("Stairs").transform, _made);
		}

		void Flight(Shapes shapes, Material body, Material wood, Transform blocks, StairPart part)
		{
			const float board = 0.04f, deep = 0.16f;
			var (rise, tread) = (part.Rise, part.Tread);
			var (ahead, side) = (part.Forward, part.Side);
			var half = part.Width / 2f;
			Vector3 At(float along, float y, float way) => Up(part.From + ahead * along + side * way * (half - 0.01f), y);
			// From below it is one smooth slope.
			float Under(float along) => Mathf.Max(0f, part.Low + along * rise / tread - deep);
			var (front, right) = (Up(ahead, 0f), Up(side, 0f));
			for (var i = 0; i < part.Steps - 1; i++)
			{
				var top = part.Low + (i + 1) * rise;
				var (from, to) = (i * tread + 0.02f, (i + 1) * tread + 0.02f);
				var under = top - board;
				var face = Rect.MinMaxRect(from, 0f, to, rise);
				foreach (var way in new[] { -1f, 1f }) shapes.Quad(body, At(from, Under(from), way), At(from, under, way), At(to, under, way), At(to, Under(to), way), right * way, face);
				shapes.Quad(body, At(from, Under(from), -1f), At(from, Under(from), 1f), At(to, Under(to), 1f), At(to, Under(to), -1f), Vector3.down, face);
				shapes.Quad(body, At(from, Mathf.Max(Under(from), under - rise), -1f), At(from, Mathf.Max(Under(from), under - rise), 1f), At(from, under, 1f), At(from, under, -1f), -front, face);
				if (i == part.Steps - 2) shapes.Quad(body, At(to, Under(to), -1f), At(to, Under(to), 1f), At(to, under, 1f), At(to, under, -1f), front, face);
				Bar(shapes, wood, part.From + ahead * (i * tread - 0.01f), part.From + ahead * ((i + 1) * tread), half, top - board, top);
			}

			foreach (var way in new[] { -1f, 1f })
			{
				// A wall is a railing already.
				if (!NearWall(part.Middle + side * way * (half + 0.05f), 0.1f))
				{
					var edge = part.From + side * way * (half - 0.03f);
					Beam(shapes, Rail, Up(edge, part.Low + rise + RailHeight), Up(edge + ahead * part.Length, part.High + RailHeight), 0.025f);
					for (var i = 0; i < part.Steps - 1; i++)
					{
						var along = (i + 0.5f) * tread;
						Post(shapes, Rail, edge + ahead * along, i == 0 || i == part.Steps - 2 ? 0.02f : 0.008f, part.Low + (i + 1) * rise, Mathf.Lerp(part.Low + rise, part.High, along / part.Length) + RailHeight);
					}
				}
				// Down to the floor: nobody walks under the steps, where the map has no way either.
				var high = part.High + Guard;
				Block(blocks, Up(part.Middle + side * way * (half + Thin / 2f), high / 2f), new Vector3(Thin, high, part.Length), part.Yaw);
			}

			// People walk on the edges of the steps as on a slope. It starts one tread before the first of them.
			var (bottom, end) = (Up(part.From - ahead * tread, part.Low), Up(part.To, part.High));
			var slope = Quaternion.LookRotation(end - bottom);
			var ramp = Block(blocks, (bottom + end) / 2f - slope * Vector3.up * deep / 2f, new Vector3(part.Width, deep, (end - bottom).magnitude), 0f);
			ramp.transform.localRotation = slope;
		}

		void Landing(Shapes shapes, Material body, Material wood, Transform blocks, StairPart part, StairPart before, StairPart after)
		{
			const float board = 0.04f, deep = 0.2f;
			var half = part.Width / 2f;
			Bar(shapes, body, part.From, part.To, half, part.Low - deep, part.Low - board);
			Bar(shapes, wood, part.From, part.To, half, part.Low - board, part.Low);
			foreach (var way in new[] { -1f, 1f }) Post(shapes, body, part.To - part.Forward * 0.06f + part.Side * way * (half - 0.06f), 0.05f, 0f, part.Low - deep);
			Block(blocks, Up(part.Middle, part.Low - deep / 2f), new Vector3(part.Width, deep, part.Length), part.Yaw);

			var corners = part.Corners();
			var high = part.Low + Guard;
			for (var i = 0; i < 4; i++)
			{
				var edge = new PlanStrip(corners[i], corners[(i + 1) % 4], Thin);
				// A flight begins or ends here.
				if (VRoomGeometry.Distance(before.To, edge.From, edge.To) < 0.01f || VRoomGeometry.Distance(after.From, edge.From, edge.To) < 0.01f) continue;
				var outward = (edge.Middle - part.Middle).normalized;
				Block(blocks, Up(edge.Middle + outward * Thin / 2f, high / 2f), new Vector3(Thin, high, edge.Length), edge.Yaw);
				if (!NearWall(edge.Middle + outward * 0.05f, 0.1f)) Fence(shapes, edge.From - outward * 0.03f, edge.To - outward * 0.03f, part.Low);
			}
		}

		// ---- On the floor above ----

		/// <summary>The floor that people stand on, the cut edge of it, and the railing around the opening.</summary>
		void BuildOpening()
		{
			const float slab = VRoomProject.SlabThickness;
			var shapes = new Shapes();
			var outside = Finished(UsualOutside, UsualOutside);
			var blocks = Child(transform, "OpeningBlocks").transform;
			var (points, triangles) = (new List<Vector3>(), new List<int>());
			foreach (var part in _grid.Rectangles(RoomGrid.Everything))
				foreach (var piece in Stairs.Cut(part))
				{
					// Seen where the floor above is bigger than the one below. A little over the ceiling, or both would flicker.
					shapes.Flat(outside, piece, 0.01f - slab, false);
					foreach (var up in new[] { true, false }) Shapes.Fan(points, triangles, piece, up ? 0f : -slab, up);
				}
			if (triangles.Count > 0)
			{
				var mesh = new Mesh { name = "Floor", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				mesh.SetVertices(points);
				mesh.SetTriangles(triangles, 0);
				mesh.RecalculateBounds();
				_made.Add(mesh);
				blocks.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
			}

			foreach (var (a, b, outward, exit) in Stairs.Edges())
			{
				shapes.Quad(Finished(Project.Wall, UsualWall), Up(a, -slab), Up(a, 0.01f), Up(b, 0.01f), Up(b, -slab), Up(-outward, 0f), new Rect(0f, 0f, (b - a).magnitude, slab));
				if (exit) continue;
				var strip = new PlanStrip(a + outward * 0.03f, b + outward * 0.03f, Thin);
				Block(blocks, Up(strip.Middle, Guard / 2f), new Vector3(Thin, Guard, strip.Length), strip.Yaw);
				Railing(shapes, strip);
			}
			shapes.Make(Child("Opening").transform, _made, false);
		}

		/// <summary>A railing along this line, without the parts that a wall closes.</summary>
		void Railing(Shapes shapes, PlanStrip line)
		{
			var count = Mathf.Max(1, Mathf.RoundToInt(line.Length / 0.1f));
			var start = -1;
			for (var i = 0; i <= count; i++)
			{
				var free = i < count && !NearWall(Vector2.Lerp(line.From, line.To, (i + 0.5f) / count), 0.12f);
				if (free && start < 0) start = i;
				if (free || start < 0) continue;
				Fence(shapes, Vector2.Lerp(line.From, line.To, start / (float)count), Vector2.Lerp(line.From, line.To, i / (float)count), 0f);
				start = -1;
			}
		}

		void Fence(Shapes shapes, Vector2 from, Vector2 to, float floor)
		{
			Beam(shapes, Rail, Up(from, floor + FenceHeight), Up(to, floor + FenceHeight), 0.025f);
			Beam(shapes, Rail, Up(from, floor + 0.08f), Up(to, floor + 0.08f), 0.012f);
			var posts = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / 0.12f));
			for (var i = 0; i <= posts; i++) Post(shapes, Rail, Vector2.Lerp(from, to, i / (float)posts), i == 0 || i == posts || i % 8 == 0 ? 0.02f : 0.008f, floor, floor + FenceHeight);
		}

		// ---- Shapes ----

		static void Post(Shapes shapes, Material material, Vector2 at, float half, float low, float high) => Bar(shapes, material, at - Vector2.right * half, at + Vector2.right * half, half, low, high);

		/// <summary>An upright box along a line on the plan.</summary>
		static void Bar(Shapes shapes, Material material, Vector2 from, Vector2 to, float half, float low, float high)
		{
			var (a, b) = (Up(from, (low + high) / 2f), Up(to, (low + high) / 2f));
			Box(shapes, material, a, b, Vector3.Cross(Vector3.up, (b - a).normalized) * half, Vector3.up * (high - low) / 2f);
		}

		/// <summary>A straight bar between two points.</summary>
		static void Beam(Shapes shapes, Material material, Vector3 from, Vector3 to, float half)
		{
			var ahead = (to - from).normalized;
			var side = Vector3.Cross(Vector3.up, ahead).normalized;
			Box(shapes, material, from, to, side * half, Vector3.Cross(ahead, side) * half);
		}

		static void Box(Shapes shapes, Material material, Vector3 from, Vector3 to, Vector3 side, Vector3 up)
		{
			var along = new Rect(0f, 0f, (to - from).magnitude, side.magnitude * 2f);
			foreach (var (out1, out2) in new[] { (side, up), (-side, up), (up, side), (-up, side) })
				shapes.Quad(material, from + out1 - out2, from + out1 + out2, to + out1 + out2, to + out1 - out2, out1.normalized, along);
			foreach (var (at, way) in new[] { (from, from - to), (to, to - from) })
				shapes.Quad(material, at - side - up, at - side + up, at + side + up, at + side - up, way.normalized, new Rect(0f, 0f, side.magnitude * 2f, up.magnitude * 2f));
		}
	}
}
