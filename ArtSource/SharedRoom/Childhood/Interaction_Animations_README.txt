INDEPENDENT UNITY ANIMATIONS

14 moving parts have individual Open and Close actions (28 motion clips).
Each source action owns exactly one object slot. Standalone actions move immediately,
over frames 1-36 at 24 fps. Preview actions only demonstrate the staged room interaction.

Use the UnityIndependent package for Unity. Each component FBX has only its own two takes.
Generated/Prefabs contains assembled furniture and boxes; each moving part has its own
Animator/Controller and bool IsOpen. Root placement is separate from the animated Motion.
Use IsOpen=true to open and false to close. Bookcase has no animation.

For box use inside the toy cabinet: open cabinet doors first. Block box opens front/back
flaps before side flaps; close in reverse order. No such sequence is baked into the
standalone clips, so gameplay can control each part independently.

See UnityIndependent/README.txt for import and naming details.
