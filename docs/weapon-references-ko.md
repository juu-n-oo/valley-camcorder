# 무기 조작 참고 자료와 소리의 출처

2026년 12월 29일 검토본. 게임용 새 파일로 가져온 자료와 연출 비교용 참고를 구분했다. 176~179 무기 변경에는 외부 게임의 모델, 동작 클립, 화면, 녹음이나 음악을 넣지 않았다.

## 의뢰자가 제공한 두 영상

Bandicam 원본 두 편에서 화면과 소리를 같이 비교했다. 아래 구간은 시작점으로부터의 초 단위이며 3~4fps로 추린 근삿값이다. 파일명은 전달받은 자료의 식별자다. 편집본과 추출 음성은 플레이어에 배포하지 않는다.

| 파일 | 구간 | 관찰한 화면과 소리 | 적용 및 한계 |
| --- | --- | --- | --- |
| bandicam 2026-12-28 16-39-08-157.mp4 | 4.0~9.0초 | 들어 돌린 뒤 보조손이 빠진다. 또렷한 기구음 뒤에 마찰음이 남는다. | 입력에 따른 소리와 손으로 충격이 돌아오는 소리를 분리했다. 실제 재생 시차는 게임 녹음으로 검사했다. |
| 같은 영상 | 25.5~29.5초 | 원형 부품을 열 때 엄지가 먼저 움직이고 다른 손의 궤적과 분리된다. | 몸체 전체의 이동, 손바닥 닿는 위치, 다섯 손가락의 위치를 따로 검사한다. 모든 손끝 접촉의 검증은 남았다. |
| 같은 영상 | 67.8~72.8초 | 70.5초 부근까지 앞쪽을 받친다. 71.5초 전후에 부품을 떼고 72초 부근에 다시 끼운 뒤 손이 제자리로 돌아온다. | 분리, 접촉, 삽입, 탄수 확정 시점을 구분한다. 장전 주기와 반동을 분리했다. |
| bandicam 2026-12-28 16-41-33-293.mp4 | 32.6~37.6초 | 탈것 가까이에서 35.35~35.60초에 장비가 내려간다. 35.8초 전후에 손이 뻗고 낮은 접촉음 두 번이 들린다. | 조향 손과 장비를 든 손의 오차를 별도로 측정한다. 차량 출입 시 손의 일치 여부는 별도 검수가 남았다. |

## 비교한 개발사 설명과 발표

본문을 직접 읽은 대목을 아래에 적었다. 공개된 글과 발표 소개에서 확인한 내용을 영상의 프레임 시각으로 표시하지 않았다. 원 출처에 사용 가능한 재생 화면이 없는 경우 수치 비교는 두 첨부 영상과 실제 게임 화면으로 한정했다.

- DICE의 **Rigging & Skinning**과 1·3인칭 캐릭터 배치 설명에서 보이는 부품에 관절을 나누고, 1인칭에서 중앙 가림과 손목을 검사하는 기준을 확인했다. 국기함은 조준 중심과 손의 가림을 함께 보고, 긴 장비는 시야 밖으로 잘리는 면을 측면과 대조한다. [Battlefield V 제작기](https://ea_dice.artstation.com/blog/jMao/animating-weapons-for-battlefield-v)
- Infinity Ward의 **Idle Hands**와 **Rethinking the Reload**에서 시야, 장비 무게, 잔탄에 따른 동작 차이를 대조했다. 시야 회전에 뒤따르는 움직임과 삽입 시점을 분리했다. [Modern Warfare 애니메이션 인터뷰](https://blog.activision.com/uk/en/call-of-duty/2019-07/Modern-Warfare-Initial-Intel-Detailing-Advancements-in-Animation-and-Authenticity)
- **ADS Idle Sway**의 조준 시작점과 점진적 호흡, **Weapon Motion**의 확대경 회전과 시각적 떨림 감소를 비교했다. 조준 후 숨이 천천히 커지게 하고 확대 상태의 떨림과 화면상 조준점을 따로 본다. 원문의 시간 수치를 그대로 옮기지 않았다. [Modern Warfare III 시즌 2](https://www.callofduty.com/patchnotes/2024/02/call-of-duty-modern-warfare-iii-season-2-patch-notes) [Black Ops 6 무기에 관한 Warzone 시즌 1](https://www.callofduty.com/patchnotes/2024/11/call-of-duty-bo6-warzone-season-01-patch-notes)
- **Gunplay Depth**에서 예측 가능한 첫 방향과 반복 시 남는 변화가 어떻게 구분되는지 대조했다. 각 장비의 첫 방향과 이후 수습에 쓰이는 계수를 구별한다. [Battlefield 6 개발 글](https://www.ea.com/games/battlefield/battlefield-6/news/bf-combat-gunplay)
- **Mag checks**에서 같은 동작 중간에 후속 입력과 상태가 갈라지는 점을 대조했다. ZULY의 기존 취소와 확정 시점을 시험한다. 외부 게임의 조작 키를 도입하지 않았다. [Ground Branch V1035](https://www.groundbranch.com/2025/05/build-update-054-ground-branch-v1035-now-live/)
- **Keeping weapon animations consistent**에서 가상 완구처럼 상상력이 강한 외형에서도 분리, 탄수 반영, 조작 가능 시각을 분명히 보여주는 방식을 살폈다. **Reusable foundations**에서 같은 움직임을 바탕으로 개성을 살리되 도구마다 시간이 달라지는 기준을 비교했다. [Riot Games 애니메이터의 Autodesk 인터뷰](https://www.autodesk.com/blogs/media-and-entertainment/riot-games-animates-valorant-with-autodesk-maya/)
- Infinity Ward의 **Reverb, Atmosphere, and Reflection**은 공간 반사음과 작동음을 분리하고 DICE의 **Audio** 패치 기록은 반실외 공간과 다른 캐릭터에게 들리는 연사음의 누락을 다룬다. 기존 실내·외 잔향을 유지하고 플레이어의 사건 횟수 및 실제 녹음을 대조했다. 모든 NPC에 대한 청감 검수는 남아 있다. [Modern Warfare 사운드 인터뷰](https://blog.activision.com/uk/en/call-of-duty/2019-07/Modern-Warfare-Initial-Intel-Creating-an-Orchestra-of-Incredible-Audio-Effects-Weapon-Sounds-in-Call-of-Duty-Modern-Warfare) [Battlefield 6 오디오 변경 기록](https://careers.ea.com/games/battlefield/battlefield-6/news/battlefield-6-game-update-2-1-3-0)
- GDC의 발표 개요에서 팔과 시야의 반응성, 짧은 시간 안에 보이는 개성, 크고 작은 소리의 동시 배치를 각각 확인했다. 게임에서는 관찰과 전투 입력의 우선순위, 장비별 자세, 소리의 우선순위에 대입했다. [Bungie 발표](https://gdcvault.com/play/1022298/The-Art-of-First-Person) [Blizzard 발표](https://www.gdcvault.com/play/1024319/Animation-Bootcamp-The-First-Person) [DICE 발표](https://gdcvault.com/play/1024111/Redefining-the-Sound-of-the)
- 포트폴리오에서는 전 모드의 1인칭 톤과 공동작업 범위가 소개된다. 해당 Vimeo 내장 화면과 GDC의 YouTube 재생 주소까지 열었지만 외부 재생 프레임은 도구로 읽히지 않았다. 일부 비교 이미지도 제공되지 않았다. 따라서 외부 영상 자체를 재생해 검증했다고 볼 수 없다. [Khoa Le 포트폴리오](https://khoale.artstation.com/projects/YeOlkV) [Vimeo](https://player.vimeo.com/video/438269691?app_id=122963&dnt=1) [GDC YouTube](https://www.youtube.com/watch?v=CXFLu8cityA)

## 완구의 비례와 표식

- 제공된 `zuly00 화양계곡맵 수정사항.pptx` 96~98쪽에서 작은 녹색 자동차의 흰 띠와 바퀴, 구슬 속의 감긴 색 띠, 정조준 화면 가운데의 앞·뒤 표시를 확인했다. 차체 위의 종이와 구슬 무늬는 플레이어가 관찰할 때 구분할 수 있도록 만들었다. 슬라이드의 사진이나 상표는 가져오지 않았다.
- [다카라토미의 2022년 1월 제품 안내](https://www.takaratomy.co.jp/products/tomica/new/2201.htm)는 04번 파제로를 1/62 축척으로 소개한다. [타미야의 미니카 설명](https://www.tamiya.com/english/products/19442/index.html)에서는 수지 차체와 대비되는 표식의 배치를 살폈다. 이 자료만으로 2000년대 한국 문구점 유통품을 확인할 수는 없다.
- [Marble King의 구슬 제품 목록](https://www.marblekingusa.com/cat-s-eye-marbles.html)에는 지름 5/8인치인 유리구슬도 있다. 이를 환산한 15.875㎜는 게임의 구슬 지름 16㎜와 가깝다. 구슬이 움직일 때에는 안쪽 무늬 방향을 바꾸고 줄지어 맞닿는 중심 간격은 유지한다.

[기존 완구](../unity/Assets/Valley/Resources/ValleyGear/Equipment.json)와 [미니카·구슬 제작 코드](../tools/unity/toys34.py)를 기준으로 덮개와 스위치가 움직이는 공간을 남겼다. 표식의 높이와 색, 모서리와 색점 크기는 화면에서 읽기 쉽도록 정했다. 1번의 00 경기 번호표와 체크무늬, 2번의 번개, 3번의 행성 궤도는 직접 그린 문양이다.

[Blender의 앞뒤 표시](../tools/unity/toy_sight_marks.py)와 [종이·사출선·체결부](../tools/unity/toy_workshop.py)를 [프로젝트 내보내기 도구](../tools/unity/heritage_mesh.py)로 [메시 세 개](../unity/Assets/Valley/Resources/ValleyGear/SightMarks.valleymesh)에 묶었다. 기존 2·3번 눈금의 꼭짓점과 삼각형이 그대로인지 이전 파일과 대조했다. 장식과 조준 축 사이의 가장 작은 높이 차는 확대·축소 전 모형 좌표에서 차례로 72.25㎜, 18.95㎜, 29.88㎜였다. 관찰 화면의 실제 가림과는 구별해야 한다.

## 엔진과 검사 기준

- Unity의 두 관절 체인은 팔이 꺾이는 방향과 손 목표점의 역할을 설명한다. 게임은 기존의 팔·손 제약 계산을 사용한다. 피부 변형 결과를 읽는 BakeMesh는 CPU에서 일어나므로 177 손목 단면 측정은 검수실의 지정 프레임으로 한정했다. [Two Bone IK](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/constraints/TwoBoneIKConstraint.html) [BakeMesh](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/SkinnedMeshRenderer.BakeMesh.html)
- Unity의 예약 재생은 절대 DSP 시계를 사용한다. 이 프로젝트의 접촉음은 동작 중 실제 사건이 발생하면 재생한다. 동작 번호, 녹음 기준 시각과 파형을 함께 남기고, 스피커 지연은 별도로 보아야 한다. [AudioSource.PlayScheduled](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AudioSource.PlayScheduled.html)
- WebGL의 동기화와 화면 읽기 비용 항목을 비교했다. 이번 실행 검증은 Windows용 Unity 플레이어에서 이루어졌다. WebGL2와 Web Audio의 브라우저 성능은 측정하지 않았다. [MDN WebGL best practices](https://developer.mozilla.org/en-US/docs/Web/API/WebGL_API/WebGL_best_practices)

## 게임에 들어 있는 소리

[효과음 폴더](../unity/Assets/Valley/Resources/FieldFoley)에서 Touch로 시작하는 94개 클립을 사용한다. 새 파일은 모두 직접 합성한 48kHz 16비트 모노 PCM이다.

| 분류 | 형식과 길이 | 확인한 내용 |
| --- | --- | --- |
| 기존 30개 | 손바닥·천·종이·재질·체결·공간음 등 각 두 벌 | 저장된 Key0·1은 현재 수식과 달라 그대로 보존했다. |
| 공용 반동 6개 | TouchStock 149ms, TouchBuffer 83ms, TouchRattle 107ms | [기존 합성기](../tools/unity/prop_foley.py)에 추가한 어깨·완충부·완구 소리다. 총 65,352바이트다. 고유 파일이 누락되면 이 계열의 소리를 대신 재생하고 누락을 기록한다. |
| 179 모델별 반동 52개 | TouchReturn + 두 자리 장비 번호 + 0 또는 1, 76~166ms | [모형별 합성기](../tools/unity/prop_returns.py)로 재질과 접촉 순서를 따로 설계했다. 26종 두 벌의 파형은 모두 다르다. 총 597,296바이트다. |
| 179 관찰음 6개 | TouchAxles 266ms, TouchRunner 215ms, TouchMarbles 247ms | 같은 합성기에서 미니카 바퀴 여럿의 감속, 작은 차체가 안내판에 닿는 소리, 구슬이 연달아 부딪히는 소리를 각각 두 벌 만들었다. 총 140,040바이트다. |

두 테이크는 모형별로 번갈아 나온다. 주인공의 반동이 첫 꼭대기에 도달하면 후속음 전용 채널 네 개 중 빈 자리에서 소리를 낸다. 관찰할 때 몸체를 뒤집는 구간에서는 완구 종류에 따라 차체나 구슬 소리를 낸다. 원래 발사음과 공간 반사, 사용자 제공 국기함 작동음은 그대로 둔다. 사용자 녹음에는 아래 CC0 표가 적용되지 않는다.

179 반동음 52개의 원본 음량 최댓값은 전체 범위의 0.743이었다. 파일마다 기준이 되는 공용음의 같은 순번과 신호 에너지를 비교한 차이는 −1.85~+1.33dB였다. 파일 시작부터 진폭 0.04를 처음 넘는 지점은 0.04~0.85ms였다. 이 수치는 원본 파형에 대한 측정이며, 게임 안에서 다른 소리와 섞인 음량이나 플레이어 기기의 지연을 나타내지 않는다.

아래는 [프로젝트의 기존 음향 출처 문서](../FIELD_FOLEY.md)에 있는 26개 원 게시물이다. 이번 검토에서 게시자 링크마다 **Creative Commons 0** 표시를 다시 확인했다. 기존 파일의 사용 구간과 가공 방식은 해당 문서에서 확인할 수 있다. 개별 소리의 활용 부위는 게임 기준이며 같은 계열이 추출본을 공유한다.

CC0의 범위 안에서 복제·편집·배포와 상업적 사용이 허용된다. 게시자가 표시한 권한의 실제 귀속은 독립적으로 입증되지 않았다. 상표권이나 제삼자의 권리가 함께 이전되지는 않는다. [Creative Commons CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) [Freesound 사용 안내](https://freesound.org/help/faq/)

| 프로젝트 내 용도 | 게시자 및 원 게시물 | 재확인한 표시 |
| --- | --- | --- |
| Catch·Seat·Slide의 짧은 접촉 세 구간 | [NoonerBear 589844](https://freesound.org/people/NoonerBear/sounds/589844/) | CC0 |
| Report의 한 구간 | [johanwestling 377789](https://freesound.org/people/johanwestling/sounds/377789/) | CC0 |
| Snap의 한 구간 | [Tito Lahaye 319401](https://freesound.org/people/Tito%20Lahaye/sounds/319401/) | CC0 |
| Bolt와 Return 두 구간 | [Zott820 370345](https://freesound.org/people/Zott820/sounds/370345/) | CC0 |
| Cylinder의 회전 접촉 | [BorzSounds 842752](https://freesound.org/people/BorzSounds/sounds/842752/) | CC0 |
| 펌프 이동음 | [TotallyPhilip 755495](https://freesound.org/people/TotallyPhilip/sounds/755495/) | CC0 |
| 빈 외피의 첫 접촉과 되튐 | [MrGungus 773860](https://freesound.org/people/MrGungus/sounds/773860/) | CC0 |
| 18·24·25번 고정 소리 | [TampaJoey 588734](https://freesound.org/people/TampaJoey/sounds/588734/) | CC0 |
| 긴 야외 잔향과 짧은 최초 소리 | [cognito perceptu 46655](https://freesound.org/people/cognito%20perceptu/sounds/46655/) | CC0 |
| 연속 작동 구간의 개별 소리 | [vabadus 151075](https://freesound.org/people/vabadus/sounds/151075/) | CC0 |
| 출입구 근처 실내·외 느낌 | [Franki-01234 201667](https://freesound.org/people/Franki-01234/sounds/201667/) | CC0 |
| 거리감이 있는 하나의 소리 | [Franki-01234 201669](https://freesound.org/people/Franki-01234/sounds/201669/) | CC0 |
| 도로에서 돌아오는 잔향 | [Franki-01234 201670](https://freesound.org/people/Franki-01234/sounds/201670/) | CC0 |
| 9번 일반 작동 | [vabadus 151065](https://freesound.org/people/vabadus/sounds/151065/) | CC0 |
| 9번 끝 동작 | [vabadus 151066](https://freesound.org/people/vabadus/sounds/151066/) | CC0 |
| 9번 복귀 | [vabadus 151067](https://freesound.org/people/vabadus/sounds/151067/) | CC0 |
| 6번 끝 동작 | [vabadus 151069](https://freesound.org/people/vabadus/sounds/151069/) | CC0 |
| 6번 슬라이드 복귀 | [vabadus 151070](https://freesound.org/people/vabadus/sounds/151070/) | CC0 |
| 6번 일반 작동 | [vabadus 151071](https://freesound.org/people/vabadus/sounds/151071/) | CC0 |
| 7번 계열의 조작음 | [Benthran 880542](https://freesound.org/people/Benthran/sounds/880542/) | CC0 |
| 8번 회전 부품의 조작음 | [steprock 760469](https://freesound.org/people/steprock/sounds/760469/) | CC0 |
| 11번 조작음 | [KeshaFilm 628693](https://freesound.org/people/KeshaFilm/sounds/628693/) | CC0 |
| 산탄 완구 계열의 숲 반사음 | [AnthonyChan0 159707](https://freesound.org/people/AnthonyChan0/sounds/159707/) | CC0 |
| 19번 조작음 | [AugustSandberg 508747](https://freesound.org/people/AugustSandberg/sounds/508747/) | CC0 |
| 27번 계열의 원거리 소리와 잔향 | [qubodup 855596](https://freesound.org/people/qubodup/sounds/855596/) | CC0 |
| 볼트 동작 계열 보강 | [MHockett 249161](https://freesound.org/people/MHockett/sounds/249161/) | CC0 |

**855596의 원자료와 배포 시 표기 확인.** 원 게시자는 Stephen Wright가 National Guard Marksmanship Training Center에서 촬영한 영상의 음향 일부를 썼다고 설명한다. 원자료 페이지에도 PUBLIC DOMAIN 표기와 별도의 이용 조건 링크가 있다. 현재 프로젝트의 출처 문서는 해당 자료에 쓰인 DoD 비보증 문구를 담고 있다. 현재 사이트 공통 안내에는 DoW 표기가 쓰인다. 누구의 보증도 암시하지 않도록 원자료 및 배포 고지에 두 페이지의 표기 차이를 반영한다. [qubodup의 게시물](https://freesound.org/people/qubodup/sounds/855596/) [DVIDS의 원자료](https://www.dvidshub.net/video/669100/snipers-fire-48th-winston-p-wilson-and-28th-armed-forces-skill-arms-meeting-sniper-championships) [DVIDS 공통 고지](https://www.dvidshub.net/about/copyright)

> The appearance of U.S. Department of Defense (DoD) visual information does not imply or constitute DoD endorsement.

위 문구는 [자료 자체의 안내](https://www.dvidshub.net/video/669100/snipers-fire-48th-winston-p-wilson-and-28th-armed-forces-skill-arms-meeting-sniper-championships)에서 확인했다. 다음 문구는 [현재의 공통 안내](https://www.dvidshub.net/about/copyright)에서 확인했다.

> The appearance of U.S. Department of War (DoW) visual information does not imply or constitute DoW endorsement.

## 교체 부품과 시야 표시

[안쪽 연결부](../tools/unity/prop_sleeves.py)와 [시야 표시의 테두리](../tools/unity/scan_eyes.py)는 게임에 이미 있던 외장 표면과 위치를 기준으로 Blender에서 새로 만든 형상이다. 178b S4 조수석과 6·9·27번 검수 사진은 위치와 움직임의 비교에 이용했다. 외부 사진이나 게임 화면을 재질로 쓰지 않았다. 기존 모델과 효과음의 배포 조건은 각 원자료의 고지를 따른다.

### 180에서 분리한 본체 입구

Windows 179 장전 시험에서 20번과 25번의 측면·아래쪽 사진을 스캔 원본의 단면과 대조했다. 20번은 도색된 부분의 폭이 약 39㎜에서 26㎜로 좁아지고, 25번은 약 42㎜에서 30㎜로 좁아지는 선을 따라 본체 가장자리를 분리했다. 경사와 광택이 없는 안쪽 테두리는 게임 모형의 보이는 면에서 추정한 연출이다. 치수는 모두 게임 내 좌표다.

[제작 스크립트](../tools/unity/prop_cuffs.py)는 프로젝트에 있던 [20번 외장](../unity/Assets/Valley/Resources/ScanArms/m16.fbx), [25번 외장](../unity/Assets/Valley/Resources/ScanArms/auga3.fbx), [안쪽 면](../unity/Assets/Valley/Resources/ScanArms/Linings.fbx)을 읽는다. 원본을 덮어쓰지 않고 도색 위치를 나타내는 UV를 유지했다. Blender 5.3.1에서 분리 전후의 겉면 넓이 차이는 두 모형 모두 0.000001㎡보다 작았다. [새 묶음](../unity/Assets/Valley/Resources/ScanArms/WellSeams.fbx)은 11개 메시, 168,028바이트다. 추가 음원이나 제3자의 자료를 가져오지 않았다.
