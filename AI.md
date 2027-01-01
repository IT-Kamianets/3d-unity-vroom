# AI.md: 3d-unity-vroom (for coding agents)

`com.itkamianets.3d-unity-vroom`: reads VRoom projects by id. Assembly `ITKamianets.Engine.VRoom`, on glTFast, Newtonsoft and URP. Unity 6000.7.

| File | Public API |
| --- | --- |
| `Runtime/VRoomProject.cs` | `VRoomProject` (`FindId`, `Read`, `Placed`, `Upper`, `Stairs`, `Storey`), walls, openings, pieces, finishes |
| `Runtime/VRoomStairs.cs` | `StairPlan` (`Of`, `Parts`, `Openings`, `Entry`, `Exit`, `Climb`, `Cut`, `Edges`), `VRoomStairs`, `StairPart`, `PlanStrip` |
| `Runtime/VRoomClient.cs` | `VRoomClient` (`Project`, `Catalog`, `Model`), `VRoomProblem`, `Answer` |
| `Runtime/VRoomCatalog.cs` | `VRoomCatalog` (`Read`, `Find`, `FileFor`), `VRoomModel` |
| `Runtime/VRoomGeometry.cs` | `Outline`, `Bounds`, `Area`, `Inside`, `Entrance`, `FaceStreet`, `Solid` |
| `Runtime/WalkMap.cs` | `BlockLine`, `BlockBox`, `BlockStairs`, `BlockOpening`, `BlockWhere`, `Reach`, `CanStand`, `StandNear`, `StandWhere`, `Way` |
| `Runtime/VRoomRoom.cs` | `VRoomRoom` (`Build`, `Furnish`, `Inside`, `Upper`, `ShowUpper`, `Stairs`), `VRoomThing`, `RoomGrid` |
| `Runtime/VRoomRoom.Stairs.cs` | The steps, railings and colliders of a room with two floors |
| `Runtime/FinishCatalog.cs` | Finishes of VRoom by id, a copy of its code |

## Usage rules

- The format is that of `ApartmentWallBuilder.Scene.cs` and `ApartmentWallBuilder.Inner.cs` in VRoom. When it changes there, change `VRoomProject` and add a test.
- The parts of the floor above have the prefix `upper-`. It counts only when its walls are closed and there are stairs, as in VRoom.
- The size of the steps in `StairPlan` is that of `ApartmentWallBuilder.Stairs.cs` in VRoom. With other numbers the stairs end beside their opening.
- Read only. The package never signs in and never writes to VRoom.
- Order of `WalkMap`: block everything, call `Reach` once from a free place, then ask.
- Tests give `VRoomClient` their own answers: no network in tests.

## Traps

- `VRoomRoom.Things`, `Project.Walls` and `VRoomGeometry` are about one floor. Ask `room.Upper` and `project.Upper` for the other.
- `WalkMap.Way` ends at the asked place even when it is blocked (a chair, a step). `StandNear` gives a place to stand, never on the stairs or over the opening.
- The colliders of the floor above are there even when it is hidden. A ray from a camera above hits them first: to pick a place on the ground floor, skip what is under `room.Upper`.
- Heights of the floor above are from its own floor: add `project.Storey`, or use the transform of `room.Upper`.
- The angle of the stairs is measured from x towards z, so it turns the other way round than the angle of a piece.
- An opening is measured from the start of its wall. An inner wall that is joined to the outside wall moves its start, so `Read` moves the openings too.
- Never wait for `FinishCatalog.Prepare` on the main thread (`Wait`, `Result`): it ends there.
- A piece has its front to +z at angle 0. Walls of VRoom go around with the inside on the left.
- New finishes of VRoom must be copied by hand. An unknown id gives the plain material.
