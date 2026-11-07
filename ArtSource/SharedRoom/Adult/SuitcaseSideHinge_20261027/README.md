# Adult suitcase: long-edge opening

This independent suitcase patch changes the lid hinge from the short end to the long edge opposite the side carry handle. It supersedes `SuitcasePacking_20261027` without modifying that package. The original closed silhouette, dimensions, material slots, pickup root, nested wrapper transforms, flat placement pose, and contents target remain intact.

## Deliverables

- `MirrorOfLife_Adult_SideHinge.blend`: full-room source, saved standing and closed.
- `UnityExport/Models/Pickup_suitcase.fbx`: independent suitcase, 12 nodes and 6 meshes.
- `UnityExport/Suitcase_Packing.json`: hierarchy, local matrices, bounds, flat placement, contents target, and animation contract.
- `Rig_Config.json`: source-space hinge and geometry configuration.
- `Previews/Suitcase_LongEdge_Open.png`: rendered long-edge opening preview.

FBX SHA-256: `dc80f32b7d915e22d1242b194538408d38fe53e098217cfe29edf32c6f8c0c94`.

## Animation and integration

The `Adult_Suitcase_Open` and `Adult_Suitcase_Close` takes are independent 0.75-second clips at 24 fps. The only varying curve is the lid pivot's raw Blender/FBX Z rotation, 0 to -110 degrees. Its assembly-local source pivot is approximately `(-0.28, 0.00631362, 0.48736426)`.

Unity must sample the imported take and inspect the actual imported local basis before configuring the runtime rotation. The manifest's coordinate-converted helper quaternion is not proof of the imported FBX node basis. Do not reuse the previous short-edge +X110 runtime motion or rotate the whole case to imitate the new hinge.

The coordinator's actual Unity sampling confirms a local delta of `(0, 0, -110)` degrees, from identity to quaternion `(0, 0, -0.8191521, 0.573576331)`. The measured local pivot is `(-0.279999763, 0.00631403644, -0.487364233)`. See `Documentation/Verification/AdultCaseLongEdge_20261027/ImportedMotionContract.json` for the Unity-specific contract. The imported ContentsTarget basis also needs Unity-side calibration so the existing document's XZ paper plane lies flat inside the cavity; the frozen source FBX is unchanged by this calibration.

Retain the functional pickup identity, original root pose, scripts, collider, rigidbody, and file GUID during integration. Replace only the independent suitcase visual. Runtime flat placement may rotate the functional root while the internal PackingPose remains identity; do not apply both transforms. ContentsTarget already compensates inherited visual scale. Keep the packed document's world scale at 0.70. The existing 2D collider remains owned by Unity integration.

## Verification

`QA/Suitcase_Independent_QA.json`: 24/24 checks passed on the frozen FBX. It verifies actual animation curves, the 5184 retained original exterior triangles and materials, closed dimensions, 111 sampled ground-support poses, the hollow cavity, and document fit. The previous package's 29 files and the other frozen source assets remain byte-identical.

`QA/Source_Isolation_QA.json`: only the lid pivot, compensated lid meshes, and hinge knuckles were modified; the other 1041 scene objects remain unchanged.

`QA/Motion_Geometry_QA.json`: the body and lining are clear of the lid and lining throughout sampled opening angles 1–110 degrees. The original interlocking zipper rim retains contact at 0–5 degrees and separates thereafter. This is not a claim that every mesh is contact-free at every angle.

Unity import, runtime interaction, and door-frame verification are recorded separately under `Documentation/Verification/AdultCaseLongEdge_20261027` by the coordinating chat.

Unity delivery is saved in `Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity`. The imported independent FBX matches the frozen SHA-256 above; its new visual prefab is referenced by the saved scene. `LongEdge_Packing8_PlayTests.xml` reports 8/8 passed; `FrontFrames_PlayTest.xml` reports 1/1 passed. Actual gameplay captures are `Screenshots/20261028_025829_190/Open.png`, `Closing.png` (document lying inside the cavity), and `Screenshots/GateA_HalfOpen.png` (foreground frame removed). The Unity-specific ContentsTarget correction is local X -90 degrees, preserving target position and scale. Separate white-outline work in the coordinating chat is outside this model patch.
