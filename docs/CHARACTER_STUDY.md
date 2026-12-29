# 캐릭터 동작과 신체 표현 검증

대상은 Unity Windows 개발본의 강나진·곰 병사·토끼 병사다. 170~173은 실게임 실행 기록, 174는 적용한 변경과 독립 계산을 구분했다. 이 문서의 빌드 번호는 검사 회차다. 웹판 재현 여부와 정식 배포 여부는 따로 확인해야 한다.

**현재 판단**  
173에서 낙차 뒤 캐릭터가 다시 보이는지 확인한 21건은 통과했다. 같은 회차의 손끝과 발 접지 검사 중 일부가 실패했다. 검사 도구의 배율 오류를 수정했으므로 같은 자세와 장비로 다시 확인해야 한다. 그 전까지 접촉 문제가 해결됐다고 판정하지 않는다.

## 1. 참고 분야와 적용 원칙

연구는 움직임과 표면을 관찰하고 시험할 기준으로 사용했다. 아래 숫자는 요청서의 분야 구분이다. 게임 캐릭터의 길이·힘·저항은 작품 속 체형과 장비에 맞춘 값이다. 논문 표본의 계측값을 캐릭터의 실제 신체 수치로 쓰지 않았다.

| 분야 | 자료와 출처 | 해석 및 주의점 |
| --- | --- | --- |
|01 인체, 02 근골격, 03 기능, 05 운동|McClure 외의 [생체 내 견갑골 3차원 계측](https://pubmed.ncbi.nlm.nih.gov/11408911/)은 팔을 올릴 때 견갑골도 함께 회전함을 보인다. Hagert의 [요척관절](https://pubmed.ncbi.nlm.nih.gov/1735234/)은 회전축과 자뼈·노뼈 관계를 설명한다.|견갑대와 위팔 움직임을 연동하고 전완 회전을 손목 한 점에 집중시키지 않는다. 성인 관절각을 아동에게 그대로 쓰지 않는다.|
|04 표면해부, 12 손|Sun 외 [손톱과 주변 피부색으로 손끝 하중 추정](https://pubmed.ncbi.nlm.nih.gov/18838361/)에서 피부 영역마다 압력에 따른 변화 폭이 다르다. Santello 외 [도구를 쥐기 전 손 자세](https://pubmed.ncbi.nlm.nih.gov/9822764/)에서 손가락 관절의 협응을 다룬다.|손끝 접촉점, 엄지의 맞섬, 손바닥과 개별 마디의 접촉 순서를 확인한다. 색 변화로 힘을 실제 계측했다고 해석하지 않는다.|
|06 생체역학, 08 발달, 10 보행 분석|Ganley·Powers [7세와 성인의 보행 비교](https://pubmed.ncbi.nlm.nih.gov/15639392/)는 연령대별 신체계측값을 썼다. [보행 속도에 따른 아동 연구](https://pubmed.ncbi.nlm.nih.gov/18466909/)는 속도가 변할 때 운동학적 변인도 변함을 다룬다.|보폭·지지 시간·체중 이동과 관절 크기를 별도 검사한다. 전체 배율만으로 아동의 보행을 규정하지 않는다.|
|07 인체측정|국가기술표준원 [Size Korea 보고서 개요](https://sizekorea.kr/human-info/meas-report/intro)와 [8차 조사](https://sizekorea.kr/human-info/meas-report?measDegree=8)에서 연령 범위를 확인했다. 2023년 3D 조사 대상은 7~19세다.|유아 연령으로 수치를 외삽하지 않는다. 원자료 파일·3D 스캔의 콘텐츠 이용허락은 미확인이다.|
|09 이동, 11 운동 조절|Whitall·Getchell [보행과 달리기 간 전환](https://pubmed.ncbi.nlm.nih.gov/7555229/), Evinger 외 [시선 도약과 깜박임](https://pubmed.ncbi.nlm.nih.gov/7813670/).|걷기에서 달리기로 바뀔 때 주기 연속성을 검토하고 시선 변화마다 기계적으로 깜빡이는 동작은 피한다.|
|13 얼굴, 14 FACS|[안면 근육 초음파 계측](https://pubmed.ncbi.nlm.nih.gov/23519888/), Gosselin 외 [표정 행동단위 조절 연구](https://pubmed.ncbi.nlm.nih.gov/20364903/), Bartlett 외 [안면 움직임 분석](https://pubmed.ncbi.nlm.nih.gov/10194972/).|눈썹, 눈꺼풀, 볼과 입 주변의 연동을 개별적으로 보고 공식 표정을 유지한다. FACS 매뉴얼과 인증 자료는 미사용이다.|
|15 피부 생리|Walters 외 [영유아 피부 장벽 변화](https://pubmed.ncbi.nlm.nih.gov/27161444/)에서 나이와 개인차를 구별한다.|균일한 모공이나 젖음 표현을 피한다. 건조 시간은 게임 조절값이다.|
|16 피부 광학, 19 물리 기반 재질|Donner 외 [층상 피부 반사 모델](https://www.cs.columbia.edu/cg/pdfs/150_donner08hskin.pdf), [GPU Gems 3의 실시간 피부 기법](https://developer.nvidia.com/gpugems/gpugems3/part-iii-rendering/chapter-14-advanced-techniques-realistic-real-time-skin), Jensen 외 [젖은 재질 렌더링](https://graphics.stanford.edu/~henrik/papers/egwr99/)에서 표면 반사, 투과, 산란 및 재질별 젖음 차이를 다룬다.|표면의 광택과 피부의 확산광을 분리한다. 실시간 저비용 근사는 조직층 물리 시뮬레이션을 대체하지 않는다.|
|17 머리카락|Marschner 외 [모발 섬유의 광산란](https://www.cs.cornell.edu/~srm/publications/SG03-hair-abstract.html), Pixar [모발 군집의 체적 해석](https://graphics.pixar.com/library/Hair/paper.pdf).|가닥 방향의 광택과 묶인 다발의 지연을 구별한다. 개별 모발을 모두 계산하는 방식은 측정 없이 채택하지 않는다.|
|18 직물|Baraff·Witkin [의복 시뮬레이션](https://graphics.cs.cmu.edu/?p=712)은 내력과 시간 적분 안정성을 다룬다.|고정점과 옷단의 상대 변위를 제한하고 긴 프레임에서 진동이 폭주하지 않게 한다.|
|20 리깅|Kavan 외 [이중 사원수 스키닝](https://users.cs.utah.edu/~ladislav/dq/index.html)은 스키닝 변형과 스케일 보정 비용을 다룬다. [Unity SetParent](https://docs.unity3d.com/cn/current/ScriptReference/Transform.SetParent.html), [SetLocalPositionAndRotation](https://docs.unity3d.com/kr/current/ScriptReference/Transform.SetLocalPositionAndRotation.html)에서 월드 크기 보존과 로컬 회전·위치 적용 범위를 확인했다.|낙상 직전의 로컬 위치·회전·배율을 보존하고 계층 복구 후 월드 배율을 검사한다. DQS 코드 이식은 하지 않았다.|
|21 모션캡처와 매칭|[CMU Graphics Lab](https://mocap.cs.cmu.edu/)은 모든 용도의 사용을 허용한다고 안내한다. [AMASS](https://amass.is.tue.mpg.de/license.html)는 비상업 과학연구용이어서 게임에서 제외한다. Holden 외 [학습 기반 모션 매칭](https://static-wordpress.ubisoft.com/montreal.ubisoft.com/wp-content/uploads/2020/07/09154101/Learned_Motion_Matching.pdf)은 대규모 동작 데이터에서 제어기를 만드는 연구다.|데이터셋 다운로드·학습·재배포 없음. 클립별 성인 체형 및 리타기팅 적합성 미검증이다.|
|22 절차적 애니메이션|Kovar 외 [발 미끄러짐 보정](https://graphics.cs.wisc.edu/Papers/2002/KSG02/), Pejsa 외 [캐릭터 시선 연출](https://graphics.cs.wisc.edu/Papers/2013/PMG13/eg13-pejsa_preprint.pdf).|지지 구간의 접지점을 고정하고 시선은 눈과 머리의 시간차를 분리한다.|
|23 물리 애니메이션|Yin 외 [SIMBICON](https://www.cs.ubc.ca/~van/papers/simbicon.htm)은 두 발 보행에서 균형 제어를 다룬다.|발 지지와 무게중심을 비교한다. 관절 기반 래그돌을 능동 균형 제어기로 부르지 않는다.|
|24 지각|Saygin 외 [사람·로봇 동작의 지각 연구](https://pubmed.ncbi.nlm.nih.gov/21515639/)는 외형과 움직임 사이의 불일치를 다룬다.|정지 화면만으로 자연스러움을 판정하지 않는다. 표정과 실루엣을 유지하면서 전환 프레임을 검토한다.|

[Unity BakeMesh 문서](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/skinnedmeshrenderer/bakemesh)에 따르면 두 번째 인수를 true로 둔 베이크는 트랜스폼 배율을 보정한다. 베이크 좌표에 다시 전체 월드 변환을 적용하는 검사에서는 이 차이가 중요하다.

## 2. 기존 문제와 진단 방법

| 신고 현상 | 원인 확인 범위 | 확인 방법 |
| --- | --- | --- |
| 달릴 때 허공에서 페달을 밟듯 보임 | 지지발의 수평 이동과 접지 시간이 속도에 맞지 않았다. | 같은 발이 두 틱 연속 지지 중일 때만 좌우·앞뒤 이동량을 계산했다. |
| 운전대 반대편에서 손목이 끊어짐 | 171 조향 중 손목 오차가 86.27mm까지 커졌다. | 손목과 그립 사이 거리, 한 프레임의 손 이동, 팔 길이와 팔꿈치를 따로 측정했다. |
| 낙차 후 몸이 사라지거나 기상 시 튐 | 낙상 리그의 기준 위치, 카메라 전환, 물리 자세 복원 순서가 서로 달랐다. | 실제 렌더러 활성 상태와 인물만 제외한 대조 화면의 픽셀 차이를 함께 조사했다. |
| 손끝·발바닥이 화면보다 크게 벌어졌다고 기록됨 | 173에서 CPU 관절 계산과 베이크 정점 계산에 같은 크기 변환이 적용되지 않았다. | 같은 틱에서 두 좌표를 비교했다. 단위가 다른 이전 결과를 접촉 개선값으로 쓰지 않았다. |
| 팔·옷·신발에서 어두운 선이 생김 | 셔츠 안감 조명 방향, 신발끈 파묻힘, 갑피 염색이 별개로 작용했다. | 소스 메시와 동작 후 메시를 나누고 정면·반측면 캡처를 비교했다. |
| 걷는 동안 얼룩·젖은 옷단이 흔들림 | 수면과 닿은 위치와 몸에 남은 자국이 같은 공간을 기준으로 움직였다. | 수위·건조 단계를 바꾸고 원단 좌표가 동작 중 유지되는지 검사했다. |

## 3. 실제 동작에 적용한 내용

- 보행 주기는 속도와 이동 거리를 사용한다. 지지 구간에서는 발을 바닥에 붙이고, 회수 구간에는 발끝과 뒤꿈치 높이를 바꾼다. 골반·흉곽·머리가 동일하게 회전하지 않도록 각 단계에서 무게 이동과 시선 반응을 조절한다.
- 손의 목표 위치는 손잡이·조향륜·작업물에서 정한다. 어깨의 허용 이동을 먼저 적용하고 위팔과 전완이 닿는 범위로 손목을 제한한다. 손가락 끝이 닿아도 가운데 마디가 물체를 관통하는지 별도로 확인한다.
- 낙차 후 입력이 없는 기상은 0.57초, 움직이면서 일어날 때는 0.34초를 기준으로 자세를 연결한다. 재피격·수영·점프·포복과 조준 전환은 각자 중단 범위가 다르다. 조준 때는 외부 카메라가 먼저 물러난다.
- 피부와 옷의 확산광·광택·그을음을 구분한다. 실시간 접촉 수위는 월드 좌표로 읽고, 물 밖으로 나온 뒤 남은 습기는 원래 옷단 높이와 연결한다. 셰이더의 물기·오염값은 0~1 범위의 게임 표현이다.
- 포니테일은 머리 회전·가속도·바람·물기에 따라 연속된 관절이 다른 시점에 따라온다. 옆머리는 바람 방향에 따른 변형과 어깨 회피량을 따로 사용한다. 머리와 눈의 움직임에는 시간차를 둔다.

## 4. 주요 소스 위치

상대 경로의 기준은 [Unity 캐릭터 런타임](../unity/Assets/Valley/Runtime/)이다. 한 파일을 여러 기능이 공유하므로 작업 부위로 나눴다.

| 기능 | 파일 |
| --- | --- |
| 주인공 뼈대·얼굴·머리·관절 | [ValleyNajin.cs](../unity/Assets/Valley/Runtime/ValleyNajin.cs), ValleyNajinReview.cs, IndexFit.cs |
| 병사 보행·장비와 손·복장 | ValleyCharacterDemo.cs, ValleyPatrolAnatomy.cs, ValleyIdleCare.cs, ValleyHands.cs, ValleySchoolKit.cs |
| 차량·자전거 | ValleySteeringGrip.cs, ValleyCabinPose.cs, ValleyRiderReach.cs, ValleyPlayerBicycle.cs |
| 플레이어 낙상·기상 | ValleyPlayer.cs, ValleyPlayerRise.cs, ValleyPlayerRecovery.cs, ValleyRiderRagdoll.cs |
| 피부와 오염 | ValleyExposure.cs, [FieldFinish.hlsl](../unity/Assets/Valley/Shaders/FieldFinish.hlsl), [ValleyYunmi.shader](../unity/Assets/Valley/Shaders/ValleyYunmi.shader), [SchoolInk.shader](../unity/Assets/Valley/Resources/SchoolInk.shader) |
| 검증 전용 | ValleyHumanLab.cs, ValleyHumanChannels.cs, ValleyHumanFidelity.cs, ValleyHumanAtlas.cs, ValleyClothCutReview.cs, ValleyHumanRecoveryReview.cs, ValleyBodyWatch.cs, ValleyIndexReview.cs, [HumanDiagnostics.shader](../unity/Assets/Valley/Resources/HumanDiagnostics.shader) |

## 5. 모델과 리깅 자료

| 부위 | 작업과 재현 기준 |
| --- | --- |
| 강나진 | [NajinPlayer](../unity/Assets/Valley/Resources/NajinPlayer/)의 Character.json, Meshes.valleymesh, Look21.bytes, Sleeves21.valleymesh, Armhole.bytes, ShoulderFacing.bytes를 사용한다. 반팔과 민소매는 같은 포즈에서 검사한다. |
| 어깨 | 윗옷 11,130개 정점 중 어깨 안쪽 160개 조명 방향만 보정하고 민소매 변형에는 원래 방향을 복원한다. 얼굴을 바꾸거나 신체 길이를 늘리는 방식은 쓰지 않았다. |
| 반바지 | 닫힌 봉제면에 연결된 이웃의 관절 가중치를 일곱 번 분산한 뒤 최초 계산값을 캐시한다. 중앙에서만 조정하고 서로 다른 바짓단의 가까운 정점을 연결하지 않는다. |
| 병사 운동화 | [Blender 생성 스크립트](../tools/unity/mascots.py)의 11번·17번 신발에서 끈의 곡률과 앞코를 고쳤다. [Mascots.valleymesh](../unity/Assets/Valley/Resources/ValleyDemo/Mascots.valleymesh)의 다른 23개 메시는 바이트가 같다. 발 하나당 삼각형은 1,048개에서 1,256개로 늘었다. |
| 강나진 운동화 | 기존 정점색으로 갑피와 끈·밑창을 구분한다. 별도 재질 드로우를 추가하지 않고 갑피에만 사용자 색을 적용한다. |

## 6. 애니메이션별 진행 상태

| 동작 | 확인한 범위 | 남은 조건 |
| --- | --- | --- |
| 걷기·달리기·저속 보행 | 173에서 0.90·1.28m/s의 무지지 표본은 0, 양발 동시 지지는 10·4였다. | 강나진 신발의 실제 수직 위치, 불규칙 경사와 빠른 전환 |
| 달리기 후 무릎·포복·방향 전환 | 발과 골반의 전환, 상체 회전 및 땅 짚기 경로가 있다. | 벽·내리막·총 길이에 따른 바닥 겹침과 팔꿈치 |
| 사격·장전·장비 조작 | 173 장비 검사 ARMS 통과, 투척물 30·31·32의 동작 확인 | 각 총의 개별 손가락·손목·개머리판과 모서리에서의 접촉 |
| 손으로 물체 다루기 | 3종 도구의 손끝을 두 좌표 경로로 측정했다. | 173 검사 실패 후 재측정, 손바닥과 중간 마디 판정 |
| 승하차·조향 | 173에서 13개 조향 구간을 65표본으로 검사했다. | 좌석·경사·동승자 조합, 운전자의 시야에 들어온 팔과 무릎 |
| 자전거 탑승·공격 | 오른손은 핸들에 남기고 왼손과 요술봉·곤봉·예도를 같이 이동시키는 경로를 추가했다. | 인물별 1·3인칭 전환, 손목 거리, 실제 소지 상태 |
| 낙차·기상·피격 | 173 플레이어 9건과 NPC 12건 회복, 제어 6개 조건 통과 | 장시간 다인 전투와 가시성 경계에서의 순간 소실 |
| 머리·시선·의복 | 15°·37°·67° 정면 부근과 측면을 촬영했다. 두 복장의 원단 좌표를 검사했다. | 실제 회전 중 옆머리·발광 경계와 젖은 옷단, 모든 장신구 |

## 7. 전후 화면과 영상

게임 실행물은 원본 해상도와 틱을 보존해 로컬 검수 묶음에 둔다. 이 저장소에는 확인용 파일명과 절차를 남긴다. 동일 인물·복장·동작·카메라·틱을 먼저 맞춘 뒤 비교한다. 비교용 정지 화면 사이에 합성 프레임을 끼워 넣지 않는다.

- HumanPairs171.mp4 및 pairs171.csv는 170과 171 중 모델·클립·보정 상태·틱·발 위상과 접지 상태가 맞는 여덟 쌍이다. 영상은 1초에 한 쌍씩 넘기는 8초 무음 비교다. 실제 속도는 원본 시간 기록으로 확인한다.
- 173 이후의 비교 대상은 Human-Face-37·67, Strike-Bear-6-14, Strike-Najin-6-14, Wheel-Sleeve와 RiseView-1-handoff-04~08이다. 실제 캡처에서 판정할 때 같은 이름이라도 시점과 포즈가 달라졌다면 나란히 둔 참고 자료임을 표시한다.

## 8. 실제 측정 결과

170의 동일한 인체 검사실에서 거리 보정을 껐다가 켠 순서다. 인물·클립·설정별 68틱을 사용하고 양발이 같은 틱을 중복 기록했을 때 자세 시간은 한 번만 센다. 지지발 이동은 두 연속 접지 표본 간의 수평 거리이며 수직 들뜸과 다르다.

| 인물·동작 | 포즈 중앙값 ms | 포즈 95백분위 ms | 지지발 이동 평균 mm | 접지 표본 수 |
| --- | --- | --- | --- | --- |
| 곰 걷기 | 0.0455 → 0.0497 | 0.0772 → 0.0686 | 15.550 → 0.002 | 29 → 55 |
| 토끼 걷기 | 0.0475 → 0.0513 | 0.0650 → 0.0744 | 15.550 → 0.002 | 29 → 55 |
| 곰 달리기 | 0.0468 → 0.0524 | 0.0698 → 0.0842 | 42.767 → 0.002 | 15 → 22 |
| 토끼 달리기 | 0.0466 → 0.0501 | 0.0612 → 0.0780 | 42.767 → 0.002 | 15 → 22 |

지지발의 수평 이동은 줄었지만 네 조건의 포즈 계산 중앙값은 모두 늘었다. 보정으로 지지 표본 수가 달라져 전후 모집단도 달라졌다. 이 수치에서 전투 FPS나 전체 게임의 최대 정지 시간을 환산할 수 없다. 진단용 베이크·캡처·가시성 감시는 실전 성능 시험에서 제외한다.

## 9. 수정한 결함과 확인 범위

- 낙상 리그의 렌더링 기준을 물리 골반으로 옮기고 복원 때 움직임 상태를 초기화했다. 173에서 아홉 복장별 각 15~34프레임을 확인했고 기준 렌더러가 빠진 프레임은 없었다. 정조준·전진·점프·수영 신호·체력 감소·포복 처리도 별개로 검사했다.
- 얕은 물에 들어간 강나진 다리의 물기는 1.000에서 0.628을 거쳐 0으로 줄었다. 오염값은 첫 물 접촉에 0.475에서 0.391로 줄었다. 시험용 수위를 입력해 확인한 값이다. 비가 오는 실제 맵 전체를 시험한 것은 아니다.
- Blender 수직 광선 검사에서 병사 신발의 두 번째·세 번째 끈 노출은 각각 20/39·24/39에서 39/39로, 앞코는 255/598에서 598/598로 늘었다. 실제 게임 재질과 조명은 별도 판정한다.
- 독립적인 허벅지 각도 418건에서 원래 길이의 3배를 넘은 반바지 변의 누계가 1,550개에서 184개로 줄었다. 피크는 3.690배에서 3.192배로 감소했다. 신체 관통 개수와는 다른 지표다.

## 10. 남은 문제와 재시험

173에서 강나진 신발의 들뜸은 걷기 61.732mm, 달리기 89.784mm로 측정됐다. 손끝도 CPU 계산 0.763mm와 베이크 판정 17.023~17.155mm가 달랐다. 배율 수정 후 손끝은 두 위치의 차이가 1mm 미만이어야 하고, 발은 바닥 침투 12mm 미만·지지 중 들뜸 15mm 미만이어야 한다. 손끝 절대 간격 및 관절 변형도 별도로 확인한다.

인체 검사실은 게임의 기존 `--index-review <결과폴더>` 실행에 다음 옵션을 조합한다. 결과 폴더를 먼저 만들어야 한다. 무거운 진단 검사는 전투 성능 시험과 분리한다.

| 검사 | 추가 플래그와 판정 |
| --- | --- |
| 신체·접지·손과 옷 | `--human-lab --human-smoke --human-hero --human-atlas --human-fidelity --walk-support --cloth-cut --wet-motion --hair-motion`. HUMAN SOLE·TOUCH·REST·SEAM·WIND·WET RUN을 확인한다. SEAM의 complete는 표본 수만 뜻한다. |
| 자전거 왼손 | `--arms-review --weapon-bench --weapon-cycle --cycle-utility`에 `--cycle-najin`, `--cycle-bear`, `--cycle-rabbit` 중 하나씩 대입한다. 30Hz 76틱에서 두 준비 틱을 빼고 손목·팔 길이 오차 3mm, 핸들 5mm, 근접무기 5mm, 요술봉 9mm 미만을 검사한다. |
| 손과 핸들 | `--scout-review --wheel-contact --wheel-outfits`. SCOUT JOIN·SWEEP·KNEE를 이미지와 함께 읽는다. |
| 가시성 | 실제 전투·낙차 시나리오에 `--body-watch`를 붙인다. 화면에 들어온 48m 이내 인물의 흉곽과 렌더러·레이어를 기록한다. 의심 화면은 Body-Check 한 장, 누락 화면은 Body-Lost 세 장까지 저장한다. 표본이 없거나 카메라 밖이면 통과로 보지 않는다. |

극단적인 −130°/32° 고관절 자세와 동승자·수면·실내 모서리의 모든 조합은 검증되지 않았다. 피부 산란, 근육과 지방의 체적 보존, 천의 장력과 개별 모발 움직임은 실시간 근사다. 안면 동작 단위 전부를 구현하거나 모션캡처 데이터로 인체를 재학습하지 않았다.

## 11. 자료 사용과 권리

- 위 분야의 논문과 기술 문서는 설계·확인 기준으로 참고했다. 도표, 논문 코드, 모션 데이터와 얼굴 동작 코퍼스를 새로 포함하지 않았다.
- 인물은 기존 게임의 캐릭터와 제공된 공식 이미지를 기준으로 했다. 신규 외부 인체 모델·스킨·모션캡처 데이터를 이 작업에서 추가하지 않았다. 기존 자료 전체의 배포 권리는 이 문서가 보증하지 않는다.
- [CMU 동작 자료](https://mocap.cs.cmu.edu/)와 [AMASS의 이용 조건](https://amass.is.tue.mpg.de/license.html)을 검토했다. 어느 쪽의 데이터도 게임에 포함하지 않았다. 시험용 자료와 사용자가 제공한 영상 원본은 배포 묶음에서 제외한다.
- 병사 신발은 기존 프로젝트의 Blender 생성 스크립트로 수정했다. 새로 구입한 모델이나 유료 도구의 출력물을 추가하지 않았다. 무기·효과음 등 다른 분야의 권리 확인은 별도 검수 범위다.
