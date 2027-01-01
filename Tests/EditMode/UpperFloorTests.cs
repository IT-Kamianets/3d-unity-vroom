using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ITKamianets.Engine.VRoom.Tests
{
	/// <summary>Projects with two floors and the stairs between them.</summary>
	public sealed class UpperFloorTests
	{
		const float Storey = 3.3f;

		static string Part(string id, string parent, string data) => ProjectTests.Part(id, parent, data);

		static IEnumerable<string> Walls(string prefix, string parent)
		{
			var i = 0;
			foreach (var width in new[] { 9, 8, 9, 8 })
			{
				yield return Part(prefix + "w" + i, parent, "{\"part\":\"" + prefix + "exterior\",\"index\":" + i + ",\"width\":" + width + ",\"height\":3,\"angle\":90}");
				i++;
			}
		}

		/// <summary>Two floors of 9 by 8 metres, 3 metres high, with the stairs in the middle.</summary>
		static string House(string stairs, bool closed = true)
		{
			var parts = new List<string>
			{
				Part("vroom-apartment", "", "{\"format\":1,\"floors\":2,\"closed\":true,\"ox\":0,\"oz\":0,\"h0\":0,\"finFloor\":\"f-lam-oak\"}"),
				Part("vroom-upper", "", "{\"part\":\"upper\",\"closed\":" + (closed ? "true" : "false") + ",\"ox\":0,\"oz\":0,\"h0\":0,\"finFloor\":\"f-tile-white\"}"),
				Part("door", "w0", "{\"part\":\"opening\",\"index\":0,\"pos\":1,\"width\":1,\"height\":2.1,\"window\":false}"),
				Part("window", "upper-w1", "{\"part\":\"upper-opening\",\"index\":0,\"pos\":4,\"width\":2,\"height\":1.5,\"sill\":0.8,\"window\":true}"),
				Part("table", "vroom-apartment", "{\"part\":\"piece\",\"index\":0,\"title\":\"Table\",\"url\":\"https://a.b/t.glb\",\"x\":1,\"y\":0,\"z\":2,\"angle\":30}"),
				Part("sofa", "vroom-upper", "{\"part\":\"upper-piece\",\"index\":0,\"title\":\"Sofa\",\"url\":\"https://a.b/s.glb\",\"x\":8,\"y\":0,\"z\":7,\"angle\":0}"),
				Part("loft", "vroom-upper", "{\"part\":\"upper-finroom\",\"index\":0,\"x\":8,\"z\":7,\"wall\":\"w-p-beige\"}"),
			};
			parts.AddRange(Walls("", "vroom-apartment"));
			parts.AddRange(Walls("upper-", "vroom-upper"));
			if (stairs != null) parts.Add(Part("vroom-stairs", "vroom-apartment", stairs));
			return "{\"sceneId\":\"house\",\"objects\":[" + string.Join(",", parts) + "]}";
		}

		static string Stairs(int shape, float angle = 90f, bool mirror = false, bool steep = false) =>
			"{\"part\":\"stairs\",\"shape\":" + shape + ",\"x\":4.5,\"z\":4,\"angle\":" + angle + ",\"width\":1,\"mirror\":" + (mirror ? "true" : "false") + ",\"steep\":" + (steep ? "true" : "false") + "}";

		static VRoomProject Read(int shape, float angle = 90f, bool mirror = false, bool steep = false) => VRoomProject.Read(House(Stairs(shape, angle, mirror, steep)));

		static VRoomRoom Build(VRoomProject project) => VRoomRoom.Build(project, VRoomCatalog.Read("[]"), null, Vector2.up, (piece, model) => Vector3.one * 0.5f);

		[Test]
		public void UpperFloor_HasItsOwnWallsFurnitureAndFinishes()
		{
			var project = Read(2);
			Assert.AreEqual(4, project.Walls.Count);
			Assert.AreEqual(1, project.Pieces.Count, "The ground floor stays as it was");
			Assert.AreEqual("Table", project.Pieces[0].Title);
			Assert.AreEqual(0, project.RoomFinishes.Count);
			Assert.AreEqual(Storey, project.Storey, 1e-4f);

			var upper = project.Upper;
			Assert.AreEqual(4, upper.Walls.Count);
			Assert.IsTrue(upper.Walls[1].Openings[0].Window);
			Assert.AreEqual("Sofa", upper.Pieces[0].Title);
			Assert.AreEqual(0f, upper.Pieces[0].Y, "From its own floor");
			Assert.AreEqual("f-tile-white", upper.Floor);
			Assert.AreEqual("w-p-beige", upper.RoomFinishes[0].Wall);
			CollectionAssert.IsSubsetOf(new[] { "f-lam-oak", "f-tile-white", "w-p-beige" }, new List<string>(VRoomRoom.FinishesOf(project)));
		}

		[Test]
		public void UpperFloor_ThatIsNotReadyIsLeftOut()
		{
			foreach (var scene in new[] { House(null), House(Stairs(2), false) })
			{
				var project = VRoomProject.Read(scene);
				Assert.IsNull(project.Upper);
				Assert.IsNull(project.Stairs);
				Assert.IsNull(StairPlan.Of(project));
				Assert.AreEqual(4, project.Walls.Count);
			}
		}

		[Test]
		public void Stairs_GoFromTheGroundToTheFloorAbove([Values(0, 1, 2)] int shape, [Values] bool mirror, [Values] bool steep)
		{
			var plan = StairPlan.Of(Read(shape, 30f, mirror, steep));
			Assert.AreEqual(Storey, plan.Height, 1e-4f);
			var height = 0f;
			var (low, high) = (Vector2.positiveInfinity, Vector2.negativeInfinity);
			var up = new Vector2(Mathf.Cos(30f * Mathf.Deg2Rad), Mathf.Sin(30f * Mathf.Deg2Rad));
			var side = new Vector2(up.y, -up.x);
			foreach (var part in plan.Parts)
			{
				Assert.AreEqual(height, part.Low, 1e-4f, "Begins where the last one ended");
				height = part.High;
				if (!part.Landing)
				{
					Assert.LessOrEqual(part.Rise, steep ? 0.2001f : 0.1751f);
					Assert.GreaterOrEqual(part.Tread, 0.2499f);
				}
				Assert.IsTrue(plan.OverOpening(part.Middle), "Nobody hits the head");
				foreach (var corner in part.Corners())
				{
					var own = new Vector2(Vector2.Dot(corner, side), Vector2.Dot(corner, up));
					(low, high) = (Vector2.Min(low, own), Vector2.Max(high, own));
				}
			}
			Assert.AreEqual(Storey, height, 1e-4f);
			// VRoom says where the middle of all of it is.
			var middle = new Vector2(4.5f, 4f);
			Assert.AreEqual(Vector2.Dot(middle, side), (low.x + high.x) / 2f, 1e-3f);
			Assert.AreEqual(Vector2.Dot(middle, up), (low.y + high.y) / 2f, 1e-3f);

			Assert.AreEqual(0f, (plan.Entry.To - plan.Parts[0].From).magnitude, 1e-4f);
			Assert.AreEqual(0f, (plan.Exit.From - plan.Parts[^1].To).magnitude, 1e-4f);
			Assert.IsFalse(plan.On(plan.Entry.Middle));
			Assert.IsFalse(plan.OverOpening(plan.Exit.Middle), "There is a floor to step on");
			var way = plan.Climb();
			Assert.AreEqual(0f, way[0].y);
			Assert.AreEqual(Storey, way[^1].y, 1e-4f);
			for (var i = 1; i < way.Count; i++) Assert.GreaterOrEqual(way[i].y, way[i - 1].y - 1e-4f);
		}

		[Test]
		public void Floor_IsCutFarFromZeroToo()
		{
			var stairs = Read(2).Stairs;
			(stairs.X, stairs.Z) = (2048f, 2048f);
			var plan = StairPlan.Of(stairs, Storey);
			Assert.AreEqual(1, plan.Cut(new Rect(2040f, 2040f, 0.5f, 0.5f)).Count);
		}

		[Test]
		public void Mirror_TurnsToTheOtherSide()
		{
			var (plain, mirrored) = (StairPlan.Of(Read(1)), StairPlan.Of(Read(1, 90f, true)));
			Assert.Greater(plain.Exit.Middle.x, 4.5f);
			Assert.AreEqual(9f - plain.Exit.Middle.x, mirrored.Exit.Middle.x, 1e-3f);
			Assert.AreEqual(plain.Exit.Middle.y, mirrored.Exit.Middle.y, 1e-3f);
		}

		[Test]
		public void Placed_MovesBothFloorsAndTheStairsTogether()
		{
			var project = Read(1, 35f);
			var before = StairPlan.Of(project);
			project.Pieces[0].X = before.Entry.Middle.x;
			project.Pieces[0].Z = before.Entry.Middle.y;
			project.Upper.Pieces[0].X = before.Exit.Middle.x;
			project.Upper.Pieces[0].Z = before.Exit.Middle.y;
			var placed = project.Placed(70f, 3f, -2f);
			var after = StairPlan.Of(placed);
			Assert.AreEqual(0f, (new Vector2(placed.Pieces[0].X, placed.Pieces[0].Z) - after.Entry.Middle).magnitude, 1e-3f);
			Assert.AreEqual(0f, (new Vector2(placed.Upper.Pieces[0].X, placed.Upper.Pieces[0].Z) - after.Exit.Middle).magnitude, 1e-3f);
			Assert.AreEqual(placed.Walls[0].X1, placed.Upper.Walls[0].X1, 1e-3f);
			Assert.AreEqual(4.5f, project.Stairs.X, "The project itself does not move");
		}

		[Test]
		public void Floor_IsCutOverTheStairs([Values(0, 1, 2)] int shape, [Values(90f, 30f)] float angle)
		{
			var plan = StairPlan.Of(Read(shape, angle));
			var open = 0f;
			foreach (var opening in plan.Openings) open += opening.Width * opening.Length;
			var left = 0f;
			foreach (var piece in plan.Cut(new Rect(0f, 0f, 9f, 8f)))
			{
				var middle = Vector2.zero;
				var area = 0f;
				for (var i = 0; i < piece.Length; i++)
				{
					var next = piece[(i + 1) % piece.Length];
					area += (piece[i].x * next.y - next.x * piece[i].y) / 2f;
					middle += piece[i] / piece.Length;
				}
				left += Mathf.Abs(area);
				Assert.IsFalse(plan.OverOpening(middle));
			}
			Assert.AreEqual(72f - open, left, 1e-2f);
			Assert.AreEqual(1, plan.Cut(new Rect(0f, 0f, 0.5f, 0.5f)).Count, "Far away nothing changes");

			var exits = 0f;
			foreach (var edge in plan.Edges())
			{
				Assert.IsFalse(plan.OverOpening((edge.A + edge.B) / 2f + edge.Outward * 0.05f));
				Assert.IsTrue(plan.OverOpening((edge.A + edge.B) / 2f - edge.Outward * 0.05f));
				if (edge.Exit) exits += (edge.B - edge.A).magnitude;
			}
			Assert.AreEqual(1f, exits, 0.06f, "As wide as the stairs");
		}

		[Test]
		public void WalkMap_GoesAroundTheStairs([Values(0, 1, 2)] int shape, [Values(90f, 30f)] float angle)
		{
			var project = Read(shape, angle);
			var plan = StairPlan.Of(project);
			var ground = new WalkMap(VRoomGeometry.Bounds(project));
			ground.BlockStairs(plan, 0.25f);
			ground.Reach(new Vector2(0.5f, 0.5f));
			Assert.IsTrue(ground.CanStand(plan.Entry.Middle));
			foreach (var part in plan.Parts)
			{
				Assert.IsFalse(ground.CanStand(part.Middle));
				var stand = ground.StandNear(part.Middle, 3f);
				Assert.IsTrue(stand.HasValue);
				Assert.IsFalse(plan.On(stand.Value, 0.2f), "A way that ends there is beside the stairs");
				Assert.AreEqual(stand.Value, ground.Way(new Vector2(0.5f, 0.5f), stand.Value)[^1]);
			}
			var above = new WalkMap(VRoomGeometry.Bounds(project.Upper));
			above.BlockOpening(plan, 0.25f);
			above.Reach(new Vector2(0.5f, 0.5f));
			Assert.IsTrue(above.CanStand(plan.Exit.Middle));
			foreach (var opening in plan.Openings) Assert.IsFalse(above.CanStand(opening.Middle));

			// Not even at the very edge, whatever cell that is.
			var (steps, edge) = (new WalkMap(VRoomGeometry.Bounds(project)), new WalkMap(VRoomGeometry.Bounds(project)));
			steps.BlockStairs(plan, 0f);
			edge.BlockOpening(plan, 0f);
			steps.Reach(new Vector2(0.5f, 0.5f));
			edge.Reach(new Vector2(0.5f, 0.5f));
			for (var x = 0f; x < 9f; x += 0.03f)
				for (var z = 0f; z < 8f; z += 0.03f)
				{
					var point = new Vector2(x, z);
					if (plan.On(point)) Assert.IsFalse(steps.CanStand(point), "On the steps at " + point);
					if (plan.OverOpening(point)) Assert.IsFalse(edge.CanStand(point), "Over the opening at " + point);
				}
		}

		static bool Seen(VRoomRoom floor)
		{
			foreach (var part in floor.GetComponentsInChildren<Renderer>(true)) if (part.gameObject.activeInHierarchy) return true;
			return false;
		}

		[Test]
		public void UpperFloor_IsShownWhenItIsLookedAt()
		{
			var room = Build(Read(2));
			try
			{
				Assert.AreEqual(Storey, room.Upper.transform.localPosition.y, 1e-4f);
				Assert.AreEqual(1, room.Things.Count, "Things of the ground floor only");
				Assert.AreEqual(1, room.Upper.Things.Count);
				Assert.IsFalse(Seen(room.Upper), "Nothing hides the ground floor from above");
				Assert.IsFalse(room.Whole.activeSelf);
				room.ShowUpper = true;
				Assert.IsTrue(Seen(room.Upper));
				Assert.IsTrue(room.Whole.activeSelf, "The ground floor is whole under it");
				Assert.IsFalse(room.Upper.Whole.activeSelf);
				Assert.IsFalse(room.Inside);
				room.Inside = true;
				Assert.IsTrue(room.Upper.Whole.activeSelf);
				room.ShowUpper = false;
				Assert.IsTrue(Seen(room.Upper), "Somebody inside may look up the stairs");
				room.Inside = false;
				Assert.IsFalse(Seen(room.Upper));
				foreach (var block in room.Upper.GetComponentsInChildren<Collider>(true)) Assert.IsTrue(block.gameObject.activeInHierarchy, "It still holds who stands on it");
			}
			finally { Object.DestroyImmediate(room.gameObject); }
		}

		[Test]
		public void OneFloor_IsEnoughForAGameThatWantsNoMore()
		{
			var project = Read(2);
			project.Upper = null;
			var room = Build(project);
			try
			{
				Assert.IsNull(room.Upper);
				Assert.IsNull(room.Stairs);
				Assert.IsNull(room.transform.Find("Stairs"));
				room.ShowUpper = true;
				Assert.IsFalse(room.ShowUpper);
				Assert.IsFalse(room.Whole.activeSelf);
			}
			finally { Object.DestroyImmediate(room.gameObject); }
		}

		[Test]
		public void Person_WalksUpAndDownAndNeverFallsIn([Values(0, 1, 2)] int shape, [Values] bool mirror, [Values(90f, 20f)] float angle)
		{
			var project = Read(shape, angle, mirror);
			var room = Build(project);
			var person = new GameObject("Person").AddComponent<CharacterController>();
			try
			{
				room.Inside = true;
				(person.radius, person.height, person.center, person.slopeLimit, person.stepOffset) = (0.24f, 1.75f, new Vector3(0f, 0.875f, 0f), 45f, 0.35f);
				var way = room.Stairs.Climb();
				person.transform.position = way[0] + Vector3.up * 0.05f;
				Physics.SyncTransforms();
				foreach (var point in way) Walk(person, point);
				Assert.AreEqual(Storey, person.transform.position.y, 0.1f, "Up");
				room.Inside = false;
				Physics.SyncTransforms();
				for (var i = 0; i < 20; i++) person.Move(Vector3.down * 0.1f);
				Assert.AreEqual(Storey, person.transform.position.y, 0.1f, "The view from above changes nothing");
				room.Inside = true;
				Physics.SyncTransforms();

				// From the floor above straight at the opening, from every side but the exit.
				foreach (var edge in room.Stairs.Edges())
				{
					if (edge.Exit) continue;
					var middle = (edge.A + edge.B) / 2f;
					var start = middle + edge.Outward * 0.6f;
					person.enabled = false;
					person.transform.position = new Vector3(start.x, Storey + 0.05f, start.y);
					person.enabled = true;
					Physics.SyncTransforms();
					Walk(person, new Vector3(middle.x - edge.Outward.x, Storey, middle.y - edge.Outward.y), false);
					Assert.AreEqual(Storey, person.transform.position.y, 0.1f, "Held by the railing");
				}

				person.enabled = false;
				person.transform.position = way[^1] + Vector3.up * 0.05f;
				person.enabled = true;
				Physics.SyncTransforms();
				way.Reverse();
				foreach (var point in way) Walk(person, point);
				Assert.AreEqual(0f, person.transform.position.y, 0.1f, "Down");
			}
			finally
			{
				Object.DestroyImmediate(person.gameObject);
				Object.DestroyImmediate(room.gameObject);
			}
		}

		static void Walk(CharacterController person, Vector3 to, bool arrives = true)
		{
			for (var i = 0; i < 400; i++)
			{
				var way = to - person.transform.position;
				way.y = 0f;
				if (way.magnitude < 0.06f) return;
				person.Move(way.normalized * Mathf.Min(0.05f, way.magnitude) + Vector3.down * 0.1f);
			}
			if (arrives) Assert.Fail("Stuck at " + person.transform.position + " on the way to " + to);
		}
	}
}
