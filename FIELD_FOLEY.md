# FieldFoley effects

These gameplay effects use extracts of the five Freesound HQ MP3 previews below. The full license link on each upload pointed to [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) when checked on 2026-12-27. This records the uploaders’ declarations. It does not independently establish chain of title. Source recordings are shared across game props and do not identify a model depicted on screen. The source audio is not music.

Times are seconds from the preview decoded to mono at 44,100 Hz. Trim, DC removal, short endpoint fades, peak scaling and PCM16 quantization were applied to each extract. Preview hashes are SHA-256.

## [Taurus G2c Misc. Foley](https://freesound.org/people/NoonerBear/sounds/589844/) by NoonerBear

- [HQ preview](https://cdn.freesound.org/previews/589/589844_3670066-hq.mp3) · `f58157178ee9bb56b20e66b49ea37a69c0755486e9da7315551ec4b582d2eb8b`
- `Catch.wav` · 0.691–0.849 s
- `Seat.wav` · 1.799–2.191 s
- `Slide.wav` · 4.457–4.854 s

## [gun_9mm_15m_in_front_m10.wav](https://freesound.org/people/johanwestling/sounds/377789/) by johanwestling

- [HQ preview](https://cdn.freesound.org/previews/377/377789_4817223-hq.mp3) · `4988858aa2ab7aa18c10ca3f350407df3666f8b6cb6711f65b7f271a80a077e2`
- `Report.wav` · 0.601–1.157 s

## [22multpl.wav](https://freesound.org/people/Tito%20Lahaye/sounds/319401/) by Tito Lahaye

- [HQ preview](https://cdn.freesound.org/previews/319/319401_453534-hq.mp3) · `f63191a0e2375654a8486c4484a72cac4f67820ef1be58aa37f1ab01e15edde3`
- `Snap.wav` · 2.704–2.968 s

## [Mosin Nagant Bolt Action Cycle](https://freesound.org/people/Zott820/sounds/370345/) by Zott820

- [HQ preview](https://cdn.freesound.org/previews/370/370345_2558531-hq.mp3) · `e18dc1b974f369d6f6ae5cefc3efb45fa078fbbd163a8122adc2ef0de5ea3309`
- `Bolt.wav` · 0.378–0.655 s
- `Return.wav` · 0.800–1.019 s

## [Cap Gun Revolver Sound Effects (Loading, Spinning, Click, Cap Gun Firing)](https://freesound.org/people/BorzSounds/sounds/842752/) by BorzSounds

- [HQ preview](https://cdn.freesound.org/previews/842/842752_16979474-hq.mp3) · `606e3a099123cf3922d7503c1e01a99a2a6dcd212b6e7c6ccb20b8d8ff026524`
- `Cylinder.wav` · 1.075–1.300 s

## Rubble0.wav and Rubble1.wav

These are new project-local mixes of staggered and pitch-shifted fragments from the following existing Resources files. Their original project terms apply separately from the five CC0 sources.

- `ValleyEffects/roadCrawl-2.wav`
- `ValleyEffects/rock-contact.wav`
- `ValleyEffects/wood-splinter.wav`
- `ValleyEffects/structure-collapse.wav`
- `ValleyEffects/leafCrawl-1.wav`
- `JumpAudio/Soil-0.wav`
- `JumpAudio/Paved-1.wav`
- `ValleyFixtureAudio/small-0.wav`

## Rifle timbre variants

The 15 files named `Tone20*`, `Tone22*` and `Tone23*` use only the CC0 excerpts listed above. The numbers identify M16, ACR and AK74U game slots. These designed game sounds do not establish a match to recordings of those models.

- Fire and Room combine Report and Snap with Return (20), Bolt (22) or Catch (23). Room adds nine early reflections from 7 to 155 ms. The listener's overhead cover test selects the near-field version for sources within nine game units.
- Seat and Latch combine Seat, Catch and Bolt in different orders. Rack combines Return with Slide or Bolt.
- Editing included onset trimming, filtering, resampling, amplitude envelopes, short delays, endpoint fades and soft limiting. Each mono clip is 44.1 kHz 16-bit PCM. All layers use the existing two-voice playback path.

Use `--arms-review --weapon-mix --rifle-compare --weapon-cue-log` with `--index-review <folder>` to compare 12 listener captures at a fixed position. This test forces each cover state and does not check the environment probe itself.

## Pump travel, empty hull and long gun layers

These four Freesound previews were separately marked [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/). Each file was checked against its public upload. They are recordings of related mechanisms, without a claim of exact make, model, distance or environment matching. Use `tools/unity/field_hull_foley.py` and supply the numbered MP3 files locally to reproduce the PCM cuts. That script checks the source byte hashes. The original previews are excluded from the repository.

- [TotallyPhilip, Remington 870, studio recording](https://freesound.org/people/TotallyPhilip/sounds/755495/) · [755495.mp3](https://cdn.freesound.org/previews/755/755495_15802209-hq.mp3). The two pulls and two returns were split at the quiet points. The M1897 animation starts each cue when the corresponding part moves. Playback no longer assumes a fixed delay between pull and return.
- [MrGungus, empty shotgun shell on a garage floor](https://freesound.org/people/MrGungus/sounds/773860/) · [773860.mp3](https://cdn.freesound.org/previews/773/773860_15468302-hq.mp3). The first impact and rebound play on separate surface contacts. The metal revolver clips stay separate.
- [TampaJoey, LoadMagazine](https://freesound.org/people/TampaJoey/sounds/588734/) · [588734.mp3](https://cdn.freesound.org/previews/588/588734_10507437-hq.mp3). A short latch tap and a firmer magazine lock for slots 18, 24 and 25.
- [cognito perceptu, carbine single](https://freesound.org/people/cognito%20perceptu/sounds/46655/) · [46655.mp3](https://cdn.freesound.org/previews/46/46655_57789-hq.mp3). The full outdoor tail is reserved for slower reports. A short transient plays through cover or in faster bursts so that multiple long echoes do not build up.

## Location reports for automatic fire

Freesound previews were offered under [CC0](https://creativecommons.org/publicdomain/zero/1.0/). This pass separates individual pulses from the following reports, retaining a little of the location response. The remixes follow the animation of each game model. Rate, level and distance are artistic choices. The location recordings do not establish a real weapon's precise sound at the listener.

- [vabadus, M16A2 firing three single rounds and two bursts](https://freesound.org/people/vabadus/sounds/151075/) · [151075.mp3](https://cdn.freesound.org/previews/151/151075_2732486-hq.mp3)
- [Franki-01234, MP5 near a doorway](https://freesound.org/people/Franki-01234/sounds/201667/) · [201667.mp3](https://cdn.freesound.org/previews/201/201667_3749344-hq.mp3)
- [Franki-01234, AK47 down the block](https://freesound.org/people/Franki-01234/sounds/201669/) · [201669.mp3](https://cdn.freesound.org/previews/201/201669_3749344-hq.mp3)
- [Franki-01234, AK47 in the street](https://freesound.org/people/Franki-01234/sounds/201670/) · [201670.mp3](https://cdn.freesound.org/previews/201/201670_3749344-hq.mp3)

The three Franki-01234 recordings come from indie film work with blanks. No music is used. Keep the downloads local and use `tools/unity/field_location_foley.py` to reproduce the small game clips.

Handling and slide-lock variations

- [vabadus, Beretta M9](https://freesound.org/people/vabadus/sounds/151065/) · [151065.mp3](https://cdn.freesound.org/previews/151/151065_2732486-hq.mp3)
- [vabadus, Beretta M9, final round](https://freesound.org/people/vabadus/sounds/151066/) · [151066.mp3](https://cdn.freesound.org/previews/151/151066_2732486-hq.mp3)
- [vabadus, Beretta M9, return to battery](https://freesound.org/people/vabadus/sounds/151067/) · [151067.mp3](https://cdn.freesound.org/previews/151/151067_2732486-hq.mp3)
- [vabadus, Desert Eagle, final round](https://freesound.org/people/vabadus/sounds/151069/) · [151069.mp3](https://cdn.freesound.org/previews/151/151069_2732486-hq.mp3)
- [vabadus, Desert Eagle, slide release](https://freesound.org/people/vabadus/sounds/151070/) · [151070.mp3](https://cdn.freesound.org/previews/151/151070_2732486-hq.mp3)
- [vabadus, Desert Eagle](https://freesound.org/people/vabadus/sounds/151071/) · [151071.mp3](https://cdn.freesound.org/previews/151/151071_2732486-hq.mp3)
- [Benthran, Glock 17 handling, used for the related G18 prop](https://freesound.org/people/Benthran/sounds/880542/) · [880542.mp3](https://cdn.freesound.org/previews/880/880542_12872294-hq.mp3)
- [steprock, Western revolver handling](https://freesound.org/people/steprock/sounds/760469/) · [760469.mp3](https://cdn.freesound.org/previews/760/760469_789424-hq.mp3)
- [KeshaFilm, Uzi handling](https://freesound.org/people/KeshaFilm/sounds/628693/) · [628693.mp3](https://cdn.freesound.org/previews/628/628693_3609395-hq.mp3)


Shotgun reports

- [AnthonyChan0, Mossberg 500A, woodland sound used on game shotguns](https://freesound.org/people/AnthonyChan0/sounds/159707/) · [159707.mp3](https://cdn.freesound.org/previews/159/159707_2886479-hq.mp3)


Bolt handles and a distant outdoor tail

- [AugustSandberg, K98 reload recorded indoors](https://freesound.org/people/AugustSandberg/sounds/508747/) · [508747.mp3](https://cdn.freesound.org/previews/508/508747_1934171-hq.mp3)
- [qubodup, Barrett M82A1, outdoor report and tail](https://freesound.org/people/qubodup/sounds/855596/) · [855596.mp3](https://cdn.freesound.org/previews/855/855596_71257-hq.mp3)
- [MHockett, Browning A-Bolt handling used as a related bolt-action layer](https://freesound.org/people/MHockett/sounds/249161/) · [249161.mp3](https://cdn.freesound.org/previews/249/249161_4557650-hq.mp3)

The Barrett clip is from [the public-domain field recording by Spc. Stephen Wright, National Guard Marksmanship Training Center, via DVIDS](https://www.dvidshub.net/video/669100/snipers-fire-48th-winston-p-wilson-and-28th-armed-forces-skill-arms-meeting-sniper-championships), excerpted by qubodup. Only the audio transient and its field ambience are used. The appearance of U.S. Department of Defense (DoD) visual information does not imply or constitute DoD endorsement.

The game uses only the late reflection of the woodland shotgun take. Short trigger reports use the original game layers underneath. The service rifle, compact automatic and sidearm variations are selected on shot counters and actual last-round state, with reloading clips scheduled from the animated part phase.
