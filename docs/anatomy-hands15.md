# Najin anatomy, hands and eyes — revision 15

Restores the original skin under sleeves and shorts, closes source boundaries, and smooths the existing joints without changing limb lengths. The hand uses volume-preserving skinning and corrected palm/thenar weights; the body retains its original linear skinning and helper bones.

Curved eye surfaces replace the overlapping old pigment. The existing blink timing and gaze drive a single clipped aperture, iris and rim. Grip profiles keep non-actuating fingers fixed while the rifle's right index and left thumb operate their own buttons. Miniature cars retain their original shapes and liveries at a uniform 1.5 source scale; pistol/rifle display scaling preserves the same physical car size. Rifle ports, rails and door travel accommodate the larger cars.

Validation: 18 relevant suites ran 97 checks (96 passed, one test fixture Array/TypedArray mismatch corrected; all 7 anatomy checks then passed). Coverage includes watertight source skin, wrist closure, normalized weights, palm stability, isolated button fingers, miniature clearance, eye closure, bone lengths, existing bicycle contact and weapon actions. The next ground-pose revision reruns the integrated suite. Native WebGL review completed a real 5-to-6-car rifle reload through open/gather/insert/close. The recording predates the final small palm-weight/contact refinements; the integrated ground-pose review covers the final assets.

Source/review: _Experiments/ZULY00_ANATOMY_HANDS_20261203/02_WORK/Najin_AnatomyHands15_FINAL.blend and 03_REVIEW/REVIEW_KO.html under the canonical F: work root. The miniature ratio is estimated from the supplied hand videos; it is not a calibrated real-world measurement. Stylized hand contacts retain small visible pad clearances.
