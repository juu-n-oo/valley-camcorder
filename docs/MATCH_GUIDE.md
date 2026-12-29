# ZULY 00 경기 가이드

이 안내는 Windows 170~173에서 촬영한 경기와 174 소스를 기준으로 합니다. 아래의 실행 번호는 개발 기록입니다. 플레이할 때 입력할 필요가 없습니다.

## 첫 경기

1. **MAIN MENU → CUSTOM BATTLE**에서 MAP, PLAYER SETUP, VEHICLE SETUP을 차례로 정합니다. NPC LEVEL은 OPTIONS에도 있습니다.
2. **MODE / RULES**의 왼쪽에서 모드를 선택하고 오른쪽 탭에서 조정합니다. FIELD는 인원과 제한 시간, RULES는 점령과 재배치, FLEET은 탑승장비, VIDEO는 종료 연출, CLOCK은 연장과 모드별 시간을 다룹니다. 비활성 항목은 현재 모드에 쓰이지 않습니다.
3. 기본 영토전은 한 팀 16명입니다. TEAM BALANCE를 켠 2팀 경기는 플레이어 1명과 NPC 31명입니다. 끄면 진영별 NPC 수를 지정합니다. 개인전과 술래잡기는 계산 방식이 다릅니다. 인원은 합계 NPC 40명 이내에서 제한됩니다.
4. **START BATTLE**에서 곰·토끼 병사 또는 강나진을 고르고 지도에서 본진을 선택합니다. 팀전은 본진에서 처음 출발합니다. 재배치할 때 확보한 거점과 허용된 장비만 선택할 수 있습니다. 팀의 잔여 대수, 해당 지점의 한도, 점수와 실제 출고 공간을 확인하세요.
5. 기본 시작 크레딧은 350입니다. 자전거 600, 정찰차 710, 장갑차 820부터이며 차체와 옵션에 따라 올라갑니다. 차량 대난투는 시작 크레딧 2,500입니다. 처치·점령·수송 등으로 얻는 개인 점수와 팀의 승점은 별개입니다.

## 조작

|상황|기본 키|
|---|---|
|보행|WASD 이동, Shift 달리기, Ctrl 웅크리기, Z 엎드리기, Space 점프|
|무기|마우스 왼쪽 발사, 오른쪽 조준, R 장전, I 관찰, T 투척, B 근접 발차기|
|탑승|E 상호작용, F 하차, B 후방 확인. 자전거에서는 H 무기, Shift+W 가속, S 제동, 오른쪽 버튼 사이렌. 차량별 추가 조작은 좌측 패널 참조|
|지도와 재배치|M 또는 N으로 전체 지도 열고 닫기. 사망 재생 중 Space로 선택 화면에 일찍 복귀하거나 재생 종료까지 대기. 재배치 대기시간은 별도|
|술래잡기|도망자는 걸어서 이동 중 왼쪽 버튼으로 질주, 오른쪽으로 펄스. 남은 횟수와 재사용 대기를 확인|
|종료|연출 초반이 지난 뒤 Space로 건너뛰기. 결산 화면에서 SIDES, ROSTER, DETAIL, 조건을 만족하면 AWARDS 확인|

**RESTART**는 직전 출발 선택을 다시 시도하고 **REMATCH**는 배치 선택을 다시 엽니다. NEXT MAP, MODES, SETTINGS, TITLE로 다른 경로를 고를 수 있습니다. 재시작도 출고 가능 여부를 다시 확인합니다.

## 15개 모드와 확인 범위

**자연전**은 승패를 주입하지 않고 시간이나 목표에 따라 끝난 시험입니다. **절차 시험**은 정해진 조건을 넣어 처리 결과를 본 것으로, 경기 균형이나 실제 승률을 뜻하지 않습니다. 아래에서 자연전 표시가 없는 시험은 모두 절차 시험입니다.

|모드|목표와 규칙|실행 번호 및 관찰|
|---|---|---|
|CONQUEST 영토전쟁|거점을 점령해 상대 티켓을 줄입니다. 중립화와 점령은 별개이며 경합 중에는 진행이 멈춥니다.|172natural 자연전 180초 두 판 패·승. 172naturalB 자연전 300초 패. 173bikeA·scoutC·armorF에서 재배치와 비용 확인|
|BREAKTHROUGH 돌파전|공격팀은 열린 구역을 차례대로 모두 점령합니다. 방어팀은 티켓·시간 소진까지 저지합니다.|170buzzer 마지막 구역 승리, 170match4 시간 종료. 장기 공방은 미확인|
|TOTAL WAR 전면전|티켓전에서 연결된 보급·차량 거점을 지켜 자원을 회복합니다.|172TotalWar 티켓 종료 확인. 장기 자원 균형 미확인|
|TEAM DEATHMATCH 팀 데스매치|팀 처치 승점을 모아 목표점에 먼저 도달합니다.|173level2 HARD, 5대5, 인지 지연 0.13초 및 목표점 종료 확인|
|FREE FOR ALL 개인전|모두가 적입니다. 개인 처치 승점으로 경쟁합니다.|173FreeForAll 9명 중 4명이 3초 안에 사망. 강제 종료는 성공했으나 초기 배치 간격 개선 필요|
|CAPTURE THE FLAG 깃발 탈취전|상대 깃발을 가져와 아군 깃발이 있는 본진에 반납합니다. 드롭된 아군 깃발을 회수하세요.|172CaptureTheFlag 운반·드롭·재획득·납품 1점. 170match2 연장 무승부|
|TERRITORY 땅따먹기|연결된 영역을 넓혀 목표 면적 비율을 유지합니다. 고립된 칸은 시간이 지나면 잃습니다.|173steps·stepOld에서 연결 차단·복구·만료 확인. 자연 점유 승리 미확인|
|TREASURE HUNT 보물찾기|보물을 확보해 본진에 전달하고 목표 승점을 채웁니다.|172TreasureHunt 드롭·재획득·납품 확인. 손·등 부착은 추가 검토|
|TAG 술래잡기|잡힌 도망자는 술래로 전환됩니다. 전원 전환 시 술래 승리, 시간까지 도망자가 남으면 도망자 승리입니다.|173tagDuty 질주 1.32배와 즉시 재사용 차단, 172Tag 시간 패배. 기술 키 표시 재검토|
|ESCORT 호송전|카트 주변에서 호송합니다. 양측이 함께 접근하면 정지하고 공격팀이 이탈하면 확보한 검문소까지 후퇴합니다. 최종 도착 시 공격 승리입니다.|173Escort·escortB 경합·후퇴와 3번 모퉁이 통과. 출발 직후 첫 지점 보너스 과다 지급 확인|
|SIEGE 공성전|구역을 돌파한 뒤 마지막 지점을 목표 시간 동안 지킵니다.|172Siege 시간 종료 확인. 마지막 점령을 자연 유지하는 전 과정 미확인|
|VEHICLE WARFARE 차량 대난투|상대 차량을 파괴해 목표 점수에 도달합니다. 수리·회수와 재출고를 활용합니다.|172motor 자연전 180초, NE 1 대 SW 0. 173armory 종료 시 차량 6대 기록|
|LAST STANDING 최후의 생존자|한정된 목숨으로 최후의 팀이나 개인이 될 때까지 생존합니다.|173lastTwo 연장전 동시 탈락 무승부. 개인전 전 조합 미확인|
|MULTI-FACTION WAR 다중 세력전|3~8팀이 독립적으로 거점과 티켓을 두고 싸웁니다. 소진된 진영은 탈락합니다.|172sides6 6개 진영 티켓 종료 확인. 8팀 장기전 미확인|
|SANDBOX 자유전투|기본 시간 제한 없이 장비와 상황을 시험합니다. F10에서 직접 종료할 수 있습니다.|171desk 3종 시점 전환, 170match5 수동 무승부|

점수전은 시간 종료 시 선두를 판정합니다. 동점·깃발 운반·거점 경합은 모드 규칙과 연장 옵션에 따라 연장할 수 있습니다. 공격 제한시간이 있는 모드에서는 공격이 이어지는지와 이탈 유예시간도 확인합니다. 결과가 확정되면 추가 피해와 점수 기록을 잠그고 지상에서 항공 시점으로 전환합니다.


## 개발자 패널

Sandbox 또는 실행 옵션 `--match-debug`에서 첫 출격 후 **F10**을 누릅니다. F10이나 Esc로 닫습니다. 일시정지나 결산 중에는 열 수 없습니다. **실제 경기 데이터를 바꾸므로** 별도 시험에서만 사용하세요.

- SIDE와 POST로 진영과 거점을 선택합니다. CLAIM, NEUTRAL, HALF는 소유권과 진행도를 바꿉니다. TICKET ±, EMPTY, PTS ±, PTS LIMIT, TIME ±, LAST SEC, OT는 승패 경계 시험에 씁니다.
- NPC ±와 ARMOR ±로 병력과 장비를 바꾸고 AI STOP으로 행동을 멈춥니다. SPAWNS, NPC PLANS, PATH는 배치와 경로 진단입니다. Sandbox에서는 ZONE으로 구역을 전환합니다.
- AERIAL → FREE CAM → GROUND 순으로 전환합니다. 자유 카메라에서는 WASD 이동, E 상승, Q 하강, 마우스 오른쪽을 누른 채 회전, Shift 가속입니다.
- WIN, LOSS, DRAW, END는 결과를 강제합니다. FILM과 OVERHEAD는 종료 화면을 검사합니다. ABORT는 경기 중단, RESTART는 다시 시작입니다.

## 검증 담당자용

Windows 플레이어에 다음 인수를 붙입니다. `<out>`은 실행마다 따로 만드는 빈 결과 폴더의 절대경로입니다. 결과는 해당 폴더의 `player.log`와 `Match-*.png`로 확인합니다.

```text
--index-review <out> --campaign 54 --match-review --mode Conquest --match-npcs 5 --match-seconds 12 --match-end tickets --match-lens -logFile <out>/player.log
--index-review <out> --campaign 54 --match-review --mode Conquest --match-npcs 18 --match-natural --match-watch --match-minutes 3 --match-no-images -logFile <out>/player.log
```

첫 번째 예시는 티켓을 강제로 조절합니다. 두 번째는 양팀 각 18명 관전이며 촬영을 끕니다. 자연전 두 판은 `--match-replay 1`, 다른 맵은 `--upper-block`, 반대 본진은 `--north-east`를 사용합니다. 장시간 관측은 `--match-minutes` 값을 5, 15, 30으로 바꿉니다. 자연전 실행에 종료 강제나 스테이지용 개입 옵션을 섞지 마세요.

|관찰할 기록|판정 범위|
|---|---|
|MATCH QA PASS, natural, MATCH INJECT, MATCH LOCK|지정 절차 통과, 개입 유무, 판정 후 추가 피해·점수 차단을 따로 읽습니다.|
|MATCH FRAME, MATCH LENS, Match-04-Film, Match-05-Board|거점이 화면 밖에 없는지, 렌즈 충돌과 카메라 전환, 마지막 지도와 집계값을 확인합니다. 물리 검사만으로 나뭇잎·구름 가림은 판정되지 않습니다.|
|MATCH ENTRY, MATCH CAPTURE, MATCH END COST, VALLEY HITCH|진입 지연, 이미지 저장, 종료 장부, 일반 프레임을 분리합니다. 저장 프레임과 다음 프레임은 같은 비용으로 합산하지 않습니다.|

172motor 자연전 180초는 10,306프레임, 평균 57.16FPS, 프레임 시간 P95 24.875ms, P99 37.875ms, 최대 374.012ms입니다. 마지막 값은 경기 179.9초의 한 구간입니다. 173scoutC에서는 지상 촬영 다음 프레임에 1,431ms가 관측됐습니다. 기종과 실행 조건이 달라 전체 성능 향상을 입증하지 않습니다. 173armorF·scoutBare는 디스크 백업과 겹쳐 비교 대상에서 제외했습니다. 174 계측은 업데이트 구간을 더 나눴으며 재시험 전입니다.

추가 점검 대상은 개인전의 초기 근접 사망, 호송 출발점 보너스, 운전석이 비었을 때 전황도 차량 누락, 건물·수관·구름의 화면 가림, 일부 복장과 장비의 접촉, HUD 겹침, 15분 이상 경기 및 연속 재시작입니다. 예컨대 173interior는 실내 조준경에서 후면과 항공으로 전환된 565개 렌즈 표본에서 물리 충돌이 없었지만 구름이 전황을 가렸습니다.

### 관련 파일

Unity 프로젝트의 `Assets/Valley/Runtime` 기준입니다.

- 규칙과 메뉴는 `ValleyMatchRules.cs`, `ValleyMatchMenu.cs`, `ValleyMatchDeveloper.cs`, 기본값은 `../Resources/ZulyMatchBalance.json`에 있습니다.
- 경기 진행과 승패는 `ValleyBattle.cs`, `ValleyBattlePosts.cs`, `ValleyBattleRoster.cs`, `ValleyBattleObjects.cs`, `ValleyBattleTerritory.cs`에서 처리합니다.
- NPC와 탑승장비는 `ValleyBattleTactics.cs`, `ValleyBattleFleet.cs`, `ValleyEncounters.cs`, `ValleyCycleVanguard.cs`를 확인합니다.
- 표시와 결산은 `ValleyBattleGUI.cs`, `ValleyBattleFilm.cs`, `ValleyBattleBoard.cs`입니다.
- 검증은 `ValleyMatchReview.cs`, `ValleyMatchNatural.cs`, `ValleyMatchLensReview.cs`, `ValleyEntryReview.cs`, `ValleyEntryTail.cs`에서 시작합니다.

