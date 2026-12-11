# 화양계곡 개발 진행 상황

- 복구 체크포인트 `6e04e14`에는 7개 거점, 5초 출격, 카메라 하강·상승, 10초 이탈 판정, 수면·대기·환경음 변경이 들어 있다.
- 외곽 작업은 `ValleyMeasuredRelief.cs`에서 기존 Unity 씬의 시각용 능선과 하류 메시를 갱신한다. 하류 선형은 확장 위성맵을 따라 추적했고, 능선 삼각형 위에 원거리 식생을 배치했다. 기존 지형에 접속하는 하류 주변에서만 지형과 같은 위치의 충돌 메시를 함께 낮췄다.
- 남동쪽 하류의 기존 수면과 연장 수면을 겹치는 구간에서 서서히 전환했다. 단면 수폭·수심과 양안 경사를 연속적으로 보간한다.
- Blender 5.3에서 가까운 활엽수의 잎·잎자루·잔가지 3종과 중거리 잎 모델을 만들었다. Unity 씬의 수관 인스턴스에 적용했다. 제작 스크립트는 `blender/hwayang-near-canopy.py`다.
- 현재 고도 데이터는 SRTM 계열의 지역 표고다. 수면과 하상 수심은 자료로 확인할 수 없어 렌더링에 필요한 값으로 근사했다.
- 주요 작업 파일은 `ValleyMeasuredRelief.cs`, `ValleyWorld.cs`, `ValleyForest.cs`, `HwayangStrategic.json`, `HwayangRelief.bytes`다.
- 품질 및 배포 판정은 [검증 기록](HWAYANG_MAP_VALIDATION.md)과 [남은 작업](HWAYANG_MAP_TODO.md)을 따른다.
