# 윗동네, 아랫동네의 승강기

179에서 추가한 승강기는 301~321동마다 한 대씩 있다. 1층 문턱 가운데가 로컬 원점이고 +Z가 로비, −Z가 실내다. 층고는 2.81m, 층수는 건물에서 받은 12~15층이다. 서 있는 층의 로비에서 버튼을 바라보고 E를 누른다. 객실로 걸어 들어가 층 번호를 선택하면 여러 층도 예약할 수 있다. 열림 버튼을 바라보고 E를 누른 채로 있으면 문이 열린 상태를 유지한다. 도착한 층에서는 문을 통해 직접 내린다.

## 참고와 재현

- 제공된 동선 영상의 검토용 사본 `_work/tripo/Block170/walk.avi`에서 약 00:50의 승강장과 01:10~01:40의 객실을 참고했다. 중앙 개폐식 두 짝 문과 금속 벽, 손잡이, 문 옆의 조작반과 후면 거울 구성을 관찰했다. 표기, 안내문, 연식과 색감은 게임의 시대와 동 번호에 맞췄다.
- Blender용 [block_lift.py](../tools/unity/block_lift.py)가 [Block/Lift.valleymesh](../unity/Assets/Valley/Resources/Block/Lift.valleymesh)를 만든다. 179 모델은 13개 부품, 39,422정점, 18,110삼각형, 233,115바이트다. 179 준비 중 법선·넓이가 0인 삼각형·같은 위치의 중복 면을 점검했다. [LiftFinish.shader](../unity/Assets/Valley/Resources/Block/LiftFinish.shader)가 금속 결, 층·방향 표시와 점등된 버튼을 표현한다. Blender의 `LiftHall179`, `LiftFront179`, `LiftRear179`, `LiftPanel179` 정지화면은 모델 확인 자료다.
- [ValleyLiftFixtures.cs](../unity/Assets/Valley/Runtime/ValleyLiftFixtures.cs)에서 승강로와 각 층 승강장, 양쪽으로 열리는 바깥문, 이동식 객실과 안쪽 문, 손잡이의 충돌 영역을 따로 구성한다. 문 폭은 1.04m다. 문 사이 공간과 통로를 다른 건축 부재가 막지 않도록 층 바닥은 로비 문턱까지 이어야 한다. 객실 안이나 열린 문 가까이에서 형광등을 켜며 거울은 기존 [ValleyGuestMirror.cs](../unity/Assets/Valley/Runtime/ValleyGuestMirror.cs)의 반사 화면을 쓴다.

## 이동과 상호작용

- [ValleyLiftDispatch.cs](../unity/Assets/Valley/Runtime/ValleyLiftDispatch.cs)는 상행 호출, 하행 호출, 객실 선택을 분리한다. 진행 방향에 맞고 제동에 충분한 거리가 남은 정차 요청을 우선 처리한다. 이동은 최대 2.12m/s, 가감속 1.24m/s², 시간 분할은 1/90초 이하다. 열림 1.18초, 통상 대기 3.12초, 닫힘 1.63초다. 승객이 문 사이에 있으면 닫힘을 막고 닫히는 도중 진입하면 다시 연다.
- [ValleyLift.cs](../unity/Assets/Valley/Runtime/ValleyLift.cs)는 이동량만큼 탑승자와 접지 이력을 함께 이동한 뒤 일반 보행과 시점 조작을 허용한다. [ValleyFloorOrders.cs](../unity/Assets/Valley/Runtime/ValleyFloorOrders.cs)가 NPC의 실제 호출·승차·하차를 맡는다. 예약은 네 자리이며 실제 점유를 반영한다. 경기 결과가 고정되면 플랫폼과 문도 멈춘다.
- [ValleyPlayer.cs](../unity/Assets/Valley/Runtime/ValleyPlayer.cs)와 [ValleyLiftControls.cs](../unity/Assets/Valley/Runtime/ValleyLiftControls.cs)에서 시선, 1.86m 이내 거리와 가림을 검사한다. [ValleyLiftSound.cs](../unity/Assets/Valley/Runtime/ValleyLiftSound.cs)는 24kHz 합성 모터, 구름음, 형광등, 걸쇠, 버튼, 도착 알림 효과음을 공유한다. 문과 벽, 층 차이에 따라 소리를 줄인다.

## 동별 상태 확인

개발자용 지도에서 **FLOORS**를 열고 동과 층을 선택하면 현재 층, 이동 속도, 문이 열린 비율, 대기 건수와 객실·상행·하행별 요청 층을 읽을 수 있다. **CALL UP**과 **CALL DOWN**으로 선택한 층을 호출한다. 표시와 호출은 [ValleyMapStudio.cs](../unity/Assets/Valley/Runtime/ValleyMapStudio.cs)와 [ValleyFloorDesk.cs](../unity/Assets/Valley/Runtime/ValleyFloorDesk.cs)에서 실제 배차 상태에 연결된다. 요청 수는 객실·상행·하행 세 종류별로 켜진 항목의 합이다. 한 층에 여러 종류가 들어오면 서로 다른 요청으로 집계한다.

## 검사 범위

179 실행 전 `_work/tripo/Body176/Draft179/LiftCheck.log`의 독립 배차 검사에서 난수 시나리오 2,048개, 11,368,323틱, 정차 30,734번, 끼임 재개방 4,341번을 실행했다. 최대 속도는 2.12m/s, 가감속 절댓값은 1.24002m/s²였다. 셰이더 기본·인스턴싱과 그림자 관련 Direct3D 11 진입점 8개를 별도 컴파일했다. 실제 플레이어에서의 시점, 소리, 가림 및 물리 접촉은 다음 순서로 검증한다.

```text
--index-review <결과폴더> --block-review --mode Sandbox --match-npcs 0 --north-east --block-time 2581 --lift-review --lift-number 301
```

1. [ValleyLiftReview.cs](../unity/Assets/Valley/Runtime/ValleyLiftReview.cs)의 `LIFT SWEEP`은 전체 21동의 승강로 장애물, 버튼, 층별 상하행 왕복과 문을 검사하고 초기 상태로 복원한다.
2. `LIFT REVIEW`는 지정 동 1층 로비에서 시작한다. 이후 보행과 시선, E 입력으로 문 재개방, 거울, 3층과 2층 연속 선택, 2층 경유, 3층 하차와 하행 호출, 1층 귀환을 확인한다. 하행 중 옆걸음과 시점 조작을 섞는다.
3. `LiftRide.csv`와 `Lift-*.png`를 대조한다. 정차 3회, 상행 및 하행 기록, 발 높이 편차 55mm 미만, 시점 위 여유 25mm 초과, 출입문 통과와 반사 확인이 필요하다. NPC 혼승 및 전투 종료는 별도 경기에서 확인한다.

[층별 이동 검사](../unity/Assets/Valley/Runtime/ValleyLevelReview.cs)는 별도 경기에서 진행한다. `MATCH LEVEL TRIP`의 호출 수와 승차 수, 계단 대체, 중도 포기, 프레임 간 최대 이동을 확인한다. `MATCH LEVEL END`는 정지한 객실과 이동 중인 객실 각각에서 종료 직전 위치를 기록한다. 결과 화면과 재시작 후의 승강기 초기화, NPC 혼승, 실제 소리와 성능은 실행 기록을 확보한 뒤 판정한다. 계단 이동과 경사의 발 위치 보정은 [캐릭터 동작과 신체 표현 검증](CHARACTER_STUDY.md)도 참고한다.

## Windows 179에서 확인한 범위

`_work/tripo/run179lifts`의 `player.log`, `LiftRide.csv`와 301동 1층 → 2층 → 3층 → 1층의 실제 화면을 대조했다. **종합 검사는 실패했다.** 21개 동 295개 승강장을 569회 방문할 때 문턱 바닥 검사에서 813건 실패했다. 165개 층에서 반복된 문제로, 전부 아래층 문 위 가로재의 윗면을 이번 층 문턱과 같은 높이로 감지했다. 기록된 높이 차이는 0.001m 정밀도에서 0이었다. 179의 `restored`는 앞선 검사도 합산한 값이므로 복원 자체에 실패했다고 단정할 수 없다. `controls=885`는 설계상 개수였다.

| 관찰 대상 | 실측과 화면 |
| --- | --- |
| 301동 승하차 | 호출, 문이 닫히던 중 진입에 따른 자동 재개방과 탑승, 두 층 예약, 2층 경유와 3층 하차, 하행 호출과 복귀, 이동 중 옆걸음이 동작했다. 세 구간의 도착 상태는 모두 열림이었다. 2층에서 3층 예약만 남고 3층과 1층에서 예약이 비었다. |
| 바닥과 시점 | CSV 1,325행 중 상승 350프레임과 하강 256프레임에서 문은 닫혀 있었다. 정지 기준과 비교해 발의 최대 높이 편차는 0.004mm, 시점은 0.90mm였다. 시점과 천장 사이 최솟값은 1.228m였다. |
| 거울 | `Lift-03-Mirror.png`에서 형광등과 맞은편 출입문, 실내 층 표시가 비쳤다. 바닥에서 0.921m인 눈높이가 거울 아래 끝 1.134m보다 낮아 자기 얼굴을 볼 수 없었다. `reflection=True`는 반사 화면의 활성화만 뜻했다. |
| 조작반과 밝기 | `Lift-05-Queue.png`에서 2·3층 버튼이 켜졌고, `Lift-09-Return-Run.png`에서 하행 화살표와 현재 2층, 예약 1층이 확인됐다. 거점 표식이 일부 버튼을 가렸다. 거울, 조작반, 문, 하행 장면의 13개 영역에서 세 채널 모두 0 또는 255인 픽셀은 없었다. 귀환 중의 위치 변화와 화면 밝기를 분리해 판독했다. |

## 180의 수정과 재검사

- 아래층 문 위 가로재를 74mm 줄여 위층의 문턱이 바닥을 단독으로 받친다. 화면 모델과 충돌체를 함께 수정했다. `LIFT SWEEP`에서 초기화 결과와 바닥·이동 결과를 분리했다. 이제 885개 버튼의 중심을 캐릭터의 서 있는 눈높이에서 각각 조준하고 실제 입력과 같은 물리 판정으로 동·층·버튼 번호를 확인한다. 이 정적 검사에서 호출을 발생시키지 않는다.
- 거울의 유효 높이는 바닥에서 0.690~1.910m, 손잡이의 중심은 0.618m로 맞췄다. 거울 면과 바탕, 프레임, 반사 카메라의 투영 범위와 감지 범위를 함께 바꿨다. `LIFT MIRROR`는 눈높이와 테두리 사이의 여유와 화면 내 위치를 기록한다. 180의 `Lift-03-Mirror.png`로 얼굴, 팔과 장비의 실제 노출도 별도로 확인한다.
- Blender로 다시 만든 233,136바이트 모델은 13개 중 승강장·객실·거울 3개만 달라졌다. 39,422정점과 18,110삼각형을 유지했다. 뒤집힌 면과 중복 삼각형, 면적이 없는 삼각형은 독립 검사 기준 0개였다. 위의 같은 실행 명령으로 180에서 재검증한다.
