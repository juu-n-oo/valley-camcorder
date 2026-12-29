# 윗동네, 아랫동네 · Upper Block, Lower Block

## 영상 관찰과 정합

2026-12-28에 받은 실사 영상은 DJI_20261228102730_0006_D.MP4 한 편이다. 1920×1080, HEVC 30000/1001 fps, 74분 37.89초, AAC 48 kHz 스테레오다. 파일의 카메라 정보는 DJI Osmo Action 4로 읽혔다. 16-39-08-157과 16-41-33-293은 각각 약 103.06초와 53.74초의 2880×1800 30 fps 게임 조작 예시다. 후자의 두 영상은 손과 장비 동작의 시간 관계를 참고하는 데만 사용했다. 지형 배치에는 첫 번째 영상만 썼다.

실사 영상의 전체 시간을 0.5초 간격으로 추출했다. 인접 프레임 특징점과 기기 자세를 비교하고 렌즈 왜곡, 수평선과 안정화 오차, 이동 중 정지를 고려했다. 8,955개 구간 중 8,679개는 20개 이상 대응점이 있었다. 2초 간격의 영상 2,238장에서 소실선 방향을 추정했다. 신뢰도가 높은 1,908장에서 주축 보정 후 각도 잔차 중앙값은 약 2.41도였다. 절대 좌표로 사용할 GPS는 확인되지 않았다. 별도로 초당 주파수 분포와 충격·보행 리듬을 집계했다. 개인 음성·얼굴·주소·차량 번호를 에셋으로 사용하지 않는다.

| 시점 | A · 영상에서 관찰한 공간 및 연결 | 게임 내 대응 |
|---|---|---|
| 00:00–01:50 | 승강기, 계단, 외부 출입구 | 공용 홀만 활용 |
| 01:50–04:20 | 청록색 유리와 살구색 하단 외벽, 출입 계단, 횡단보도, 초록 차양, 경비소, 쉼터 | 동쪽 단지의 중앙 진입로와 G |
| 04:20–07:10 | 다색 놀이시설과 소나무, 고무 바닥과 모래 구역 | F |
| 07:10–12:10 | 긴 주차로, 두 번째 놀이터, 뒤편 숲길과 방음벽 | 동쪽·북쪽 외곽 |
| 12:10–19:05 | 수거장, 주차 행렬, 경사, 구불거리는 녹색 산책로, 상가 진입 | E와 D 사이의 중간 접근로 |
| 19:05–22:15 | 산책로, 동 출입구, 차양과 지하 보행 계단 | G와 중앙 지하주차장 |
| 22:15–32:20 | 노란 띠 기둥과 소방 배관, 계단실과 승강기, 주차 통로, 계단으로 복귀 | 공용 지하층, 보행 출입구 |
| 32:20–35:30 | 이전 차양과 주차행렬, 녹색 마당, 벤치, 단지 앞 보도 | G 남쪽, 동쪽 상가 |
| 35:30–39:40 | 2층 상가와 난간, 도로와 버스 차로, 담과 진입부 | 남단 도로, C |
| 39:40–46:00 | 회백색 단지, 벽돌 경비소, 복도식 주동, 진입 계단, 엘리베이터, 우편함 | 서쪽 공용 복도와 남측 마당 |
| 46:00–51:10 | 오르막 주차로, 높은 구역, 경사로, 버스와 운동장 망, 돌 경계 | B와 서북부 |
| 51:10–55:50 | 자전거 차양, 남북 주차 골목, 막다른 길과 방향 전환 | 서쪽 자전거길과 내부 도로 |
| 55:50–61:20 | 정자, 쉼터, 경비소, 외곽 담장, 수거장과 주차장 재방문 | A, 서남 외곽 |
| 61:20–65:05 | 벽돌 상가 내부와 계단, 휴게 공간으로 복귀 | A 상가 |
| 65:05–70:58 | 외부 벽돌담, 정류장과 큰길, 옹벽, 계단 | 서·북단 완충 구역 |
| 70:58–74:38 | 신호 교차로와 건널목, 운동공원 | 북동 원경 |

## 축척과 해석

B · 지하 통로 22:50 / 31:14, 차양 21:40 / 32:20, 주차행렬 03:22 / 32:37, 서쪽 골목 40:04 / 53:54, 42:14 / 60:24 및 42:28 / 60:34, 쉼터 앞 56:28 / 64:22를 대응점으로 사용했다. 재방문 간격을 제약으로 넣은 후 남은 위치 오차는 이 일곱 곳에서 약 0.1~5.7 m다. 이는 **보정에 사용한 지점의 잔차**다. 다른 지점의 오차는 수십 m까지 가능하다. 거리와 층수는 실측치로 단정할 수 없다. 지도 위가 게임의 북쪽이다.

게임 1단위를 1 m로 두고 하단 현관의 단수와 턱, 층별 창대 반복, 차량 폭 대비 주차선 간격, 양쪽 주차 열 사이에 남은 통행 폭을 함께 비교했다. 단위 주차면은 약 2.35×5 m, 층은 약 2.8 m, 보행 단차는 0.12~0.17 m, 차로 유효 폭은 대개 5.6~7 m로 잡았다. 장소별 경사·층고·가려진 동의 끝과 세대 수, 복귀 경로의 정확한 길이는 추정이다. 주차장으로 올라가며 높이가 변하는 서쪽 구간과 옹벽은 높이고 녹색 산책로 및 동쪽 입구는 완만하게 연결한다. 두 단지 전체의 높낮이 관계와 이름은 게임을 위한 해석이다.

C · 전투 가능 경계는 354×334 m다. 원본 동선의 축을 바탕으로 남쪽 공도, 공용 경사 보행로, 북쪽 우회로를 남기고 중앙 계단과 연결부는 교착을 피하도록 보완했다. 실제 거주지 도면과 다른 위치, 가상 동 번호, 가상 점포명, 개방 범위를 쓴다. 승강기 내부와 세대 내부, 실제 잠금장치는 재현하지 않는다. 두 광장의 폭, 지하주차장의 연장과 출구, 북쪽 연결로, 폐쇄된 골목의 재배치, 외부 배경은 플레이용이다. 기준은 게임 달력과 맞춘 2004년 여름이다.

## 참고 자료

링크는 실루엣, 간격과 재료, 그 시대의 시설 및 경기 설계에 대한 참고다. 외부의 사진, 녹음, 모형 또는 타 게임 지도를 복제하지 않는다. 법령 링크는 대략적 크기를 가늠하는 보조 자료다. 촬영지의 설계나 준공 기준을 증명하지 않는다.

- [서울역사아카이브 반포 주거 단지](https://museum.seoul.go.kr/archive/archiveNew/NR_archiveView.do?ctgryId=CTGRY482&fileId=H-TRNS-100296-486&fileSn=300&type=A&upperNodeId=CTGRY486)
- [서울기록원 둔촌아파트의 경비 공간과 생활 흔적](https://archives.seoul.go.kr/upload/contents/2022/0106/164035302.pdf#page=10)
- [단지 보행로와 놀이 공간](https://museum.seoul.go.kr/archive/archiveNew/NR_archiveView.do?ctgryId=CTGRY482&fileId=H-TRNS-100315-486&fileSn=300&type=A&upperNodeId=CTGRY486)
- [주차 구획과 선](https://www.law.go.kr/LSW/lsInfoP.do?lsiSeq=102721)
- [공용 계단·참](https://www.law.go.kr/LSW/lsInfoP.do?lsiSeq=79856)
- [현대차 아반떼 XD, 2000년](https://www.hyundai.com/kr/ko/brand/brandstory/heritage/2000-avante-xd)
- [EF 쏘나타, 1998년](https://www.hyundai.com/kr/ko/brand/brandstory/heritage/1990-sonata-ef)
- [뉴 EF 쏘나타, 2001년](https://www.hyundai.com/kr/ko/brand/brandstory/heritage/2000-new-ef-sonata)
- [스타렉스, 1997년](https://www.hyundai.com/kr/ko/brand/brandstory/heritage/1990-starex-a1)
- [대한민국역사박물관 상가 사진](https://archive.much.go.kr/data/01/folderView.do?idnbr=2016014032&jobdirSeq=317)
- [국가기록원 공동주택의 변화](https://theme.archives.go.kr/next/koreaOfRecord/apartment.do)
- [EA의 엄폐물, 접근로와 시선 보완 사례](https://careers.ea.com/games/battlefield/battlefield-6/news/map-updates-blackwell-fields-new-sobek-city)
- [GDC 멀티플레이 레벨 설계](https://www.gdcvault.com/play/1025183/Level-Design-Workshop-The-Holy)
- [GDC 파괴와 전장 변화](https://www.gdcvault.com/play/1012330/contactUs)

### 두 단지의 공용 공간과 노면

174에서는 상가와 지하층을 잇는 경사로 양옆, 현관과 차도 사이, 두 놀이터의 동선을 기준으로 공용 시설 252점과 위치별 충돌 범위를 배치했다. 경비실 유리와 지붕, 미끄럼틀의 받침·격자·계단, 그네의 줄과 안장, 운동 기구, 쓰레기 분리수거장, 자전거 거치대, 전화 부스, 자판기, 거울과 펜스, 배수구와 과속방지턱을 각각 Blender에서 구성했다. 단지명과 상표는 게임용으로 다시 썼다. 빈 공간을 찾을 때에는 현관·차도와 거점·영상 재촬영 지점 주변을 제외했다. 조립 단위 219개 중 58개는 원래 위치에서 옮겼다. 지면 높이는 현장 실측값을 확보할 수 없어 영상의 출입구와 계단, 연석과 차도 사이의 단차를 기준으로 맞췄다.

[국립민속박물관의 아파트 생활사](https://webzine.nfm.go.kr/2017/04/25/아파트-따뜻한-추억이-가득한-우리들의-고향/)와 [자양동 단지 사진](https://kbland.kr/se/c/699)으로 철제 놀이 기구와 작은 경비실의 비례, 저층 현관의 그늘과 보행로를 비교했다. 사용자 제공 영상의 05:12~06:02 및 06:53, 서쪽 상가 장면을 배치 기준으로 삼았다. 사진과 영상은 배포물에 넣지 않았다.

노면은 [Poly Haven의 CC0 재질](https://polyhaven.com/license) 네 종류에서 색·법선·차폐·거칠기 정보를 가져와 압축하고 용도별로 반복 간격을 맞췄다.

| 위치 | 촬영 재질과 제작자 | 게임 안의 한 주기 |
| --- | --- | --- |
| 차도 | [Asphalt 04](https://polyhaven.com/a/asphalt_04) · Jenelle van Heerden, Sergej Majboroda | 4.04 m |
| 보도 | [Brick Pavement 03](https://polyhaven.com/a/brick_pavement_03) · Charlotte Baglioni | 2.50 m |
| 흙과 낙엽 | [Forrest Ground 03](https://polyhaven.com/a/forrest_ground_03) · Rob Tuytel | 2.00 m |
| 포장 및 광장 | [Pavement 03](https://polyhaven.com/a/pavement_03) · Dario Barresi, Charlotte Baglioni | 2.00 m |


## 수목과 주차장

### 여름 수목
영상의 04분대 놀이터, 07∼12분 방음벽 방향, 12∼19분 경사 보도, 46∼51분 주차로를 기준으로 수관과 통로가 차지하는 비율을 비교했다. 영상으로 수종을 확정할 수 없는 곳은 국내 주거지에서 볼 법한 여름 수형으로 해석했다. 종별 식물 사진은 [느티나무](https://plants.ces.ncsu.edu/plants/zelkova-serrata/), [소나무](https://plants.ces.ncsu.edu/plants/pinus-densiflora/), [은행나무](https://plants.ces.ncsu.edu/plants/ginkgo-biloba/), [회양목](https://plants.ces.ncsu.edu/plants/buxus-sinica/)에서 가지의 분기, 수관, 잎 실루엣을 참고했다. [산림청 자료](https://www.forest.go.kr/kfs/images/data/down/imsan/imsan_06_03.pdf#page=7)도 검토했다. 내부 수종 키 elm은 느티나무형, fan은 은행나무형이다. 식재 위치, 크기와 뿌리는 추정이다.

### 차종과 시대
2004년 여름 이전 판매가 확인되는 일곱 유형을 선택했다. 영상 속 개인 번호·상표·사진을 옮기지 않고 블렌더에서 직접 만든 모형이다. 번호판은 [전국 번호판 도입 시기](https://www.korea.kr/briefing/policyBriefingView.do?newsId=60005120)를 참고한 가상 녹색 판이다.

| 모델 | 기준 자료 | 중점 |
|---|---|---|
| Rose | [1998 EF 쏘나타](https://www.hyundai.com/kr/ko/brand/brandstory/model/sonata-history/1998-sonata-ef) | 길게 돌출된 양끝, 유선형 창틀, 중형 세단의 전조등 |
| Pebble | [1995 아반떼 J2](https://www.hyundai.com/kr/ko/brand/brandstory/model/avante-history/1995-avante-j2) | 짧은 트렁크, 얇은 라디에이터 그릴과 낮은 실루엣 |
| Nest | [1987 프라이드](https://worldwide.kia.com/ko/brand/our-brand/heritage/vehicles/pride) | 소형 해치백, 짧은 뒤 오버행, 직립에 가까운 뒷면 |
| Ridge | [2000 싼타페](https://www.hyundai.com/worldwide/en/footer/corporate/vehicle-history/2000/santa-fe) | 큰 휠하우스, 투톤 범퍼, 지붕 레일 |
| Travel | [1998 카니발](https://worldwide.kia.com/ko/brand/our-brand/heritage/vehicles/carnival-1st-gen) | 다인승 미니밴의 천장과 창문 분할, 세 줄 좌석 |
| Metro | [1997 스타렉스](https://www.hyundai.com/kr/ko/brand/brandstory/model/starex-history/1997-starex-a1) | 승합차의 높은 실내, 전면 유리와 짧은 후드 |
| Dock | [1996 뉴포터](https://www.hyundai.com/kr/ko/brand/brandstory/model/porter-history/1996-new-porter-au) | 앞축 위 운전석, 낮은 적재함 경첩과 뒤 등화 |

[현대자동차 2003 영업보고서](https://www.hyundai.com/content/dam/hyundai/kr/ko/html/pdf/ir/sales-report/2003-hyundai-motor-company-report.pdf#page=26)의 내수 판매 수치와 [당대 차체색 선호 기사](https://www.carisyou.com/magazine/FOCUS/16447)를 참고해 세단과 백색·은색·검은색을 많이 배치했다. 회사별 신차 판매량이 거주자 보유량을 뜻하지는 않는다. 특정 단지의 2004년 등록 자료는 확보하지 못했다. 모형의 축간 거리, 실내 지지대와 시트, 손잡이·휠·와이퍼 형상, 색·배치 비율, 긁힘과 손상량은 게임을 위한 해석이다. 차량은 엄폐 및 환경 피해를 받는 물체로만 쓰이며 플레이어의 자전거나 장난감 자동차와 구분한다.

외부 자료는 관찰용이며 외부 사진이나 제작사의 자동차 모델을 배포하지 않는다. 배치 데이터에는 로컬 게임 좌표만 있다. 블렌더에서 tools/unity/upper_lower.py, block_landscape.py, block_motorpool.py 순서로 실행한 뒤 Python으로 upper_lanes.py를 실행해 보행·차량 도로 데이터를 다시 만든다.

