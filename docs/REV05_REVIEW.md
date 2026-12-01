# ZULY 00 — REV05 review candidate

**Unapproved. Performance target not met. This is not a stable release.**

Canonical Najin and shared articulated hands now connect to bicycle mounting, steering, RMB sirens, physical-eye cameras, fall/get-up, hair and the three existing weapons. Native bicycle .blend/.fbx files are in blender/bicycle-rev05-approval-pending.*. Local Unity WIP is preserved separately; REV05 Unity integration is not claimed.

## Validation

169 maintained Node tests pass, with no skips. Run npm test in the full repository. Scratch experiments are excluded. Actual inputs cover nine sirens, C/B, B+steering, foot ADS, firing/reload for all three weapons, and four side/view recovery-and-remount cases. Production START/EXIT and initial character frames were inspected.

334 actual four-weight skin samples had no unexpected bicycle crossing beyond the declared contact tolerance. Eight dynamic cases remained finite with worst ground delta about -0.196micrometres. These are sampled checks, not a continuous swept-volume proof.

## Real original-map performance

Intel Iris Xe, ANGLE/D3D11; adaptive resolution around585x386;180+ wall-clock RAF intervals per scene, without recording or forced gl.finish.

| Scene | Mean FPS | Mean ms | p95 ms | p99 ms |
| --- | ---: | ---: | ---: | ---: |
| walk | 8.82 | 113.41 | 372.20 | 735.50 |
| run | 11.28 | 88.65 | 156.50 | 233.10 |
| bicycle-ride | 9.58 | 104.34 | 193.30 | 233.50 |
| steer-siren | 9.05 | 110.49 | 152.80 | 496.10 |
| balance-fall-getup | 9.62 | 103.96 | 254.90 | 671.10 |
| hair-third-person | 10.58 | 94.53 | 213.90 | 437.30 |
| weapon-ads-fire-reload | 12.62 | 79.24 | 173.80 | 199.00 |

Fixed-camera1008x672 mounted original-map comparison improved5.03 to11.13FPS. A separate clean-plane render reached about60FPS; it is not the full bicycle gameplay view. The stored camera was identical; environmental variation remains.

Detail-preserving optimizations include instancing, exact terrain indexing, bead broadphase, numeric cable/chain buffers, equivalent collision-support hulls and in-place constraints. All816,640 chain/spoke buffer components per case matched exactly at seven crank phases. Discarded RGB batching and broad world chunks are reverted.

## Remaining work

- Original-map smoothness/60FPS: FAIL. GPU terrain/forest, submission, wheel support and allocation/GC remain costly.
- Separate clothing material audio is not implemented; body audio is shared.
- Every reload-finger contact, all hair/body triangle contacts and all previous world interactions remain unverified.
- Walking hands need a steep downward look; natural framing/fist appearance requires review.
- Legacy push/reverse foot channels need review against the canonical seated pose.
- User approval is pending. Do not promote to main/stable.

See [input, audio, rig and physics notes](REV05_INPUT_PHYSICS.md). Local delivery includes12 continuous videos and10 modeling comparisons. Capture frame rate is not game FPS.
