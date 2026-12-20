# Unity 검증 기록

Unity 6000.6.12f1 · D3D11 · HwayangValley. 경로는 저장소 상위 폴더 기준이다.

- 734c15d · _work/hwayang-final-ground-and-river/result.txt에서 22개 통과. 거점 선택, 하강, 숲 보행, 경계 이탈과 복귀, 사망 후 재배치를 포함한다.
- 같은 폴더의 environment-audit.json에서 본 지형 수목 15,373개와 외곽 83,248개를 검사했다. 암석 1,930개 중 1,890개는 지면, 40개는 다른 돌에 닿았다. 이 수치는 접지 판정이다.
- graphics-presets.csv에서 1920×1080 출력, Intel Arc B370, 설정별 60프레임 평균 렌더 시간은 LOW부터 ULTRA 순서로 숲 9.85 / 12.41 / 13.26 / 16.87ms, 물가 8.88 / 10.26 / 12.11 / 15.21ms였다. 동적 해상도 적용, 전체 게임 FPS 미측정. 추가 충돌체 적용 전 측정값이다.
- e24354c · _work/revision35/trunk1/result.txt 23개 통과. 줄기 2,477개를 재사용하고 12,904개를 1,117개 타일에 추가했다. 15,381개에서 허리 높이의 두 방향 광선이 목재 충돌체에 닿았다. 외곽은 이동 경계 내부만 포함한다. 같은 폴더의 environment-audit.json에서 접지 경고 0건.
- af8a808 · _work/revision35/channel4/result.txt 24개 통과. channel-before 대비 655점에서 수면 누락 83→0, 하상 돌출 또는 깊이 4cm 이하 84→0. 줄기 15,365개 통과. 암석 1,930개 중 지면 1,886개, 다른 돌 위 44개. 재배치한 바위 24개에 추가한 충돌체를 각각 위에서 검사하여 24개 통과.
- _work/revision35/ui3 · f9622dc · 28개 통과. 리와인드와 위성 상승 시 몸체 비활성, 재배치 후 복귀 확인. D 방향 271m 표시와 로그 일치. 슬라이드 41의 image101 배경 RGB(0,2,200), 트림 (1,0,69), image104 강조색 (201,211,84)을 사용했다.

## 연장 수면과 자연석

- _work/revision35/banks0 대비 rocks3에서 수면 아래 792점의 오판이 791→0건, 수면 위 및 바깥 1,555점의 오판이 28→0건으로 줄었다. 렌더 메시와 수위 차이가 5mm를 넘는 표본은 792→0건이다. 실제 계곡 수심을 측량한 결과는 아니다.
- rocks1에서 캡처 중 거점 재선택 시험이 실패해 자동 검사에서만 시간을 직접 진행하도록 했다. rocks3에서 2초 후 재선택과 5초 대기를 포함한 28개 검사 통과.
- 1,930개 암석을 위치에 따라 두 재질로 분류했다. 접지 경고는 0건이다. 근접 캡처의 구도에 따라 주변 물체가 시야를 가릴 수 있다.

## 보도블록

슬라이드 17의 image47.jpeg 규격을 참고했다. paver0과 paver1의 12-pavers.png에서 동일 지점의 줄눈을 비교했다. 출입구 9곳을 포함한 81개 포장 구간을 확인했고 29개 검사가 통과했다. 블록마다 독립 충돌체를 만들지 않고 기존 보도 충돌 메시를 유지했다.

## 금사담 부근의 하상

_work/revision35/sand0과 sand2에서 같은 좌표의 하상과 수위 차이를 비교했다. 게임 좌표 325~385m 구간을 길이 방향 1m마다 가로 19점씩 조사했다. 단면별 폭이 달라 표본 비율을 면적 비율로 해석할 수 없다.

|게임 속 하상 표본|수정 전|수정 후|
|---|---:|---:|
|수면 이상|129|331|
|수면 아래 60cm 이내|164|360|
|60cm 초과|847|449|
|누락|0|0|

전체 30개 검사가 통과했다. 배치한 돌 251개 중심에서 아래쪽으로 쏜 광선이 공유 충돌 메시와 만났다. 개별 돌 위 보행과 수영 전환은 별도 확인이 필요하다. 수정 전후의 13-geumsadam.png를 비교했다.

## 08 암서재 외관과 마루

Unity D3D11 검사 폴더는 작업 루트의 `_work/revision35/study0`(변경 전), `study3`(변경 후)이다. 14-study-11, 16, 39는 건물 로컬 좌표의 카메라 위치에서 가져온 파일명이다. 39는 건너편 구도 비교용이며 동원식당 좌표를 측량한 결과는 아니다.

31개 검사가 통과했다. 추가한 검사는 대청과 오른쪽 툇마루에서 충돌면 높이 오차 3cm 이내, 문 앞 중앙 2m 구간에서 새 메시와 가슴 높이 광선의 충돌 없음, 지붕 렌더러 활성 상태를 확인했다. 기존 계단 보행과 문 개폐는 별도 확인 대상이다. 기존 실내동의 지붕 충돌은 유지했고 추가 처마에는 충돌이 없다.

Blender 5.3에서 `blender --background --factory-startup --python-exit-code 1 --python tools/unity/amseojae.py`로 재생성한다. 마루와 기둥 1,220개, 지붕과 장식 72,224개 삼각형의 인덱스 범위와 정점 유한성을 검사했다.

## 09 채운암 도로 절개면

road0과 road2의 15-road-south 및 15-road-north를 비교했다. 원본 2863번 타일의 인접 높이 차가 23.26m였다. 지형 경계를 공유해 낮은 정점을 올리지 않고 높은 정점을 제한했다. Unity에서 변경한 15개 타일 모두 표시 메시와 충돌 메시가 같았다. 검사지역(x -341~ -176, z -576~ -475)의 격자 축 방향 최대 높이차/수평거리 비는 0.989였다. 실측 경사나 삼각면 전체의 최대 기울기를 의미하지 않는다. 32건 통과.

## 08 후속 출입 시험

door2에서 38건 통과. 두 문짝의 Use를 각각 호출한 뒤 실제 플레이어 이동으로 계단을 올라 실내로 진입했다. 안에서 문을 닫고 닫힘 위치를 검사한 후 다시 열고 내려왔다. 키 입력과 조준 인식은 별도 확인 대상이다. 15-store는 기존 상점 쪽 시야로 수목에 일부 가린다. 동원식당의 정확한 좌표로 간주하지 않는다.

## 10 채운암 석탑

court1 검사 39건 통과. 15-court와 17-pagoda로 대웅전과의 배치를 확인했다. 탑 중앙에서 수직으로 충돌을 검사했다. Blender 5.3에서 공통 내보내기 모듈 분리 전후 암서재 파일의 SHA256이 같다.

## 09 사면 보강

slope3 검사 41건 통과. 새로 배치한 바위 159개의 접지와 공유 충돌 메시를 검사했다. 전체 2,340개 중 산사면 678개, 하천 1,662개로 집계됐다. 새 암석의 모든 정점을 기존 CHAEUNAM ROAD와 FOREST TRAIL 구역에 대조했다. 영역에 들어가는 정점은 없었다. 삼각형 전체나 실제 이동 경로의 무충돌을 보장하는 검사는 아니다. 관목 1,102개는 렌더링 인스턴스다.

## 10 대웅전 처마

hall1 최종 42건 통과. 수면 792개와 육지 1,555개 표본 오분류 및 수위 오차 판정 0건. 환경 검사 findings 0건. 마당과 처마 근접 화면에서 현판과 출입구 가림을 점검했다. 목탁은 시각 요소이며 타격 상호작용은 없다. 작업 루트 _work/revision35/compare-08-10.html에서 수정 전후 여섯 구도를 볼 수 있다. 전후 이미지 쌍의 크기 일치와 내용 차이를 확인했다.

## 08~10 · 암서재 기단과 채운암 상단, 능운대 연결 구간

- _work/revision35/site3에서 Unity D3D11 검사 49건 통과. Blender에서 내보낸 메시 6개에 잘못된 정점 인덱스, 비유한값, 퇴화 삼각형이 없었다.
- 화양동2길 굽이의 충돌면 432곳을 확인했다. 플레이어를 기존 도로에서 출발시켜 연결부를 왕복하고 펜션 마당에 다녀오게 했다. 별도로 삼성각 계단 아래에서 상단까지 올랐다. 암서재 문과 계단 왕복도 다시 확인했다.
- 하천 655개 단면과 물 안쪽 792곳, 바깥쪽 1,555곳의 환경 검사에서 오류가 없었다. 기존 하천 및 사면 바위 2,340개 집계에 새 능운대 메시를 포함하지 않는다.
- _work/revision35/compare-sites.html에서 12개 구도를 비교할 수 있다. 보행 시험은 자전거와 자동차 주행, 실측 위치 검증을 대신하지 않는다.

## 08~10, 13 · 실내 출입과 화양동2길 굽이

- inside5 Unity D3D11 검사 57개 통과. --valley-forest-walk 및 --valley-bend-ride 사용. 실내 출입은 삼성각 계단과 중앙 출입구, 두 펜션의 마당과 현관에서 플레이어 이동으로 확인했다. 지붕은 하향 광선 검사로 한정했다.
- PASS Shrine and lodge roof contacts 75/75
- PASS Starex clearance 249 poses, 996/996 tire points, 0 blocked
- PASS Bike 0 reached 10/10, two wheels 1031/1031, peak 3.95 m/s, end (-385.21, 5.60, -487.84)
- PASS Bike 1 reached 10/10, two wheels 1527/1534, peak 2.49 m/s, end (-374.47, 8.34, -540.15)
- inside2에서 급커브 차체 간섭 1건을 발견하고 해당 구간 노면 중심에서 난간까지의 거리를 2.12m에서 2.68m로 늘렸다. 스타렉스는 차체 4.71 × 1.82 × 1.985m, 바퀴 중심 좌표는 Blender 기준점, 하단 여유는 0.25m로 가정했다. 굽이 양 끝 2.4m 제외, 중앙선 각 선분 방향 기준이다. 동적 회전 반경과 충돌 반응을 시험하지 않았다.
- 자전거는 양쪽 끝에서 각각 정지 출발하고 도중에 위치 보정 없이 페달, 제동, 조향 입력으로 이동했다. _work/revision35/inside5/bend-0.csv와 bend-1.csv는 10틱 간격이다. 구간 도착 허용 반경은 중간 1.65m, 종점 1.2m다.
- _work/revision35/interiors-drive.html에 화면과 주행 궤적을 정리했다.

## 08~10 · 건축 마감과 채운암 접근로

approach4에서 Unity 검사 58개를 통과했다. PPT 9~15와 게임의 같은 위치에서 촬영한 inside5 및 approach4 화면을 _work/revision35/approach-review.html에 정리했다. Blender 내보내기 메시 8개에서 인덱스 범위 오류와 퇴화 삼각형은 없었다.

- approach1에서 도로 횡단 공사 펜스에 막혔다. 원본 구조와 충돌체를 보존하고 자전거 경로만 북쪽으로 최대 3.95m 비켜 잡았다. 직진 통과로 해석하지 않는다.
- approach2에서 반대 방향 펜션 앞 진입판에 걸렸다. 가장자리가 도로면 아래로 이어지게 조정했다.
- --valley-bend-ride 검사에 CHAEUNAM ROAD 90개 지점과 기존 굽이 9개 지점을 사용했다. 각 방향 출발점에서 정지 출발하고 이동 중 위치 보정은 없다. 중간 도달 반경 1.65m, 종점 1.2m, 좌표 기록 간격은 물리 10틱이다.
- PASS Bike 0 reached 99/99, two wheels 4730/4757, peak 4.06 m/s, end (-162.64, 6.61, -488.02) · 수평 이동 약 298.5m. 펜스 인근 표본 x=-311.38, z=-525.62
- PASS Bike 1 reached 99/99, two wheels 4302/4344, peak 4.27 m/s, end (-385.21, 5.60, -487.82) · 수평 이동 약 297.3m. 펜스 인근 표본 x=-311.49, z=-525.65

## 14 · 고정 차량 유지

스타렉스와 EF쏘나타는 고정 지형물로 유지한다. 운전 변경분은 제외했고 기존 상호작용을 유지했다. --valley-starex-review의 fixedvan 검사 26개가 통과했다. 스타렉스 8대와 쏘나타 11대가 유지되며 스타렉스의 문, 유리, 좌석, 지붕 아래 공간 및 차체 반응을 확인했다. 이 결과는 연식 및 실제 모델 형상 일치를 보장하지 않는다.

## 10~11 · 지붕 접지와 금성식당민박 뒤뜰

- Unity 6000.6.12f1 D3D11 --valley-environment-audit 및 --valley-strategic-smoke 실행. _work/revision35/abc3/result.txt 전체 54건 통과.
- 삼성각과 능운대펜션 두 동의 지붕마다 5×5 지점에서 약 1.6m 위에 플레이어를 놓고 입력 없이 각 65회 20ms씩 이동 함수를 호출했다. 75개 지점 모두 마지막 15회 이상 연속 접지, 수직 오차 28cm 미만, 3차원 변위 50cm 미만이었다. 지붕에 올라가는 경로나 처마 전체는 검사 범위 밖이다.
- abc1에서 주방 뒤판이 바깥을 향해 통행이 막혔다. 배치 방향을 180도 수정하고 양쪽에서 각각 6m 이상 걸어 출구를 확인했다. 가전제품과 수도는 장식이다.
- _work/revision35/abc-review.html에서 뒤뜰 수정 전후, 착지, 주변 건물의 게임 화면을 비교할 수 있다.

## 11 · 물존과 금사담, 송시열 유적과 만동묘

- _work/revision35/courtABC0은 변경 전 기준이다. courtABC1에서는 보행 검사에 통과한 금사담 바비큐장의 한쪽 벤치가 지면에 묻혔다. 건물 주위 사면과 충돌면을 함께 낮추고 11×9 지점에서 가장 먼저 충돌한 대상이 해당 부속 시설인지 검사했다.
- courtABC2에서 Unity 6000.6.12f1 D3D11 --valley-strategic-smoke 및 --valley-environment-audit 실행. 63개 항목 통과. 두 부속 시설 각각 99/99, 플레이어 내삼문 중앙과 두 시설의 통로 왕복 성공. 수목 28그루를 줄이고 낮은 풀 1,142포기를 추가했다. 줄기 두 방향 검사 15,328개 누락 없음.
- 기존 9개 메시의 압축 해제 본문은 c890fe5와 일치한다. 새 메시 삼각형 26,360개, 7,700개, 3,440개는 유한한 좌표이며 퇴화가 없었다. _work/revision35/courtyard-review.html에서 동일 구도 전후를 비교한다.

## 11~12 · 외장과 통행

- frontBase에서 기존 모습을 기록하고 front2에서 Unity 6000.6.12f1 D3D11 --valley-strategic-smoke 및 --valley-environment-audit를 실행했다. 검사 71개 통과. _work/revision35/front-review.html에 동일 위치 비교 8쌍을 기록했다.
- 양추문 앞뒤, 두 본관의 현관 앞에서 베란다까지 왕복했다. 기존 성공문 중앙, 매점과 바비큐장 통행 및 바닥 검사도 포함했다. 자판기는 고정 소품이다. 전 객실 개폐와 접근성은 별도 확인이 필요하다.
- HwayangSites의 기존 메시 12개는 9546657과 동일하다. 신규 메시 5개의 좌표 및 삼각형 면적을 확인했다.
- frontBase와 front1에서 바비큐장 사면의 화강암 한 개에 지지면 간격 0.446m가 기록됐다. ValleyRockAudit.cs에서 바비큐장 중심 반경 12m 내 지지면이 끊긴 바위에 기존 지면 정렬 및 충돌체 보정을 적용했다. front2의 암석 2,340개 검사 결과 지지면 확인 후보 0개, 환경 검사 지적 사항 0건.

## 13~16 · 차량과 화양동 건축물, 읍궁암

- Unity 6000.6.12f1 D3D11, HwayangValley. svx3에서 스타렉스 8대와 EF쏘나타 11대의 지붕 착지 171회와 보닛·트렁크 접촉 30회를 통과했다.
- basins47에서 --valley-strategic-smoke 검사 80개 통과. 식탁·벤치 접촉 6곳과 읍궁암 돌개구멍 깊이 6곳을 확인했다. --valley-environment-audit 결과 지적 사항 0건.
- _work/revision35/review46.html에 비교 화면과 결과를 연결했다. 차량은 svx3 시점, 건물과 암반은 basins47 시점이다.

## 2026-12-14 · C구역, 운영담과 주변 산림

Unity 6000.6.12f1에서 실제 HwayangValley 장면을 로드했다. 아래 기록은 내부 게임 시험 결과이며 사용자의 최종 시각 승인은 별도다.

- reach5/result.txt에서 93개 통과. reach5/environment-audit.json의 findings는 비어 있다. 하천 655지점과 소 1140지점을 검사했다.
- reach3에서 작업동 출입구 기둥이 이동을 막았다. Blender에서 기둥을 제거한 뒤 농로 보행과 두 작업동 지붕 접촉, 계단을 통한 실내 진입을 검증했다.
- 운영담의 새 암벽 충돌 8곳과 흰 부표 9개의 위치를 확인했다. 움직임은 밧줄과 함께 상하 이동하는지 검사했다. 기존 지형과 수심은 유지했다.
- 사격장 경계에서 화양계곡의 원경 지형이 머리 위를 덮었다. reach4에서 해당 지형을 숨긴 뒤에도 원경용 수목은 공중에 떠 있었다. 이후 카메라 위치에 따라 숲의 렌더링 범위를 분리했다. 기존 74그루와 새 937그루를 렌더링 지면과 대조했다.
- Blender 5.3에서 tools/unity/hwayang_sites.py와 tools/unity/range_woods.py를 실행해 다시 생성할 수 있다. 검증 자료는 작업 루트의 _work/revision35 아래에 보관한다. 전후 캡처는 reach-review.html에 연결했다.

## 2026-12-14 · 사격장 반달곰과 토끼

- Blender 5.3에서 tools/unity/mascots.py로 관절별 메시 16개를 내보냈다. 각 캐릭터는 공통 부품과 선택한 두건을 합쳐 15개를 사용한다.
- Unity 6000.6.12f1에서 HwayangValley를 열고 사격장 진입 입력으로 두 캐릭터를 불러왔다. npc5/result.txt에서 102개 검사 통과. 환경 검사 findings는 비어 있다.
- 접근에 따른 달리기 전환은 0.02초 간격으로 이동 로직을 실행했다. 충격에 따른 체력 감소와 래그돌 전환, 사라진 한 명의 교체 및 퇴장 정리를 확인했다. 대기 시간은 테스트에서 시뮬레이션으로 넘겼다.
- 기본 설정은 2명, 체력 100, 래그돌 4초 후 제거, 5초 후 재생성 시도다. 공간이 부족하면 다시 시도한다. 설정 가능한 1~4명의 모든 조합과 모든 시야에서 생성 위치를 검증한 것은 아니다.
- 비교 화면은 _work/revision35/mascot-review.html에 모았다.
- UnityEditor.Search.SearchDatabase의 시작 시점 인덱싱에서 ArgumentOutOfRangeException이 발생했다. 플레이 장면과 결과 파일 생성은 완료됐으며 편집기 인덱스 문제는 미해결이다.

## 20. 자전거 주행 및 3인칭 카메라

- 상태 · 게임 반영 및 물리 시험 통과, 사용자 시각 검토 대기
- 슬라이드 · 30 · image81.png, image82.png
- 원인 · 보조바퀴 유무를 무시한 조향 연동 롤과 측면 회전 때 시선을 이동시키는 보행 카메라
- 변경 · 지면 법선 기준 복원, 보조바퀴 양쪽 탈락 시에만 뱅킹. 기본/가속 페달 목표 8.6/12.5 m/s, 가속 배율 1.18. 탑승 중 2.38 m 중심 회전과 장애물 회피, 승하차 보간
- 파일 · ValleyBicycle, ValleyPlayerBicycle, ValleyNajin, ValleyYunmi, ValleyBicycleSlopeSmoke
- 시험 · PASS 30 live bicycle slope assertions. 같은 초기 속도에서 320 물리 스텝 후 기존 5.65 → 변경 6.66 m/s. 실측 최고속도는 미확정
- 수정 전 이미지 · 슬라이드 30
- 수정 후 이미지 · _work/revision35/bicycle-review.html 및 _work/revision35/bike03
- 테스트 영상 · 미촬영
- 남은 문제 · 실제 마을길 장거리 주행, 좁은 골목과 불규칙한 노면, 다양한 화면비에서 확인 필요
- 추가 자료 · 같은 경사와 시점으로 현장 대조

HwayangValley.unity · --valley-bicycle-slopes. 마당에서 생성된 자전거로 시험 경사로에서 승차하고 좌우 회전, 시점, 벽 회피, 10도 상승 및 6도와 12도 하강을 검사했다. 맵 밖 시험로에서는 보행 가능 영역 검사로 하차가 거부되어 마당 원위치로 복귀해 하차를 확인했다. UnityEditor.Search.SearchDatabase 인덱스 예외가 시험 중 기록되어 별도 점검이 필요하다.

~~~
0 (0.25, 0.00, 0.97) center (0.00, 0.89, 0.00)
1 (0.97, 0.00, -0.25) center (0.00, 0.89, 0.00)
2 (-0.25, 0.00, -0.97) center (0.00, 0.89, 0.00)
3 (-0.97, 0.00, 0.25) center (0.00, 0.89, 0.00)
4 (0.25, 0.00, 0.97) center (0.00, 0.89, 0.00)
turn -14.92065 steer -16.17867 roll -0.02211788 supports True True
turn 13.34986 steer 16.0318 roll 0.02300786 supports True True
exit DISMOUNTING BICYCLE (-23.93, 2.08, -47.89)
~~~

## 21. 강나진 공식 얼굴, 의상 및 머리카락

- 상태 · 플레이어 반영, 정지 화면 대조 완료, 추가 동작 점검 필요
- 슬라이드 · 31 · image83.png, image84.png 및 사용자 LookLock 시트 1~9
- 원인 · 소매와 위팔의 서로 다른 변형 범위, 단순 주기 기반 포니테일, 좁은 표정 배치
- 변경 · Blender에서 뺨·턱선과 옆머리, 소매 재단선과 팔 안쪽, 반바지 여유분을 수정하고 소매 웨이트를 다시 배분했다. 얼굴 표정 레이어의 눈과 입 비율 조정. 이동, 감속, 회전, 바람에 따라 기존 포니테일 본과 양옆 머리카락 변형 두 개를 감쇠 보간한다.
- 파일 · tools/unity/najin_look21.py, Look21.bytes, Face22.shader, ValleyNajin, ValleySummerAmbience, ValleyNajinReview
- 시험 · HwayangValley, --valley-najin-player-review <folder> --look21, 38건 통과. 18개 표정 로딩, 걷기·달리기·수영·자전거·그릇 집기. 동작 상태 판정과 시각 검토는 별도다.
- 전후 이미지 · _work/revision35/najin-review.html, lookBase 및 look2. 편집본 Look21b.blend
- 테스트 영상 · 없음
- 남은 문제 · 앞에서 본 자전거 어깨 피부 노출이 감소했다. 달릴 때 들린 다리에서 반바지 경계가 깨지고 수영 시 목 부분 늘어짐이 보인다. 모든 자세의 관통 방지 및 사용자 외형 승인은 미확정이다.
- 추가 자료 · 바람 방향은 기존 여름 환경음의 강약과 차폐에 맞춰 추정했다. 실측 풍향 정보는 없다.

UnityEditor.Search.SearchDatabase에서 인덱스 예외가 다시 발생했다. 게임 검사 종료와 캡처 저장을 확인했다. 원본 메시 또는 리그 교체 시 Blender 파생 파일을 다시 생성해야 한다.

## 22. 전신 리깅과 기본 움직임 개선

- 상태 · 1차 게임 적용, 후속 시각 검토 필요
- 슬라이드 · 32~35. image85와 image86~91 GIF에서 접지, 체중 이동, 달리기 부상 구간과 낮은 자세를 비교했다.
- 변경 · Blender에서 네 가지 주기 곡선을 작성했다. 이동 중 어깨와 골반의 반대 방향 회전, 착지와 상승, 대기 호흡, 엎드린 상태의 팔과 다리 위상을 조절한다. 발 고정 후 좌우 간격을 제한하고 반바지 양쪽 밑단의 가중치를 분리했다. 자전거 속도 변화와 제동에 따라 상체와 골반 위치가 변한다. 순찰 NPC의 골반에도 호흡과 보행 곡선을 연결했다.
- 파일 · najin_gait22.py, najin_look21.py, Gait22.json, Look21.bytes, ValleyNajin, ValleyCharacterDemo, ValleyBicycleMotion 및 검사 코드
- 시험 · move2 48건 통과. 좌·우·후진 각 48프레임 최소 발목 간격 13.2cm, 무릎 15.3cm. 앞선 drive22 자전거 32건과 npc22 통합 102건 통과, 환경 검사 findings 없음.
- 화면 · _work/revision35/najin-review.html, move2. 편집본 Gait22.blend, Fit22.blend
- 남은 문제 · 발 미끄러짐과 비탈 접지는 전 구간 미확인. 달리기 밑단의 교차는 감소했지만 허벅지 경계와 수영 목 늘어짐을 더 확인해야 한다. 모든 NPC 유형에는 아직 확대하지 않았다. 영상 미촬영.

## 23. 계곡 암석과 산사면 암석의 구분

- 상태 · 금사담 여울과 채운암 사면 1차 반영
- 슬라이드 · 36~37, image92~94
- 변경 · 밝은 회색과 베이지 화강암의 마른 표면, 수면 경계와 사면의 어두운 물자국. Blender로 자갈과 풀 4종, 층상 암석과 뿌리·이끼 4종, 병·캔·꽁초·봉지 각 1종 제작
- 파일 · tools/unity/margins23.py, Margins23.valleymesh, ValleySurface.shader, ValleyRockAudit, ValleyStrategicSmoke
- 시험 · stones3 통합 검사 105건 통과, 환경 검사 findings 없음. 자갈 68곳, 사면 36곳, 생활 흔적 4곳에서 지면 높이 확인. 금사담 251개와 채운암 159개 바위 접촉 확인, 길 안쪽 사면 바위 정점 0개
- 이미지 · _work/revision35/stones-review.html, 편집본 Margins23.blend
- 남은 문제 · 장식은 비충돌이며 근접 시 각진 모서리가 보인다. 물자국은 정적이다. 나머지 계곡 전 구간 배치와 영상은 미완료다.

## 24~25 수영 및 잠수

water4/result.txt 69건 통과. 강나진 수영과 잠수, 수면 복귀, 임시 NPC 수심 전환과 보행 충돌 복원. npc25/result.txt 105건 통과, environment-audit.json findings 빈 배열. Unity 검색 인덱스 예외 별도 점검 필요.

## 26 거점과 캠코더 메뉴

osd26c/result.txt 112건 통과, 환경 검사 findings 없음. 이탈 시 진행 취소, 양 팀 경합, 점령 및 중립화, 재점령. 상대 팀 역할은 임시 오브젝트로 검증. 기존 리와인드와 복귀 통과. 편집기 검색 인덱스 예외는 별도 이슈.

## 27 능운대 객실

lodge27b 112건 통과, 환경 검사 findings 없음. 두 객실과 근접 화면 확인. 최초 캡처에서 보인 구형 장식장 문짝 제거. VCM1 34개 중 인덱스 3 외 33개 동일.

## 27 숙박시설과 식당

period2 121건 통과, 환경 검사 findings 빈 배열. 책상과 중앙 통로는 신규 메시 대상 광선 검사다. 최초 밥솥 위치와 욕조 폭을 수정하고 캡처로 재확인했다. Unity 검색 인덱스 예외 지속.

## 28~29 하상과 여울

drop29 통합 122건, dive28 움직임 70건 통과. 환경 보고서 findings 없음. bed1 대비 암반 각짐 및 낙차 반복 무늬를 줄임. Unity 검색 색인 예외는 별도 문제.

## 30~35 · 부분 적용

D 작업 사본의 HwayangValley 게임 진입 후 --valley-marble-review로 확인했다. 자료는 _work/revision35/tag3, 모음은 review27-35.html에 있다. 단독 모형차는 검토 카메라용 임시 인스턴스다. Blender 원본은 Toys34.blend와 Freeze32.blend이다.

PASS 25 live marble assertions
Inspection palm offsets (m) 0 / 0

기존 반경 하한이 현재 캐릭터 축척과 달라 기존 계산식과의 일치 및 월드 외경을 별도 검사했다. 1인칭의 머리 숨김은 외부 검토 카메라에서 부자연스러워 해당 촬영 시 전신으로 전환했다. UnityEditor.Search.SearchDatabase 열거 중 ArgumentOutOfRangeException이 기록됐다. 런타임 검사 결과와 별도로 에디터 인덱스 점검이 남았다. 기능 통과는 외관 승인이 아니다.

## 21~22 · 허벅지와 반바지 밑단

Blender najin_look21.py에서 기존 메시의 끝부분만 연장해 상단을 의상 안쪽으로 넣고 다리와 밑단에 같은 변형 기준을 적용했다. 공식 강나진 동작 시트와 기존 dive28/run.png를 기준으로 대조했다. 게임 진입 검증 fit21c/result.txt 70개 통과. run, run-all, cycle-side, dive2를 확인했다. 모든 프레임의 교차를 수치 검사한 결과는 아니다.

## 27 · 식당 좌석과 상차림

diner27e에서 기존 122개 항목과 업소별 좌석 및 식탁 검사 6개가 통과했다. environment-audit.json의 findings는 비어 있다. 업소별 의자 12개와 방석 12개가 기존 가구에 연결됐으며 6개 식탁·좌탁에 소품이 함께 이동하도록 부모를 지정했다. 기존 충돌체를 유지했다. diner27d의 금속 프레임과 바닥 명도가 유사해 프레임을 어둡게 조정하고 다시 검사했다. 검토 페이지는 _work/revision35/review-fit-dining.html이다. Unity Search 색인 예외가 기록되었으며 게임 검사와 구분했다.

## 27 · 객실 24곳

diner27f 게임 검사 200개 통과. 이전 128개와 방별 설치·화장대 및 욕조 높이·욕실 입구의 신규 충돌체 겹침 검사 각 3개다. 환경 검사 findings는 비어 있다. 세 곳의 304호와 기존 객실의 근접 화면을 촬영했다. 호수는 게임 검사용이다. 전 방 보행 및 문 동작 검사는 남아 있다. 거울은 색을 입힌 유리 표현이며 벽등과 전화기는 정적이다. 기존 편집기 검색 색인 예외는 별도다.

## 21·25 · 목선과 반소매

기준 joinBase에서 joinE까지 HwayangValley의 --look21 --gait22 --water25 검사를 반복했다. 수면 네 시점, 잠수 네 시점, 자전거 두 구도에서 목뼈와 머리 중심 사이 길이를 원본과 비교했다. 총 80개 통과. 두 소매의 어깨와 끝단 중심도 소스 좌표계의 팔뼈 축과 0.2mm 허용 범위에서 대조했다. 초기 joinC의 축 반전은 수정했다. 확대 장면에서 소매 이음새와 목선이 보일 수 있다. 모든 프레임의 표면 교차를 보장하는 검사는 아니다. 에디터 검색 색인 예외는 남았다.

## 27 · 객실 침구와 화장대 반사

Blender 5.3에서 hwayang_sites.py로 Diner27i.blend와 HwayangSites.valleymesh를 생성했다. 기존 메시 49개는 압축 해제 후 바이트가 동일하고 49~54번만 추가했다. 게임 HwayangValley 진입 후 _work/revision35/roomI의 게임 검사 230건 통과, 환경 감사 findings 0건, Unity 종료 코드 0. 전 24실의 침구 축과 충돌체 설정 및 욕실 입구 여유를 검사했다. 세 건물 201호의 거울 좌우 시점과 침구를 확인했다. 이전 roomH의 1인칭 전용 소품이 반사되는 문제를 수정했다. review-bedding.html에서 roomBase와 비교할 수 있다.

3.8m 내 화면에 들어온 가장 가까운 화장대 하나만 288×352로 초당 최대 약 12회 갱신한다. 캐릭터 몸을 거울 앞에 직접 세운 검증과 전 객실 보행·문 동작, 사용자 시각 승인은 남아 있다. 이전 roomH의 UnityEditor.Search.SearchDatabase 색인 예외는 이번 roomI에서 재현되지 않았다.

## 27 · 객실 번호판과 출입 동선

Blender Hall27e.blend 및 hwayang_sites.py에서 복도용 호실판을 만들었다. 기존 55개 메시 일치, 추가 메시 55~62번의 번호가 복도 방향인지 대조했다. walkC에서 보인 호실판 뒷면 노출과 walkD의 좌우 반전을 수정했다. 게임 HwayangValley 진입 검사 353건 통과, 환경 검사 findings 0건. 자료는 _work/revision35/walkE 및 review-hall.html에 있다.

방마다 복도 시작점에 플레이어를 옮기고 열린 문을 통해 화장대 앞까지 왕복했다. 이동은 ValleyPlayer.Step, 문 조작은 ValleyFixture.Use로 실행했다. 처음부터 열린 문은 재사용하고 퇴실한 뒤 모두 닫아 문 충돌체를 광선으로 확인했다. 검사 후 열림 상태를 복원했다. 키 입력부터 손잡이 동작까지의 전체 과정이나 욕실 내부와 층간 보행은 검사하지 않았다.

세 숙소의 201호에서 기본 게임 카메라로 거울에 비친 강나진을 촬영했다. 반사 영상을 432×528로 올리고 자유로운 손을 반사에 포함했다. 강제로 게임 업데이트 도중에 그리던 검사를 일반 LateUpdate 결과를 확인하도록 변경했다. 반사 대상은 가까운 화장대 한 곳이며 손에 든 1인칭 전용 소품은 반사에 포함되지 않는다. 움직이는 모든 자세에 대한 검증 및 사용자 승인은 남아 있다.

## 27 · 창호, 프런트, 욕실 및 계단

Blender Window27B.blend와 hwayang_sites.py에서 63~68번 메시를 추가했다. 앞선 63개 메시의 원본 데이터는 동일했다. D 작업 사본 _work/revision35/glassB, review-windows.html. HwayangValley 시작 후 게임 검사 477건 통과, 환경 검사 findings 0건, 종료 코드 0.

세 건물의 양쪽 계단에서 각각 1→2→3→2→1층을 이동 처리로 왕복했다. 계단별 시작점으로 옮긴 후 중간 워프는 없었다. 별도로 24실의 각 복도에서 시작해 화장대와 욕실 안쪽을 거쳐 복도로 돌아왔다. 문은 기존 Use 호출로 열었고 손 조작은 미검증이다. 창유리 144장의 기존 충돌체와 소재 속성을 검사했다. 유리에 시선 각도별 투명도, 가장자리 먼지와 광택을 적용했다. 화장대 방식의 별도 반사 카메라는 창에 사용하지 않았다.

세 곳 201호 창문과 프런트 근접 화면을 비교했다. 걸쇠와 프런트 소품은 고정형이다. 시계는 고정 시각이며 안내문 본문은 선으로 표현했다. 사용자 외관 검토와 동영상은 남아 있다.

## 28·29 · 강바닥과 여울

D 작업 사본에서 Blender riverbed28.py와 Riffle29D.blend로 제작했다. 기존 8개 메시의 정점 데이터를 보존했다. 모래와 잔자갈의 추가 삼각형은 묶음마다 riverB 2,322개에서 786개로 줄였다. 게임의 전체 렌더링 성능을 비교한 수치는 아니다. 새 암반에는 충돌을 넣고 물줄기 메시에는 넣지 않았다. 기존 낙차 소리의 위치와 수중 감쇠를 유지했다.

HwayangValley 진입 검사 486건 통과, 환경 검사 findings 0건. _work/revision35/riverD 및 review-river.html. 아래 값은 수면 위에서 암반에 닿은 수직 광선 개수와 부유 소품의 수면 추적 기록이다.

- PASS Submerged clusters 1219, solid 265
- PASS Emergent granite 0 hits 67
- PASS Emergent granite 1 hits 61
- PASS Eddy placement 0
- PASS Eddy 0 120 waterline samples, reach 0.285 m
- PASS Eddy placement 1
- PASS Eddy 1 120 waterline samples, reach 0.348 m

둔치의 4개 소품은 유지했다. 물 위 2개는 기존 margins23.py의 병·캔을 재사용한다. 둘 다 지면 높이와 수심을 검사한 후 배치하고 0.1초 간격으로 120회씩 중심과 수면의 차이를 검사했다. 작은 범위에서 움직이는 비충돌 장식이며 개별 파도나 다른 물체와의 물리 상호작용은 지원하지 않는다. 근접 사진 및 장치별 성능은 사용자 검토 대상이다.

## 30·31 손목과 보행
HwayangValley · _work/revision35/gripC/result.txt · 30개 통과. 30/60/120 Hz 기준 합성 방향 교차 구간 최대 회전은 프레임당 14/7/3.5도. 조사 자세 양손 오차 각각 0m. 검사 시 고정 170프레임 대기를 동작 종료와 조사 이벤트 대기로 바꿨다. 기존 소품 접촉 고정은 유지한다. 순찰 캐릭터 전용 손가락 동작은 미구현.

## 지면 반사 대칭 제거
Gravel과 ForestFloor의 양축 Mirror를 Repeat로 바꾸고 맵 재생성 설정도 변경했다. riverG와 riverI의 15-soil, 15-court 같은 위치에서 중앙의 네 갈래 명암 반복이 사라졌다. HwayangValley 통합 490개 통과, 환경 검사 지적 0건. 전체 맵 수동 검토는 남아 있다.

## 31 깃발 소품
gripD/result.txt · 32개 통과. 보행 35틱 중 최대 0.92도, 정지 40틱 후 기준 각도와 차이 0.06도 이내. 손가락과 소품 표면 사이 간격은 별도 확인이 필요하다.

## 29 갈래물길과 부유물
riverJ/result.txt 통합 검사 490개 통과. 환경 검사 지적 0건. 중심선 29곳에서 지형과 충돌체를 확인했다. 정지 상태에서 흐름 계수 0 / 0.5 / 1.5의 이동량은 병 0 / 0.0389 / 0.1166m, 캔 0 / 0.0386 / 0.1156m. 수면 높이 표본 각 120개. mesh-audit.json에서 기존 12개 메시 유지 및 2개 추가를 확인했다. 첫 배치가 기존 암반과 겹쳐 위치를 옮겼다.

## 29 사면 지류
riverM 통합 검사 492개 통과, 환경 검사 지적 0건. X 50.592, Z -10을 기점으로 본류까지 중심선 높이와 수면 안팎 판정 57/57개 통과. 기존 14개 메시 동일, 새 메시 2개. 사면 식생과 일부 암석은 수변에 걸치며 전 폭 통행은 검증하지 않았다.

## 30·32
patrolD 게임 검사 36개 통과. 조사 동작 12프레임에서 엄지를 제외한 손끝 간격 11mm 기준 겹침 4.60mm → 0.00mm. 마스코트 네 손가락의 가로 간격은 메시 기준 최소 1.8mm. 대화와 양방향 얼음땡, 장소 이동 시 취소 확인. 전체 손 표면과 소품의 관통 검사는 남아 있다.

## 33·34
patrolD 36개 검사 통과. 6종 미니카 길이 76~77mm, 구슬 외피 원본 지름 16mm. 표시용 부모 축척으로 인해 손 안의 구슬 지름은 10.54mm다. 표시용 축척 차이는 남아 있다.

## 30 소품 고정
patrolF · 마스코트가 미니카를 보여 주는 구간 15프레임에서 오른손 기준점과의 거리 오차가 0.1mm 미만이었다. 손을 움직이고 나서 소품이 비활성화됨을 확인했다. 시각적 연출이며 NPC의 독립 장전 동작은 남아 있다.

## 35 UI
patrolF/result.txt · 4:3, 16:9, 16:10, 21:9, 32:9 화면에서 원점이 이동한 가상 뷰포트를 사용했다. 1인칭 전환 시작, 중간, 완료 좌표 및 3인칭 투영 위치 유지 검사 통과. 실제 디스플레이 캡처 검증과 구분한다.

### 30 · 34 화양계곡 장면
- Unity 6000.6.12f1 --valley-marble-review 종료 0. _work/revision35/refillC/result.txt 81건 통과. review-refill.html에서 전후 비교 가능.
- NPC 왼손 부착 84표본, 표시 개수 12→20과 소품 해제 확인. 플레이어 보충에 반응하는 연출이며 NPC 소지품은 바꾸지 않는다.
- 강나진 양손 9자세와 조사 12프레임의 손끝 기준점 간격 11mm 미달량 최대 0.00mm. 피부와 소매, 소품의 전체 메시 교차 여부는 별도 검토가 필요하다.
- 구슬 20개 표시 지름 16mm와 간격 확인. 이동 시 기존 충돌 반경을 유지한다. 04-inspection의 근접 시점에서는 내부가 여전히 가려진다.

### 순찰 NPC 및 근접 조사 · soloE
- D 작업 사본 _work/revision35/soloE/result.txt · PASS 85 live marble assertions · Unity 6000.6.12f1 HwayangValley 장면 --valley-marble-review
- Blender 5.3 · tools/unity/mascots.py, freeze32.py 실행 후 audit_case30.py 검사. 왼손 손바닥과 엄지 통합 메시 및 손가락 4개, 보관함, 지름 16mm 구 20개를 401개 시점에서 대조했다. 교차 0, 손바닥 받침 최소 간격 약 0.10mm, 구슬 표면과 손 사이 최소 여유 약 2.88mm.
- 이전 실험에서 보관함과 엄지가 겹쳐 손목 방향으로 이동했다. 조사 중 뒷면과 팔이 가리는 문제를 줄이기 위해 소품과 양손이 각각 닿는 위치를 조정했다. 근접 응답과 보충이 겹치는 상황을 줄이기 위해 대화와 상호작용을 우선한다.
- NPC 전용 반복 연출로 플레이어의 소지품을 변경하지 않는다. 플레이어 손끝은 반경 5.5mm로 근사하며 소매와 손 전체의 교차 검사로 해석할 수 없다.
- NPC glass refill tracked and released over 70 samples
- NPC cosmetic count 12 to 20
- Autonomous case cycle leaves player inventory and action untouched
- Inspection palm offsets (m) 0 / 0
- Finger pad overlap over 12 inspection frames 0.00 mm
- 20 glass centres framed during first-person inspection
- Inspection glass to left pad margin 15.97 mm
- Hand and world diecast length match 0.07682601

### 30 · 34 소품 전환 및 유리 조명
- Blender 5.3 Sleeve30.blend, PropSwap.blend. audit_case30.py 결과 _work/revision35/wrist30.txt. 소매 안쪽 피부 단면 2개씩을 대조하고 보관함 관련 401개 시점 검사도 재실행했다. 좌우 각 366개 저장 자세에서 손목 중심 36mm 바깥에 세 꼭짓점이 모두 있는 손 삼각형과 팔뚝 교차 0건. 연결부 내부, 보간 자세, 다른 캐릭터는 제외했다.
- 실제 HwayangValley · Unity 6000.6.12f1 종료 0. _work/revision35/lightA/result.txt. 중앙 56×56 픽셀 평균 밝기를 같은 조명에서 외피를 숨긴 경우와 비교했다. 투과율 실측값은 아니다. 주광 설정과 외피 표시를 복원했다. 화면 색 샘플과 주변광 기반 근사다.
- PASS 91 live marble assertions
- NPC glass refill tracked and released over 64 samples
- Case to diecast exchange on separate hands over 58 samples
- Glass warm centre luma 0.4667, bare core 0.4520
- Glass shade centre luma 0.2799, bare core 0.2662
- Glass noon centre luma 0.5575, bare core 0.5175
- Glass responds to directional lighting

### 31 · 깃발 상자 이동
- Blender 5.3 Lower31.blend. 33개 전환 표본은 0에서 1까지 단조 증가한다. 원래 Gait22의 samples 및 turns 값은 동일하다.
- HwayangValley · Unity --valley-marble-review · _work/revision35/lowerC/result.txt · PASS 94 live marble assertions
- Flag displacement run 1.595 m, crawl 0.772 m · Flag run 0.919, crawl 0.147, peak step 0.413 degrees, returned to rest
- 0.02초 간격 115회 입력. 회전량은 정지 시 소품의 로컬 회전 기준이다. 깃발 상자의 달리기와 포복, 기립 복귀를 확인했다. 다른 소품의 전체 조합과 손가락 접촉은 별도 검토가 필요하다.

### 30 · 31 · 34 강나진 팔과 구슬
- _work/revision35/fitF/result.txt · PASS 118 live marble assertions · HwayangValley, Unity 6000.6.12f1 --valley-marble-review
- Blender 5.3에서 najin_look21.py로 저장한 원본을 열고 audit_najin30.py -- <검사 폴더>로 게임에서 변형된 팔·소매·손 삼각형을 대조했다. fitF/triangle-audit.txt에서 22개 팔 표본 모두 소매 교차 0건. 손목은 두 표면이 연결돼야 한다. 각 표본에서 기준점부터 가장 먼 교차 지점까지 거리는 16.79~18.15mm다. 관통 깊이가 아니다.
- 1·3인칭 조사 및 1, 3, 5번 소품별 측면 이동, 점프, 엎드림 표본이다. 실시간 모든 프레임이나 다른 캐릭터는 포함하지 않는다.
- 역광은 주광을 카메라 방향으로 맞췄다. 수심 0.3m와 1.2m는 화양계곡 바위 위에 같은 방향의 검사용 구슬을 배치하고 가까이서 촬영했다. 밝기는 중앙 56×56 픽셀의 평균이며 투과율 실측값이 아니다.
- Inspection palm offsets (m) 0 / 0
- Najin inspection arms 2, sleeve skin radius 19.35 mm, wrist end 0.73 mm
- Najin third person arms 2, sleeve skin radius 19.39 mm, wrist end 0.74 mm
- Backlight centre 0.2641
- River glass 0.3 m centre 0.3468
- River glass 1.2 m centre 0.3700
- Najin slot 1 frame 16 arms 2, sleeve skin radius 19.33 mm, wrist end 0.75 mm
- Najin slot 1 frame 53 arms 2, sleeve skin radius 19.33 mm, wrist end 0.75 mm
- Najin slot 1 frame 94 arms 2, sleeve skin radius 19.34 mm, wrist end 0.75 mm
- Slot 1 lowered
- Slot 1 sidestep 0.85 m jump 1.01 m and recover
- Najin slot 3 frame 16 arms 2, sleeve skin radius 19.34 mm, wrist end 0.77 mm
- Najin slot 3 frame 53 arms 2, sleeve skin radius 19.35 mm, wrist end 0.74 mm
- Najin slot 3 frame 94 arms 2, sleeve skin radius 19.33 mm, wrist end 0.74 mm
- Slot 3 lowered
- Slot 3 sidestep 0.85 m jump 1.01 m and recover
- Najin slot 5 frame 16 arms 2, sleeve skin radius 19.32 mm, wrist end 0.77 mm
- Najin slot 5 frame 53 arms 2, sleeve skin radius 19.36 mm, wrist end 0.74 mm
- Najin slot 5 frame 94 arms 2, sleeve skin radius 19.34 mm, wrist end 0.74 mm
- Slot 5 lowered
- Slot 5 sidestep 0.85 m jump 1.01 m and recover

### 30·31·34 및 35 회귀 검사 · boundaryD
- HwayangValley 진입 후 --valley-marble-review 검사 155건 통과. 35번 화면 중심은 오프셋 뷰포트 5종에서 확인했다.
- 1·2·3·5번 각각 좌우 이동, 점프, 포복, 일어서기 120단계와 양방향 교환 12경로 699단계. 50Hz 기준 총 1,179단계에서 손목의 카메라 기준 최대 연속 변위가 boundaryA 512.1mm에서 84.3mm로 감소했다. 비활성 구간을 가로질러 변위를 계산하지 않았다.
- Blender 5.3 audit_najin30.py로 52개 팔 표본, surfaces.bin에서 복원한 활성 팔 2,145건을 검사했다. 비활성 팔 213건 제외. 소매와 팔 교차 0건, 손목 연결부 삼각형 최대 반경 18.00mm, 손목 기준점 오차 최대 0.065mm. 모든 렌더 프레임과 손가락 대 소품의 교차를 검사한 것은 아니다.
- 34도 시야각, 1100×825, 같은 위치의 구슬 유무에 따른 중앙 6×6 영역 평균 절대 명도차. 수면 위 0.2316, 경계 0.2499, 바로 아래 0.0402. 수심 0.65m에서 거리 0.45·1.5·3m 순으로 0.1453, 0.1036, 0.0430. 월드 표시 지름 16mm 유지. 저해상도와 다른 각도에서의 시인성은 별도 검토가 필요하다.
- _work/revision35/review-boundary.html, boundaryD/Transition30.blend 및 result.txt, triangle-audit.txt. 외관 승인 대기.

### turnB · 순찰 손가락 및 회전 중 교환, 원거리 비교
- Unity HwayangValley 170건 통과. 순찰 캐릭터의 왼손 보관함과 오른손 미니카 교환, 인사·응답과 복귀, HUD 좌표 화면비 5종 포함.
- Blender 5.3으로 Freeze32.bytes에 손가락 두 채널을 추가했다. audit_case30.py에서 두 미니카 각각 노출 구간 335개 시점을 검사했다. 중지·약지 겹침 합계 차종별 110건에서 0건. 손바닥과 네 손가락 메시 모두 차체 교차 없음. 왼손 보관함 401개 시점과 소매·손목 366개 자세 재검사.
- 1·2·3·5번 각 교환을 양방향으로 12회 실행하며 좌우 178.2° 급회전 후 복귀. 이동 포함 1,179단계, 양팔 활성 2,145건, 비활성 213건. 소매 교차 0, 손목 오차 최대 0.132mm, 카메라 기준 연속 변위 최대 84.27mm. 거듭 입력하여 교환을 중단하는 경우는 미검증.
- 미니카 3·6·9m 동일 자세 비교. 수심 65cm에서 구슬 표시 유무에 따른 중앙 6×6픽셀 명도차 3m 0.0495, 4.5m 0.0162, 6m 0.0093, 9m 0.0053. 1100×825, 수직 시야각 34도. 9m는 희미한 점 수준이다. 크기·충돌 반경 유지.
- _work/revision35/review-turn.html, CarGrip31.txt, turnB/result.txt, turnB/triangle-audit.txt. 사용자 외관 검토 대기.

### battleF · 화양계곡에서 적대 NPC와 플레이어의 상호작용
- Unity HwayangValley에서 --valley-match-review --valley-marble-review 출력경로 옵션으로 실행했다. 기본 설정은 본맵 2명, 사격장 2명, 속도 배율 1이다. 재현 검사는 본맵 한 명과 배율 1.5를 사용했다. 테스트는 플레이어 입력 대신 Step과 Encounters를 직접 호출한다.
- 본맵에서 추격, 플레이어 피해, 보충 후 소품 변경, 게임의 발사체를 사용한 반격, NPC 쓰러짐, 제거와 재등장, 플레이어 체력 0과 되감기, 기본 시작점에서 체력 100 복귀를 확인했다. 사격장 이동 뒤 본맵 개체 제거와 토끼·반달곰 소품 활성화를 확인했다. 전략 화면의 모든 배치 지점이나 두 명의 동시 이동은 별도 검토 대상이다.
- 강나진 52단계 중 달리기 49단계, 엎드리기와 일어서기 통과. NPC 추격 18장과 보충 17장, 달리기 24장과 낮은 자세 19장을 별도 카메라로 촬영했다. Blender에서 Patrol.mp4 105프레임과 Najin-slow.mp4 162프레임을 다시 열어 1100×824, 25fps로 확인했다. NPC 영상은 등간격 표본 재생, 강나진 영상은 ¼ 배속이다.
- _work/revision35/review-encounters.html, battleF/result.txt, Pursuit31.blend. 이동은 지면 검사와 국소 회피를 사용하며 복층 건물의 장거리 우회, 근접 반응의 모든 분기, 모든 소품과 손가락의 접촉 및 모든 GIF의 일치는 미검증이다.
- 최종 회귀 검사 · turnFinal/result.txt 170건 통과. turnFinal/triangle-audit.txt 팔 표본 52건과 활성 팔 2,145건 검사, 교차 예외 0건. 플레이어 급회전 12개 경로 포함.

## 2026-12-17 · 화양계곡 추격과 달리기
Unity HwayangValley 본맵에서 --valley-group-review --close-pair로 출발 위치와 시각을 맞추고 두 NPC가 달리는 중에만 검사용 충돌벽을 삽입했다. 일반 플레이에서는 이 조건이 적용되지 않는다. groupD에서는 토끼 정체로 실패했다. 지면 샘플 간격을 줄이고 정체 방향 비용과 코너 감속·가속을 수정했다.
- Group route 2 plans, 9 nodes, second 15, wall clearance 0.342, pair gap 0.911, actions 1/1, hp 87
- Map outdoorWood mesh collision (-13.96, 0.68, -54.88) -> (-13.54, 0.66, -59.66), 6 nodes
- Najin running samples 49
- chase True hurt True swap True down True new rival True rewind True respawn True
벽 거리는 첫 NPC의 몸통 중심 기준이다. Map 항목은 본맵 메시를 가로막는 구간 한 곳에서 계획 경로만 검사했다. 3~4인 군집, 모든 사면, 동작별 손가락 접촉, 최종 시각 승인은 남아 있다.

## 2026-12-17 · 낮은 이동과 다중 NPC
Blender Low31.blend를 내보내고 캐릭터 런타임에서 사용했다. audit_case30.py로 NPC 손과 구슬 케이스 401표본, 미니카 2종 각 335표본에서 충돌을 찾지 못했다. lowA의 무기용 손에서 최대 5.11mm 겹침이 검출돼 다중 마디 보정을 추가했다. lowB에서 중간 마디 최대 1.158mm가 남아 lowC에서 중간 관절 회전 보정을 추가했다. 무기용 손 끝과 현재 손의 다섯 지점을 별도 측정했다.
- Bent 121 of 144, weapon pad 0.000 mm, pad 0.000 mm, joint 0.231 mm
- PASS 170 live marble assertions
- Crowd 3 gap 1.565 hp 71 actions 1/1/1
- Crowd 4 gap 0.996 hp 42 actions 2/3/2/1
- Terrain success bounds -454,114.8384,-374.9136,616 complete 180/182 of 225 pairs, blocked direct 60 chase 142/142
regressionC/triangle-audit.txt에서 Blender 정지 팔 52개와 전환 중 활성 팔 표면 2,145개를 확인했다. 소매 교차 및 손목 접합부 예외 0건. NPC는 공격 상태 전환 시 상체를 낮추고 호흡을 유지한다.
--valley-crowd-review에서 생성 시각을 앞당기고 템포를 0.6으로 설정했다. 일반 플레이 설정은 유지했다. 화양계곡 필드 경계 15×15 격자 중 유효한 6.4m 구간 182개를 계산했다. 두 실패 구간은 각각 끝점이 outdoorWood mesh collision, 시작점이 indoorStone collision과 겹쳤다. 좌표 및 충돌 명칭은 crowdB/survey.csv에 있다.
별도로 유효한 11.2m 구간에서 목표를 마지막으로 본 위치를 지정하고 정지한 플레이어를 향해 40ms 단위로 AdvancePatrol을 호출했다. 7초 이내 공격 상태 도달 여부를 crowdB/pursuit.csv에 기록했다. 최초 발견, 실제 피해, 장거리 및 움직이는 목표 추격은 이 격자 검사의 범위 밖이다. 모든 소품과 손 표면의 전 프레임 무관통 및 시각 승인은 미확정이다.

## 2026-12-17 · 소품을 든 달리기 및 이동 추격
- 본맵 캐릭터와 장비에 반영했다. --valley-stride-review로 슬롯 3, 1, 2, 5를 전환하고 정면과 측면을 촬영했다. strideA와 strideF를 비교했다. 초반 1배속과 ¼ 배속 영상은 strideF/Stride.mp4에 있다.
- audit_stride31.py로 고정한 첫 프레임 소품 메시와 움직이는 손끝 중심 간 최단거리를 검사했다. 두 손 달리기 기준으로 슬롯 1~3에서 5.5mm 미만 표본이 strideB 368/425, strideD 99/425, strideF 85/425였다. 양면 거리이므로 접촉과 내부 관통을 판별할 수 없다. 슬롯 5는 본체 메시만 집계돼 손잡이의 검증이 불충분하다. NPC와 모든 상호작용 소품의 전체 표면 검사는 남았다.
- regressionF에서 Unity 170개 검사 통과. StrideFit31.blend 및 audit_najin30.py로 팔 52개와 소매·손목 전환 표면 2,145개를 검사했다. 예외 0건. 시각 승인은 별도다.
- --valley-course-review로 플레이어 Move와 NPC AdvancePatrol을 40ms씩 500회 진행했다. 첫 시야 확보 후 걷기, 달리기와 좌우 이동을 반복한다. 공격 대기 시간을 늘렸고 생성과 소멸은 검사 중 생략했다. 모든 좌표의 연속 순회나 실제 프레임 속도 검사는 아니다.
- 초기 courseA 39/46, strideF 46/48. 주변 접지 조건을 추가하면서 일부 출발점이 달라졌다. courseJ 결과는 48/48. 미달 구역 [], 미측정 구역 [(0, 6)]. 추가 격자 121곳에서도 시야와 지면, 높이 차 조건을 모두 충족하는 경로를 찾지 못했다. 통과 기준은 플레이어 수평 변위 42m 초과, NPC 이동 40m 초과, 최종 수평 거리 22m 미만, 탐색 또는 중단 0틱이다.

## 등선과 달리기 전환 · balanceD
- 본맵에서 --valley-stride-review --also-courses --endurance 실행. Blender의 Balance31.blend를 Gait22.json으로 내보냈다. 직전 strideF와 측면 프레임 28개를 같은 시간 순서로 비교했다. NPC는 장면 안에서 이동하므로 위치와 배경 차이가 있다.
- 구역별 40ms × 3000틱, 120초 왕복. 시야 확보 후 추격 중 가시 거리는 44m에서 60m로 조정했다. 첫 발견은 30m이며 장애물 시야 검사를 유지한다. 공격은 대기 시간을 고정해 막았다. 가속 검사 중 발소리 오디오 채널 초과 경고가 있어 음향 및 실시간 성능은 판정하지 않았다.
- 통과 49/49. 플레이어 이동 270m 초과, NPC 이동 120m 초과, 끝 간격 22m 미만, 탐색·중단 0틱. 0,6은 직선로가 짧아 6.88초마다 반전했다. 플레이어 378.7m, NPC 132.7m, 끝 간격 5.0m. 나머지는 20초 간격이다. 모든 좌표나 자유 전투를 검증한 것은 아니다.
- 슬롯별 표본, 내부 추정, 불확실, 5.5mm 미만 순서로 [['1', 170, 0, 1, 9], ['2', 85, 0, 2, 17], ['3', 170, 1, 1, 7], ['5', 170, 0, 0, 34]]. 슬롯 5는 읽기 제한이 있는 FBX까지 포함한 11개 메시다. 첫 프레임의 소품 로컬 메시와 4틱마다 기록한 손끝 중심을 비교했다. 부품별 경계 안에서 세 방향 모두 홀수 교차인 경우 내부로 추정했다. 열린 메시와 움직이는 부품에는 오차가 있다. 손가락 전체 체적, NPC, 장전, 비장비 소품은 완전 판정 전이다.

## 보폭 및 장비의 상대 크기 · 두 NPC 전투
- --valley-stride-review --measure-pace --pace-battle로 본맵에서 이동 입력과 NPC 발사, 체력 감소, 되감기를 검사했다. 플레이어는 이동만 하고 반격하지 않았다. 6000틱 × 20ms 기준이며 단일 NPC가 120초 동안 중단 없이 추격한 결과는 아니다. pace1은 발사 59회, 이동 252.10m, 되감기 4회였다. pace2는 발사 63회, 이동 253.90m, 되감기 4회, 플레이어 활성 87.44초, 최소 한 NPC가 추격 상태인 시간 46.76초였다. 다른 49개 경로의 전투는 미검증이다.
- pace3에서 NPC 표면 교차는 160개 중 59개였다. 체형별로 Blender BVH를 이용해 이동 후보를 비교했다. pace4는 최종 접점과 걷기 높이와 발 디딤 및 손 위치 보정 후 --pace-gloves로 평지 이동과 전투 중 NPC 손을 검사했다. 검토 영상은 걷기와 달리기, 스크린샷은 체형과 소품 확인용이다.
- 걷기 한 걸음 0.91m, 발목 앞뒤 간격 최대 0.641m, 지지 발 수평 이동 53개 표본 중앙값 0.00mm, 최대 17.95mm, 팔 길이 대비 어깨~손목 거리 67.7%~99.2%. 달리기 한 걸음 1.14m, 발목 앞뒤 간격 최대 0.743m, 지지 발 수평 이동 31개 표본 중앙값 0.00mm, 최대 0.00mm, 팔 길이 대비 어깨~손목 거리 58.0%~97.0%. 처음 20틱은 제외했다. 지지 발은 오른발과 왼발 각각 보행 위상 6~41%, 달리기 위상 6~30%의 움직임을 검사했다.
- 플레이어 장비 1·2·3·5번의 손끝 중심 595개 중 내부 추정 1개, 불확실 14개. 장전·교환과 모든 비장비 소품을 포괄하지 않는다.
- audit_gloves31.py로 NPC 손가락과 장비의 삼각형 표면 교차 5/144개 표본. 접촉과 관통 깊이, 완전히 내부에 있는 면을 별도로 분류하지 않는다.

## 이동 파지 · 공격과 장전을 포함한 구역별 추적
- 본맵 --valley-course-review --combat-courses, combat49 폴더. 7×7 구역별로 플레이어와 NPC 1명을 배치하고 시작 시야 확보 후 40ms 간격으로 최대 3,000회 이동, 일반 NPC 동작과 발사, 투사체 비행 및 체력 처리를 실행했다. 0,6은 6.88초마다, 나머지는 20초마다 방향을 바꿨다.
- 연속은 같은 NPC가 추격·공격·장전·접촉 중인 시간을 뜻한다. 탐색 또는 중단은 연속을 끊는다. 구역 도중 NPC 교체와 플레이어 부활은 없고 구역 간에는 재설정한다. 플레이어는 반격하지 않는다. 전체 프레임이나 다른 물리 객체를 모두 재생하지 않는 가속 검사라 성능과 실시간 오디오를 검증하지 않았다. 첫 실행에서 오디오 채널 부족 경고가 발생했다.
- 전체 기준은 생존 및 연속 120초, 발사 1회 이상, 플레이어 270m·NPC 120m 초과 이동과 최종 거리 22m 미만. 48/49 통과. 120초 유지 48곳. 총 발사 1269회, 피해 발생 49곳. 미달 [('3', '2')].
- 별도 --valley-stride-review --measure-pace --pace-gloves. guard2. 장비 1·2·3·5번 손끝 중심 595개 중 내부 추정 1개, 판정 불확실 20개. 곰·토끼 손가락과 소품 표면 교차 0/144개. 표면 교차는 단순 접촉을 포함하며, 열린 메시와 움직이는 부속품은 오차가 있다. 전체 자세·전체 소품의 무관통 확인은 남았다.

- 강나진 내부 추정은 slot 1, tick 4, hand 1, finger 3에서 표면까지 0.056mm. 불확실은 slot 1에서 7개, slot 2에서 13개. 이전 pace4 내부 추정 1개, 불확실 14개, NPC 표면 교차 5/144개. 강나진의 개선은 이 검사만으로 확정할 수 없다.
- 지지 발 수평 이동 중앙값은 보행과 달리기 모두 0mm, 최대는 각각 17.69mm, 0mm. 설정된 한 걸음은 각각 0.91m, 1.14m.
- (3,2)에서는 94.52초 시점에 플레이어 체력이 0이 되어 종료됐다. 이때 NPC와 거리는 0.50m, 탐색 상태는 0회였다.

## 가속과 정지, 실시간 전투 추격 및 프레임 측정
- Unity 본맵 --traverse. 자동 이동 입력으로 시작점에서 1회 배치 후 실제 렌더 프레임마다 Step과 Encounters를 호출한다. 시간 배율은 1이고 이동 적분 간격은 45ms로 제한한다. 부활 없이 같은 NPC를 추적한다. 각 실행은 별도다. 플레이어는 반격하지 않는다.
- 첫 검사에서 NPC가 강으로 진입하지 못했다. 두 번째는 수영 후 공격했지만 플레이어가 운용담 석축 앞에서 사망했다. 높이는 (26,22)에서 0.09m, (27,22)에서 8.52m였다. 세 번째부터 남쪽 완경사로 향한다. 도착 판정은 플레이어 X≥81, 동일 NPC X≥62, 생존과 발사, 연속 추적을 요구한다. 추적 시간에는 공격·장전·접촉을 포함한다.
- trail1 elapsed=200.0074 wall=201.5677191 travel=469.016 chain=200.0074 frames=28830 slow=12 x=26.48421 hp=100. 발사 5회, 최소 체력 71, 최장 프레임 753.7ms.
- trail2 elapsed=154.459 wall=155.1019307 travel=444.3849 chain=154.4424 frames=25956 slow=10 x=26.40534 hp=0. 발사 12회, 최소 체력 4, 최장 프레임 347.6ms.
- trail3 arrived=True elapsed=167.988 wall=168.8069769 travel=517.8856 chain=167.988 frames=30269 slow=10 x=81.02644 hp=100. 발사 4회, 최소 체력 87, 최장 프레임 293.0ms.
- trail4 reusedSteps=521 arrived=True elapsed=168.2894 wall=169.4623561 travel=518.1585 chain=168.2894 frames=31391 slow=10 x=81.01613 hp=100. 발사 4회, 최소 체력 87, 최장 프레임 701.4ms.
- trail5 reusedSteps=524 arrived=True elapsed=167.8786 wall=168.2473952 travel=518.1213 chain=167.8786 frames=31090 slow=3 x=81.01229 hp=100. 발사 4회, 최소 체력 87, 최장 프레임 309.5ms.
- trail6 reusedSteps=522 arrived=True elapsed=167.5049 wall=167.8707789 travel=517.8601 chain=167.5049 frames=30084 slow=5 x=81.02148 hp=100. 발사 4회, 최소 체력 87, 최장 프레임 125.9ms.
- 에디터 배치 모드 Time.unscaledDeltaTime으로 측정했다. 0.25초 간격 표본 및 50ms 초과 프레임 전부를 기록했다. 4~6차는 셰이더 컴파일을 동기로 강제하지 않았다. 로딩과 캐시, 경로와 전투 차이로 단일 변경 효과를 분리할 수 없다. NPC 리그와 gzip 동작은 시작 시 한 번 준비하고 카메라와 손가락 목표 버퍼, 발소리 재생 객체를 재사용한다. 6차에서 재생 전 오디오 287개를 준비했다. 최초 시각 이후 플레이어 처리 8ms 초과 기록은 없었지만 이동 중 전체 프레임 4개가 50ms를 초과했다. 5차와 6차의 최장 프레임은 각각 309.5ms와 125.9ms였고 50ms 초과 횟수는 3회와 5회다. 끊김 원인이 모두 확인되지는 않았다. 전체 지형의 모든 길과 배포 빌드는 미검증이다.
- --valley-stride-review --measure-pace --pace-gloves --all-pads. skid6. 20ms 입력, 1초에 달리기 입력 해제. 추가 각도 최대 5.60도, 골반 하강 최대 17.7cm, 제동 0.726m.
- 장비 1·2·3·5번 강나진 손끝 중심을 Blender에서 재검사했다. 4틱 간격 595개 중 내부 추정 0개, 불확실 4개. 66프레임 전체 2310개 중 내부 추정 0개, 불확실 24개. 곰·토끼 손가락 표면 교차 0/144. 열린 메시와 첫 프레임 이후 움직인 부품에는 판정 오차가 있다. 전체 동작과 소품은 추가 검증이 필요하다.

## 30·31번 가속 동작 재검사
_work/revision35/grip8에서 Unity --valley-stride-review --measure-pace --pace-gloves --all-pads 통과. 가속 기울기 5.60도, 급정거 거리 0.726m. 슬롯 3·1·2·5 각각 66틱의 활성 접촉점 2,310개를 skid6와 슬롯·틱·손·손가락별로 대조했다. 기존 외부 2,286개 유지, 보류 24개 중 소총 왼손 5틱 새끼손가락과 7틱 중지가 외부로 바뀌었다. 나머지 22개는 audit_pad_clearance31.py에서 256방향 중 차폐되지 않은 방향이 하나 이상 있었다. 닫힌 메시라면 중심점이 내부에 없다는 근거다. 첫 틱 소품 기준이며 움직이는 표면과 열린 메시에는 한계가 있다. 최소 보류점 간격 2.349mm. 손가락 사이 관절 겹침 추정 최댓값은 소총 0.048mm, 나머지 0mm. NPC 장갑 표면은 144개 표본 중 교차 0개.

### 움직이는 소품의 표면 교차 재검사
- 이전 24개 키를 --surface-list로 넘겨 손가락과 소품을 같은 틱의 소품 로컬 공간에 저장했다. Blender audit_finger_surfaces31.py로 손가락 주 가중치가 붙은 정점을 하나 이상 포함한 면과 당시 활성 소품 삼각형을 대조했다.
- surface9에서 세 지점이 교차했다. 슬롯 3의 5틱 왼손 엄지, 슬롯 1의 5틱 왼손 새끼손가락, 슬롯 2의 48틱 오른손 약지다. 중심점에 열린 방향이 있어도 표면은 겹칠 수 있었다. Blender에서 손끝별 목표와 권총 손바닥의 옆 방향 보정을 조정했다.
- surface12에서 skid6의 원래 24개 키 일치, 교차 0/24. 기본 광선 판정 2,289 외부, 21 보류, 내부 0. 보류 21개는 전부 원래 24개 안에 있으며 256방향 검사에서 각각 열린 경로가 있었다. NPC 장갑 0/144. 관절 사이 깊이 추정 최댓값은 소총 0.060mm. 각 손 전체나 모든 프레임에 대한 무관통 증명은 아니다.
- 재현하려면 Blender로 najin_gait22.py를 내보내고 위 Unity 명령에 --surface-list <이전 crossings.csv>를 추가한다. audit_stride31.py 및 audit_pad_clearance31.py에 새 결과 폴더를 넘긴다. audit_finger_surfaces31.py에는 새 폴더와 이전 crossings.csv를 순서대로 넘긴다. 로컬 소스는 _work/revision35/GripSurfaces31.blend.

### 화양계곡 실시간 추격
Unity HwayangValley 배치 플레이에서 --traverse --all-rows 사용. --rows 5,4,6 등으로 구간을 선택하며 -1은 북쪽에서 남쪽으로 달린다. 여러 수정 단계에서 각 경로를 완주한 기록이다. 경로마다 플레이어와 NPC를 새로 준비했다. 각 주행 중에는 순간이동이나 체력 초기화 없이 강나진이 이동하고 동일한 적 하나가 추격하고 발사했다. 플레이어 반격은 자동화하지 않았다. 공격과 재장전, 수영은 연속 시간에 포함한다. 탐색이나 중단 상태로 넘어가면 연속 시간을 다시 센다. 도착 판정은 진행 축 기준으로 NPC가 결승선 19m 이내에 도달해야 한다.

|경로|시험|거리 m|게임 초|최장 연속 초|발사|최저 체력|50ms 초과 / 전체|최장 ms|
|---|---|---:|---:|---:|---:|---:|---:|---:|
|row0|sweep3|513.7|159.4|159.4|15|12|2 / 29055|1033.9|
|row1|sweep2|499.4|155.3|155.3|8|78|제외|제외|
|row2|sweep1|511.6|165.2|165.2|3|87|0 / 29609|20.8|
|row3|sweep2|508.9|161.4|161.4|8|61|제외|제외|
|row4|sweep4|503.2|158.0|158.0|3|87|1 / 28532|1068.2|
|row5|sweep4|512.1|163.8|163.8|5|74|4 / 31747|241.5|
|row6|sweep4|469.4|145.6|145.6|5|84|0 / 25306|25.2|
|north|sweep2|839.0|267.0|267.0|4|87|제외|제외|

- 플레이어 표본 49/49칸. 지형의 모든 점이나 단일 연속 전맵 주행, 여러 NPC의 동시 완주를 의미하지 않는다. 최종 수영 판정은 sweep4에서 row5·4·6을 재시험했다. 이전 row4·5에서 플레이어가 장애물 앞에서 쓰러져 우회 입력을 추가했다. row6은 남서쪽 가장자리에서 시작하도록 조정했다.
- sweep1 절전 중단 구간은 집계에서 제외했다. sweep2는 900프레임마다 진행 파일을 저장해 프레임 시간 비교에서 제외했다. row0 파일 저장 제거 전후 50ms 초과 28회와 2회를 관측했다. 전투와 캐시 상태 차이가 있어 단일 원인으로 단정하지 않는다.
- NPC 교환용 소품과 물리 쿼리 버퍼를 재사용하고 비활성 팔 숨김 처리의 배열 생성을 없앴다. 수영 중 바닥 측정에서 캐릭터 충돌체를 제외했다. sweep4 row4 116.773초에서 1068.2ms 프레임이 남았다. 해당 표본의 Step과 Patrol 시간은 1.063ms, 0.159ms였다. 실제 빌드의 CPU·GPU 병목은 추가 확인이 필요하다.
- 로컬 세부 표본은 _work/revision35/sweep*/경로/traverse.csv 및 routes35/index.html에 있다.
