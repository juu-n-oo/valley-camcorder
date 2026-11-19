# EF Sonata reference inspection

The editable source is `valley-assets.blend`. The supplied opaque FBX remains in its hidden reference collection; it is not used as a photographed exterior shell. Original photographs and the FBX are read-only inputs.

View 14 uses a frontal orthographic component check so the instrument face can be inspected without the wheel blocking it. The remaining views use perspective cameras.

The 29 camera/check records in `sonata-inspection.json` correspond to `43845_1_img.jpg` through `43845_29_img.jpg`. The first three cameras use wheel-based approximate calibration; the other records frame individual components. Camera and lighting differences are not measurements of geometric error. Building reflections, background scenery, the reference sales plate and existing game registration are not copied into the body texture.

The physical body is aligned to the [manufacturer EF Sonata dimensions](https://www.hyundai.com/kr/ko/brand/brandstory/model/sonata-history/1998-sonata-ef): 4710 mm length, 1820 mm width, 1420 mm height and 2700 mm wheelbase. The original photograph tire type is retained. Circular wheel meshes are excluded from the body envelope warp.

## Corrections

- The old nearest-scan displacement lattice reset its derivative every 14 cm. A low-frequency symmetric analytic alignment now preserves the fair stampings, axle datums and nested structural layers. The hood crown uses one continuous blend into the fenders.
- A/B/C interior trim and belt guides follow the actual window-post surfaces. The B-post has inner returns and a lower shoe; its lining bevel uses its own height origin and terminates above the adjacent scuff plate; the bonded glazing has an opaque ceramic perimeter.
- The fixed rear door jamb is a thin flange following the actual quarter opening; its latch is seated on that flange instead of a free-standing rectangular post. The rear carpet, ribbed loading sill and garnish share the actual curved rear envelope. The six SONATA glyphs follow the same garnish crown with a positive backing clearance.
- The cluster and airbag pad proportions, rear integrated head restraint curve, wheel openings and lug bores, overhead console/visor seating, closed glovebox lower return and dense walnut figure were reviewed in the reference views. Moving storage pivots and mounted ashtray/lighter positions use the exported datums.
- The lower console tray and its socket plinth have a continuous mounting surface. Coin wells pass through both the walnut trim and tunnel top, the lighter follows its actual socket below the radio, and the glovebox has shaped hinge returns. Door fabric/pocket proportions, the shift-head texture and recessed wheel fasteners follow the close-ups.
- External lamp covers use a separate transparent pass; instrument needles remain opaque. Engine-bay metal and luggage felt retain their roughness and fine surface pattern in the game.
- Hood and boot hinge axes, straps, landing plates and bolts remain below the closed outer skins. The wheel-center cap includes its Hyundai emblem.

## Repeatable geometry checks

Run against the assembled source, not a screenshot:

```sh
blender --background --threads 4 --python blender/sonata-validate.py -- --report tmp/sonata-quality.json
node --test tests/animation.test.cjs tests/blender-assets.test.cjs tests/first-person-hand.test.cjs tests/vehicles.test.cjs
```

The Blender check casts through the actual exported source surfaces to inspect pillar/guide containment, rear trim and closed-lid hardware, and measures high-frequency hood curvature. The Node regression also checks decoded game geometry, all six garnish letters and the original opening, glass breakage, impact and neighboring-car isolation paths. The exported lower B-post boundary is also checked against the actual sill scuff plate. Named component index ranges and pivots are retained in the JS export for these independent checks.

A visual review must inspect all 29 views, including the open doors, glove compartment, boot and engine bay. Passing containment checks alone does not establish photographic identity; it establishes that the measured nested surfaces do not cross. Hidden details not shown by any supplied reference cannot be verified from these photographs.

## Game renderer inspection

The batch-only Editor entry point `ValleyCamcorder.Editor.SonataReferenceCapture.Run` renders all 29 catalog views from the imported game mesh bundles, including mounted loose props. Use `.Orbit` for 360 frames at 24 fps. Both methods exit the batch Editor after writing under `tmp/sonata-correction`. Invoke with `-batchmode -force-d3d11 -projectPath unity -executeMethod <entry point>` after exporting the current Unity data.

The scene rebuild refuses to verify an old scene if saving the regenerated scene fails. The final native play check must follow a successful save.
