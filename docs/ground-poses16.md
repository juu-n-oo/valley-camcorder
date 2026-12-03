# Ground poses — revision 16

Prone posture now remains active through ready, aimed, crawling and reload states. The pelvis and back stay low, feet use the original shoe hulls, and elbow poles seek ground support within the original arm lengths. A raised cervical segment keeps the long-gun rear sights visible without arching the whole back. The original 32 body and 16 hand bones remain in use.

Crawling holds the gun in the right hand, plants an open left hand in world space and recovers it between steps. The muzzle stays forward. Deep crouch uses two planted feet, short alternating steps and a low pelvis. Ctrl+X switches between deep squat and the previous one-knee pose. Automatic corner peeking composes with both crouch poses. Pistol support wraps the opposite side of the primary knuckles; reload, inspection and other owned actions retain their authored hand frames.

Controls: Ctrl crouches, Ctrl+X selects squat/kneel, Z enters prone/crawl. X cycles prone/side/supine for the prone pistol. Standing X retains the existing weapon carry/one-hand choices.

Validation: 34 final checks passed across ground poses, corner peeking and rifle/SMG/pistol movement. A broader 107-check run identified three compatibility regressions (new crouch lean composition and unnecessary standing matrix round-trips); all were corrected and covered by the final run, with an additional pistol reload hand ownership check. The existing anatomy, contact, eye, bicycle and stance checks were included in the broader run. Native WebGL review completed all three prone reloads and checked aimed sights, crawl hand ownership, squat/kneel controls, pistol floor poses and finite original limb lengths. Existing Unity WIP (19 files) was SHA-256 verified unchanged.

Limit: precision rifle/SMG ADS prioritizes the original proportions and a visible rear sight. Some elbow positions remain above the ground, especially the forward support arm. Full ground contact at every aim angle is not claimed.

Review and editable source under the canonical F: work root: _Experiments/ZULY00_GROUND_POSES_20261204/03_REVIEW/REVIEW_KO.html; 02_WORK/Najin_GroundPoses16.blend contains nine timeline marker poses. Runtime movement remains procedural in ground-poses16.js. Revision 15 body/hand/eye sources remain in their own experiment folder.
