Unity phase-two read-only validation handoff

Prepared files:
  DeskAgent_FinalReadOnlyValidation.cs.txt
  DeskAgent_SourceManifestAudit.json

Execute the .cs.txt contents as a method body via Unity MCP execute_code,
compiler="codedom" (C# 6 lambdas), after import/rebinding finishes. The target is stopped Edit
Mode in Level1TestScene, with the furniture in its authored closed initial pose.
This agent has not called Unity, compiled the snippet in Unity, or modified Assets.

The method returns JSON. It does not write files, dirty the scene, toggle objects,
sample animation, or move physics objects. Parent may persist the returned JSON.

Coverage:
  StaticRoom floor, roof, enlarged bed, chair, bookshelf and mirror renderer bounds.
  Four furniture wrapper transforms and whole closed bounds; nested BlockBox and
  BubbleBox transforms/bounds are also checked to catch double scaling.
  Four additions transforms, renderer bounds and renderer counts.
  Fixed source mirror aperture and oak frame; functional mirror reference/geometry.
  Five visible BuildingBlock_* bounds against the real cardboard interior.
  Exactly 15 independent animation references, 30 named open/close takes,
  bool parameters, and mutual left/right door pairing with common cabinet root.
  Missing scripts, null material slots and error shaders throughout Level1TestScene.

Important expected world bounds (Unity x,y,z sizes, metres):
  BedsideTable with alarm: .5940, .9152, .517831
  GameStorage with plant: .5060, 1.6280, 1.3860
  Wardrobe: 1.3200, 2.5212, .771470
  ToyCabinet: 1.718640, 2.2000, .762291
  AwardsDisplay: 2.3430, 2.747490, .590700
  ViolinCase: .8400, .1640, .3580
  StudyDesk: 2.955027, 1.3300, 2.242500
  Decorations: 5.906577, 4.707490, 7.287971

The mirror real surface center is Unity (4.66325, 2.015, -.45).
Its Room_Layout transform origin is (4.73875, 2.015, -.45), so do not use that
origin to position the functional mirror. The mesh has a local mounting offset.
Room_Layout dimensionsUnity is not necessarily a world AABB after rotation.

The four cabinet wrappers are scale 1.10; their FBXs retain unit-normalized bounds.
AwardsDisplay also uses wrapper 1.10. StudyDesk and Decorations use identity
wrappers because their meshes preserve room-space placement. Imported AssetRoot
axis corrections must be preserved rather than counted as a second layout scale.
For nested BlockBox/BubbleBox, validate the declared ToyCabinet socket and identity
local wrapper/AssetRoot transforms. They inherit the parent's +90X FBX correction;
their world wrapper rotation is intentionally unlike a standalone prefab wrapper.
World position, world scale and full renderer bounds remain checked independently.
Additions wrappers are selected as direct _ChildhoodAdditions children, because
their imported model clones may carry the same name farther down the hierarchy.

Block containment subtracts the authored .012m shell walls and .021m bottom/liner
from actual cardboard renderer bounds, scaled automatically with the shell.
This checks the CLOSED storage pose only. Runtime carry/placement/opening behavior
requires the independent play-mode QA already assigned to another agent.
