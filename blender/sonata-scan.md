# EF Sonata 2001 scan fit

The supplied `tripo_convert_1430e179-cb3c-4812-a49c-823c99d9116d.fbx`
is stored as a texture-free reference cage in `sonata-scan.blend`.
Its 1,961,764 source triangles were reduced to 49,631 reference triangles.
The cage is normalized to a 4.78 m length and 1.43 m height; mirror-inclusive
width is 2.061 m. Blender's -Y direction is the front of the vehicle.

`vehicle-scan-fit.py` fits the editable panel topology to the cage with a
regularized continuous displacement field. Doors, bonnet, boot, glass,
lamp reflectors, grille openings and wheel openings remain separate.
Cabin controls and engine parts keep their authored shapes. The rear
quarter liners are seated 27 mm behind the fitted C-pillar steel.

The photographed building reflections are not used as a material. Paint,
glass and lamp optics use their own finishes, and the existing 대전00 /
가 0000 registration is retained. The editable assembly includes black,
silver grey and pearl white examples.

Run `blender/build-assets.py` in Blender to rebuild the models, then
`tools/unity/export.cjs` to transfer the map. The normalized cage is
included, so rebuilding does not require an F-drive source path.

Parking uses a reproducible seed shared by browser and Unity exports:
three roadside cars, two visitor-lot cars, and two cars at each of the
three lodge forecourts. Directions and paint assignments are mixed while
entry paths and building footprints stay clear.

Vehicle damage is instance-local. Windows and lamp covers use the common
projectile/glass damage path. Painted panels accumulate four damage stages,
with a 24 cm maximum local displacement. Unity updates the damaged mesh
normals and triangle collider. A running approach and thrown rigid props
also damage the contacted vehicle.

Engine service details include slotted worm-drive clamp screws at the radiator
hose ends, ribbed connector strain reliefs and a crossed weave on the existing
booster vacuum hose. Their paths retain the reference-aligned coolant, hydraulic
and electrical routing.

After a full Unity export, run
`ValleyCamcorder.Editor.ValleySceneBuilder.RebuildAndPlaySmoke` to rebuild the
scene before play verification; mesh IDs and fixture counts can change when
parking instances are added.

Deep dents move nearby interior liners with the exterior pressure column. The
column is limited to 45 cm in depth so a hit cannot deform the opposite body
side; both runtimes verify that the liner stays behind the crushed steel.
The same-car interior fixtures, including seats and the engine bay, follow a
nearby intrusion while the other parked cars retain their own mesh state.
Interior door locks follow photograph 43845_11: a 31 x 34 mm rounded grey tab
at the upper rear of the recessed release handle, with a thin red witness.
There are no window-sill lock pins. The four mirrored tabs swivel together
when a broken side pane permits unlocking; their contact points follow the
tab and door motion.

For a lock-only refresh, run Blender with --background --python
blender/update-sonata.py, then node tools/unity/vehicle-lock-export.cjs.
The exporter keeps all unrelated world records and packed mesh IDs intact.
Use ValleyCamcorder.Editor.ValleySceneBuilder.RebuildLandscapeAndPlaySmoke
with --valley-door-lock-review <folder> to verify the imported tabs while
preserving existing project settings.
