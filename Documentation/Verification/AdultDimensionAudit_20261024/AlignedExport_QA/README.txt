Dimension-aligned Adult export QA preparation

Run only after the owner confirms Adult/DimensionAlignedExport is complete.
These scripts read exports only. They do not invoke Blender/Unity or modify source/Assets.

1. audit_aligned_export.py
   Uses the existing pure binary FBX parser; never calls the prior auditor's run().
   Checks actual static vertices and full hierarchy after D, same-axis architecture
   against both Childhood and Student actual FBXs, raw mesh/material/topology,
   all exported local animation samples, independent opened/closed world endpoints,
   three pickup local meshes/wrappers and five functional relocation references.
   Writes Aligned_Export_QA.json and .txt in this directory.

2. audit_protected_patches.py --layout <new Room_Layout.json> --output <this directory/Protected_QA.json>
   Protects original UnityExport eleven resources, NotebookPatch eight files and
   SlippersPatch/Source_Sync.json against the immutable Protected_Baseline.json.
   Validates referenced normalized Book-local data without comparing old world poses.

Python: C:/Users/cs200/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe

Expected rigid mapping:
  Blender new=(oldY-3.73675, -oldX-.45, oldZ+.015).
  Unity new=(oldZ-3.73675, oldY+.015, -oldX-.45).
  Identity room root -> Adult_CanonicalCoordinateRoot carries D -> original trees.
  All original mesh/material/local animation data remain unchanged.

Approved source recovery before D:
  PreviousSaved backup SHA 8F6C980EDA1CA319D61BEC237380C2B9328D382C0C00F426E1C86B614AC2F4D7
  restores previously accepted Preview_ProjectionBook_Climb / Islands geometry and
  Adult_Slippers_Root, Adult_Slipper_L / L_Mesh, Adult_Slipper_R / R_Mesh.
  The source comparison reports other 1027 old objects unchanged.
  Preview notebooks remain outside static FBX; NotebookPatch normalized mesh data
  remain immutable. Five slippers nodes and canonical empty make 942 static nodes,
  912 meshes. No other additions/removals are allowed by this validator.

Prepared and syntax checked only; no new package verdict until an explicit run.
