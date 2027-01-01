# 3d-unity-vroom

Loads a room made in [VRoom](https://github.com/IT-Kamianets/VRoom) by its project id and builds it in a Unity scene: outside and inner walls, doors, windows, finishes and furniture from the Assetra catalog, on one floor or on two with the stairs between them. It also knows where people can walk. It has no words, prices or rules of a game.

### Install

In Unity open Window > Package Manager > + > Add package from git URL and enter the URL with the version tag:

```text
https://github.com/IT-Kamianets/3d-unity-vroom.git#v<version>
```

or add it to `Packages/manifest.json` of the game (pin a tag, never a branch):

```json
{
  "dependencies": {
    "com.itkamianets.3d-unity-vroom": "https://github.com/IT-Kamianets/3d-unity-vroom.git#v0.1.0"
  }
}
```

The versions are listed on the [releases page](https://github.com/IT-Kamianets/3d-unity-vroom/releases) with their changelog. Unity needs 6000.7 or newer.

### Logic

```csharp
var client = new VRoomClient(folder);                              // keeps copies, so a room opens without a network
var (project, problem) = await client.Project("a link or an id", false);
if (problem != VRoomProblem.None) return;
var catalog = await client.Catalog(false);

project = VRoomGeometry.FaceStreet(project, new Vector2(0, 0));    // the entrance at this point, looking to -z
var room = VRoomRoom.Build(project, catalog, transform, view, sizeOf);
await room.Furnish(client, catalog, light: false);

var map = new WalkMap(VRoomGeometry.Bounds(project));              // mark walls and furniture, then ask for ways
```

- `room.Inside = false` cuts the walls near the camera low, for a view from above. `true` shows whole walls and the ceiling.
- `VRoomThing.Model.Tags` says what a piece is. A game reads its own tags, for example `coffee:till`.
- `light: true` loads the small model files, for phones.

### Two floors

`project.Upper` is the floor above, read like the ground floor and on the same plan, and `project.Stairs` is the way to it. Both are null when the project has one floor.

```csharp
if (room.Upper != null)
{
	foreach (var thing in room.Upper.Things) { }                   // room.Things are those of the ground floor only
	map.BlockStairs(room.Stairs, 0.25f);                           // on the map of the ground floor
	var upperMap = new WalkMap(VRoomGeometry.Bounds(project.Upper)); // the floor above has a map of its own
	upperMap.BlockOpening(room.Stairs, 0.25f);
	upperMap.Reach(room.Stairs.Exit.Middle);                       // after its walls and furniture
	var stand = upperMap.StandNear(place, 1f);                     // never over the opening; null when there is no place
	var way = room.Stairs.Climb();                                 // points from the ground floor up to the floor above
}
```

- `room.Inside = true` shows both floors. Seen from above there is only the ground floor with the stairs; `room.ShowUpper = true` looks at the floor above instead.
- The colliders of the floor above stay when it is hidden, so nobody falls down when the camera changes.
- `Way` always ends where it is asked, also on the steps. Ask `StandNear` first when a place may be there.
- A `CharacterController` walks up and down by itself (slope limit 45 degrees), and the railings hold it. People who follow a `WalkMap` need the points of `Climb`.
- A game that wants only the ground floor sets `project.Upper = null` before `Build`. Then there are no stairs either.

Unity 6000.7 with URP. The materials are in `Runtime/Resources/VRoom`, so a player has their shaders.

### Status

Used by Coffee Shop Business Simulator.
