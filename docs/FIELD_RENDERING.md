# ZULY00 · 야외 표면과 시야

두 맵의 실제 게임 카메라에서 표시 및 성능을 확인하는 방법과 제작 원본을 함께 기록한다. 내부 검사에 통과해도 원본 사진과의 일치나 사용자의 최종 승인을 의미하지 않는다.

## 게임에서 확인하는 순서

그래픽 옵션에서 LOW, MEDIUM, HIGH, ULTRA 중 하나를 선택하거나 CUSTOM에서 각 항목을 따로 조절한다. 하단의 RESTORE HIGH로 복원할 수 있다. 화질 변경은 캐릭터의 이동, 시야 판정, 장애물 충돌과 분리했다.

|설정|적용 위치|
|---|---|
|TEXTURES, MODELS, TERRAIN, VEGETATION|텍스처 밉 제한, 모델 단계, 지면의 가까운 세부와 식생 범위|
|SHADOWS, SHADOW RANGE|그림자 해상도와 부드러움, 표시 거리|
|REFLECTIONS, WATER|반사 갱신 간격·크기와 물결·화면 공간 반사|
|ATMOSPHERE, MIST, PARTICLES|하늘과 구름, 안개, 효과 방출량|
|POST EFFECTS, EDGE AA|화면 마무리와 경계 처리. 조준선은 게임 광학 효과 뒤에 그린다.|
|RESOLUTION, DRAW DISTANCE|내부 해상도 배율과 원경 거리|

밝기는 카메라의 위쪽 네 방향으로 10.5m까지 천장을 조사하고 실내·실외 전환 속도를 달리한다. 총구 섬광 한 번에 화면 전체가 바뀌지 않도록 했다. 이 방식은 조도계를 이용한 실측 노출이나 완전한 간접광 해석을 대신할 수 없다. 화면 공간 반사는 화면 밖 물체를 복원할 수 없어 하늘과 강변 추정값을 사용한다.

## 지면과 식생의 제작 원본

[Poly Haven 이용 조건](https://polyhaven.com/license)에 따라 아래 CC0 재질을 썼다. 원본 웹페이지 사진이나 촬영본은 게임에 포함하지 않았다. 재질은 현지의 돌·식물을 직접 채취한 표본과 구분한다.

|배열 순서|교체 폴더|소스|게임 용도|
|---|---|---|---|
|0|shingle|[River Small Rocks](https://polyhaven.com/a/river_small_rocks)|계류 주변 잔돌|
|1|leaves|[Leaves Forest Ground](https://polyhaven.com/a/leaves_forest_ground)|활엽수 낙엽층|
|2|needles|[Forest Ground 03](https://polyhaven.com/a/forrest_ground_03)|수종 전이부의 흙과 낙엽|
|3|pine|[Pine Bark](https://polyhaven.com/a/pine_bark)|침엽수 껍질|
|4|oak|[Jolcham Oak Bark 01](https://polyhaven.com/a/jolcham_oak_bark_01)|활엽수 껍질|
|5|granite|[Rock 3](https://polyhaven.com/a/rock_3)|건조 암석의 표면 대용|

Blender 스크립트 `tools/unity/bake_field_matter.py`는 2K JPG 4장과 파일 목록을 각 재질에서 읽는다. 자체 촬영본으로 교체할 때는 위 폴더명 아래에 동일 위치와 축척의 정사각 PNG 네 장을 둔다. 파일명은 `Diffuse.png`(sRGB), `nor_gl.png`(OpenGL 접선 법선), `Displacement.png`(첫 채널 높이), `arm.png`(R 간접광 가림, G 거칠기)다. 2K나 4K를 권장한다. 사진에 직사광선과 사람의 그림자가 찍히지 않도록 한다.

```text
blender -b --factory-startup --python-exit-code 1 -P tools/unity/bake_field_matter.py -- <source-directory>
```

밝기는 선형 공간에서 축소하고 법선을 정규화한 뒤 해상도 이하에서 사라진 굴곡을 거칠기에 더한다. `FieldMatter.valleyscan`은 50,331,756바이트의 중간 파일이다. Unity의 `ValleyScanImporter`가 순서와 크기를 검사하고 한 변 1,024픽셀, 11단계 밉, BC3 색·높이 및 선형 법선·가림·거칠기 배열로 압축한다. 원본 2K를 그대로 GPU에 올리지 않는다. 머티리얼 배열의 용량과 실제 게임 전체의 그래픽 메모리 측정은 별개다.

화양에서는 식생의 위치, 물가와 하도 폭, 뿌리에 가까운 정도를 토양 분포에 기록한다. 돌이 많은 하상과 낙엽 경계는 표면 높이와 이 분포로 결정한다. 화면과 평행해지는 지면에도 같은 타일 한 장으로 수렴하지 않도록 서로 다른 축척과 방향의 표본을 남긴다. 나무가 쓰러져도 쌓인 낙엽은 바로 사라지지 않는다.

`blender/woodland.py`는 기존 나뭇가지 끝과 새 순을 연결하고 키 작은 나무, 양치류, 잔풀과 마른 잎을 입체 메시로 만든다. `blender/hwayang-near-canopy.py`의 `--shade`는 잎을 촬영용과 그림자용으로 구분한다. 그림자에서 가지와 잎의 면적을 근사하므로 지면의 그림자 윤곽에는 차이가 있다. 원경에서는 간단한 형상을 쓰며 모든 수종의 계절별 실측 자료가 있지는 않다.

- [화양동 계곡 트레킹](https://korean.visitkorea.or.kr/detail/ms_detail.do?cotid=95bc652b-cc78-4e0f-ba5d-b3485e7c4fad)과 사용자 수정 도면 6·7쪽은 계곡 암반·수목·길의 관계를 검토하는 데 썼다.
- [관중](https://plantfinder.mobot.org/PlantFinderDetails.aspx?taxonid=285949), [개암나무](https://landscapeplants.oregonstate.edu/plants/corylus-heterophylla), [생강나무](https://www.rhs.org.uk/plants/19593/lindera-obtusiloba/details)의 줄기·잎 배열과 수형을 참고했다. 실제 현장 식생 목록으로 간주하지 않는다.
- [Unity 일괄 렌더링](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Graphics.RenderMeshInstanced.html)을 참고해 불필요하게 큰 고정 범위와 실제 인스턴스 범위를 비교한다.
- [d’Eon 등, 피부의 실시간 렌더링 연구](https://eugenedeon.com/pdfs/efficientskin.pdf)는 빛의 번짐과 반사 분리의 참고다. 현재의 표면 조명은 다층 피부 확산을 직접 푸는 방식과 차이가 있다.

## 건물·차량 경계

`tools/unity/block_rim.py`는 단지 바깥의 가로와 건물, 서쪽 수림을 연결한다. 실제 교전 가능 범위와 배경을 구분한다. [송강그린](https://hogangnono.com/apt/4Afcb), [한마을](https://hogangnono.com/apt/4Al5f), [송강그린 아파트 동 사진](https://kbland.kr/se/c/8441), [구즉도서관](https://lib.yuseong.go.kr/web/menu/10039/contents/40018/contents.do) 및 첨부 항공사진에서 상대 방향과 큰 건물군을 확인했다. 바깥 도로와 동별 창호, 보이지 않는 파사드, 시대별 디테일은 재구성이다. 실측 오차와 보행 구간은 [맵 문서](../UPPER_LOWER_BLOCK.md)에 정리했다.

정찰차는 기존 S3·S4·S5·S7의 차체별 유리 아랫변과 대시보드 높이를 읽고 `blender/scout-sills.py`로 맞춤 곡면, 고무 몰딩, 받침, 와이퍼를 만든다. 원래의 색상 아틀라스와 부착물을 보존한다. [탑승 완구 제작사 자료](https://www.pegperego.com/en_eu/toys/hot-wheels-rc-pcode-000000001168.html)는 성형 플라스틱의 처리만 참고했다. 안쪽 부품 치수는 원본의 빈 부분에 맞춰 추정했다. 스타렉스는 사용자가 준 사진과 차체 모델의 휠베이스를 우선했다. [현대자동차의 1997 스타렉스](https://www.hyundai.com/kr/ko/brand/brandstory/heritage/1990-starex-a1)는 실루엣과 연식 대조용이며 모델과 축거가 다른 사양을 그대로 대입하지 않았다.

## 재검사 방법

Windows 플레이어의 `--index-review <directory>` 뒤에 검사항목을 붙인다. 출력 폴더는 비어 있는 별도 경로로 고른다. 측정 경로에서 저장한 사진은 참고용이며 일반 전투의 프레임 통계와 섞지 않는다.

|추가 인자|확인 내용|
|---|---|
|`--graphics-check`|네 프리셋과 커스텀 저장 값|
|`--campaign 54 --ground --brush-window --check-woodland`|화양 D 거점 숲, 원본 비교는 `--original-brush`|
|`--site-audit`|지형, 가구, 도로와 인접물 검사. 아파트는 `--upper-block` 추가|
|`--block-review --district-check --court-views --light-chart --grove-path --motor-pool`|단지 경계와 시야, 광원, 주차 차량|
|`--scout-review --scout-clearance --review-surface`|정찰차 조수석 손과 차체. `--scout-window`로 창문 자세도 포함|
|`--campaign 4029 --match-review --match-natural --match-watch --match-minutes 2 --match-tickets 2800 --match-npcs 16 --mode Conquest --match-patrol --match-no-images --north-east --frame-report`|32명 교전. 아파트는 `--upper-block` 추가|

프레임 간격은 플레이 중의 실제 경과시간을 사용한다. [Unity FrameTimingManager](https://docs.unity3d.com/6000.0/ScriptReference/FrameTimingManager.html)의 CPU·GPU 값은 결과가 늦게 들어오므로 같은 행의 긴 프레임 원인으로 단정하지 않는다. 화면 저장, 초기 로딩, 승패 연출을 별도 기록한다. 시드가 같아도 물리·경로·전투는 완전히 동일하게 재현되지 않는다. `--match-stages --detail-cpu`를 더하면 세부 진단 비용이 발생하므로 일반 성능 측정과 분리한다.

## 화면에 실제로 그려졌는지 확인하기

- 단지 나무에는 전용 재질 Garden을 넣었다. [Unity의 인스턴싱 변형 보존 조건](https://docs.unity3d.com/cn/6000.0/Manual/class-GraphicsSettings.html)에 맞춰 플레이어에서 쓸 변형도 빌드에 남긴다. `--verify-trees`는 카메라와 조명, 그릴 목록을 고정한 뒤 수관을 보이고 감춘 영상의 픽셀 차이를 본다. 개체 수만 맞아도 통과하던 종전 검사와 따로 기록한다.
- `--fan-compare`는 화양 근경 수관의 6개 가지별 범위와 본래 수관 전체를 비교한다. [Mesh.SetSubMeshes](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Mesh.SetSubMeshes.html)로 인덱스의 묶음만 나눈다. 바람으로 움직일 여백과 그림자를 남긴다. 시간, 삼각형 수와 함께 움직일 때 가지나 잎이 사라지지 않는지 비교한다.
- 단지 차고의 바닥, 벽, 조명과 차체는 같은 등기구 위치와 층 높이를 쓴다. 재생성 순서는 `upper_lower.py`, `block_landscape.py`, `block_motorpool.py`, `upper_lanes.py`다. 처음 세 개는 Blender 5, 마지막은 파이썬에서 실행한다. 파손 검사는 `--block-review --yard-views --yard-damage`로 각 물체를 여러 번 타격해 부품 분리, 이동로, 재시작 후 복구까지 본다.
- `--valley-starex-review` 뒤 결과 폴더를 적고 `--svx-lens-test --parked-feet --road-glass`를 붙인다. 번호 2, 4의 사진과 원본 모델에서 바퀴 중심, 앞문 손잡이, 번호판과 후미등 등 13곳씩을 수작업으로 짚어 촬영 위치와 화각을 추정했다. 640×427 기준 추정 평균 제곱근 오차는 각각 8.1, 6.2픽셀이다. 차의 실제 치수나 최종 게임 화면에 대한 오차로 해석하면 안 된다. 배경은 게임의 계곡이다.
- 구급함은 [Aero Healthcare의 ABS 상자](https://aerohealthcareonline.com/product/green-plastic-first-aid-cases-medium/?print-products=pdf#page=1)와 [경질 상자 자료](https://cdn.hoffmann-group.com/dsh/en-GB/dsh_en-gb_1431095.pdf#page=1)를 참고해 손잡이와 체결부 형태를 확인했다. 초록색 본체, 흰 십자, 고무 패킹, 손잡이 위치와 크기는 기존 디자인에 맞췄다. 바닥, 모서리, 리브, 경첩 등 세부는 추정이다. `blender/field-medicine.py`는 71개 부품을 1개 메시로 묶어 `FieldMedic.valleymesh`로 내보낸다. 자료의 사진, 상표와 도면은 포함하지 않는다. 실제 NPC 지급, 치료와 보상까지 보려면 `--match-review --mode Conquest --match-npcs 5 --match-aid --aid-model`을 사용한다.

## 정체 원인을 분리하는 기록

`--startup-report`는 시작, 플레이어 준비, 단지 전환 때 걸린 시간을 LOAD 행으로 구분한다. `--frame-report --os-work`는 Windows에서 실행 중인 게임 자체의 작업량 차이를 기록한다. 검증용 옵션을 쓰지 않은 플레이에서는 매 프레임 조사하지 않는다.

|표시|해석|
|---|---|
|userMs, kernelMs|[GetThreadTimes](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getthreadtimes)로 잰 메인 스레드 실행 시간. 짧은 프레임은 시간 분해능 때문에 0이 될 수 있다.|
|mainCycles|[QueryThreadCycleTime](https://learn.microsoft.com/en-us/windows/win32/api/realtimeapiset/nf-realtimeapiset-querythreadcycletime) 값의 차. 주파수가 달라질 수 있으므로 초 단위로 바꾸지 않는다.|
|readOps, readBytes|[GetProcessIoCounters](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getprocessiocounters)로 잰 프로세스의 읽기. 디스크 외 입출력도 포함한다.|
|pageFaults, residentKB|[GetProcessMemoryInfo](https://learn.microsoft.com/en-us/windows/win32/api/psapi/nf-psapi-getprocessmemoryinfo)의 페이지 폴트 수 증가량과 현재 상주 용량. 페이지 폴트는 메모리 안에서 해결될 수도 있다.|

프레임 간격과 주 스레드가 실제로 CPU에서 실행한 시간, 그래픽 처리 시간은 서로 다르다. 한 지표만으로 그래픽카드나 저장장치를 정체 원인으로 단정하지 않는다.

## Windows에서 모델과 지도 데이터 읽기

첫 차량을 만났을 때 재질과 실내 부품을 한꺼번에 만드는 지연을 줄이기 위해 준비 단계에서 자주 쓰는 차종의 부품을 먼저 조립한다. 주행 중인 차량 수를 늘리지 않는다. `--cold-cabins`로 이 준비를 생략해 비교할 수 있다.

180에서는 건물·식생을 그리는 데만 쓰는 모델을 그래픽 메모리에 올린 뒤 CPU 쪽 사본을 해제한다. 게임 중 면·정점 정보가 필요한 물리 모델과 파손·변형용 모델은 제외한다. [Unity의 메시 읽기 설정](https://docs.unity3d.com/jp/current/ScriptReference/Mesh-isReadable.html)과 [업로드 동작](https://docs.unity3d.com/kr/current/ScriptReference/Mesh.UploadMeshData.html)을 기준으로 했다. `--retain-static-meshes`로 사본을 유지할 수 있다. `LOAD MESH`의 bytes는 대상 정점·인덱스 버퍼의 총량이다. 실제 상주 메모리는 운영체제와 그래픽 드라이버의 관리 때문에 다를 수 있다.

Windows 실행본에는 [Unity의 LZ4 블록 압축](https://docs.unity3d.com/ScriptReference/BuildOptions.CompressWithLz4.html)을 사용한다. 모델, 텍스처, 음원의 입력 자료는 동일하다. 비교용 빌드를 만들 때 편집기 실행 인수에 `-valley-unpacked`를 주면 이 단계를 생략한다. 저속 외장 디스크에서의 이점과 압축 해제 비용을 확인할 때는 같은 진영과 지도에서 읽기량, 메모리와 프레임 시간을 함께 본다. 연속 실행 시 파일 캐시 조건이 달라질 수 있다.

## 네 가지 실제 전투 비교

같은 Windows PC에서 정복전, 캠페인 4029, NPC 32명, 북동부 진영, 1,920×1,080 창 안 1,440×1,080 게임 화면으로 측정했다. `--match-natural --match-watch --match-minutes 2 --match-tickets 2800 --match-npcs 16 --mode Conquest --match-patrol --match-no-images --north-east --frame-report --match-stages --detail-cpu --os-work`를 사용한다. 단지 맵은 `--upper-block`을 추가했다. 장비를 늘린 시험은 `--match-funds 900 --match-vanguard --match-bicycle-pct 40`도 사용한다. 같은 시작 조건이어도 전투 중 카메라가 머무는 위치와 초과전 시간은 달라진다.

| 맵과 조건 | 실행판 | 전투 초 | FPS | 99% 프레임 이하 ms | 최장 ms | D 부근 최장 ms | 50 ms 초과 | 100 ms 초과 |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 아파트 기본 | 178b | 120.2 | 58.83 | 34.7 | 364.0 | 364.0 | 1 | 1 |
| 아파트 기본 | 179 | 120.0 | 58.82 | 34.9 | 50.5 | 39.4 | 1 | 0 |
| 화양 기본 | 178b | 120.0 | 49.70 | 36.9 | 40.1 | 40.1 | 0 | 0 |
| 화양 기본 | 179 | 125.1 | 45.48 | 37.1 | 43.6 | 43.6 | 0 | 0 |
| 아파트 장비 증원 | 178b | 120.0 | 59.04 | 32.5 | 48.0 | 39.7 | 0 | 0 |
| 아파트 장비 증원 | 179 | 122.5 | 57.96 | 37.5 | 69.7 | 26.0 | 5 | 0 |
| 화양 장비 증원 | 178b | 120.0 | 48.57 | 43.5 | 58.5 | 58.5 | 14 | 0 |
| 화양 장비 증원 | 179 | 126.2 | 46.20 | 51.8 | 72.3 | 71.4 | 67 | 0 |

178b 아파트 기본 시험의 82.3초에 364 ms 지연이 났다. 그 구간에서 차량 장착 단계가 339 ms를 사용했다. 179는 실내 장착을 준비 단계로 옮겼고 재시험의 D 부근은 39.4 ms 이하였다. 단일 재시험에서 재발하지 않은 결과이며 여러 시간의 무중단 플레이를 보장하지 않는다. 179의 화양 기본 시험과 장비 증원 시험에는 평균 또는 하위 프레임이 나빠진 경우도 있다.

179 아파트 장비 증원 시험의 G 근처에서 50 ms를 넘은 프레임 5건 중 3건은 동일한 좌표의 NPC 이동 경로를 반복 계산했다. 진행 방향의 공간 검사에만 매회 10 ms 이상을 썼다. 180은 보병·자전거가 길을 찾을 때 실제 충돌 물체를 먼저 확인한다. 길이 열린 곳에서는 탄환용 바퀴·케이블·탑승자 표면을 별도로 확인한다. 탐색용 검사는 간격 10 cm 이하의 연속된 캡슐로 공간을 덮는다. 무기 충돌 쪽은 바꾸지 않았다. `--check-road-sweeps`에서 기존 검사와 함께 비교하고 `--legacy-road-sweeps`를 붙여 기존 검사만 쓸 수 있다. 이 비교 중에는 추가 검사까지 걸린 시간이 포함되므로 전투 성능과 구분한다.

## 180판 재측정

시드 4029, 각 진영 NPC 16명, 북동측 관전, 1440×1080 표시 영역에서 2분과 연장 구간을 측정했다. 179판과 동일한 조건의 단일 회차다. 연장전과 카메라 이동, 차량 수와 시야에 따라 비용이 달라진다.

| 맵·자금 | 초 | FPS | 99% 이내 ms | 최장 ms | D 부근 최장 ms | 50 ms 초과 | 100 ms 초과 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 아파트 기본 | 120.0 | 58.63 | 34.523 | 64.799 | 42.407 | 1 | 0 |
| 화양 기본 | 120.0 | 48.48 | 36.729 | 51.746 | 51.746 | 1 | 0 |
| 아파트 증원 | 149.8 | 58.65 | 34.831 | 56.097 | 20.506 | 1 | 0 |
| 화양 증원 | 120.3 | 47.66 | 43.589 | 405.106 | 53.614 | 16 | 1 |

화양 증원전에서 50 ms 초과는 67회에서 16회로 줄었다. 단 남서 본부 관전 6.1초 시점 653프레임이 405.106 ms였다. 엔진 측정치 WaitForLastPresentationAndUpdateTime가 이 경계에서 387.23 ms, 메인 스레드 사용 시간은 15.625 ms, 파일 읽기는 0, GC 누계도 일정했다. 이 관측만으로 GPU나 드라이버 또는 창 상태가 원인이라고 단정할 수 없다. 길 찾기나 차량 생성의 장시간 실행과 표시 대기를 구분해서 추적한다.

## 표시 대기와 메시별 비용 조사

182판의 `--frame-report`는 기존 열 뒤에 화면 표시 대기와 렌더링 스레드 시간을 ms로 추가한다. 두 열은 엔진에서 늦게 도착하는 표본이다. 같은 줄의 프레임에서 보낸 비용으로 단정하지 않는다. 실제 프레임 간격, 운영체제 작업량과 엔진 단계 기록을 함께 확인한다.

`--match-natural --frame-report --draw-census`는 전투 초반 8개 시점의 카메라 안에 걸리는 메시를 분류한다. DrawCensus 파일의 거리는 경계 상자까지의 최단 거리로 0~12 m, 12~40 m, 40~120 m, 그 이상을 구분한다. 그림자 전용은 별도 열에서 세고 서브메시 수와 실제 그리기 호출도 구분한다. 일괄 제출하는 수목은 별도 로그에 나타난다. 이 실험은 표시 대상을 순회하므로 일반 프레임 측정에서 제외한다.

차량 안 풀은 운전석과 실제 차체의 지상 점유 범위를 기준으로 낮춘다. 높이가 다른 주차장, 차체 밖과 뒤로 지나온 자리의 식생은 보존한다.

## 183·184판 맵 전환과 차량 세부 묘사

아파트를 고르면 계곡에서만 사용하는 건물과 숲, 차량이 계속 그려지지 않도록 맵 단위로 숨긴다. 다른 이유로 이미 숨긴 렌더러는 원래 상태를 보존한다. 183판에서 맵 전환 다섯 번을 통해 12,107개 중 11,023개가 돌아오고 1,084개는 숨김 상태를 유지하는 것을 확인했다. 상가 2150번의 진입부에서 인접 보행판 경계에서 밀리미터 단위의 틈을 발견했다. 184판은 같은 치수를 사용한 두 보행판 끝을 연장했다. 보행 실험에서는 강제 이동이 한 번이라도 있으면 구분해 기록한다.

멀리 세워 둔 차는 기존 스타렉스와 세단의 원본에서 Blender로 만든 외장 형상을 쓴다. `blender/parked-distance.py`로 다시 만들 수 있다. 원형과 사진은 기존 `blender/starex23.md`, `blender/sonata-scan.md`를 참조한다. 대상 489묶음의 원형 10,935,498 삼각형에 대응하는 원거리 형상은 1,341,584 삼각형이다. 이 차이는 한 화면에서 절약되는 양과는 다르다. 충돌면과 파손될 부품은 유지한다. 피격된 부품은 근거리 원본을 사용하고 형상이 변형되지 않은 대체 부품을 끈다.

정찰차 발밑은 [Peg Perego 제품 사진](https://www.pegperego.com/en_eu/baby/gaucho-xp-pcode-000000000154.html)과 [조립 설명서](https://www.pegperego.com/media/catalog/product/download/GAUCHO-XP-FI002301G228B.pdf)의 성형된 바닥과 모서리 이음 형태를 참고했다. 보이지 않는 뒷면과 S3 치수는 기존 게임의 차체를 기준으로 추정했다. `blender/scout-sills.py`에서 좌우 모서리를 감싸는 패널을 만든다. 183판의 `--scout-review --scout-clearance --review-surface --scout-window --scout-floor`에서 S3·S4·S5·S7은 눌린 상태의 발밑 216방향씩 모두 외부로 열린 틈이 없었다.

같은 전투 진단 조건에서 32명과 함께 약 1분씩 플레이한 182판과 183판을 비교했다. 아파트에서 평균 56.64→59.94fps, 가장 긴 프레임은 65.2→32.2ms였다. 계곡은 평균 49.26→52.01fps, 최장 580.7→63.1ms였다. D 주변에서 관측한 최장 프레임은 52.3→50.6ms였다. 전투 전개, 드라이버 대기 및 백그라운드 부하가 매번 다르므로 추가 반복이 필요하다.

## 전투 사진과 처리 시간 분리

186판에서 실시간 관전 사진을 켠 화양 D 거점 1524번째 프레임은 320.38ms였다. 같은 프레임에서 화면 읽기에 27.95ms, PNG 변환에 156.25ms, 디스크 저장에 117.61ms가 들었다. 아파트 거점과 첫 피격·처치 사진도 각각 228.93, 216.06, 214.19ms가 들었다. 이 값은 사진을 저장한 검사의 비용을 포함한다. 일반 플레이나 과거의 모든 지연이 이 문제로 생겼다는 근거는 없다.

187판의 `--match-natural --match-watch --match-moments`는 지원 장치에서 [Unity의 화면 복사](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ScreenCapture.CaptureScreenshotIntoRenderTexture.html)와 그래픽 장치의 비동기 읽기를 사용한다. 완료 시점에 바이트를 복사하고 별도 작업에서 [PNG로 변환](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ImageConversion.EncodeArrayToPNG.html)해 쓴다. 원래 사건이 일어난 프레임을 기록하며 저장 결과는 종료 화면에서 검사한다. 읽기·기록 실패, 검은 화면, 제한 시간 초과는 실패로 처리한다. `--match-sync-images`는 기존 방식 대조용이다. 속도를 비교할 때는 양쪽 모두 `--match-no-images`를 사용하며 사진을 남기거나 렌더러 목록을 읽은 판을 계측값에 합치지 않는다.

## Review 188 — camera orientation

The first D3D12 asynchronous objective still from review 187 preserved the right moment but had top-first rows. Convert them on the encoding worker when graphicsUVStartsAtTop is set and clear any alpha masks in the exported still. Check orientation using the scoreboard and ground in the saved image, not file size alone. The callback frame can be later than the captured tick. Keep the submitted frame on the record. This affects optional review captures only.
