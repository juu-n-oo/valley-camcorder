# 윗동네, 아랫동네의 외곽과 과속방지턱

## 경계에서 먼 능선까지

작전 구역과 사망 판정은 그대로다. 지도에 표시된 구역 바깥은 관찰용이다. 건물과 산의 모양, 하천과 교량은 비행선과 고층 복도에서도 보인다. 먼 경관의 건물에는 내부나 충돌 판정이 없다.

단지에서 가장 가까운 기존 시가지 30개 구획의 가장자리와 새 지형을 같은 좌표에 이어 붙였다. 1,268곳의 접합부를 대조했다. 바깥으로 갈수록 지형의 표본 간격을 늘리고, 중심에서 약 34 km까지 지형 자료를 사용한다. 그 밖은 곡률과 지평선 아래로 이어지는 경사면이다. 실제 지구 전체를 그리지는 않는다.

가까운 주변 시가지에는 지도에서 얻은 건물 윤곽 2,294개를 사용했다. 이웃 도로, 교량과 철도, 용지 분류, 물가와 능선을 따라 건물과 수목을 더 배치했다. 윤곽을 구할 수 없는 곳의 보충 건물 5,054채와 가까운 경계에 보완한 84채, 대부분의 높이, 지붕, 입면은 추정했다. 시험 구역 안 도로에 맞춘 축별 보정이 있으므로 이 경관은 측량용 모형으로 사용할 수 없다.

## 노면

이전 방지턱에는 도로 경사와 무관한 수평 충돌 상자가 6개씩 있었다. 차선 중앙의 시험에서 탑승자 이탈이 매번 재현되지는 않았지만 측면에서 바로 옆 표본과 높이가 최대 약 32 cm 달랐다. 새 충돌면은 기존 12개 방지턱의 도색과 같은 좌표 및 경사 함수를 사용한다. 끝부분에서 바깥 도로 밑까지 부드럽게 잇는다. 자전거 보조바퀴와 차체의 방지턱 반응은 이 표면에서만 보정한다. 벽, 연석이나 다른 차량과의 충돌은 계속 판정한다.

## 재생성

1. 작업 폴더에 아래 두 공개 래스터와 OpenStreetMap 질의 결과를 저장한다. 첫 질의는 `corridors.json`, 둘째는 `outline.json`이다. 게임은 원자료를 읽거나 네트워크에 연결하지 않는다.
2. `tools/unity`에서 NumPy, SciPy가 있는 파이썬으로 `python block_geodata.py <작업폴더>`를 실행한다. 결과는 `land.npz`와 `parcels.json`이다.
3. Blender 5.3의 백그라운드 모드로 `blender -b -t 2 -P block_horizon.py -- <작업폴더> <출력폴더>`와 `blender -b -t 2 -P block_road_tops.py -- <출력폴더>`를 실행한다.
4. `Beyond.valleymesh`, `Hinterland.png`, `RoadTops.valleymesh`를 `unity/Assets/Valley/Resources/Block`에 반영한다. 충돌용 메시의 읽기 설정과 지형의 색 공간, 거리별 표시를 확인한다. 온라인 원본은 편집에 따라 달라질 수 있다.

```overpass
[out:json][timeout:50];(way[highway~"^(motorway|trunk|primary|secondary|tertiary)(_link)?$"](36.376,127.316,36.489,127.452);way[railway="rail"](36.376,127.316,36.489,127.452);way[waterway~"^(river|canal)$"](36.376,127.316,36.489,127.452););out geom;
```

```overpass
[out:json][timeout:68];way[building](36.411,127.356,36.452,127.414);out geom;
```

## 지형 및 지도 출처

- [Terrain Tiles](https://registry.opendata.aws/terrain-tiles/)의 `skadi/N36/N36E127.hgt.gz`. NASA · NGA · USGS SRTM 자료를 바탕으로 표고를 보간하고 도심 표면의 이상치 및 물가 높이를 보정했다.
- [ESA WorldCover 10 m 2021 v200](https://doi.org/10.5281/zenodo.7254221) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). © ESA WorldCover project 2021 / Contains modified Copernicus Sentinel data (2021) processed by ESA WorldCover consortium. `ESA_WorldCover_10m_2021_v200_N36E126_Map.tif`에서 토지 피복을 재표본화해 토양색, 식생, 경작지, 수면, 시가지 배치에 사용했다.
- © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright) · [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). 건물과 도로 자료의 좌표 변환과 단순화 과정은 위의 질의와 공개된 생성 도구에 있다. 해당 자료를 유래로 하는 데이터베이스에는 같은 라이선스가 적용된다.

## 208b Windows 실행본 확인

구역 모서리 네 곳과 중앙의 최대 비행 고도, 더 낮은 고도에서 조종석 시야 13장을 저장했다. 비행선 조종과 카메라 검사 18건이 통과했다. 208a의 동남쪽 시야에서 눈에 띈 평지를 수정해 208b에서는 가장자리에 1,279개의 나무 군락과 추가 건물을 배치했다. 원거리 표현은 가까운 거리보다 단순하게 유지한다.

방지턱 12곳과 자전거, 바퀴형 장갑차, 궤도형 장갑차, 정찰차의 주행을 확인했다. 진행 방향과 사선 접근을 섞은 24회 및 가장자리 16회 모두 탑승을 유지한 채 지나갔다. 모든 각도와 모든 속도를 망라한 시험은 아니다.
