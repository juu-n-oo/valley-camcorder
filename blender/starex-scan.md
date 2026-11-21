# Starex SVX: supplied FBX and photograph reconstruction

The playable van follows the same process as the EF Sonata: keep a reduced supplied
FBX as a hidden reference, author smooth panels and separate working parts from the
original photographs, then fit the complete assembly to one symmetric analytic field.

- Source: Tripo FBX 46a136cd-ac0d-4758-afe5-5fa23b775481, SHA-256
  50969a5463d101a4afd83470b9b0f31310bbb8d440b0b3959b178c9547147b92.
- Original mesh: 1,888,151 triangles; reduced reference: 66,085 triangles / 32,884 vertices.
- Reference calibration: length 4.710 m, middle body width 1.820 m, height 1.985 m.
  These are calibration datums, not a claim that the Tripo reconstruction is a measured engineering scan.
- Game axes: +Y up / +Z front; Blender: +Z up / -Y front.
- Wheel stations: Z -1.465 / +1.345 m; radius .338 m. The fitting field fixes both axle
  datums exactly and never deforms the circular shared tire or wheel mesh.
- Photos 1–6 set the silhouette and window arrangement; 7–34 guide the leather cabin,
  wood dash, switches, folding center tray, roof fittings and engine;
  35–41 guide the scoop, grille, lamps, mirrors and wheel covers.

The new exterior uses rounded roof shoulders, a curved windscreen/cowl, a short bonnet
with an offset intercooler scoop, convex front bumper with four recessed honeycomb
intakes, separate chrome reflector headlamps and round fog lamps. The rear lamps form
continuous red/clear oval clusters split at the liftgate seam. Rear corner returns,
glazing and their interior cards share the same continuous shape.

The bounded field is fitted using robust least squares and low degree Chebyshev
functions; the X displacement is odd and the other two displacements are even in X.
A Jacobian grid limits local scale to .82–1.18 and displacement to .110 m. Every panel,
liner, fitting, child origin, grip and registration anchor uses this field. Physical
collision boxes evaluate the same exported coefficients. The generated model records
its sample count, median reference distances and local scale bounds.

48 exported part definitions preserve all three working doors, sill locks, both lids,
separate glass, engine, glovebox and center tray. The editable Blender file contains
gray and white assemblies, a hidden reference collection and the door animation at
frames 1–70. Original photographic reflections and the dealer advertisement are not
used as finished materials. Both game variants use the Sonata's existing
대전00 / 가 0000 registration and atlas UVs.

Rebuild the reference only when necessary, with the original attachment:

    blender -b -t 6 --python-exit-code 1 --python blender/prepare-starex-reference.py -- SOURCE.fbx

Rebuild the playable assets and update the current map:

    blender -b -t 6 --python-exit-code 1 --python blender/build-starex.py
    node tools/unity/starex-export.cjs
    node --test tests/starex.test.cjs tests/starex-export.test.cjs
    node tools/unity/rebuild-landscape.cjs --starex-review --output tmp/starex-native-review

The focused Unity exporter preserves all unrelated world objects, collision boxes,
use links and mesh IDs. It updates Starex material meshes, pivots, moving children,
collision boxes and grip locations, retaining the existing plate UVs. It requires
the same fixture count and parking layout. The eight sites are six roadside
locations and two lodge forecourts, with four gray and four white vans.

The native review verifies the two paints, all eight vans, the eleven existing
Sonatas, collisions, unlocking, sliding and hinged doors, lid children, tire damage
and local body dents. The export test compares the binary baked meshes, transforms,
registration UVs and interaction/collision locations with the live assembly.
