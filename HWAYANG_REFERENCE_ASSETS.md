# 화양계곡 참고 자료와 에셋

| 자료 | 확인한 내용 및 용도 |
| --- | --- |
| 맵경계·맵경계+거점·위성맵 PNG | 빨간 사각형의 범위와 7개 거점. 100m 바와 기존 씬의 물존펜션·만동묘를 기준으로 등록 |
| 화양계곡위성맵연장·화양계곡등고선·화양계곡지형 PNG | 경천벽계곡부터 학소대 방향까지 물길과 도로가 이어지고 산 능선의 음영이 굴곡을 드러냄. 200m 바는 하류 배치의 근사 축척에 사용 |
| 화양계곡지상·화양계곡결과 PNG | 근거리 잎의 각진 실루엣, 위성 시점의 하류 절단과 동쪽 수관 공백을 비교할 기준 |
| Bandicam 지도 영상 | 교량, 시설물과 화면별 지도 확대 수준 |
| 2001-08-17·18·26 캠코더 | 바위 사이 얕은 흐름과 흰 포말, 깊은 올리브색 물, 햇빛 반짝임. 8월 17일 영상의 날짜는 화면 자막과 일치 |
| 최근 등산 영상 | 13개 추가 영상에서 프레임을 추출했다. 검토한 20260516_170942와 20260919_150436에서 경사지의 낙엽과 뿌리, 넓고 겹치는 수관, 반점 형태의 햇빛을 확인했다. 촬영지를 화양계곡 좌표로 등록하지 않았다 |

- 표고 원본은 [Mapzen Terrain Tiles](https://registry.opendata.aws/terrain-tiles/)의 1초각 `N36E127` HGT 타일이다. [Tilezen 출처·이용 조건](https://github.com/tilezen/joerd/blob/master/docs/attribution.md)을 참조한다. 재현 코드는 `tools/unity/crop-hwayang-height.py`다.
- 위성·일반 지도 이미지와 개인 영상 프레임은 참고용으로 작업 데이터에 보관했다. 신규 배포 에셋에는 선형 좌표와 고도 배열을 사용했다. 기존 Blender 숲과 재질의 출처는 `assets/reference-terrain/provenance.json`에 있다.

- 20010817_계곡, 20260516_170942, 20250802_093602에서 9초 오디오 검토용 발췌를 만들었다. 매미 단독 녹음으로 사용할 구간과 루프는 아직 검증하지 않았다.

- 왜가리 영상의 매미 소리에는 `20250802_093525.mp4` 00:10–00:21과 `20250802_093602.mp4` 00:18–00:32의 발췌를 사용했다. 지속적으로 강한 약 4.5–6.9 kHz 대역을 확인했고, 4.15 kHz 고역 통과와 7.75 kHz 저역 통과 필터를 각각 두 번 적용했다. 24 kHz 모노로 저장하고 볼륨과 양끝 페이드를 조정했다. 원본 영상과 원본 오디오 트랙은 작업 자료로 보관했다.
- `20260524_131250`의 흙과 암석 경계, `20260524_131006`의 숲과 지붕, 5월 16일 후반 영상의 도로·건물 표면, `20260603_141340`의 산 능선과 숲을 비교했다. 촬영 위치가 확인되지 않은 영상은 표면과 구조 참고로 사용했다.

## 2026-12-12 장면 재검수

D 드라이브에 제공된 스타렉스 ZIP에는 FBX 1개와 JPG 재질 5개가 있다. 압축 안 FBX의 SHA-256은 9137F78C12EDE2D062A0D2A3AA980AC55002027B6AF7D5AB1CD09867CAAA7AE4로 기존 Blender 제작 입력과 일치한다. 현장·농촌 사진과 확대 위성지도는 색, 수관 실루엣 및 경계 비교 자료이며 고도 실측 자료로 사용하지 않았다.

## 강변 암석과 자갈 재질

- 위치와 물가 암반의 형태는 [한국관광공사 화양구곡](https://korean.visitkorea.or.kr/detail/ms_detail.do?cotid=b9c774bf-1c58-42d6-998f-3d78af47ba5d)과 [현장 사진](https://v.daum.net/v/uSUaUBiB6d)에서 확인했다. 사용자 캠코더 2001-08-18의 14초·1분 43초·4분 41초, 2001-08-26의 24초와 5분 38초를 대조했다. 얕은 여울의 따뜻한 회색 표면, 물에 닿는 어두운 띠와 불규칙한 층, 자갈 위의 둥근 모서리를 반영한다. 기존 게임 사진 묶음 08-river.png는 물과 교량의 배치 비교에만 썼다. 개인 자료와 웹 사진은 저장소에 넣지 않았다.
- [Mossy Rock](https://polyhaven.com/a/mossy_rock) · Rob Tuytel. [River Small Rocks](https://polyhaven.com/a/river_small_rocks) · Rob Tuytel, Rico Cilliers. 두 재질 모두 [Poly Haven CC0](https://polyhaven.com/license). 화양계곡에서 직접 측정한 재질이 아니며 화강암 균열과 자갈의 크기, 물때의 경계와 반사량은 화면 기준 근삿값이다. 원본 한 주기의 폭을 바위 약 3m, 자갈 약 2.9m로 두었다.
- `tools/unity/riffles.py` 산출물에서 세 가지 원형을 읽는다. `blender -b -t 2 -P tools/unity/creek_granite.py -- INPUT`으로 대형 돌과 표면 지도를 생성한다. INPUT에는 위 두 자료의 2K JPG 세트(diff, nor_gl, arm)가 필요하다. 공개 API의 체크섬과 대조한 파일만 사용했다. 2048² 컬러와 1024² 선형 표면 지도(XY 법선, 차폐, 거칠기)에 각각 BC7을 적용했다. 블렌더에서 인접 삼각형 방향, 닫힌 면, 교차와 데이터 채널 왕복 오차를 검사한다.
- 새 원형의 정점은 원래 표면으로부터 모델 좌표 0.05 이내다. 기존 위치·회전·크기·배치 순서를 유지한다. 큰 바위의 외형과 충돌은 같은 메시를 쓴다. 경로상의 작은 돌은 기존 가벼운 원형을 사용한다. `--check-shoals`와 `--old-stone`으로 실게임에서 같은 위치를 비교한다.

## 숙소 벽체와 도기

- 사용자 지정 화양계곡 사진 묶음에서 18, 23, 26~30번을 확인했다. 벽 하부 마감, 객실 안쪽 창, 좁은 욕실의 흰 변기와 물탱크, 연분홍·청록·회색 띠 타일을 기준으로 삼았다. 별도 원본 슬라이드는 E·F 드라이브 접근이 되지 않아 확인하지 못했다.
- 벽체는 [현장조사 논문의 파손 사진 설명](https://journals.sagepub.com/doi/10.1193/010817eqs009m)을 참고해 표면 박락, 블록 층 사이의 얇은 이음, 거친 속재와 개구부 바닥의 소형 잔해를 분리했다. 도기는 [파손 도기 사진 설명](https://www.popularmechanics.com/home/interior-projects/how-to/a7680/how-to-replace-your-toilet-8757437/)을 참고해 굽은 유약면과 무광 파단면을 구분했다. 이미지 검색의 설명으로 형태를 참고했고 외부 사진을 게임에 넣지 않았다.
- Source/World.json의 벽 9개와 세면대·변기 48개 배치 및 VCM 원본을 측정했다. 벽체는 긴 변 3.64~6.50m, 단면 0.166m이고 2층 창문 벽은 폭 4.55m, 높이 2.69m이다. 하부 걸레받이와 상단 테두리를 포함하고 블록 주기, 파편 분포와 내부 색은 추정했다. Blender 스크립트 `tools/unity/wall_scars.py`로 재생성한다. 파편은 시각 효과로만 동작한다. 층·계단과 원래 통행 충돌을 유지한다.

## 장총의 외형과 장전 표현

- 첨부된 kar98k, awm, cheytac, barrett, auga3, m1897 원본 메시와 사용자 영상 kar98, kar98-2, awm, cheytac, barrett50cal, AUG, m1897의 동작을 기준으로 삼았다. 모델의 오른쪽 손잡이를 일반형과 근접형에서 각각 분리하고 잘린 경계에 같은 재질의 면을 보탰다. 원본에서 분리한 부분에는 겹치는 대체 손잡이를 붙이지 않는다. 손잡이 축, 손목 궤적, 가려지는 접촉면과 게임 내 장전 시간은 영상과 메시에서 추정한 값이다.
- [M1897 사진 설명](https://www.rockislandauction.com/detail/83/461/wwi-era-u.s.-winchester-model-1897-trench-shotgun-with-bayonet)의 하단과 앞쪽 경계, [Kar98 계열 사진 설명](https://www.rockislandauction.com/detail/1037/507/two-world-war-ii-german-mauser-bolt-action-rifles-with-bayonets)의 총몸 오른쪽 윤곽, [AWM 측면 사진 설명](https://www.militaryfactory.com/smallarms/detail.php?smallarms_id=1034)의 총몸과 조준기 사이 간격, [CheyTac M200 제품 이미지 설명](https://cheytac.com/product/m200-intervention/)의 광학 장비와 부착물 위치를 외부 참고로 사용했다. 공개 사진과 사용자 영상 원본은 포함하지 않았다. 모든 각인과 숨은 부품의 원본 일치 여부 및 첨부 모델별 배포 권한은 별도 확인 대상이다.

## 스타렉스 문 안쪽 충격 변형

- 사용자 사진 17~18번의 앞문과 스위치 배치, VCM 속 회색·흰색 스타렉스 문 6개의 표면을 사용했다. 왼쪽 앞문 중간에서 초기 철판과 내장재까지 간격은 약 75mm다. 외피만 75mm 이상 눌리면 원본 내장재의 긴 삼각형이 외부로 노출됐다.
- `blender -b --factory-startup -P tools/unity/svx_inside.py -- unity/Assets/Valley`가 원래 도어 패널의 가장 긴 변을 나누고 경계, 표면적, 색, UV와 힌지 좌표를 검사한다. `SVXBacking.valleymesh`는 최초 변형된 내장재에만 사용한다. 충돌용 메시에는 적용하지 않는다. 손상 깊이와 누적 하중에 대한 반응은 게임 연출용 추정값이다.

## Walking-camera tree detail

The Blender source `blender/hwayang-near-canopy.py` retains the forks in the project's original reference forest. Revision slides 6 and 7 and the Hwayang Issue 06 stream photograph show uneven canopy openings, individual branches over the stream bank, and trunks with room to walk between them. The [Goesan cultural landscape description](https://www.goesan.go.kr/tour/selectTourInfo.do?clgn=&key=887&tourNo=588) was used to check the location. The comparison also used the project frames 01-forest0, 03-forest3, 04-track and 08-river and a standing view near the D flag. Photographs and slides remain local.

The transition pass keeps all 2,304 leaves per tree, their attachment points and tips, the branch line, and the same tint seed. Fewer sections follow each blade. The integrated unbent area determines width correction and projected diameter determines the thin stem correction. The mesh distances and leaf profiles are estimates. Tree placement, cover, trunk collision and the full close mesh are independent of this export.

```
blender -b -P blender/hwayang-near-canopy.py -- unity/Assets/Valley/Resources/HwayangCanopyTransition.valleymesh --transition
```

## Windthrow and retracting headlamps · December 28 field revision

* [USDA Forest Service, root pit and mound](https://research.fs.usda.gov/download/treesearch/3073.pdf#page=42) and the [wind break illustrations](https://research.fs.usda.gov/download/treesearch/3073.pdf#page=53) distinguish a tipped root plate with soil from a trunk broken above ground. The three exposed masses, tapering rootlets and torn clods are authored in [windthrow.py](tools/unity/windthrow.py). Their dimensions, radial variation, seed and soil colour are inferred to match the game trees. They remain attached during rotation.
* [Toyota MR2 GT reference](https://global.toyota/en/download/8464146) and [hinge and cover views](https://forum.miata.net/vb/showthread.php?t=676640) informed the bonnet shut line and rotating cover. Both blue house chassis retain their in-game fender geometry, UV coordinates and upper shell. Each pocket, seat, return, lens and raised bezel in [popup_lamps.py](tools/unity/popup_lamps.py) is original. The pivot, closed angle and vertical travel are inferred separately from the game body and its tracked variant. Trim.bytes selects affected donor triangles. Lift.valleymesh supplies the replacement geometry.
* [Unity AudioSource custom curves](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AudioSource.SetCustomCurve.html) describes the rolloff and spatial blend controls used in ValleyFieldMic. Ranges and air filtering are mix decisions. No third-party reference photographs or recordings are packaged here.

Run each Python file from the project root with Blender in background mode using the script paths above. The lamp export needs the original H3 and H3T runtime donor files and block_geometry.py beside the script.

## Hwayang walls, timber railing, benches and lookout signs

The geometry and hardware in `tools/unity/field_course.py` are original. Their locations come from the existing world data. The supplied revision deck and nearby views (12, 37–41) are the main references for site levels, walls, the lookout, posts and rails. [Goesan County](https://www.goesan.go.kr/tour/selectTourInfo.do?key=858&tourNo=633) gives site context. [Seoul Shinmun](https://www.seoul.co.kr/news/plan/seodc/2017/12/09/20171209016001) and [Sports Kyunghyang](https://sports.khan.co.kr/article/202307120600003) provide additional views of the masonry setting and the deck by the water. These are viewing references only. No imagery or article text was copied. Tile pitch, stone depth, plank joints, anchor bolts and internal fracture sections are estimates. The intact walkway stays in place for play.


## Lodging seats, window steps and service failures

Studied the light wood, storage, television surround and small furnishings in [Danyang County's room view](https://www.danyang.go.kr/stay/attach/stay/20080714202529_2.jpg), the low-table layout in [a Hwayang guesthouse](https://www.huiln.com/bitem/goesan_pension_01), padded leather construction in [a period two-seat sofa photograph](https://www.pamono.co.uk/buckingham-2-seater-sofa-in-dark-green-leather-from-stressless), and stepped support and joinery in [IKEA's solid wood stool](https://www.ikea.com/kr/ko/p/bekvaem-step-stool-aspen-50225592/). These are visual references for construction. The original Blender models have game-specific shapes, colours, dimensions and separable parts. The seats and tables follow the measured original proxy locations. The bedroom steps and low footboard are a playability addition. The original floor and stairs remain in place.

The flow study used [a photograph of an upper-storey leak](https://www.fontanka.ru/2025/05/19/75476375/) to judge the change from a sheet at the lip to dispersed drops. The static gas hardware follows the game's own service module and [visual references for cylinders](https://m.bunjang.co.kr/search/products?q=LPG%EA%B0%80%EC%8A%A4%ED%86%B5). The torn lead and crimp, wet edges, mist, and breakup timing are inferred. Vapour visibility is deliberately exaggerated for feedback. Modelling and data generation are in `tools/unity/lodge_sittings.py`, `field_spill.py` and `bake_coupling.py`. No external image, mesh or sound is redistributed.


### Gravel bars, water edge and exposed tile courses

- The main-reach outcrops reuse the three surveyed CreekGranite Blender masters at intervals, on both margins. The breaks are for gameplay. Their lateral spacing is estimated from the author's slides 1, 2, 5 and views 05–10. See the [county description of Geumsadam](https://www.goesan.go.kr/archive/selectArchv.do?archvNo=184&key=1013) for clear water and sandy pools. Contact suds follow actual scene depth and the river station flow.
- The [Goesan county view](https://www.goesan.go.kr/tour/selectTourInfo.do?key=858&tourNo=587) and [AKS reference on convex tiles](https://encykorea.aks.ac.kr/Article/E0031748) were reviewed with the campus photographs 37–43 and issue 15. Roof slopes and scrolls come from the existing valley mesh, released individually. The substrate, lath dimensions, damage thresholds and loose clay behaviour are inferred. Rebuild with Blender using tools/unity/giwa_repair.py. No external photos are embedded.

### 어린이 자전거 부품 · 173

- 12월 28일에 받은 사진 43장 중 001·005의 차체 곡선, 55와 옛 탑승 사진의 높은 노란 사이렌·파란 바구니·빨간 등받이, 740 두 장의 청록색 타이어와 원형 타공, 20130505와 sam 시리즈의 투톤 안장·갈빗대·바구니 체결쇠를 대조했다. 분홍, 노랑, 연두 등은 개별 도장과 별도의 색 조합으로 준비했다. 사진 인물과 상표, 기존 캐릭터 스티커는 사용하지 않았다. 차체와 체인케이스의 표면 장식은 게임 고유 무늬다.
- ET벨 3장의 22 mm 클램프와 외경 65 mm 표기를 사용했다. 보조바퀴 2장, 사이렌 2장, 사진 022·023과 앞뒤 구슬 사진에서 검은 프레스 받침, 단추형 허브, 투명 렌즈의 동심원, 케이블과 레버, 튀어나온 타이어 숄더, 앞·뒤 유색 구슬의 위치를 확인했다. [삼천리 18 하이킥](https://www.samchuly.co.kr/index.php/bicycle/view?code=T003002&no=1806&type=style)과 [18 루트](https://www.samchuly.co.kr/index.php/bicycle/view?code=T003002&no=1959&type=style)는 자전거 부품 명칭과 어린이용 비례를 보조 확인하는 데만 사용했다.
- 화양계곡 수정사항 20번 슬라이드 30의 앞·뒤 사선 시점과 ChildBicycle 기록을 대조했다. `tools/unity/child_cycle.py`에서 기존 자전거 축·바퀴 현가장치·손잡이·페달·손상 부위 원점을 기준으로 모델링했다. 사진에 없는 후면 고정부와 캡의 깊이, 호스 곡률, 구멍 간격과 색은 추정했다. 전장과 손 접점은 기존 게임 원점에 맞췄다. 도장과 부품 세트는 여러 사진에서 관찰한 조합을 재구성했다. 정밀 실측 복제나 원본 사진의 게임 내 배포를 전제로 하지 않는다.

