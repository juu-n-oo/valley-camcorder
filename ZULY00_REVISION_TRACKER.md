# 화양계곡 수정 이력

2026-12-13 · 35개 항목. 자료 추출과 구현 검증을 구분한다. 파일명은 ZULY00_REFERENCE_MANIFEST.md의 슬라이드 폴더에 대응한다.

## 2026-12-21 · 30~31 진행 상황
- 화양계곡 7×7 격자를 잇는 1인 추격 성공 후 경로 계산을 분할했다. 일반 플레이에서 1초 정지 원인과 다수 NPC 장거리 시험은 남아 있다.
- _work/revision35/all20 · 소총·권총·기관단총·깃발 케이스를 든 강나진의 달리기와 점프를 20ms 간격으로 66프레임씩 측정했다. Blender에서 스킨 변형을 반영한 손과 표시 중인 소품을 대조했다. 손 462개 × 손가락 5개 기준 표면 교차 767 → 0건(각각 0 / 0 / 0 / 0). 이전 미확정 24건은 전부 교차 0건. 검사표는 grip-review.html, 데이터는 grip-comparison.csv, 편집 원본은 GripSweep31.blend에 있다. 표면이 떨어진 간격, 완전한 내부 포함, 모든 장전·교체 자세와 NPC 손은 이 수치로 판정할 수 없다.

## 공통 지면 재질
- 네 잎 꽃무늬처럼 맞물리는 거울 반복은 쓰지 않는다. Blender로 생성한 흙과 자갈을 서로 다른 방향과 축척으로 섞는다. 보도블록의 실제 줄눈은 유지한다.
- 채운암 마당 동일 시점 · riverG/15-soil.png → riverI/15-soil.png

## 01. 능운대펜션 인근 계곡 복구

- 상태 · 위치 대조 중
- 슬라이드 · 1~1 · image1.png, image2.png, image3.png, image4.png
- 요구 요약 · 현재 게임 내 능운대펜션 인근 계곡이 지면에 묻혀 있거나 중간에서 끊어져 있다. 원본 위성사진을 기준으로 계곡의 연속성을 복구하라. 해당 구간은 물이 가득 찬 넓은 강이 아니라 바위와 자갈이 많이 노출되고 그 사이로 물이 흐르는 계곡으로 제작한다.
- 원인 · 측량 하천의 끝부분에 수면 누락과 하상 돌출이 확인됨
- 변경 · 수로 연결 및 인접 돌 24개 재접지. 해당 슬라이드 위치와의 일치 여부 미확정
- 파일 · ValleyMeasuredRelief.cs, ValleyRockAudit.cs, ValleyEnvironmentAudit.cs (af8a808)
- 시험 · 중심선 655점의 수면 및 하상 통과
- 수정 전 이미지 · 슬라이드 1 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/channel4/06-channel.png
- 테스트 영상 · 미촬영
- 남은 문제 · 실제 위치, 수심, 유속과 제방 폭 확인
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 02. 운영담 이후 금사담 및 C·D·E 구역의 계곡 구조

- 상태 · 구현 중
- 슬라이드 · 2~2 · image1.png, image2.png
- 요구 요약 · 운영담을 지나 금사담부터 이어지는 계곡은 깊고 넓은 물웅덩이가 연속되는 형태가 아니다. 물보다 바위와 돌 및 자갈이 많이 노출되는 계곡으로 표현한다.
- 원인 · 암서재 부근의 지형에서 수심 60cm 초과 구간이 표본의 약 74%를 차지했다.
- 변경 · 암서재 앞 양쪽 모래톱에 높이와 재질 변화를 적용하고 기존 Blender 돌 251개를 크기와 방향을 달리해 배치했다.
- 파일 · ValleyMeasuredRelief.cs, ValleyRockAudit.cs, ValleySurface.shader, ValleyEnvironmentAudit.cs, ValleyStrategicSmoke.cs
- 시험 · 1,140점 중 하상 노출 331점, 얕은 물 360점. 돌 충돌 251개 확인
- 수정 전 이미지 · _work/revision35/sand0/13-geumsadam.png
- 수정 후 이미지 · _work/revision35/sand2/13-geumsadam.png
- 테스트 영상 · 미촬영
- 남은 문제 · 모래톱 형태와 돌 위치는 추정치다. C·D·E 전 구간 및 물거품, 유속 대조 필요
- 추가 자료 · 괴산군과 충청북도 자료를 참조 기록에 연결했다.

## 03. 경천벽계곡 방향으로 이어지는 외곽 지형

- 상태 · 구현 중
- 슬라이드 · 3~4 · image5.png, image6.png, image7.png, image8.png
- 요구 요약 · 프레젠테이션에 표시된 다리를 기준으로 현재 구현이 누락된 외곽 하천을 복구한다. 원본 위성사진에서는 해당 계곡이 경천벽계곡 너머까지 이어져 있다.
- 원인 · 기존 하천 종점과 외곽 지형이 분리됨
- 변경 · 연장 메시 삼각형으로 양안과 수위를 판정하고 보 구간의 기존 계산 유지
- 파일 · ValleyWorld.cs, ValleyMeasuredRelief.cs, ValleyGroundSurface.cs, ValleyEnvironmentAudit.cs
- 시험 · 연장부 수면 아래 792점, 수면 위와 물가 밖 1,555점 판정 오류 0건. 중심선 655점 통과
- 수정 전 이미지 · 슬라이드 3 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/trunk1/01-overhead.png
- 테스트 영상 · 미촬영
- 남은 문제 · 실제 지형 및 수심과 대조, 도로와 모래톱 연결 확인
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 04. 다리 주변의 바위, 자갈 및 식생

- 상태 · 미착수
- 슬라이드 · 5~5 · image9.png, image10.png
- 요구 요약 · 프레젠테이션에 표시된 다리 주변의 자연물 배치를 개선한다. 현재 바위와 자갈이 지나치게 적으며 건너편 산림의 나무 수도 부족하다.
- 원인 · 미확인
- 변경 · 없음
- 파일 · 없음
- 시험 · 미실행
- 수정 전 이미지 · 슬라이드 5 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · 없음
- 테스트 영상 · 미촬영
- 남은 문제 · 구현 및 실기 대조
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 05. 나무 및 자연물의 충돌 판정

- 상태 · 구현 중
- 슬라이드 · 6~6 · image11.png, image12.png
- 요구 요약 · 현재 플레이어가 일부 나무와 지형물을 그대로 관통하여 지나갈 수 있다. 나무와 바위 등 실제로 통과할 수 없어야 하는 오브젝트에는 적절한 Collider를 적용한다.
- 원인 · 이전 지형 경계를 기준으로 줄기 충돌체 일부를 내보내지 않았다.
- 변경 · 기존 줄기와 누락 줄기를 구분하고 지형 보정 후 정적 메시를 타일별로 생성했다.
- 파일 · ValleyTreeGrounding.cs, ValleyStrategicSmoke.cs (e24354c)
- 시험 · 허리 높이 두 축 검사 15,381개 통과, 숲 보행 75m 통과
- 수정 전 이미지 · 슬라이드 6 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/trunk1/04-ground-canopy.png (동일 구도 미확인)
- 테스트 영상 · 미촬영
- 남은 문제 · 뿌리, 암석, 경사면 및 캐릭터 접촉 범위 재검사
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 06. 자연물 종류와 배치의 다양성

- 상태 · 미착수
- 슬라이드 · 7~7 · image12.png, image13.png
- 요구 요약 · 현재 숲은 나무와 풀, 반복되는 흙 텍스처 정도로 구성되어 있다. 실제 자연환경에서는 지형과 자연물의 종류가 매우 다양하다.
- 원인 · 미확인
- 변경 · 없음
- 파일 · 없음
- 시험 · 미실행
- 수정 전 이미지 · 슬라이드 7 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · 없음
- 테스트 영상 · 미촬영
- 남은 문제 · 구현 및 실기 대조
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 07. E 거점 인근 계곡 복구

- 상태 · 위치 대조 중
- 슬라이드 · 8~8 · image14.png, image15.png
- 요구 요약 · E 거점 인근의 계곡이 원본 위성사진과 달리 끊겨 있다. 원본 자료에 따라 물길을 복구하고 바위와 자갈이 많이 노출되는 실제 계곡 형태로 제작한다.
- 원인 · 측량 하천의 끝부분에 수면 누락과 하상 돌출이 확인됨
- 변경 · 수로 연결 및 인접 돌 24개 재접지. 해당 슬라이드 위치와의 일치 여부 미확정
- 파일 · ValleyMeasuredRelief.cs, ValleyRockAudit.cs, ValleyEnvironmentAudit.cs (af8a808)
- 시험 · 중심선 655점의 수면 및 하상 통과
- 수정 전 이미지 · 슬라이드 8 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/channel4/06-channel.png
- 테스트 영상 · 미촬영
- 남은 문제 · 실제 위치, 수심, 유속과 제방 폭 확인
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 08. 암서재 재제작

- 상태 · 구현 중
- 슬라이드 · 9~9 · image16.png, image17.png, image18.png
- 요구 요약 · 현재 동원식당 인근에서 계곡 건너편을 바라보았을 때 실제 암서재 건물이 제대로 보이지 않는다. 첨부된 위성사진, 로드뷰 및 실제 암서재 사진을 참고하여 다음 사항을 수정한다.
- 원인 · 기존 실내동의 측벽과 작은 지붕만 보여 개방된 마루와 처마 윤곽이 빠졌다.
- 변경 · 대청, 툇마루, 팔작지붕, 현판, 미닫이문, 반침, 기단과 마루에 이어 주초, 난간 살대와 결구를 추가하고 마루와 서안 주변 목재에 나뭇결을 적용했다.
- 파일 · tools/unity/{amseojae,hwayang_sites}.py, Resources/{Amseojae,HwayangSites}.valleymesh, ValleyWorld.cs, ValleyFixture.cs, ValleySurface.shader, ValleyStrategicSmoke.cs
- 시험 · approach4 계단과 문 개폐, 실내 진입 통과.
- 수정 전 이미지 · _work/revision35/study0/14-study-{11,16,39}.png
- 수정 후 이미지 · _work/revision35/approach4/14-study-{11,16,39}.png, 16-study-room.png, 23-overlook.png
- 테스트 영상 · 미촬영
- 남은 문제 · 동원식당 실제 시점과 실측 평면 미확보. 기존 고정 문짝은 안쪽에 남아 있다.
- 추가 자료 · 한국민족문화대백과사전 암서재 항목, 실측 도면 미확보

## 09. 채운암 진입로의 부자연스러운 흙절벽 제거

- 상태 · 구현 중
- 슬라이드 · 10~10 · image19.png, image20.png
- 요구 요약 · 채운암 진입로에 거대한 수직 흙벽처럼 보이는 부자연스러운 지형이 존재한다. 이러한 지형이 실제 참고 자료와 일치하는지 확인한다.
- 원인 · 도로를 따라 잘린 33×33 격자에서 인접 정점 고도차 최대 23.26m 확인.
- 변경 · 타일 연결 경사 완화, 충돌과 수목 높이 보정, 사면 암석 159개와 관목 1,102개 추가
- 파일 · ValleyMeasuredRelief.cs, ValleyWorld.cs, ValleyRockAudit.cs, ValleyForest.cs, ValleyStrategicSmoke.cs
- 시험 · approach4 채운암 진입로와 굽이 자전거 양방향 99/99. 공사 펜스에서 북쪽 가장자리 경유.
- 수정 전 이미지 · _work/revision35/road0/15-road-south.png, 15-road-north.png
- 수정 후 이미지 · _work/revision35/slope3/15-road-south.png, 15-road-north.png
- 테스트 영상 · 미촬영
- 남은 문제 · 사면 뿌리와 침식, 우회 구간 현장 대조. 공사 펜스 정면은 원본대로 통행 불가.
- 추가 자료 · PPT 10, 13~15번과 괴산군 자료. 지형 단면 실측 자료 없음

## 10. 채운암, 화양동2길 및 능운대 일대 전면 재제작

- 상태 · 구현 중
- 슬라이드 · 11~15 · image21.png, image22.png, image23.png, image24.png, image25.JPG, image26.JPG, image27.JPG, image28.JPG, image29.JPG, image30.JPG, image31.JPG, image32.JPG, image33.JPG, image34.JPG, image35.JPG, image36.JPG, image37.JPG, image39.JPG, image40.JPG, image41.JPG, image42.JPG
- 요구 요약 · 현재 채운암은 실제 건축물에 비해 매우 투박하며 건물과 시설물이 누락되어 있다. 프레젠테이션에 포함된 사진과 위성사진을 모두 참고한다.
- 원인 · 기존 대웅전 앞에 사진의 석탑이 빠져 있었다.
- 변경 · 삼존과 연등, 삼성각과 두 펜션 내부에 이어 대웅전 측후면 기둥과 단청, 뒤창 격자, 펜션 주방 타일과 포트, 걸레받이와 수납장 손잡이 추가. 건물별 나뭇결 및 벽 질감 적용. 진입판 단차를 줄였다.
- 파일 · tools/unity/{chaeun,heritage_mesh,hwayang_sites}.py, Resources/{Chaeun,HwayangSites}.valleymesh, ValleyWorld.cs, ValleyLocation.cs, ValleyTreeGrounding.cs, ValleyStrategicSmoke.cs, ValleySurface.shader
- 시험 · 삼성각 및 능운대펜션 2동에 플레이어 낙하 착지 75/75 통과. approach4 Unity 58건 통과. 지붕, 계단과 실내 출입, 공사 펜스 옆을 포함한 자전거 주행 양방향 확인.
- 수정 전 이미지 · _work/revision35/road0/15-court.png, site0/19~24
- 수정 후 이미지 · _work/revision35/approach4/17~34 및 approach-review.html
- 테스트 영상 · 미촬영
- 남은 문제 · 채운암 실측 도면과 실내 도상, 시기별 펜션 외관과 객실 배치, 욕실과 문 개폐. 공사 펜스와 실제 우회로 대조.
- 추가 자료 · PPT 11~15, 한국민족문화대백과사전 독성탱화와 채운암 목조 여래 좌상, 능운대펜션 객실 안내, 괴산군 화양구곡

## 11. ABC 구역의 건물 밀집지역 재구축

- 상태 · 구현 중
- 슬라이드 · 16~16 · image43.png, image44.png
- 요구 요약 · 다음 시설물과 주변 지역을 실제 위성사진 및 로드뷰를 기준으로 재검토한다. 현재 게임에 존재하는 건물의 개수와 배치, 전체적인 형태가 실제 자료보다 단순하다.
- 원인 · 기존 내삼문과 펜션 부속 시설 누락, 정면 시야를 가리는 수목, 금사담의 경사면 간섭.
- 변경 · 금성식당민박 공용 주방에 이어 물존 매점, 금사담 바비큐장과 만동묘 내삼문을 배치했다. 기존 본관과 유적 기준점은 유지했다. 수목과 줄기 충돌체를 함께 정리하고 낮은 풀을 보충했다. 물존 매점과 금사담 바비큐장의 이격 거리 조정, 성공문과 양추문 현판 및 양추문 기둥과 문짝 보강.
- 파일 · tools/unity/hwayang_sites.py, HwayangSites.valleymesh, ValleyWorld.cs, ValleyForest.cs, ValleyMeasuredRelief.cs, ValleyStrategicSmoke.cs
- 시험 · courtABC2 Unity 63건 통과. 내삼문과 두 부속 시설 왕복, 바닥·가구 노출 198/198, 나무 충돌 15,328개 누락 없음. front2 양추문과 두 본관 현관 왕복 확인.
- 수정 전 이미지 · _work/revision35/abc0/37-yard.png 및 courtABC0/36~39
- 수정 후 이미지 · _work/revision35/abc-review.html, courtyard-review.html 및 courtABC2/36~40 front-review.html
- 테스트 영상 · 미촬영
- 남은 문제 · 부속 시설과 문 치수, 위치, 본관과 부속동 수, 외장 및 시대별 간판과 수목 분포의 현장 대조. 양쪽 문과 집기는 고정 모델이다.
- 추가 자료 · PPT 16, 금성식당민박 소개와 방문기, 국가유산 디지털 서비스, 연합뉴스 현장 기사, NOL 펜션 안내. 출처는 참고 자료 목록에 기록했다.

## 12. 펜션 및 시설물 외관과 지그재그 보도블록

- 상태 · 구현 중
- 슬라이드 · 17~17 · image45.png, image46.png, image47.jpeg
- 요구 요약 · 현재 펜션과 시설물의 외관 및 내부가 지나치게 단순하고 매끄럽다. 실제 로드뷰와 위성사진을 참고하여 건물을 재제작한다.
- 원인 · 도로 재질이 직사각 줄눈을 반복했다.
- 변경 · 도면의 220×110mm 규격을 기준으로 유닛을 맞물리게 배치하고 모서리와 틈새 풍화를 셰이더로 표현했다. 창틀, 층간 띠, 석재 하단, 배수관, 물존 차양 및 자판기, 금사담 창 하부 난간 추가.
- 파일 · ValleySurface.shader, ValleyStrategicSmoke.cs hwayang_sites.py, HwayangSites.valleymesh, ValleyWorld.cs
- 시험 · Unity 검사 29개 통과. 포장 81개 구간에 출입구 9곳 포함 front2 Unity 71건 통과.
- 수정 전 이미지 · _work/revision35/paver0/12-pavers.png _work/revision35/frontBase/36,41,42
- 수정 후 이미지 · _work/revision35/paver1/12-pavers.png _work/revision35/front2/36,41,42
- 테스트 영상 · 미촬영
- 남은 문제 · 펜션 건축물과 내부, 출입구별 연결 및 바닥 평면 노출 대조
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 13. 건물 및 시설물의 충돌 판정과 세부 모델링

- 상태 · 구현 중
- 슬라이드 · 18~18 · image48.png, image49.png
- 요구 요약 · 현재 건물 및 차량의 지붕이나 표면 중 플레이어가 발을 디딜 수 없고 그대로 관통하는 부분이 존재한다. 정상적으로 발을 디딜 수 있어야 하는 표면은 적절한 충돌체를 갖추어야 한다.
- 원인 · 삼성각 2개 지점에서 기와 장식의 경사면을 밟는 문제를 확인했다. 다른 건물과 차량의 원인은 미확인.
- 변경 · 삼성각 기와 장식의 가파른 면을 충돌 메시에서 분리하고 삼성각과 펜션 두 동 지붕에 위에서 아래로 충돌면을 확인하는 검사를 추가했다.
- 파일 · hwayang_sites.py, ValleyWorld.cs, ValleyStrategicSmoke.cs, HwayangSites.valleymesh
- 시험 · PASS Shrine and lodge roof contacts 75/75
- 수정 전 이미지 · 슬라이드 18 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/halls44/43-machine.png, 43-muljon.png, 43-geumsadam.png
- 테스트 영상 · 미촬영
- 남은 문제 · 나머지 건물 지붕 착지와 실물 자판기 연식, 펜션 부속 시설의 정확한 치수 대조
- 추가 자료 · 물존 자판기 버튼·상품창·반환구, 금사담 식탁 보강대와 양쪽 벤치 추가. 상판과 좌판 6곳 높이 검사 통과. 차량 결과는 14번 참조.

## 14. 스타렉스 디자인 및 차량 물리 수정

- 상태 · 검증 중
- 슬라이드 · 19~19 · image50.png, image52.png, image53.jpg
- 요구 요약 · 현재 스타렉스 디자인은 원본과 비율 및 외형이 다르며 여러 부품의 위치가 어긋나 있다. 사용자가 별도로 제공하는 스타렉스 디자인 파일을 최우선 기준으로 적용한다.
- 원인 · 추가 휠 형상이 원본 볼트와 정렬되지 않았고 EF 트렁크 장식은 사용자 요청으로 철회했다.
- 변경 · 기존 휠 스포크를 살리고 테두리와 홈, 흡기구, 뒷문 스포일러와 보조 제동등을 제작했다. EF 트렁크를 이전 외형으로 복구했다.
- 파일 · hwayang_sites.py, HwayangSites.valleymesh, ValleyWorld.cs, ValleyStarexReview.cs
- 시험 · svx3에서 19대 지붕 착지 171회와 보닛·트렁크 접촉 30회, 문·창·좌석과 타이어 등 검사 통과.
- 수정 전 이미지 · _work/revision35/auto2/*.png
- 수정 후 이미지 · _work/revision35/svx3/*.png
- 테스트 영상 · 미촬영
- 남은 문제 · 정확한 연식, 측면과 실내 비례, 앞 유리 및 등화류 마감 추가 대조 필요.
- 추가 자료 · 사용자 정정에 따라 스타렉스는 EF쏘나타와 같은 고정 지형물로 유지한다. 운전 기능은 작업 범위에서 제외한다.

## 15. 우암 송시열 유적 전면 재제작

- 상태 · 구현 중
- 슬라이드 · 20~23 · image54.png, image55.png, image56.jpg, image57.jpg, image58.jpg, image59.jpg, image60.png, image61.png, image62.png, image63.png, image64.png, image65.png, image66.png, image67.png, image68.png
- 요구 요약 · 현재 구현된 우암 송시열 유적은 지나치게 투박하고 단순하다. 프레젠테이션에 첨부된 모든 실제 사진과 위성사진을 참고한다.
- 원인 · 정면 창호와 석주가 생략됐고 사당에 한글 현판이 남아 있었다.
- 변경 · 만동묘 창살, 석주 한 쌍, 萬東廟 현판, 단청과 서까래, 동서 부속채와 강당 목구조·기단 및 동쪽 마루 소화기 추가.
- 파일 · hwayang_sites.py, HwayangSites.valleymesh, ValleyWorld.cs, ValleyStrategicSmoke.cs
- 시험 · halls44에서 새 모델 4개와 충돌체 로드 확인. 양추문과 성공문 왕복 검사 통과.
- 수정 전 이미지 · 슬라이드 20 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/halls44/43-shrine.png, 44-shrine.png, 43-annex-*.png, 43-lecture.png
- 테스트 영상 · 미촬영
- 남은 문제 · 중앙 출입문과 계단, 부속채 현판 고증 및 배치 정밀 검토. 소화기 위치는 추정.
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 16. 읍궁암 및 돌개구멍

- 상태 · 구현 중
- 슬라이드 · 24~24 · image69.png, image70.png, image71.png
- 요구 요약 · 프레젠테이션에 표시된 읍궁암의 위치를 반영한다. 읍궁암의 바위 표면에 존재하는 포트홀, 즉 돌개구멍을 구현한다.
- 원인 · 사진의 침식 분지와 고인 물 형상이 생략됐다.
- 변경 · 슬라이드 24 image69~71에 맞춰 수면 부근에 화강암, 깊이가 다른 돌개구멍 6개와 정적인 물 표면을 추가했다.
- 파일 · hwayang_sites.py, HwayangSites.valleymesh, ValleyWorld.cs, ValleyStrategicSmoke.cs
- 시험 · basins47에서 가장자리와 바닥의 충돌 높이 차이 6곳 확인.
- 수정 전 이미지 · 슬라이드 24 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/basins47/45-eupgungam.png, 46-eupgungam.png
- 테스트 영상 · 미촬영
- 남은 문제 · 게임 좌표와 깊이는 위성사진 및 주변 랜드마크를 이용한 추정치. 물의 반사와 암반 질감 추가 대조 필요.
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 17. C 구역의 건물 밀집지역 및 농경지

- 상태 · 부분 적용 · 게임 검증 통과, 시각 승인 대기
- 슬라이드 · 25~25 · image72.png
- 요구 요약 · 현재 C 구역의 펜션과 식당 밀집지역은 실제 위성사진에 나타나는 것보다 건물과 시설물이 적다. 위성사진을 기준으로 확인할 수 있는 건물과 시설물의 목록을 작성한다.
- 원인 · 경작지와 농로 경계가 수목 분포에서 제외되지 않음
- 변경 · 위성사진 지명 목록 기록. 밭 두 구획, 이랑, 지주, 농로와 작업동 두 동을 Blender로 제작하고 수목 배치와 충돌을 조정했다.
- 파일 · hwayang_sites.py, HwayangSites.valleymesh, ValleyWorld.cs, ValleyStrategicSmoke.cs, farm_heights.txt
- 시험 · 농로에서 마당까지 보행, 작업동 두 곳의 지붕 충돌과 계단 진입
- 수정 전 이미지 · reachBase/48-fields.png
- 수정 후 이미지 · reach5/48-fields.png, 53-yard.png, 54-rows.png, 55-sheds.png
- 테스트 영상 · 미촬영
- 남은 문제 · 식당 밀집지의 전체 동수와 간격, 공터 및 개별 실내의 시대 고증
- 추가 자료 · 슬라이드 25와 출처 목록 참조. 작업동의 용도와 수량은 추정

## 18. 운영담의 실제 암벽과 흰색 부표

- 상태 · 부분 적용 · 게임 검증 통과, 시각 승인 대기
- 슬라이드 · 26~26 · image73.png, image74.png
- 요구 요약 · 현재 게임 속 운영담의 바위는 어두운 젤리 덩어리를 쌓아놓은 것처럼 보인다. 실제 운영담의 사진과 사용자가 촬영한 과거 영상을 기준으로 재제작한다.
- 원인 · 기존 암석 반복으로 절리와 수면 경계가 구분되지 않음
- 변경 · 기존 암반 앞에 풍화면, 갈라진 수직 암벽과 소나무를 배치했다. 흰 부표 9개와 밧줄이 같은 축으로 상하 이동하고 기운다.
- 파일 · hwayang_sites.py, HwayangSites.valleymesh, ValleyWorld.cs, ValleyStrategicSmoke.cs
- 시험 · 암벽 8지점 충돌, 부표 9개 수위와 움직임, 소나무 로딩
- 수정 전 이미지 · reachBase/50-wall.png
- 수정 후 이미지 · reach5/49-pool.png, 50-wall.png, 51-bluff.png, 52-buoys.png
- 테스트 영상 · 미촬영
- 남은 문제 · 2001년 영상 시점의 암벽 윤곽과 수관 추가 대조. 산 높이와 기존 수심 유지. 개별 파도와 밧줄 변형은 미연동
- 추가 자료 · 슬라이드 26의 2001년 정지 화면 기준. 정확한 부표 수와 간격은 미확정

## 19. 사격장 전면 개선 및 NPC 추가

- 상태 · 부분 적용 · 사격장 수목과 NPC 외형, 이동, 재등장 검증. 사용자 시각 승인 대기
- 슬라이드 · 27~29 · image75.png, image76.png, image77.png, image78.png, image79.png, image80.png
- 요구 요약 · 현재 사격장 레인지에도 화양계곡 맵과 동일한 환경 제작 오류가 존재한다. 나무와 바위가 공중에 떠 있으며 전체적인 자연환경이 부자연스럽다.
- 원인 · 외곽에 기존 나무 74그루가 산재해 수관이 끊겼다.
- 변경 · 외곽 수목 937그루와 원경 분리. 반달곰과 토끼 의상, 전화번호부 두 권, 걷기·달리기 전환, 체력과 래그돌, 빈자리 재생성 적용
- 파일 · range_woods.py, RangeWoods.json, ValleyForest.cs, mascots.py, Mascots.valleymesh, ValleyCharacterDemo.cs, ValleyPlayer.cs, ValleyStrategicSmoke.cs
- 시험 · 기존 74그루와 추가 937그루 접지. 사격장 입장과 퇴장, 캐릭터 2종, 이동, 충격 반응, 재생성 검사
- 수정 전 이미지 · 슬라이드 27 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · reach5/56-woods.png, 57-woods.png 및 npc5/58-bear.png ~ 63-run.png
- 추가 변경 · 본맵과 사격장에 적대 NPC 적용. 탐색·추격·피격·보충·교환·쓰러짐과 재등장을 연결했다. ValleyEncounters.cs, battleF/result.txt 및 battleF/Patrol.mp4
- 동시 전투 · 검증용 출발 시각으로 3명에서 4명까지 참여. 본맵 전역의 142개 표본에서 목표 위치 기억 상태부터 추격 확인. crowdB/pursuit.csv, review-crowd.html
- 추가 검증 · 반달곰과 토끼의 근접 출발, 장애물 우회, 독립적인 전투 참여. groupF/result.txt
- 테스트 영상 · _work/revision35/review-agility.html
- 남은 문제 · 세부 신체 판정과 추가 행동 상태, 종이 질감과 가상 내지 인쇄, 암석·원경·환경음 추가 검토
- 추가 자료 · 슬라이드 27~29 원본 및 mascot-review.html 비교 화면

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

## 21. 강나진 공식 얼굴, 의상 및 머리카락

- 상태 · 플레이어 반영, 정지 화면 대조 완료, 추가 동작 점검 필요
- 슬라이드 · 31 · image83.png, image84.png 및 사용자 LookLock 시트 1~9
- 원인 · 소매와 위팔의 서로 다른 변형 범위, 단순 주기 기반 포니테일, 좁은 표정 배치
- 변경 · Blender에서 뺨·턱선과 옆머리, 소매 재단선과 팔 안쪽, 반바지 여유분을 수정하고 소매 웨이트를 다시 배분했다. 얼굴 표정 레이어의 눈과 입 비율 조정. 이동, 감속, 회전, 바람에 따라 기존 포니테일 본과 양옆 머리카락 변형 두 개를 감쇠 보간한다.
- 파일 · tools/unity/najin_look21.py, Look21.bytes, Face22.shader, ValleyNajin, ValleySummerAmbience, ValleyNajinReview
- 시험 · HwayangValley, --valley-najin-player-review <folder> --look21, 38건 통과. 18개 표정 로딩, 걷기·달리기·수영·자전거·그릇 집기. 동작 상태 판정과 시각 검토는 별도다.
- 전후 이미지 · _work/revision35/najin-review.html, lookBase 및 look2. 편집본 Look21b.blend
- 테스트 영상 · 없음
- 추가 적용 · Fit21c.blend에서 허벅지 상단 숨김 영역을 연장하고 반바지 밑단 폭과 다리 변형 가중치를 조정했다. fit21c/run.png에서 들린 허벅지의 틈이 사라진 것을 확인했다.
- 수영 및 자전거 · 목과 몸통의 변형 가중치를 통일하고 Blender에서 양쪽 소매에 둥근 어깨와 접힌 끝단을 만들었다. joinE.blend, joinE/result.txt 80개 검사 통과. review-swim-rooms.html에서 전후를 비교할 수 있다.
- 남은 문제 · 근접 화면의 목선과 소매 이음새, 전체 동작의 옷·머리카락 관통 검토 및 외관 승인
- 추가 자료 · 바람 방향은 기존 여름 환경음의 강약과 차폐에 맞춰 추정했다. 실측 풍향 정보는 없다.

## 22. 전신 리깅과 기본 움직임 개선

- 상태 · 1차 게임 적용, 후속 시각 검토 필요
- 슬라이드 · 32~35. image85와 image86~91 GIF에서 접지, 체중 이동, 달리기 부상 구간과 낮은 자세를 비교했다.
- 변경 · Blender에서 네 가지 주기 곡선을 작성했다. 이동 중 어깨와 골반의 반대 방향 회전, 착지와 상승, 대기 호흡, 엎드린 상태의 팔과 다리 위상을 조절한다. 발 고정 후 좌우 간격을 제한하고 반바지 양쪽 밑단의 가중치를 분리했다. 자전거 속도 변화와 제동에 따라 상체와 골반 위치가 변한다. 순찰 NPC의 골반에도 호흡과 보행 곡선을 연결했다.
- 파일 · najin_gait22.py, najin_look21.py, Gait22.json, Look21.bytes, ValleyNajin, ValleyCharacterDemo, ValleyBicycleMotion 및 검사 코드
- 시험 · move2 48건 통과. 좌·우·후진 각 48프레임 최소 발목 간격 13.2cm, 무릎 15.3cm. 앞선 drive22 자전거 32건과 npc22 통합 102건 통과, 환경 검사 findings 없음.
- 화면 · _work/revision35/najin-review.html, move2. 편집본 Gait22.blend, Fit22.blend
- 남은 문제 · 발 미끄러짐과 비탈 접지는 전 구간 미확인. 달리기 대표 자세의 허벅지 경계는 개선했다. 수영 목 길이는 검사했으며 근접 이음새가 남았다. 모든 NPC 유형에는 아직 확대하지 않았다. 영상 미촬영.

## 23. 계곡 암석과 산사면 암석의 구분

- 상태 · 금사담 여울과 채운암 사면 1차 반영
- 슬라이드 · 36~37, image92~94
- 변경 · 밝은 회색과 베이지 화강암의 마른 표면, 수면 경계와 사면의 어두운 물자국. Blender로 자갈과 풀 4종, 층상 암석과 뿌리·이끼 4종, 병·캔·꽁초·봉지 각 1종 제작
- 파일 · tools/unity/margins23.py, Margins23.valleymesh, ValleySurface.shader, ValleyRockAudit, ValleyStrategicSmoke
- 시험 · stones3 통합 검사 105건 통과, 환경 검사 findings 없음. 자갈 68곳, 사면 36곳, 생활 흔적 4곳에서 지면 높이 확인. 금사담 251개와 채운암 159개 바위 접촉 확인, 길 안쪽 사면 바위 정점 0개
- 이미지 · _work/revision35/stones-review.html, 편집본 Margins23.blend
- 남은 문제 · 장식은 비충돌이며 근접 시 각진 모서리가 보인다. 물자국은 정적이다. 나머지 계곡 전 구간 배치와 영상은 미완료다.

## 24. 수영 자세와 무기 자동 수납

- 상태 · 게임 반영 및 입수·잠수·복귀 검사
- 슬라이드 · 38, image95~96
- 변경 · 수영 진입 시 손에 든 물건을 정리하고 수중 지상 상호작용과 팔 표시를 제한한다. 기존 입수 및 이탈 수심 차이를 유지한다.
- 파일 · ValleyPlayer.cs, ValleyNajin.cs, ValleyNajinReview.cs
- 시험 · water4 입수 후 빈손, 잠수, 부상 및 이후 자전거 승하차 확인
- 남은 문제 · 모든 소지 상태별 입수와 실제 경사 물가 연속 출수, 영상 검증

## 25. 자유형 수영과 평영 잠수 애니메이션

- 상태 · 두 체형 게임 반영, 수심별 상태 확인
- 슬라이드 · 39, image97~99
- 변경 · Blender에서 자유형 및 평영 손목과 발목 궤적을 각각 32단계로 기록했다. 수면에서 양팔의 위상차를 두고 잠수 시 동기화한다. 기존 순찰 NPC의 팔다리 길이에 맞춰 관절을 회전한다.
- 파일 · tools/unity/najin_swim25.py, Swim25.json, ValleyNajin.cs, ValleyCharacterDemo.cs, ValleyNajinReview.cs
- 시험 · water4 69건, npc25 105건 통과. 환경 검사 이상 없음
- 이미지 · _work/revision35/swim-review.html, 편집본 Swim25.blend
- 남은 문제 · NPC는 검증 시에만 계곡에 임시 배치해 수심을 바꿨다. 자체 입수 경로 및 잠수 의사결정, 목과 손 근접 시 관통, 영상 검증은 남아 있다.

## 26. 리스폰 오류 제거 및 게임 UI 전면 통일

- 상태 · 구현 중
- 슬라이드 · 40~41 · image100.png, image101.png, image102.png, image103.png, image104.png
- 요구 요약 · 플레이어가 사망한 뒤 리스폰 대기 상태가 되고 리와인드 소리가 재생될 때 화면에 이상한 캐릭터 상체가 생성되는 문제가 존재한다. 다음 항목을 검사한다.
- 원인 · 리와인드 중 공유 몸체가 다시 켜졌고 기존 파란색 오버레이가 반투명했다.
- 변경 · 전환 동안 공유 몸체 숨김, 불투명 배경과 한글 카운트다운, 7개 거점 및 거리 표시
- 파일 · ValleyNajin.cs, ValleyTape.cs, ValleyStrategicView.cs, ValleyStrategicSmoke.cs
- 시험 · f9622dc · 28개 통과. 리와인드와 위성 상승 시 몸체 비활성, 재배치 후 복귀 확인. D 방향 271m 표시와 로그 일치
- 수정 전 이미지 · 슬라이드 40 참조, 동일 위치 기준 캡처 미확보
- 수정 후 이미지 · _work/revision35/ui3/07-countdown.png
- 테스트 영상 · 미촬영
- 추가 변경 · A~E 점령과 중립화, 양 팀 경합, 메뉴 및 게이지 색 적용. 별도 팀 관리자를 찾지 못해 참가자 등록 방식 사용. 기본 반경 8m와 5초는 조정 가능하다.
- 추가 시험 · osd26c 112개 통과. 07-countdown.png 및 08-ground-ui.png 확인
- 남은 문제 · 상대는 임시 참가자로만 시험했다. 실제 팀 구성 연동, 손 모델 및 차량 사망 대조, 메뉴 해상도별 확인과 영상은 남았다.
- 추가 자료 · 동시점 게임 캡처 및 해당 위치 원본 대조 필요

## 27. 식당, 간판, 모텔, 펜션 및 사무실

- 상태 · 능운대 객실 및 3개 업소 식당의 좌석·테이블 소품 게임 반영
- 슬라이드 · 42~66 사진 50장 일람 검토, 56~61 객실 및 66 영상기기 참고
- 변경 · 평면 TV와 기존 장식장 교체. 곡면 유리, 후면 하우징, 스피커, 비디오 데크와 테이프, 리모컨, 콘센트 및 배선 추가
- 파일 · tools/unity/hwayang_sites.py, HwayangSites.valleymesh, ValleyStrategicSmoke.cs
- 시험 · lodge27b 112건 통과. 34개 메시 중 능운대 묶음 3번만 변경
- 이미지 · lodge27b/27-green-tv.png, 27-orange-tv.png, 28-orange.png, 29-green.png. 편집본 Lodge27b.blend
- 추가 적용 · 물존·금성·금사담 식당 간판, 차양, 메뉴판, 조리대 소품, 프런트 사무기기, 건물별 2층과 3층 각 한 객실 화장대와 욕실. 기존 상호작용 가구는 유지
- 편집 및 시험 · period2.blend, period2/result.txt 121건 통과, 세 곳의 책상과 중앙 통로 검사. 실내 배치 및 가격은 추정치
- 추가 적용 · Diner27e.blend에서 식탁 소품 3종, 의자 3종, 방석 3종 제작. 물존 목재·금성 금속 프레임·금사담 플라스틱 의자와 업소별 방석을 기존 이동식 가구에 연결했다. 좌석 72개, 식탁·좌탁 18개. 수저통과 양념병 등은 식탁에 고정되며 개별 조작은 미지원이다.
- 검토 · diner27e/result.txt 128건 통과, review-fit-dining.html. 좌석 충돌체와 상호작용 컴포넌트를 검사했다. 모든 좌석에 직접 앉아 본 것은 아니다.
- 객실 추가 · 물존·금성·금사담 2~3층 각 층 4실에 욕실 타일·욕조·수건걸이와 화장대·스툴·거울·벽등·전화기를 배치했다. 기존 6실 포함 총 24실. Diner27f.blend 및 diner27f/result.txt.
- 객실 침구 · 24실에 건물별 2가지 조합의 누빔 이불·베개·접은 이불·커튼을 배치하고 화장대에 근거리 반사를 적용했다. roomI 230건 통과, review-bedding.html 참고.
- 호실 안내와 보행 · 201~204호 및 301~304호 황동색 호실판을 세 건물에 설치했다. 복도에서 화장대까지 24실 왕복 및 닫힌 문 충돌, 세 곳 201호의 강나진 거울 화면을 확인했다. walkE, review-hall.html 참고.
- 창호·프런트 · 24실 창호에 레일·잠금쇠와 유리 마감, 세 곳의 프런트에 탁상 계산기와 벽시계 및 안내문을 추가했다. glassB 게임 검사 477건, 욕실 왕복과 양쪽 계단 1~3층 왕복 포함. review-windows.html 참고.
- 남은 문제 · 객실별 추가 차별화, 창유리의 실내상 반사, 영상 및 사용자 검토. 모텔 별동의 실제 위치와 형태는 확인되지 않았다. 추가 기기는 정적 소품

## 28. 계곡 수중 환경

- 상태 · 슬라이드 67~69 1차 게임 반영
- 변경 · Blender 암반과 자갈 8종, 지형 높이와 경사별 배치. 거리 및 수심에 따른 감쇠, 부유물과 움직이는 집광 무늬, 수면 아래 표현
- 파일 · riverbed28.py, Riverbed28.valleymesh, ValleyRockAudit, ValleyWater, Immersion28.hlsl, ValleySurface 및 ValleyYunmi 셰이더
- 시험 · drop29 강바닥 1219개 묶음 중 265개 충돌, dive28 잠수 카메라 조명 확인
- 추가 반영 · 기존 암반 8종에 낮게 쌓인 모래와 잔돌을 각각 3곳씩 추가했다. Riffle29D.blend, riverD/mesh-audit.json에서 기존 정점과 삼각형 수를 비교했다.
- 남은 문제 · 실측 수중 지형과의 일치, 자갈 개별 접촉, 하류 연장부 및 기기별 성능 추가 검증 필요

## 29. 여울과 낙차

- 상태 · 슬라이드 70~71 기존 보와 수면에 반영
- 변경 · ValleyRiver와 ValleySurface의 물줄기, 소용돌이, 낙차 하단 거품과 반사. 기존 낙차 음원 및 23번 하천 생활 소품 유지
- 시험 · drop29/29-rapids.png, 통합 122건
- 추가 반영 · 보 양쪽에 Blender 암반과 갈라진 물줄기 각 2개 메시를 배치했다. ValleyEddy에서 소용돌이 안의 병과 캔 각각 1개를 수면 높이에 맞춘다. riverD, review-river.html.
- 보 하류 약 7m 갈래물길과 흰 물살을 Blender로 추가했다. 강폭과 수심에 따라 소용돌이 안의 부유물 속도와 방향을 갱신한다. riverJ, review-soil.html.
- 독립 지류 · 사면에서 발원해 본류로 합류하는 16m 구간과 양안 암석을 Blender에서 만들고 실제 수면 판정에 연결했다. riverM/29-source.png, 29-bank.png, 29-mouth.png.
- 남은 문제 · 지류의 실측 위치 대조, 유속 실측, 부유물의 충돌 반응, 동영상과 사용자 검토

## 30. 플레이어 및 NPC의 장전 애니메이션 개선
- NPC가 소품 3종을 처음 사용할 때 생성하고 다음 교환부터 같은 캐릭터의 소품을 재사용한다. 장갑 144개 표본에서 교차가 없었다. 모든 장전 동작 검증은 남아 있다.

- 강나진의 손가락과 곰·토끼의 보조 손 위치를 조정했다. 잔여 교차는 검증 보고서에 기록했다.

- 손가락과 손잡이의 위치 수정. 장전 중 4.5m 이상 떨어지면 시야 기억이 남아 있는 동안 저속 이동한다.

- NPC 두 체형의 손가락 8개와 소품 표면 교차를 따로 측정한다. 결과는 검증 보고서 참조.

- 1·2·3·5번 슬롯의 손끝을 Blender에서 검사했다. 장전 및 NPC 손가락 전체 표면은 추가 확인이 필요하다.

- 12월 17일 · 슬롯 1~3 그립과 손가락 간격을 게임 축척에 맞춰 조정했다. 접촉과 관통을 구분하는 추가 검사가 남았다.

- 12월 17일 · 플레이어 손가락의 중간 마디와 끝을 다섯 지점에서 검사하고 검지 고정 후 이웃 마디 분리를 보정한다. NPC 미니카 및 구슬 케이스는 Blender에서 재검사했다. _work/revision35/review-crowd.html

- 상태 · 일부 적용, 외관 승인 대기
- 슬라이드 · 72~80 · image166.gif, image167.gif, image168.gif, image169.gif, image170.gif, image171.gif, image172.gif, image173.gif, image174.gif, image175.gif, image176.gif, image177.gif, image178.gif, image179.gif, image180.gif, image181.gif, image182.gif
- 요구 요약 · 현재 NPC의 장전 애니메이션은 탄창이 손에 제대로 붙어 있지 않고 공중에 떠 있으며 손목과 손가락이 비정상적으로 꼬여 있다. 첨부 GIF는 게임 캐릭터의 애니메이션 품질, 손 모양, 움직임의 자연스러움 및 소품 상호작용을 위한 시각적 참고 자료로 활용한다.
- 변경 · 손목 방향이 겹치는 구간에서 직전 손바닥 방향을 유지하며 초당 420도 이내로 회전하고 조사 자세의 손바닥 오차를 검사한다.
- 파일 · ValleyHands.cs, ValleyEquipment.cs
- 시험 · gripC/result.txt · 30개 통과
- 수정 전 이미지 · 해당 슬라이드 참조
- 수정 후 이미지 · gripC/04-inspection.png
- 테스트 영상 · 미촬영
- 손 · Blender에서 마스코트의 양손에 가동 손가락 8개를 추가하고 플레이어 손끝의 겹침을 보정했다. patrolD/result.txt.
- NPC · 1번 미니카 조사에 맞춰 가까운 마스코트가 오른손에 미니카를 올려 보여 준다. Blender의 41프레임 동작으로 팔부터 시선까지 연결했다. patrolF/10-patrol-car.png.
- 추가 변경 · freeze32.py의 Blender 동작을 순찰 NPC에 연결했다. 플레이어의 구슬 보충에 반응하며 왼손 소품을 고정한다. 강나진 다섯 손끝 간격 보정. refillC/11-refill.png 및 refillC/result.txt
- 독립 보충 · Blender 전용 보관함과 손동작, 입력 없는 순찰 중 12→20개 표시, 독립 주기와 대화 우선 처리. soloE/11-refill.png 및 audit_case30.py
- 추가 변경 · 양팔 소매 안쪽과 손목 단면 수정. 순찰 중 왼손 보관함을 내리고 오른손 미니카를 보여준다. lightA/12-exchange.png 및 wrist30.txt
- 강나진 · 소매 안 피부와 손목 연결부 수정. 22개 팔 표본 fitF/triangle-audit.txt
- 강나진 50Hz 연속 검사 · 활성 팔 2,145건의 소매 교차 없음. boundaryD/triangle-audit.txt
- 순찰 미니카 2종과 오른손 손가락 검사. CarGrip31.txt
- 남은 문제 · 다른 의상 및 나머지 휴대 소품 접촉

## 31. 아이템을 소지한 상태의 움직임
- GripSurfaces31.blend의 가속 파지 보정을 Gait22.json에 적용했다. surface12에서 보류했던 24개 손가락 표면과 움직이는 소품을 다시 대조해 교차 0개를 확인했다. 별도 손가락 관절 사이 겹침 추정 최대 0.060mm와 미검사 자세는 남아 있다.

- Blender 가속·제동 곡선을 플레이어와 전투 NPC에 적용했다. 화양계곡 동서 연속 추격을 실시간으로 검사했다. _work\revision35\skid6/index.html

- 상체·골반·양손의 이동 파지 곡선을 본맵에 적용하고 49개 위치에서 발사와 체력 감소를 포함한 왕복 추격을 검사했다. _work/revision35/guard2/index.html

- StrideLength31.blend에서 발 회수와 착지 곡선 수정. 강나진과 NPC 보폭, 발소리 주기, 장비 크기와 양손 자세를 조정했다. _work/revision35/pace4/index.html

- Balance31.blend에서 몸통 기울기 중복을 제거하고 골반, 어깨, 목의 전환 시간을 분리했다. 강나진과 NPC에 적용했다. 화면 확인은 _work/revision35/balanceD/index.html에서 가능하다.

- 12월 17일 · 달리기와 점프 · Blender Loaded31.blend, StrideFit31.blend. 두 손 달리기가 기본이며 한 손 선택을 유지했다. 강나진의 하중 이동, 착지와 반바지 안단, NPC 골반과 무릎을 조정했다. _work/revision35/review-stride.html

- 12월 17일 · Blender Low31.blend에서 낮은 보행의 접지와 발 들기, 골반 하중 이동을 키프레임으로 작성했다. NPC 정지 직후 상체 전환 및 대기 호흡을 반영했다. _work/revision35/review-crowd.html

- 달리기 · Blender Agility31.blend의 발 회수 곡선 33점, 팔 흔들림과 NPC 체중 이동을 본맵에 적용. battleG/Najin-slow.mp4 및 Patrol.mp4. 전 자세의 소품 접촉과 GIF 일치 여부는 추가 검토 대상.

- 상태 · 일부 적용, 외관 승인 대기
- 슬라이드 · 81~93 · image183.gif, image184.gif, image185.gif, image186.gif, image187.gif, image188.gif, image189.gif, image190.gif, image191.gif, image192.gif, image193.gif, image194.gif, image195.gif, image196.gif, image197.gif, image198.gif, image199.gif, image200.gif, image201.gif, image202.gif, image203.gif, image204.gif
- 요구 요약 · 첨부된 모든 애니메이션 참고 자료를 확인한다. 현재 캐릭터가 무기를 소지한 채 이동하는 모습이 지나치게 경직되어 있다.
- 변경 · Blender에서 32단계로 만든 회전 곡선을 보행 주기에 시야 속 소품의 흔들림을 동기화하고 정지 구간에서 감쇠했다.
- 파일 · ValleyEquipment.cs, ValleyNajin.cs, najin_gait22.py, Gait22.json
- 시험 · gripC/result.txt · 30개 통과
- 수정 전 이미지 · 해당 슬라이드 참조
- 수정 후 이미지 · gripC/08-walk.png
- 추가 변경 · Blender 보행 곡선에 상체 하중과 팔 회수 채널 추가. 강나진과 순찰 캐릭터에 반영. battleF/Najin-slow.mp4
- 테스트 영상 · _work/revision35/review-agility.html
- 깃발 · ValleyFlagCase.cs에서 보행 회전과 위치를 반영하고 정지 시 감쇠. gripD/08-flag-walk.png
- 전환 · 달리기에서 포복으로 이동할 때 0.32초 동안 Blender 곡선에 따라 흔들림을 줄이고 포복 경로로 바꾼다. lowerC/14-flag-run.png 및 15-flag-crawl.png
- 이동 · 1·3·5번 소품을 바꿔가며 옆걸음·회전·점프·포복·복귀 확인. fitF/result.txt
- 1·2·3·5번 양방향 교환 12개와 이동 4개. boundaryD/motion.csv
- 178.2도 급회전 소품 전환 전 방향 12개 통과. turnB/motion.csv
- 남은 문제 · 연속 입력으로 교환을 중단하는 경우

## 32. 근접 상호작용 및 제압 애니메이션

- 상태 · 일부 적용, 외관 승인 대기
- 슬라이드 · 94~95 · image205.gif, image206.gif, image207.gif, image208.gif, image209.gif
- 요구 요약 · 플레이어와 NPC의 거리가 일정 범위 이내일 때 사용할 수 있는 새로운 게임 내 근접 상호작용 기능을 추가한다. 해당 기능은 기존 상호작용 키와 충돌하지 않는 별도의 입력으로 관리한다.
- 변경 · Q로 시작하는 비접촉 얼음땡. 순찰 NPC와 방향 정렬, 양측 이동 잠금, 승패 표시, 대기 및 장소 이동 시 취소를 연결했다. 기본 거리 0.92~1.7m, 대기 4초, NPC 선행 1.5초는 게임용 설정이다.
- 파일 · freeze32.py, Freeze32.bytes, ValleyPlayer.cs, ValleyCharacterDemo.cs
- 시험 · tag3/result.txt · 부분 회귀 검사
- 수정 전 이미지 · 해당 슬라이드 참조
- 수정 후 이미지 · tag3/09-freeze.png
- 추가 변경 · 본맵 NPC도 기존 Q 상호작용 대상에 포함하고 반응 중 공격을 중단한다. 본맵 근접 분기의 전체 검증은 남아 있다.
- 테스트 영상 · 미촬영
- 추가 · 대화, 양손 항복, 한 손 호출, 순찰 복귀를 구분했다. patrolD/09-freeze.png, 09-reply.png.
- 남은 문제 · 모든 지형의 관통 확인

## 33. 미니카 모델의 시각적 크기

- 상태 · 일부 적용, 외관 승인 대기
- 슬라이드 · 96~96 · image210.png, image211.png
- 요구 요약 · 게임 속 미니카 모델은 프레젠테이션에 첨부된 소형 금속 다이캐스트 장난감 자동차의 크기와 비율을 참고한다. 대략 1:60~1:67 축척의 장난감처럼 보이는 시각적 크기를 목표로 한다.
- 변경 · Blender에서 색상 6종의 소형 SUV를 제작했다. 월드 길이 약 76.8mm. 보닛과 유리를 분리하고 타이어 홈, 지붕 보강선, 와이퍼와 옆면 띠를 추가했다. patrolD/00-wagon.png.
- 파일 · toys34.py, Toys34.valleymesh, ValleyGearAssets.cs
- 시험 · tag3/result.txt · 부분 회귀 검사
- 수정 전 이미지 · 해당 슬라이드 참조
- 수정 후 이미지 · tag3/00-wagon.png
- 테스트 영상 · 미촬영
- 손 안과 월드의 동일 차종 길이 약 76.83mm 확인. soloE/10-patrol-car.png
- 미니카 3·6·9m 비교. turnB/20-car-*.png
- 남은 문제 · 움직이는 시점과 역광에서 가독성

## 34. 유리구슬 모델의 크기와 시각 효과

- 상태 · 일부 적용, 외관 승인 대기
- 슬라이드 · 97~97 · image212.jpg, image213.jpg
- 요구 요약 · 현재 게임에 등장하는 문구점 유리구슬이 지나치게 작아 보이며 가상 아이템 내부에서도 제대로 확인되지 않는다. 프레젠테이션에 첨부된 일반 문구점 유리구슬의 시각적 크기와 외형을 반영한다.
- 변경 · 16mm 유리 외피 안에 네 갈래 색 심을 넣었다. 종류에 따라 굴곡을 달리하고 유리 반사를 조정했다. patrolD/06-landed-marble.png. 반사와 굴절은 화면 기반 근사이며 기존 충돌 반경 계산을 보존했다.
- 파일 · toys34.py, ValleySurface.shader, ValleyEquipment.cs
- 시험 · tag3/result.txt · 부분 회귀 검사
- 수정 전 이미지 · 해당 슬라이드 참조
- 수정 후 이미지 · tag3/06-landed-marble.png
- 테스트 영상 · 미촬영
- 추가 변경 · 손 안과 이동 중 표시 지름 16mm 통일. 충돌 반경 유지. refillC/02-full-magazine.png 및 refillC/result.txt
- 근접 조사 · 투명한 면을 시점에 맞추고 보조 손을 아래에 배치. soloE/04-inspection.png 및 soloE/result.txt
- 추가 변경 · 광원에 맞춘 반사와 유리 투명도. lightA/13-warm.png, 13-shade.png, 13-noon.png 비교
- 역광과 수중 반사 조정. fitF/13-back.png, 13-shallow.png 및 13-deep.png
- 수면 위·경계·아래 및 수중 0.45·1.5·3m 비교. boundaryD/18-*.png
- 구슬 4.5·6·9m 반사와 표시 검증. turnB/18-9m.png
- 남은 문제 · 다른 시야각과 탁도, 9m에서 색심 식별 한계

## 35. 정조준 UI 및 아이템 움직임 개선

- 상태 · 일부 적용, 외관 승인 대기
- 슬라이드 · 98~98 · image214.jpg, image215.png
- 요구 요약 · 현재 정조준 시 아이템이 화면 중심보다 지나치게 높은 위치에 나타나는 문제가 있다. 기존의 정조준 카메라 및 아이템 표시 위치를 검사하고 자연스럽게 수정한다.
- 변경 · 시야 전환과 소품 높이를 조절하고 표시 폭을 줄였다.
- 파일 · ValleyTape.cs, ValleyEquipment.cs
- 시험 · tag3/result.txt · 부분 회귀 검사
- 수정 전 이미지 · 해당 슬라이드 참조
- 수정 후 이미지 · tag3/07-view.png
- 테스트 영상 · 미촬영
- 화면 표시 · 전환 중 격자 폭과 투명도를 줄이고 중앙점을 표시한다. 1인칭과 3인칭의 기준점을 구분한다.
- 남은 문제 · 화면비 5종의 좌표 검사는 통과했으며 실제 HUD가 포함된 화면비별 영상 검토는 남아 있다.

## PPT 01~35 전체 구현 및 검증 후 진행할 별도 작업

세 항목 모두 대기 중이다. 먼저 PPT의 남은 문제를 처리한다. 원본은 D 작업 사본 References/AfterPPT에 보관한다.

- 놀이집 배터리카 · Playhouse.txt 및 Playhouse.png
- 2인승 정찰 배터리카 · Scout.txt 및 Scout.png
- Child Bicycle NPC 자율 탑승 및 전투 시스템 · ChildBicycle.txt. 기존 디자인과 플레이어 조작을 유지한다. 사격장 레인지에서 자율 승하차, 주행, 사이렌, 낙차와 기상, 회수·재탑승과 도보 복귀를 반복 검증한다. NPC 상태 보존 및 다른 탈것과의 연동을 확인하고 수정 파일, 구현 상태, 검사 결과와 미해결 문제를 기록한다.

- 추가 요청 · PPT 완료 뒤 화양계곡 본맵에서 차량·자전거에 탑승한 적대 NPC 등장, 접근, 하차 및 도보 전투 연속성 구현. 스타렉스·EF쏘나타는 고정 지형물 유지.

## 36차 화양계곡 본맵 적용

- 거점 표시는 플레이 중 높이 3.5~35m에 투영한다. 기준 화면에서 표식 높이는 44픽셀이다. 실제 트리거는 지면에서 반경 8m다. 중립 거점은 15초, 완전히 점령된 적 거점은 중립화까지 포함해 30초가 걸린다. 양 팀이 동시에 있으면 진행률이 멈춘다. 거점을 떠나면 진행 신호를 숨긴다. 거점 선택 화면과 본부는 별도다.
- 기본 적 6명, 최대 10명. A~E에서 반경 5m와 10m의 지점만 검사하고 플레이어와 수평 32m 이내인 곳은 제외한다. 거점 담당이 근처에서 점령을 시도하며 시야에 플레이어가 들어오면 교전한다. 다른 대원들은 좌우에서 접근한다. 소품은 장전 완료 시 거리에 따라 선택한다. 수영과 계단, 최근 이동 경로, 낮은 장애물 넘기, 가스통과 차량 엄폐 행동을 연결했다.
- 거점당 두 자전거를 배치한다. 자리에서 20m 이상 이동하거나 주행 불능 상태가 60초 지속되면 비어 있는 자리에 보충한다. 상한 30대에 도달하면 사용 중이거나 가까운 자전거를 유지한다. 자전거를 선점한 NPC가 탑승·사이렌·하차를 조절한다. 스타렉스와 EF쏘나타는 계속 고정 지형물이다.
- 사망 시 공격자를 추적한다. 사인이 환경이거나 공격자가 사라진 경우 사망 지점을 본다. 스페이스바 1초 유지로 항공 선택 화면으로 돌아간다. 일반 속도의 간헐적 긴 프레임, 강나진 3번 소품 장전, 차량 엄폐 및 다층 연속 수색의 실전 반복 검증은 남아 있다. 사용자 시각 승인 전이다.

## 37차 화양계곡 본맵 적용

- 30·31번은 Blender 표면 검사를 바탕으로 강나진의 소품별 손 위치를 보정하고 장전 접촉점에 가까워질수록 손목 보정량을 줄였다. 1번 장전과 3번 수납을 포함해 남은 교차가 있다.
- NPC가 창문을 깬 직후 이탈하지 않도록 하고 잠금장치와 손잡이를 상위 차문에 연결했다. 계단참에서는 복도 방향을 따라 다음 계단으로 돌아 들어간다. 세 건물 상하행과 차체 차폐를 시험했으며 임의 객실에서 이동하는 플레이어를 찾는 전 구간 수색은 추가 검증 대상이다.
- 빈 자전거는 양 바퀴가 닿아 안정되면 물리와 바퀴 갱신을 줄인다. 자전거 탑승 및 수영 동작과 첫 사이렌의 초기 읽기를 맵 준비 단계로 옮겼다. 플레이어의 1초 끊김 재현과 실제 화면상의 관통 정도, 사이렌 청감은 별도 확인이 필요하다.
