# 계곡 캠코더

Unity와 Blender 개발 환경은 [Unity 프로젝트 안내](unity/README.md)에 있습니다.

폴더 안의 `index.html`을 WebGL 2가 활성화된 Chrome이나 Edge에서 열고 **PLAY TAPE**를 누릅니다. 인터넷 연결 없이 실행됩니다.

물존펜션 앞마당에는 빨간 어린이 자전거가 있습니다. 가까이서 **F**로 타거나 내리고, **W**로 발을 굴러 출발한 뒤 페달을 밟고, **Shift+W**로 더 빠르게 가속합니다. 평지에서는 페달 리듬에 따라 시야가 가볍게 흔들립니다. 오르막에서는 안장에서 일어나 천천히 페달을 밟으며 호흡이 거칠어지고, 언덕을 넘으면 다시 앉습니다. 내리막에서는 브레이크를 놓으면 경사에 따라 가속하며 페달도 저절로 돌아갑니다. **A/D**로 핸들을 돌리고, **S**로 천천히 제동한 뒤 발로 뒤로 걷습니다. **Space**는 급제동, 마우스는 자유 시점입니다. **H**를 누를 때마다 사이렌 1~8과 총집합이 순서대로 선택되며, 키를 놓아도 선택한 파일을 끝까지 한 번 재생합니다. 재생 중 H를 다시 눌러도 현재 파일을 끊지 않습니다. **J**는 왼쪽 ET 경적입니다. 사이렌 순서는 다시 타도 유지됩니다. 타이어·림·브레이크·바구니·사이렌은 따로 손상되고, 강한 충돌이나 피격 때는 몸이 물리적으로 튕겨 나갑니다.

강나진의 자전거 동작은 원본 `20040508_자전거.mp4`의 추출 프레임과 실제 사진을 대조해 다시 맞췄습니다. 가까운 손부터 핸들을 잡고 낮은 프레임 위로 다리를 옮기는 약 2.65초의 탑승, 발로 밀고 페달에 옮기는 출발, 발을 먼저 딛고 양손을 차례로 놓는 약 2.4초의 하차를 사용합니다. 1인칭에서도 현재 시선을 유지하며 같은 전신·손 리그를 봅니다. 조향 때 상체가 따라가며 팔 길이를 늘리지 않습니다. 양옆 착지 공간이 막혀 있으면 내리지 않습니다. **V**로 같은 동작을 전신 시점에서 확인할 수 있습니다.

기본 플레이어는 현재 강나진 Step B 수정 모델입니다. 흰 티셔츠·남색 반바지·자주색 운동화·낮은 포니테일을 유지하고, 같은 몸을 1인칭과 **V** 전신 시점에서 사용합니다. **WASD** 이동, **Shift** 달리기, **Ctrl** 쪼그려 이동, **Z** 엎드리기와 기어가기, 의자 앞 **E** 앉기/일어나기, **H** 물건 집기·내려놓기·무기 수납을 사용합니다. 아래를 보면 걷거나 달리는 다리와 발이 보이고, 무기와 사물 조작에는 원본 비율의 손가락 리그가 표시됩니다. **G**는 비무장 상태의 손 흔들기입니다.

[Blender 작업본](blender/najin-playable.blend)은 몸 32관절과 양손 각각 16관절, Neutral·Walk·Run·Crouch·CrouchWalk·Prone·Crawl·Sit 클립을 포함합니다. 기본 얼굴은 보존한 C2 Neutral이며, 이전 캐릭터의 22개 표정을 이 얼굴에 자동으로 적용하지 않습니다. 기존 자전거의 핸들 접촉 리그와 한국어 음성 자료는 유지합니다. 일부 yunmi 이름은 기존 코드와의 호환을 위해 남아 있습니다.

새 모델 검사는 `node --test tests/najin-player.test.cjs`로 실행합니다. 같은 `NAJIN_PLAYER.json`을 `node tools/unity/najin-export.cjs <파일 경로>`로 내보내 웹과 Unity의 메시·가중치를 함께 갱신합니다. Unity 실제 씬 검사는 `ValleyCamcorder.Editor.ValleyNajinReviewEditor.Run`과 `--valley-najin-player-review <검사 출력 폴더>`로 실행합니다.

발사기를 든 채 자전거에 타면 자동으로 수납합니다. 강나진 손은 손가락 굽힘과 벌림 범위를 제한하고 물체 접촉점을 따라갑니다. 라이플은 미니카 한 대를 엄지와 검지로 집고, 중지로 받친 뒤 바퀴가 아래를 향한 채 장전구에 넣습니다. 차가 들어가면 손을 놓고 검지로 밀어 넣습니다. 권총과 라이플은 사진 기반 미니카 여섯 차종을 사용하며, 기존 소나타는 맵의 주차 위치 11곳에 배치돼 있습니다. 첨부 FBX와 원본 사진 41장으로 Blender에서 다시 만든 1세대 후기형 스타렉스도 회색·흰색 각 4대씩, 길가 6곳과 숙소 주변 2곳에 추가했습니다. 스타렉스는 앞문 2개와 우측 슬라이딩 도어, 보닛, 뒤쪽 리프트게이트, 글로브 박스와 가운데 좌석 트레이가 따로 움직입니다. 유리를 깨고 검은 창가 잠금 탭을 올리면 해당 차량만 잠금 해제되며, 차체 찌그러짐·유리 파손·타이어 바람 빠짐도 차량별로 적용됩니다. 번호판은 소나타와 같은 대전00 / 가 0000입니다.

기관단총은 사진을 참고한 청록색 투명 유리구슬을 발사합니다. 구슬 안에는 빨강·노랑·파랑·초록 계열의 꼬인 색 띠가 있으며 여섯 종류가 탄창에 섞여 있습니다. **3**으로 선택하고, 한 탄창에 20발씩 채워진 구슬을 왼쪽 클릭으로 연속 발사합니다. 초기 탄창과 예비 탄창 두 개를 합쳐 60발입니다. **R**로 교체할 때 남은 구슬이 있는 탄창을 보관하고, **C** 검사 중에도 분리된 투명 탄창 속 구슬을 볼 수 있습니다.

2026년 5월 원본 영상과 숲 사진에서 낙엽·흙길·바위·나무껍질·잎 재질을 추출해 지형에 적용했습니다. 가까운 활엽수 잎은 접힌 입체 메시로, 먼 숲은 가벼운 단계 모델로 그립니다. 15,390그루가 여섯 종류의 메시를 공유하며 시야 밖 나무를 제외합니다. 낮은 관목은 절 주변과 산 능선까지 이어지며, 보도 가장자리는 흙에 묻히거나 블록이 일부 빠진 형태로 마감됩니다.

숲 사이로 햇빛이 비치며 잎의 역광과 옅은 빛줄기를 볼 수 있습니다. 태양을 바라보면 따뜻한 번짐과 작은 렌즈 플레어가 나타나고, 나뭇잎·건물·산에 가리거나 시선을 돌리면 줄어듭니다.

전투 구역을 벗어나면 화면 중앙에 캠코더 글꼴로 **RETURN TO THE COMBAT AREA**와 10초 카운트다운이 표시됩니다. 구역 안으로 돌아오면 취소되고, 10초 동안 밖에 머무르면 사망해 되감기로 복귀합니다. 자전거 탑승 중에도 적용되며 일시정지 중에는 시간이 흐르지 않습니다.

사망하면 파란 화면에서 제공된 캠코더 리와인드 원본 녹음을 정상 속도로 한 번 재생합니다. 약 8초의 녹음이 끝난 뒤 리스폰합니다.

모래톱에서 숲 가장자리의 길을 따라 올라가면 약 1.07km의 주 탐방로에 닿습니다. 화양2교 쪽에는 운영담 절벽과 폭포가 있고, 반대 방향으로 가면 물존펜션과 금성식당·민박, 관광안내소, 화양서원·만동묘, 금사담을 둘러볼 수 있습니다. 금사담을 지나 화양3교를 건너면 숲길과 화양동2길을 따라 채운암에 닿습니다. 채운암에서 암서재 쪽 숲길을 따라 내려와 여울을 건너면 금사담 쪽으로 돌아옵니다. 공사 펜스 뒤에도 도로와 숲이 이어집니다.

물존펜션, 금성식당·민박, 금사담펜션은 각각 3층입니다. 1층에는 로비, 접수실과 식당이 있고 양쪽 계단은 2·3층의 중앙 복도로 이어집니다. 2층에는 201~204호, 3층에는 301~304호가 있습니다. 각 객실에는 거실과 주방, 브라운관 TV와 침상을 갖춘 침실, 전용 욕실이 있습니다. 객실 문과 욕실 문, 침실의 격자 미닫이문과 테라스 유리문을 보고 **E**를 잠시 누르면 열거나 닫을 수 있습니다. 냉장고, 수도꼭지, 전등 스위치, 가스 밸브와 레인지 손잡이는 **E**를 짧게 눌러 조작합니다. 미니카에 맞은 유리는 깨지며, 변기와 세면대는 충격이 누적되면 부서집니다.

로비의 접수실 문과 유리 접수창도 **E**를 잠시 눌러 여닫습니다. 접수대의 팜플렛과 서류, 수납함의 객실 열쇠 여덟 개를 **H**로 집거나 **T**로 던질 수 있습니다. 접수실 브라운관 TV는 로비와 테라스 입구의 게임 속 카메라 화면을 번갈아 보여줍니다.

각 숙소의 1층 식당에는 의자석과 창가의 좌식 마루가 있습니다. 의자나 방석을 보고 **E**를 누르면 앉고, 다시 누르면 일어납니다. 주방에는 냉장고, 가스 밸브와 레인지, 세척용 개수대와 조리용 싱크대가 있습니다. 접시, 그릇, 유리잔과 물병은 미니카에 맞거나 단단한 바닥에 세게 떨어지면 깨집니다. 식기와 냄비는 **H**로 들고 **T**로 던질 수 있습니다.

민박, 안내소, 매점, 쉼터 외벽에 가스통과 계량기, 실외기가 설치돼 있습니다. 게임 속 가스통이 미니카에 여러 번 맞으면 벽과 유리가 깨지고 주변 가구가 날아갑니다. 가까이 있으면 되감기 화면을 거쳐 리스폰하고, 조금 떨어져 있으면 체력이 깎인 뒤 다시 일어섭니다. 벽 파손과 해당 건물의 가스·전원 차단 상태는 리스폰 후에도 유지됩니다.

위성사진에서 하천 양안, 도로 중심선과 건물 위치를 옮겼습니다. 위성사진의 50m 눈금과 두 사진의 확대율 차이로 수평 거리를 보정했습니다. 높낮이와 수심, 자료에서 확인할 수 없는 연결 숲길과 실내는 게임용으로 구성했습니다. 채운암의 기와 처마와 단청, 불단의 좌상은 괴산군 공개 사진을 참고했습니다. [채운암 대웅전](https://www.goesan.go.kr/tour/selectTourInfo.do?key=858&tourNo=657) · [채운암 좌상](https://www.goesan.go.kr/tour/selectTourInfo.do?clgn=&key=887&tourNo=624)

첨부 로드뷰의 16초 부근에서 다리 난간과 보를, 48초 부근에서 운영담 전망 데크를 참고했습니다. 4분 48초 부근의 매점과 자판기, 5분 20초 부근의 물가 난간과 층진 암벽을 화양동길에 옮겼습니다.

육지에서 **F**를 누르면 가상의 솔숲 미니카 경기장으로 이동합니다. 나무 데크와 쉼터를 오가며 원판 표적 여덟 개를 맞히면 타이머가 멈춥니다. 보급 상자 옆에서는 **R**을 길게 눌러 미니카를 보급받습니다. **F**를 다시 누르면 출발했던 탐방 위치로 돌아옵니다.

야외 암반과 돌 포장길을 걸을 때는 `야외 돌바닥 발소리3.mp3`와 `야외 돌바닥 발소리4.mp3`의 발소리가 재생됩니다. 실내외 돌바닥을 달릴 때는 `실내 돌바닥 발소리.mp3`와 `실내 돌바닥 발소리2.mp3`에서 발이 닿는 구간만 잘라 재생합니다. 아스팔트 도로와 다리 위에서는 `야외 돌바닥 아스팔트 발소리.mp3`에서 추출한 걷기·달리기 소리가 재생됩니다.

돌, 아스팔트, 나무 바닥 녹음에서 발이 닿는 부분을 골라 바람 잡음을 줄였습니다. 폭포 소리는 화양교 2 위와 폭포 주변 어느 방향에서든 들리며 폭포에서 멀어질수록 잦아듭니다.

돌계단을 오르내릴 때는 `실내 계단 올라가기.mp3`와 `실내 계단 내려가기.mp3`를 이동 방향에 맞춰 재생합니다. 높은 곳에서 돌바닥으로 착지하면 `실내 계단 내려가기 점프.mp3`에서 추출한 타격음이 낙하 속도에 맞춰 재생됩니다.

물가의 나무 발판, 전망 데크와 숙소 테라스에서는 `야외 나무바닥 발소리.mp3`와 `야외 나무바닥 발소리2.mp3`에서 자른 녹음이 걷기와 달리기에 맞춰 재생됩니다.

숙소 로비·복도·객실의 마루와 식당의 좌식 마루에서도 같은 녹음의 걷기·달리기 발소리가 재생됩니다.

실내외 나무 계단을 오를 때는 `야외 나무계단 올라가는 소리.mp3`에서, 내려갈 때는 `나무계단 내려가는소리.mp3`에서 자른 발걸음이 재생됩니다.

숙소 접수실·식당·객실 욕실의 타일과 안내소 등의 실내 석재 바닥에서는 `실내 돌바닥 발소리.mp3`와 `실내 돌바닥 발소리2.mp3`에서 자른 발걸음을 재생합니다.

낙엽이 깔린 흙바닥과 비포장 길, 연습장의 흙바닥에서는 `야외, 흙길 낙엽 발소리.mp3`에서 자른 걷기·달리기 발걸음을 재생합니다.

낮은 잔디를 걷거나 달릴 때는 `야외 잔디밭 발소리.mp3`와 `잔디밭 발소리2.mp3`에서 자른 발걸음이 재생됩니다.

무성한 풀숲에서는 `풀숲헤쳐나가기 풀밭 발소리.mp3`의 발걸음과 풀잎이 스치는 소리가 이동 속도와 접촉 강도에 맞춰 들립니다.

달리기를 계속하면 `호흡소리.mp3`에서 자른 호흡이 점차 가빠집니다. 걷기로 돌아오면 숨이 느려지고 마지막에 천천히 심호흡한 뒤 잦아듭니다.

## 캐릭터 애니메이션 검증

Chrome 또는 Edge의 주소창에서 열린 `index.html` 주소 뒤에 `?animation-test=1`을 붙이고 **WINDOWED**, **F**를 누릅니다. 연습장에서 임시 캐릭터가 걷기, 달리기, 정지, 회전을 반복합니다. 상자를 양손으로 든 채 이동하며 도구 반동과 작은 충격에 반응합니다. 임시 캐릭터는 테스트 모드에서만 생성됩니다. `node --test tests/animation.test.cjs`로 30·60·120 FPS 입력 간격의 포즈, 그립, 발 고정, glTF 로딩을 재현할 수 있습니다.

- `animation.js`는 본 계층, 포즈와 클립 샘플링, 가중치·본 마스크·가산 혼합, Two-Bone IK, 120Hz 고정 업데이트를 담당합니다. 렌더러는 본 팔레트와 정점 가중치 네 개를 사용해 WebGL 2에서 스키닝합니다. 기존 1인칭 손과 소매는 각각 손목 앵커와 절차적 메시 변형을 사용합니다.
- NPC나 다른 플레이어를 연결할 때는 이동 계층에서 확정된 월드 위치 `at`, 방향 `yaw`, 월드 속도 `velocity`, 접지 여부 `grounded`를 `Character.update(dt, input)`에 전달합니다. 시간 단위는 초이며 `yaw`는 게임 카메라와 같은 라디안 방향을 사용합니다. 캐릭터 리그는 `pelvis`, `spine`, `head`, `upper` 본 마스크용 인덱스 목록, 좌우 `legs`·`arms` 본 체인, `ankleHeight`를 연결합니다. `ground(x,z,ankleY)`는 지면 높이 `y`, 법선 `normal`, 오디오 표면 `surface`를 반환합니다. `render(meshes)`는 보간된 그리기 데이터를 반환합니다. 발이 새로 고정되면 `footstep` 이벤트를 보냅니다.
- 보행 클립은 한 주기에 좌우 발이 각각 한 번씩 디디는 제자리 동작을 사용합니다. `gaits` 옵션의 `stride`는 한 주기에 이동하는 거리, `stance`는 각 발의 접지 비율입니다. `Turn`의 `frequency`는 초당 회전 걸음 주기입니다. 외부 모델을 연결할 때는 모델의 진행 방향과 본 인덱스, 클립 위상에 맞춰 이 값을 지정합니다. 리그별 관절 굽힘 방향과 각도는 `kneePoles`, `elbowPoles`, `kneeLimits`, `elbowLimits`로 조정할 수 있습니다.
- `useTool(action)`의 `pose` 콜백은 보간된 캐릭터 행렬과 포즈를 받아 도구의 렌더링 행렬과 좌우 손목 그립의 월드 위치·회전을 반환합니다. `toolImpulse()`와 `impulse()`는 포즈에 적용되는 감쇠 반응입니다. 1인칭 착지·충돌 반응은 소매와 들고 있는 소품에 전달됩니다. 이동 충돌체, 조준, 발사 판정은 게임 로직이 관리합니다. `H` 집기·내려놓기와 `E` 조작은 기존 1인칭 앵커와 충돌 검사를 사용합니다.
- `await Valley.characterGLTF.load(renderer, source, {node, buffers, resolveBuffer})`는 GLB 또는 glTF 2.0 JSON에서 선택한 스키닝 메시와 본 변환 클립을 읽습니다. 팔레트당 본은 최대 128개입니다. 메시에는 기본 색상과 정점 색상을 적용합니다. PBR 텍스처, 모프 타깃, 압축 확장은 별도 렌더링 지원이 필요합니다. [Khronos glTF 2.0 스킨 규격](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#skins)
- 임시 캐릭터의 메시, 본과 보행 클립은 코드로 생성합니다. 실제 인물 수준의 결과를 내려면 스키닝된 전신 메시와 그 리그에 맞는 걷기·달리기·횡이동·회전 클립, 도구 그립 데이터가 필요합니다. 부분 액티브 래그돌에는 별도의 강체 관절과 충돌 처리가 필요합니다.

| 입력 | 동작 |
| --- | --- |
| 마우스 | 시야 이동 |
| W A S D | 걷기 |
| Shift + W A S D | 달리기 |
| Space | 서 있는 상태에서 점프하거나 낮은 바위를 타고 넘기 |
| Ctrl | 육지에서 누르고 있으면 쪼그리기 / 수영 중 누르면 잠수 전환 |
| C | 들고 있는 발사기 검사 |
| Z | 엎드리기 전환 |
| 왼쪽 클릭 / 누르고 있기 | 한 대 발사 / 연속 발사 |
| 오른쪽 클릭 | 정조준 전환 / 정조준 중 격자 숨김 |
| 1 / 2 / 3 | 보라색 미니카 라이플 / 연두색 미니카 권총 / 스파이럴 유리구슬 기관단총 꺼내기 |
| R | 라이플에 한 대씩 장전 / 권총이나 기관단총의 카트리지 교체 / 더플백 근처에서 길게 눌러 보급 |
| M | 권총의 모터 켜기와 끄기 |
| H | 가까운 물건 들기 / 손에 든 물건 내려놓기 |
| T | 손에 든 물건이나 발사기를 앞으로 던지기 |
| E | 설비 조작 또는 앉기·일어서기. 문과 접수창은 잠시 누르기 |
| F | 미니카 경기장으로 이동 / 계곡 탐방으로 돌아오기 |
| Esc | 일시정지 |

Ctrl을 누른 채 Z를 두 번 누르면 엎드렸다가 쪼그린 자세로 돌아옵니다. 텐트 밖에서는 Ctrl을 떼면 일어섭니다. 텐트 안에서는 낮은 자세를 유지합니다.

깊은 물에 들어가면 자동으로 수영합니다. Ctrl을 눌러 잠수한 뒤 마우스로 아래나 위를 보고 W를 누르면 해당 방향으로 헤엄칩니다. S는 뒤로, A와 D는 좌우로 이동합니다. 수면 아래에서는 발사기와 주변 효과음이 먹먹해지고 물 흐름과 기포 소리가 들립니다. 수면 위로 올라오면 숨이 차오릅니다. 물속에서 숨을 모두 쓰면 체력이 줄고, 체력이 0이 되면 들고 있던 물건을 떨어뜨린 뒤 파란 되감기 화면을 거쳐 모래톱에서 다시 시작합니다. 리스폰하면 기존 발사기를 다시 듭니다. 나머지 떨어뜨린 소품과 게임 시각은 이어집니다.

마지막 피해를 받고 4초가 지나면 체력이 1씩 회복됩니다. 회복을 시작한 뒤 5초가 지나면 회복 간격이 점차 짧아지고, 체력 100에서 멈춥니다.

의자, 탁자, 튜브에 몸을 대고 걸으면 무게에 따라 밀립니다. 탁자 위 컵, 도시락통, 보온병도 H로 들 수 있습니다. 이 물건들은 미니카에 맞거나 달려서 탁자를 들이받으면 흩어집니다. H로 내려놓거나 T로 던진 물건은 가까이서 바라보고 H로 다시 줍습니다. 가까운 물건이 없는 상태에서 H를 누르면 발사기를 넣거나 꺼냅니다. 발사기를 든 채 바닥을 바라보고 H를 누르면 바닥에 내려놓습니다. 의자에 앉은 상태에서도 미니카를 발사할 수 있습니다.

바람이 빠진 튜브는 들면 손 아래로 늘어집니다. H로 내려놓거나 T로 던지면 바닥에 처음 닿을 때 비닐 가장자리가 접히고 철퍽 소리가 납니다.

텐트와 파라솔 천은 바람에 움직입니다. 미니카를 가까이서 맞히면 텐트, 파라솔, 의자 천이 찢어지고 튜브는 바람이 빠집니다. 찢어진 영역이 누적되며 기존 구멍으로는 미니카가 통과합니다. 멀리서 맞힌 천과 튜브는 잠깐 눌렸다 펴집니다. 플라스틱 탁자는 가까운 충돌에 불규칙하게 휘거나 파편이 떨어집니다. 의자와 탁자의 금속 프레임, 파라솔 기둥에 맞으면 불꽃이 튀고 충돌이 가까울수록 크게 휩니다. 탁자에 손상이 쌓이면 상판과 좌판, 프레임이 분리돼 바닥에 떨어집니다. 의자와 파라솔은 한쪽이 심하게 휘면 균형을 잃고 넘어집니다.

텐트의 금속 지지대에 미니카가 맞으면 금속 타격음과 불꽃이 나고 미니카가 튕깁니다. 같은 곳을 반복해서 맞히면 더 크게 휘며, 서로 떨어진 세 곳 이상에 손상이 충분히 쌓이면 지지대와 천이 함께 내려앉습니다.

권총은 카트리지 다섯 개로 시작합니다. 교체할 때 빈 카트리지는 버리고, 미니카가 남아 있으면 주머니에 돌려놓습니다. 미개봉분은 보라색 뚜껑을 따고 카트리지를 옆에서 밀어 끼웁니다. 보관분을 다시 꺼내면 남은 미니카 그대로 장착합니다. C로 검사할 때는 카트리지를 빼서 노란 축이 도는 모습을 확인하고 다시 끼웁니다.

라이플은 장전된 미니카 여섯 대와 예비 미니카 열여덟 대로 시작합니다. R을 누르면 옆문을 열어 한 대씩 장전합니다. 빈 상태에서 시작하면 벨트로 새 미니카를 보내며, 처음 두 대를 넣을 때 작은 벨트음이 납니다. 미니카가 남은 상태에서 시작하면 검지로 밀어 넣습니다. 남은 미니카가 적을수록 깊게 밀어 넣습니다. 장전 중 왼쪽 마우스 버튼을 누르면 문을 닫고 기본 자세로 돌아갑니다. 오른쪽 마우스 버튼을 누르면 문을 닫은 뒤 정조준합니다. 이미 들어간 미니카는 남습니다. C로 검사할 때는 옆문을 열어 내부를 살펴봅니다.

모래톱의 더플백 옆에서 R을 2.4초 동안 누르면 권총을 선택했을 때 카트리지 두 개, 라이플을 선택했을 때 예비 미니카 열두 대가 추가됩니다. 게이지가 차는 동안 가방을 뒤적이는 소리가 나고, 보급이 끝나면 주머니에 넣는 소리가 두 번 들립니다. 도중에 키를 떼거나 가방에서 멀어지면 게이지가 초기화됩니다. R을 떼고 다시 길게 눌러 보급을 반복할 수 있습니다.

권총은 주황색 스위치를 오른쪽으로 밀면 모터가 켜지고 왼쪽으로 밀면 꺼집니다. 모터가 꺼져 있으면 벨트가 미니카를 앞쪽 롤러까지 보내고 멈춥니다. 빈 카트리지에서는 벨트가 계속 돕니다. 라이플은 발사할 때 전방 모터음과 벨트의 기어·롤러 소리가 함께 납니다. 두 발사기 모두 발사 중 왼쪽 마우스 버튼을 계속 누르면 연속으로 이어지고, 손을 떼면 진행 중인 한 번의 동작을 마치고 멈춥니다. 미니카는 권총보다 라이플에서 더 빠르게 출발하고 더 멀리 날아갑니다.

## 그래픽 에셋

Blender 원본은 [valley-assets.blend](blender/valley-assets.blend)에 있습니다. 2001년 8월 18일과 26일 촬영 영상에서 운영담 암벽의 균열과 숲 경계, 자갈톱과 수면 색을 참고했습니다. 계곡과 건축 마감 재질, 숙소 시설물, 조립한 소나타, 야영 식기, 16관절 1인칭 손을 컬렉션별로 확인할 수 있습니다. 영상은 풍경을 참고한 자료로 사용했습니다.

윤미 확인 자료: [전신과 몸짓](assets/design/yunmi-summer.png), [22가지 표정](assets/design/yunmi-expressions.png), [손 인사 애니메이션](assets/design/yunmi-wave.gif), [눈 깜빡임](assets/design/yunmi-blink.gif), [제공 FBX와 비교](assets/design/yunmi-before-after.png).

윤미의 편집 원본은 [yunmi-player.blend](blender/yunmi-player.blend), 교환용 파일은 [yunmi-player.fbx](blender/yunmi-player.fbx)입니다. 제공된 Tripo FBX는 뼈대가 없는 약 187만 삼각형의 단일 메시였으므로, [보존한 FBX 참조](blender/yunmi-reference.blend)의 비율을 바탕으로 변형 메시를 다시 구성했습니다. 원본 포니테일 표면을 유지하고 두피·앞머리·얼굴·손·의상의 뭉개진 부분은 편집 가능한 표면으로 교체했습니다. 코의 돌출과 코 선은 없습니다. 눈 중심 간격 128mm·한쪽 눈 폭 70mm·안쪽 간격 58mm, 눈 높이 1.476m와 입 위치를 [랜드마크](blender/yunmi-landmarks.json)에 기록했습니다.

몸 27개 변형 뼈와 양손 각각 16개 관절, 별도 IK 제어 뼈 9개를 편집할 수 있습니다. Idle/Walk/Run/Jump/Fall과 9가지 손짓의 몸·손·얼굴·신발 액션 및 NLA 미리보기가 동기화돼 있습니다. 얼굴은 공통 정점에 22개 표정의 열림·깜박임 모프와 시선·좌우 눈 제어를 사용합니다. 브라우저와 Unity가 같은 모프·관절 좌표·동작 카탈로그를 사용하며 손짓에는 실제 손가락 관절을 적용합니다. V는 시점 전환, G는 인사입니다. 맨손 3인칭에서 인사를 확인할 수 있습니다.

`blender --background --python-exit-code 1 --python blender/yunmi-player.py`로 재생성하고 `node tools/unity/yunmi-export.cjs`로 Unity 메시·관절 가중치·얼굴 모프를 갱신합니다. 피부, 앞머리, 얼굴은 각각 `blender/yunmi-fbx-body.py`, `yunmi-fbx-fringe.py`, `yunmi-facial-rig.py`에 있습니다. 음성 재생성은 `python tools/yunmi-voice.py --model-dir <Supertonic-3 캐시> --deps <supertonic 패키지 경로>`로 실행합니다. 모델은 별도로 받으며 저장소에는 생성된 WAV와 모델 버전·문구·시드·해시를 담은 `assets/audio/yunmi/Manifest.json`만 포함합니다. 실제 장면 검증은 `--valley-yunmi-review <결과 폴더>` 옵션으로 실행하며 전신·얼굴·표정·1인칭·무기 파지·탑승·전도 화면을 저장합니다.

자전거 원본은 `blender/bicycle.blend`와 `blender/bicycle.fbx`, 자전거용 손은 `blender/najin-cycle-hand.blend`와 `blender/najin-cycle-hand-right.fbx`입니다. `blender/build-bicycle.py`와 `blender/build-cycle-hand.py`로 해당 모델만 다시 생성합니다. `tools/author-bicycle-grip.cjs`가 엄지·제동 손가락의 접촉을 맞추고, `tools/export-cycle-motion.cjs`와 `blender/yunmi-bicycle-motion.py`가 게임의 27개 몸 관절·양손 16개 관절 값을 편집 가능한 타임라인으로 옮깁니다. 기존 `yunmi-` 파일명은 프로젝트 호환을 위해 유지하며, 공식 캐릭터 이름은 강나진입니다.

`node --test tests/bicycle-reference.test.cjs tests/bicycle-first-person.test.cjs tests/bicycle-grip.test.cjs`로 양쪽 동작, 독립 손 접촉, 관절 길이, 발바닥의 페달 접촉, 지면 지지와 시점 연속성을 검증합니다. Unity의 `--valley-cycle-reference-review <출력 폴더>`와 `tools/bicycle-browser-review.cjs`는 실제 F 입력부터 양쪽 탑승·하차, 주행, 제동과 버튼 누르기를 실행하고 화면을 저장합니다. 비교 이미지는 `assets/design/najin-bicycle-model.png`, `najin-bicycle-hands.png`, `najin-bicycle-motion.png`, `najin-bicycle-game.png`입니다.

유리구슬의 원본은 `blender/smg-marbles.blend`, 디자인 미리보기는 [smg-marbles.png](assets/design/smg-marbles.png)에 있습니다. `blender --background --python-exit-code 1 --python blender/smg-marbles.py`로 구슬을 다시 생성하고 `node tools/unity/gear-export.cjs`로 탄창과 발사체 메시를 Unity에 내보냅니다. `node --test tests/marbles.test.cjs`는 구체 표면과 내부 색 띠, 잔탄·급탄·장전 상태를 확인합니다. Unity의 `--valley-marble-review <출력 폴더>`는 실제 연사·장전과 구체 충돌·착지를 검증하고 화면을 저장합니다.

스타렉스의 편집 원본은 [starex.blend](blender/starex.blend), 교환용 파일은 [starex.fbx](assets/models/starex.fbx)입니다. 첨부 FBX를 줄인 [기준 메시](blender/starex-scan.blend)와 원본 사진 41장을 사용해 둥근 지붕, 보닛·전면 유리, 앞뒤 램프와 범퍼를 다시 맞췄습니다. 소나타와 같은 대칭 곡면 보정으로 48개 부품, 실내와 움직이는 경첩을 함께 맞추며, 회색·흰색 각 4대를 맵 8곳에 적용합니다. [제작·재생성 방법](blender/starex-scan.md), [모델 검토](assets/design/starex-model.png), [게임 화면](assets/design/starex-in-game.png)을 참고하세요. Blender 생성 후 `node tools/unity/starex-export.cjs`로 메시·경첩·손잡이·충돌을 갱신하고, `node tools/unity/rebuild-landscape.cjs --starex-review`로 Unity 맵과 실제 개폐·파손 동작을 검증합니다. 기존 번호판 UV와 다른 차량·맵 데이터는 보존합니다.

기존 시설물 모델을 다시 생성하려면 Blender 실행 파일로 `blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python blender/build-assets.py`를 실행합니다. 이 명령은 Blender 원본과 게임에서 직접 읽는 [메시](blender-models.js) 및 [텍스처](location-textures.js)를 함께 생성합니다.

`20010818_화양계곡.mp4`의 2분 23초와 6분 14초 부근에서 모래톱 텐트와 물가의 다색 파라솔, 파란 탁자와 노란 접이식 의자를 참고했습니다. 3분 20초 부근의 올리브빛 수면과 밝은 물결, 4분 24초와 5분 05초 부근의 다리 너머 숲과 산세, 7분 12초 부근의 파란 보트형 튜브도 게임의 3D 장면으로 옮겼습니다.

하류 지형은 `20010818_화양계곡.mp4`의 3분 48초 부근에 보이는 물가 숲과 8분 26초 부근의 얕은 물 아래 자갈, `20010826_화양계곡.mp4`의 5분 06초 부근에 보이는 층진 암반을 참고해 구성했습니다.

손의 피부와 캠핑 천, 튜브 비닐, 낡은 성형 플라스틱에는 내장 이미지 생성 도구로 만든 [추가 재질](camcorder-surfaces.js)을 씁니다.

<details>
<summary>추가 재질 생성 프롬프트</summary>

```text
Use case: photorealistic-natural
Asset type: square four-material diffuse texture atlas for a 3D summer picnic scene from a Korean 2001 home-video aesthetic.
Create a 2 by 2 grid of exactly four photographic material swatches. Each covers its quadrant completely with straight flush boundaries at the middle and no visible margins. Upper left is lightly used neutral gray-beige woven nylon camping fabric, real fine ripstop threads and a few shallow soft folds, diffuse natural light. Upper right is off-white slightly glossy flexible inflatable PVC, very fine texture, softly worn, subtle cloudy creases and wet sheen, neutral so it can be recolored. Lower left is a very tight macro flat texture of warm light-tan hand and forearm skin, fine pores, faint skin creases, faint small cool veins, fine peach fuzz, softly lit and realistic, with no recognizable face, limb shape, nails or fingers. Lower right is muted cool light-gray early-2000s molded picnic furniture plastic, slight stipple, tiny handling scratches, and irregular faint fading. All four are flat orthographic evenly exposed material studies, edge to edge with no objects, figures, logos, text, hard shadows, background, or dividers.
```

</details>

내장 이미지 생성 도구로 모래, 화강암, 숲 수관, 소나무 껍질의 사진 질감과 투명한 잎사귀 이미지를 만들었습니다. 게임은 [textures.js](textures.js)에 들어 있는 이미지를 지형과 식생 메시의 표면에 사용합니다.

<details>
<summary>질감 생성 프롬프트</summary>

```text
Use case: photorealistic-natural
Asset type: one square four-material color atlas for an offline 3D first-person game.
Make a clean 2 by 2 grid of FOUR photographic material tiles, each filling exactly one quadrant, with flush unmarked boundaries at 50% x and 50% y. Top left: warm gray beige riverbank sand with fine natural gravel, intermittent brown silt, sparse small round pale pebbles, diffuse light, straight down. Top right: weathered Korean valley granite, silver gray with rose-beige streaks and dark hairline fissures, rough crystalline grain, subtle mottled moss stains, straight-on, no large cast shadow. Bottom left: dense summer Korean mixed broadleaf woodland canopy as seen from directly above, small tightly packed varied deep green treetops and olive highlights, dark leafy interstices. Bottom right: close straight-on deeply textured pine bark, muted charcoal brown, vertical grain. Consistent subdued natural daylight and true photographed detail. Each tile should be as seamless and evenly exposed as possible. All 4 quadrants edge to edge, no outer margins or gaps, no labels, text, borders, figures, objects, water, hills, horizon or perspective.
```

```text
Use case: photorealistic-natural
Asset type: transparent foliage cutout texture for a 3D summer valley.
Isolated large dense irregular spray of green Korean mixed broadleaf tree foliage, photographed in soft humid afternoon daylight against genuine transparent alpha. Broad shallow-dome silhouette with several overlapping olive-green and deep forest green sprays of small naturally crisp leaves and many tiny transparent gaps at all edges. Look straight at the side of a mature canopy branch, at the level of the leaves, with slender brown twigs partially hidden in it. Fill nearly the entire wide frame with one contiguous organic leafy spray, centered and fully in frame. Natural photographed exposure and authentic texture. No ground, no central trunk, no distant branches, no cast shadow or background, no text.
```

</details>
