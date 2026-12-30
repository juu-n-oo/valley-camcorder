# ZULY 00 경기 가이드

이 안내는 179의 규칙과 조작을 기준으로 합니다. 170~179 Windows 실행 결과와 179 검증 이후의 180 개발 변경은 구분해 표시합니다. 시험 조건과 남은 확인 사항은 [경기 구현·검증 기록](MATCH_VERIFICATION.md)에 정리했습니다.

## 첫 경기

1. **MAIN MENU → CUSTOM BATTLE**에서 MAP, PLAYER SETUP, VEHICLE SETUP을 차례로 정합니다. NPC LEVEL은 OPTIONS에도 있습니다.
2. **MODE / RULES**의 왼쪽에서 모드를 선택하고 오른쪽 탭에서 조정합니다. FIELD는 인원과 제한 시간, RULES는 점령과 재배치, FLEET은 탑승장비, VIDEO는 종료 연출, CLOCK은 연장과 모드별 시간을 다룹니다. 비활성 항목은 현재 모드에 쓰이지 않습니다.
3. 기본 영토전쟁(Conquest)은 한 팀 16명입니다. TEAM BALANCE를 켠 2팀 경기는 플레이어 1명과 NPC 31명입니다. 끄면 진영별 NPC 수를 지정합니다. 개인전과 술래잡기에서는 **NPC TOTAL**로 전체 NPC 수를 2명씩 조절하며 플레이어는 별도입니다. 인원은 합계 NPC 40명 이내에서 제한됩니다.
4. **START BATTLE**에서 곰·토끼 병사 또는 강나진을 고르고 지도에서 본진을 선택합니다. 팀전은 본진에서 처음 출발합니다. 재배치할 때 확보한 거점과 허용된 장비만 선택할 수 있습니다. 팀의 잔여 대수, 해당 지점의 한도, 점수와 실제 출고 공간을 확인하세요.
5. 기본 시작 크레딧은 350입니다. 차량 대난투와 자유전투는 2,500으로 시작합니다. 자전거는 600입니다. 정찰차와 장갑차는 기본 요금 710과 820에 차체와 옵션 비용을 더합니다. 기본 설정에서 가장 저렴한 조합은 각각 800과 900입니다. 처치·점령·수송 등으로 얻는 개인 점수와 팀의 승점은 별개입니다.
6. 더 일찍 교전하려면 **FLEET → OPENING CREDIT** 아래에서 시작 자금을 고르세요. **STD**는 모드 기본값, **BIKE 600**은 자전거, **SCOUT 800**은 정찰차, **ARMOR 900**은 장갑차의 최저가에 맞춥니다. 좌우 화살표로 50점씩 조절할 수 있습니다.
7. 이 금액은 양 진영의 플레이어와 NPC 모두에게 적용됩니다. 기본 350에서 처치만으로 자전거를 사려면 세 번의 처치가 필요합니다. 첫 출격부터 양쪽이 자전거와 차량을 함께 쓰게 하려면 **ALLOW TRANSPORT**를 켜고 **MOTOR POOL**과 **BICYCLE POOL**을 모두 0보다 크게 정한 뒤 **ARMOR 900**을 선택하세요. 장비를 받으면 그 가격만큼 차감됩니다. 진영에 남은 대수, 지점별 허가, 선택한 옵션의 가격과 실제 공간에 따라 출고 여부가 정해집니다.
8. 모든 병사는 첫 출격 때 본진에서 시작합니다. 두 본진 사이가 약 833m인 화양은 첫 교전까지 긴 행군이 필요합니다. 짧은 경기에서는 아파트 단지를 선택하거나, 화양에서 시작 자금과 이동 장비 비율을 높여 보세요.

### 세부 규칙

- 땅따먹기(Territory)에서 **RULES**는 칸 크기, 목표 면적과 유지 시간을 정합니다. **CLOCK**에서 고립 후 중립화까지의 시간(ISOLATION), 점령·중립화 시간, 경합 시 재배치 및 빈 구역 회복 시간을 조절합니다.
- 팀 데스매치의 **TEAM PENALTIES**와 개인전의 **SELF PENALTY**는 FLEET에서 바꿉니다. **RULES → INFINITE AMMO**는 양쪽의 소모한 예비 탄약을 다시 채워 줍니다. 재장전에는 여전히 시간이 걸립니다.
- 깃발·보물 운반자의 무기와 탑승, 적 지도 노출은 RULES에서 고릅니다. **TRACK CARRIER**를 켜면 상대 지도에는 6초마다 1.3초씩 나타납니다. 아군 위치는 계속 표시됩니다.
- **환경미화상**은 떨어진 아군 깃발을 회수하거나, 떨어진 상대 깃발·보물을 주워 본진에 가져온 횟수가 가장 많은 참가자에게 수여합니다. 개인 기록의 DROPS RETURNED에 표시됩니다. 자동 복귀와 최초 획득은 제외하며 1회 이상 기록한 참가자가 있어야 합니다.
- 양 진영 경기의 실시간 지도는 내 편을 하늘색, 상대를 주황색으로 표시합니다. **!**는 경합, **X**는 잠금이나 보급 단절을 뜻합니다. 결산 화면에서는 진영별 고유색을 씁니다.

## 전방 거점 출고

점령 가능한 경기에서는 양쪽 모두 다음 거점을 확보해 재배치할 수 있습니다. 지도에서 거점 옆의 자전거나 차량 그림을 고른 뒤 차종과 비용을 확인하고 **BUY**를 누릅니다. 그림의 숫자는 해당 거점의 남은 대수와 최대 대수입니다. 선택 후 아래쪽 **TEAM**은 본진과 모든 전방 거점이 함께 쓰는 잔여 대수입니다.

|지도|거점|자전거|차량|
|---|---|---|---|
|화양|A, D|거점마다 2대|거점마다 정찰차 또는 장갑차 1대|
|상단·하단 블록|A, C, E, G|거점마다 2대|거점마다 정찰차 1대|
|상단·하단 블록|B|2대|정찰차 또는 장갑차 1대|
|상단·하단 블록|F|2대|장갑차 1대|
|상단·하단 블록|D|없음|없음|

### 거점에서 바로 탑승하기

1. 확보한 전방 거점에서 걸음을 멈추고 출발할 쪽을 바라봅니다. 보급이 가능하고 주위가 안전하면 화면에 장비와 가격이 표시됩니다.
2. **[** 또는 **]** 로 자전거(BIKE), 정찰차(SCOUT), 장갑차(ARMOR) 중 허용된 장비를 고릅니다. 현장에서는 기본형을 받습니다. 도색과 무장 등 세부 구성은 배치 화면에서 정합니다.
3. **P**를 0.8초 이상 누르면 현재 위치 옆에서 장비에 탑승합니다. 키를 놓거나, 시선을 크게 돌리거나, 이동·공격·장비 전환을 하면 신청이 취소됩니다. 거점을 나갔다 돌아올 때는 P를 다시 눌러야 합니다.
4. **LOW SCORE**는 잔액 부족, **UNAVAILABLE**은 재고나 출고 권한 부족입니다. **NO CLEAR BAY**가 보이면 주변이 트인 곳에서 다른 방향을 향해 다시 시도하세요. 출고 실패 시 비용이 들지 않습니다. 현장 출고 후 12초 동안은 추가 신청을 받지 않습니다.

양 진영 NPC도 출격 뒤 얻은 개인 점수로 장비를 삽니다. 다음 목표가 멀고 짧은 우회가 유리하면 영토전쟁·전면전의 보병이 최대 32m 안의 아군 보급 거점에 들릅니다. 최근 피격, 교전, 방어·구호 임무 중에는 우회하지 않습니다. 장비는 실제로 거점에 들어와 조건을 다시 확인한 뒤 받습니다. 첫 출격에서는 양쪽 선행조가 같은 거점을 노리며, 화양의 초기 장거리 점령조는 교전 전 불필요한 건물 수색을 미룹니다.

- 팀마다 자전거 5대와 차량 5대를 따로 관리합니다. 한 거점에서 장갑차와 정찰차는 차량 한도를 함께 사용합니다. 거점 주인이 바뀌어도 기존 장비는 처음 출고한 팀의 한도에 남습니다.
- 경합 중이거나 점령을 완전히 회복하지 못한 거점에서는 장비를 받을 수 없습니다. 보병의 경합 중 재배치를 허용해도 이 제한은 유지됩니다. 전면전은 본진까지 연결된 보급망과 잔여 자원도 확인합니다.
- 배치 중 다른 차량이나 쓰러진 나무가 길을 막으면 가까운 출구를 다시 찾습니다. 안전한 출구가 없으면 선택 화면에서 **LAUNCH AREA BLOCKED**가 표시됩니다. 장비가 실제로 출고될 때 비용을 냅니다.
- 자전거 선두는 확보하지 못한 거점으로 먼저 향합니다. 넓은 곳에서는 탄 채로 점령 구역을 돌며 사격하고, 왼손으로 요술봉을 던지거나 곤봉·검을 휘두릅니다. 실내나 급경사에서는 하차할 수 있습니다. 최고 속도는 직선 도로에서 발휘되며 급커브, 경사, 교차 통행 때는 감속합니다.

## 조작

|상황|기본 키|
|---|---|
|보행|WASD 이동, Shift 달리기, Ctrl 웅크리기, Z 엎드리기, Space 점프|
|무기|마우스 왼쪽 발사, 오른쪽 조준, R 장전, I 관찰, T 투척, B 근접 발차기|
|탑승|E 상호작용, F 하차, B 후방 확인. 자전거에서는 H 무기, Shift+W 가속, S 제동, 오른쪽 버튼 사이렌. 차량별 추가 조작은 좌측 패널 참조|
|거점에서 구매|[ 또는 ]로 장비 선택, P 길게 눌러 출고. 이동이나 방향 변경으로 취소|
|지도와 재배치|M 또는 N으로 전체 지도 열고 닫기. 사망 재생 중 Space로 선택 화면에 일찍 복귀하거나 재생 종료까지 대기. 재배치 대기시간은 별도|
|술래잡기|도망자는 걸어서 이동 중 왼쪽 버튼으로 질주, 오른쪽으로 펄스. 남은 횟수와 재사용 대기를 확인|
|종료|연출 초반이 지난 뒤 Space로 건너뛰기. 결산 화면에서 SIDES, ROSTER, DETAIL, 조건을 만족하면 AWARDS 확인|

**ENEMY HQ**는 적 본진 중심에서 50m 안으로 들어갔다는 경고입니다. **OUT OF BOUNDS**는 지도 경계를 넘었을 때 뜹니다. 남은 초가 0이 되기 전에 허용 구역으로 돌아오세요. 깃발 탈취·보물찾기·호위·술래잡기·다중 진영전과 개인전은 적 본진 제한이 없습니다.

**RESTART**는 직전 경기의 첫 출격 본진·역할·이동 수단과 차량 구성을 다시 시도합니다. **REMATCH**는 같은 규칙으로 배치 선택을 다시 엽니다. NEXT MAP, MODES, SETTINGS, TITLE로 다른 경로를 고를 수 있습니다. 재시작도 출고 가능 여부를 다시 확인합니다.

## 15개 모드와 확인 범위

**자연전**은 승패를 주입하지 않고 시간이나 목표에 따라 끝난 시험입니다. **절차 시험**은 정해진 조건을 넣어 처리 결과를 본 것으로, 경기 균형이나 실제 승률을 뜻하지 않습니다. 아래에서 자연전 표시가 없는 시험은 모두 절차 시험입니다.

|모드|목표와 규칙|실행 번호 및 관찰|
|---|---|---|
|CONQUEST 영토전쟁|거점을 점령해 상대 티켓을 줄입니다. 중립화한 뒤 점령합니다. 동수일 때 진행이 멈추고 우세한 쪽은 병력 차이에 따라 더 빨리 점령합니다.|176metric·metricU 자연전 120초, 화양 NE 승·블록 SW 승. 170tickets0 동시 소진 무승부. 전방 출고 결과는 아래 기록 참조|
|BREAKTHROUGH 돌파전|공격팀은 열린 구역을 차례대로 모두 점령합니다. 방어팀은 티켓·시간 소진까지 저지합니다.|176breakH에서 전선 2회 보너스와 최종 공격 승리. 170buzzer 마지막 점령과 시간 종료 동시 판정. 장기 공방은 미확인|
|TOTAL WAR 전면전|티켓전에서 연결된 보급·차량 거점을 지켜 자원을 회복합니다.|172TotalWar 티켓 종료 확인. 장기 자원 균형 미확인|
|TEAM DEATHMATCH 팀 데스매치|팀 처치 승점을 모아 목표점에 먼저 도달합니다.|173level2 HARD, 5대5, 인지 지연 0.13초 및 목표점 종료 확인|
|FREE FOR ALL 개인전|모두가 적입니다. 개인 처치 승점으로 경쟁합니다.|173FreeForAll 9명 중 4명이 3초 안에 사망. 목표점 종료 확인. 보완한 첫 배치 간격은 재시험 필요|
|CAPTURE THE FLAG 깃발 탈취전|상대 깃발을 가져와 아군 깃발이 있는 본진에 반납합니다. 드롭된 아군 깃발을 회수하세요.|172CaptureTheFlag 운반·드롭·재획득·납품 1점. 170match2 연장 무승부|
|TERRITORY 땅따먹기|연결된 영역을 넓혀 목표 면적 비율을 유지합니다. 고립된 칸은 시간이 지나면 잃습니다.|173steps·stepOld에서 연결 차단·복구·만료 확인. 178bland·landU에서 고립·복구·만료 재검사 통과. 자연 점유 승리는 확인 필요|
|TREASURE HUNT 보물찾기|보물을 본진에 가져오면 HUD에 표시된 승점을 얻습니다. 3점 이상 보물은 지도에 이중 사각형으로 표시됩니다.|172TreasureHunt 드롭·재획득·납품 확인. 손·등 부착은 추가 검토|
|TAG 술래잡기|잡힌 도망자는 술래로 전환됩니다. 전원 전환 시 술래 승리, 시간까지 도망자가 남으면 도망자 승리입니다.|173tagDuty 질주 1.32배와 즉시 재사용 차단, 172Tag 시간 패배. 178에서는 마지막으로 본 위치를 1.8초까지 기억하며, 전환과 동시에 피아 판정과 추적 명령을 새로 정함|
|ESCORT 호송전|카트 주변에서 호송합니다. 양측이 함께 접근하면 정지하고 공격팀이 이탈하면 확보한 검문소까지 후퇴합니다. 본진과 짧은 회전점에는 시간 보너스가 없습니다. 최종 도착 시 공격 승리입니다.|173Escort·escortB 경합·후퇴와 3번 모퉁이 통과. 출발 직후 보너스가 지급되던 문제를 176 소스에서 수정|
|SIEGE 공성전|구역을 돌파한 뒤 마지막 지점을 목표 시간 동안 지킵니다.|176siege·siegeU에서 화양 4단계와 블록 2단계 전진, 마지막 유지 각 250/250틱, 공격팀 승리. 자연 돌파 미확인|
|VEHICLE WARFARE 차량 대난투|상대 차량을 파괴해 목표 점수에 도달합니다. 수리·회수와 재출고를 활용합니다.|173motor 자연전 180초, NE 4 대 SW 2. 173armory 종료 시 차량 6대 기록|
|LAST STANDING 최후의 생존자|한정된 목숨으로 최후의 팀이나 개인이 될 때까지 생존합니다.|173lastTwo 연장전 동시 탈락 무승부. 개인전 전 조합 미확인|
|MULTI-FACTION WAR 다중 세력전|3~8팀이 독립적으로 거점과 티켓을 두고 싸웁니다. 소진된 진영은 탈락합니다.|172sides6 6개 진영 티켓 종료, 177retire 3개 진영 탈락자 6명 중 잔류 0명. 8팀 장기전 미확인|
|SANDBOX 자유전투|기본 시간 제한 없이 장비와 상황을 시험합니다. F10에서 직접 종료할 수 있습니다.|171desk 3종 시점 전환, 170match5 수동 무승부|

점수전은 시간 종료 시 선두를 판정합니다. 동점·깃발 운반·거점 경합은 모드 규칙과 연장 옵션에 따라 연장할 수 있습니다. 공격 제한시간이 있는 모드에서는 공격이 이어지는지와 이탈 유예시간도 확인합니다. 결과가 확정되면 추가 피해와 점수 기록을 잠그고 지상에서 항공 시점으로 전환합니다. 전적표의 **SCORE**는 팀원이 얻은 개인 점수의 합계입니다. 점수전의 **PTS**는 승패를 결정하는 승점입니다.


## 두 단지 지도와 층간 이동

두 진영 모두 첫 출격은 본진입니다. 거리의 A~G는 유지되며 모드에 따라 실내 목표가 추가됩니다. 기본 시작금은 350점, 자전거는 600점입니다. 자전거를 처음부터 살 수 있게 하려면 FLEET의 시작금을 600점 이상으로 올리세요. 양 진영에 같은 금액을 적용하며, 재고와 출발 공간이 확보돼야 출고됩니다.

|거점|건물과 층|점령 장소|
|---|---|---|
|H|317동 4층|서쪽 복도|
|I|318동 9층|상층 복도|
|J|301동 4층|계단실 앞 공용 홀|
|K|303동 9층|동쪽 공용 홀|
|L|801 상가 1층|상가 안쪽|
|M|900 지하 1층|지하주차장|

- **현재 층**은 실내 미니맵 아래에 표시됩니다. 계단 모양은 계단실로, 위아래 화살표가 나란한 표시는 승강기로 연결됩니다. 목표 옆의 위·아래 삼각형은 상대 높이입니다. 지하에서는 주차 차량의 위치도 확인할 수 있습니다.
- **M 또는 N**으로 전체 지도와 주변 지도를 전환합니다. 실내 미니맵에는 같은 건물과 층의 병사를 표시합니다. 전체 지도에도 다른 층 아군의 위치와 목표의 층을 표시합니다. 운반자가 숨겨진 동안에는 운반물로 적 위치를 추적할 수 없습니다.
- **점령**하려면 해당 층·구역에 들어가세요. 계단·승강기 안이나 지하 거점 바로 위 도로에서는 점령되지 않습니다. 재배치 지도에서 표지의 거점 ID 아래에 건물과 층이 표시됩니다. 선택 시 배치 버튼 위에서도 확인할 수 있습니다. 실내 거점에서는 차량을 출고하지 않습니다.
- **NPC**는 출입구까지 보행로를 따라가며 계단 동선과 승강기 예상 시간을 비교합니다. 승차할 수 없거나 대기가 길어지면 계단으로 돌아섭니다. 차와 자전거는 실내 진입 경로를 배정받지 않습니다.
- **모드별 설정**은 [MatchLevels.json](../unity/Assets/Valley/Resources/Block/MatchLevels.json)에 있습니다. `posts`의 `building`·`floor`·`node`는 건물 데이터의 실제 위치를 가리킵니다. `radiusEast`, `radiusSouth`, `height`는 m 단위의 반경과 상하 허용 높이입니다. `modes`의 `extra`는 추가 목표, `bays`는 출고 가능 거점, `closed`는 해당 모드의 실내 임무 대상에서 제외할 건물 번호입니다. `closed`만으로 문이나 벽이 생기지는 않습니다.

### 거점 파일과 출고 허가

[두 단지의 거점 규칙](../unity/Assets/Valley/Resources/Block/MatchLevels.json)은 [건물과 지면](../unity/Assets/Valley/Resources/Block/Plans.json), [거리 거점](../unity/Assets/Valley/Resources/Block/Posts.json)과 함께 읽습니다. 집 번호와 층수를 바꿀 때는 해당 위치에 실내 노드가 있고 입구에서 걸어서 갈 수 있는지 먼저 확인하세요.

|항목|의미와 단위|
|---|---|
|`buildings`|거리 지도를 만드는 `Plans.json`의 모든 동 번호를 한 번씩 등록합니다. 193판 단지는 아파트 301~323동, 상가 801·802, 지하 주차장 900입니다. 특정 모드에서 제외할 건물은 해당 모드의 `closed`에 넣습니다.|
|`street`, `posts`|거리와 실내 거점입니다. `id`는 지도에서 선택할 표지, `links`는 전면전의 보급 연결, `sector`는 돌파전·공성전의 구역 번호입니다. `redeploy`는 소유·연결 조건을 만족했을 때 재배치할 수 있는지 정합니다.|
|`depots.site`, `allow`, `teams`|출고 거점과 허용 조합입니다. 보병 1, 자전거 2, 놀이집 장갑차 4, 정찰차 8을 더합니다. 예를 들어 11은 보병·자전거·정찰차입니다. 진영은 첫 팀부터 1, 2, 4 순으로 더하며 255는 전체입니다. 지도의 기존 허가와 경기 규칙, 현재 소유 팀 조건도 적용됩니다.|
|`bikes`, `cars`, `chance`, `restockSeconds`|동시 출고 상한, 출고 기회 0~1, 재보급 대기 초입니다. 기회는 10초 동안 같은 지점의 메뉴와 실제 구매에 같은 값을 씁니다. 1은 항상 허용, 음수 대기시간은 경기의 차량 대기시간을 따릅니다.|
|`route`, `facing`, `exitMeters`|출발 경로 사용 여부, 진행 방향, 확보할 진출 거리(m)입니다. `lane`은 도로에 맞추고 `north`, `south`, `east`, `west`는 기준 방향을 한정합니다.|
|`floorTolerance`, `bikeWidth`, `carWidth`|각 바퀴의 바닥 높이 허용차와 출발 공간의 폭(m)입니다. 출발점 주변의 실제 벽·다른 장비·주차 차량 및 앞쪽 통로를 검사합니다.|

## 점수와 장비 기본값 변경

일반 플레이에서는 **CUSTOM BATTLE → MODE / RULES**에서 조정합니다. 프로젝트에서 기본값을 바꾸려면 [ZulyMatchBalance.json](../unity/Assets/Valley/Resources/ZulyMatchBalance.json)을 UTF-8로 열어 숫자만 바꿉니다. 소수점은 마침표를 쓰고 값에 따옴표나 단위를 붙이지 마세요. Unity가 자산을 다시 읽은 뒤 실행하거나 플레이어를 다시 빌드하면 반영됩니다. 이미 실행 중인 경기에는 적용되지 않습니다.

|키|기본값과 단위|적용 방법|
|---|---|---|
|`capturePoints`, `neutralPoints`, `defensePoints`|65, 40, 30점|점령·중립화·방어. 아군 깃발 회수도 방어 점수를 줍니다.|
|`killPoints`, `assistPoints`, `teamPenalty`|100, 40, 50점|처치·도움·감점입니다. 감점은 양수로 입력합니다.|
|`supplyPoints`, `medicalPoints`, `repairPoints`|20, 10, 30점|아군 보급, 아군 누적 회복 20HP, 수리·복구에 대한 보상입니다.|
|`transportPoints`, `objectivePoints`, `vehiclePoints`|25, 150, 50점|아군 수송 구간 보상, 특수 임무, 탑승장비 파괴의 기본 점수입니다. 보물 반납과 장비 파괴는 각각 대상 가치만큼 곱합니다.|
|`bikeWreckValue`, `scoutWreckValue`, `wheelWreckValue`, `amphibiousWreckValue`, `trackWreckValue`|1, 2, 3, 4, 5배|자전거·정찰차·차륜 장갑차·수륙 장갑차·궤도 장갑차 순입니다. 1~100의 정수입니다. 차량 대난투의 팀 승점도 이 값입니다. 총력전 보급 자원 손실은 원래 차종으로 계산합니다.|
|`driverCreditSeconds`, `damageCreditSeconds`|15초, 5초|최근 적의 탑승 운용과 공격자의 마지막 타격이 각각 이 시간 이내여야 파괴 보상을 줍니다. 각 1~300초입니다.|
|`transportMeters`|125m|아군 동승자를 태운 운전자의 누적 이동 거리입니다. 구간을 넘을 때마다 수송 점수를 한 번 받습니다. 1~10,000m입니다.|
|`defenseCooldown`, `serviceCooldown`|20초, 18초|같은 병사의 방어 재보상과 수리·복구 재보상 최소 간격입니다. 각각 1~600초입니다.|
|`startingCredit`, `vehicleCredit`|350, 2,500점|일반 모드와 차량 대난투·자유전투의 개인 시작금입니다. FLEET에서 STD를 골라야 이 기본값을 사용합니다.|
|`cyclePrice`, `scoutPrice`, `armorPrice`|600, 710, 820점|자전거 정가와 정찰차·장갑차 기본 요금입니다. 각 1~10,000점입니다.|
|`scoutTrim`, `scoutBurner`, `hullTrim`|30, 70, 35점|정찰차 사양 번호와 장갑차 차체 번호에 각각 사양·차체 단가를 곱합니다. 정찰차 화염 장치는 별도입니다.|
|`cannonUpgrade`, `rocketUpgrade`, `burnerUpgrade`, `trackUpgrade`|130, 105, 45, 140점|장갑차의 대포·로켓·화염 장치 중 한 가지와 선택한 궤도 비용입니다.|
|`bleedMax`|초당 3티켓|전체 활성 거점 중 양 팀 점유 수의 차이에 해당하는 비율을 곱합니다. 0~99입니다. 동수이면 거점에 의한 차감은 멈춥니다.|
|`grace`, `overtimeLimit`, `restoreAfter`|6초, 120초, 0초|공격 이탈 유예 0~60초, 연장 상한 5~900초, 거점 유휴 복구 대기 0~300초입니다.|
|`sectorSeconds`, `isolatedSeconds`|180초, 45초|구역 돌파 추가 시간 0~1,800초와 땅따먹기 고립 허용 시간 5~300초입니다. 구역 추가 시간은 정수입니다.|
|`flagReturn`, `carrierSpeed`|30초, 0.83배|떨어진 물품의 자동 복귀는 5~180초, 운반 이동 속도는 일반 속도의 0.35~1.25배입니다.|

별도 범위를 적지 않은 점수와 비용은 0~10,000의 정수입니다. 값이 빠졌거나 형식·범위가 틀리거나 같은 키가 두 번 있으면 그 항목만 기본값을 사용합니다. 파일이 없거나 문법이 깨져 전체를 읽을 수 없으면 표의 기본값을 사용합니다. 게임 메뉴에서 따로 지정한 시작금, 시간과 운반 설정은 유지됩니다. **DEFAULTS**으로 모드 기본값을 다시 불러올 수 있습니다.

예를 들어 `transportMeters`를 100, `transportPoints`를 25로 설정한 뒤 아군 동승자를 태우고 240m를 달리면 수송 점수는 50점입니다. 다음 수송 보상까지 60m가 남습니다.


## 개발자 패널

Sandbox 또는 실행 옵션 `--match-debug`에서 첫 출격 후 **F10**을 누릅니다. F10이나 Esc로 닫습니다. 일시정지와 종료 영상 재생 중에는 열 수 없습니다. 진행 중인 경기의 패널은 **실제 경기 데이터를 바꾸므로** 별도 시험에서 사용하세요.

- SIDE와 POST로 진영과 거점을 선택합니다. CLAIM, NEUTRAL, HALF는 소유권과 진행도를 바꿉니다. TICKET ±, EMPTY, PTS ±, PTS LIMIT으로 승패 조건을 시험합니다.
- TIME +는 30초를 더합니다. 제한이 없는 경기에서 누르면 30초 카운트다운을 시작합니다. TIME -는 남은 시간에서 30초를 빼고 LAST SEC는 1초를 남깁니다. CLOCK OFF는 제한을 해제합니다. OT는 연장 판정을 시작합니다. 연장 중에도 시간 설정으로 복귀할 수 있습니다.
- NPC ±는 선택한 진영의 병력을 한 명씩 바꿉니다. NPC 숫자는 생존 인원과 해당 진영의 전체 NPC 수입니다. 제거한 인원은 점수와 잔액을 유지하며 같은 진영으로 복귀할 수 있습니다. 개인전에서는 새 진영을 추가할 수 없습니다. AI STOP으로 행동을 멈춥니다.
- ARMOR +는 플레이어 측 본진에 빈 시험 장갑차를 배치합니다. 재고 한 칸을 사용하며 잔액은 유지합니다. ARMOR -는 빈 시험 차량만 철거하고 재고 한 칸을 돌려줍니다. 사람이 탔거나 탑승 중이라면 먼저 내려야 합니다. 일반 출고 차량은 이 버튼으로 철거할 수 없습니다.
- SPAWNS에서 선택한 진영의 거점 상태와 점령 경계를 확인합니다. 하늘색 점은 근처 적의 시야를 피하는 배치 후보, 노란 점은 적에게 보이는 예비 후보입니다. 숫자는 두 종류의 후보 수입니다. CLOSED는 배치 불가, BLOCKED는 허가는 있으나 비어 있는 안전 지점이 없다는 뜻입니다.
- NPC PLANS는 번호와 임무, 해당하는 거점·목표물, 다음 이동 지점까지 거리를 표시합니다. PATH는 종료 카메라의 경로를 그립니다. HIDE PANEL을 누르면 전장이 넓게 보이고 SHOW PANEL로 돌아옵니다. Sandbox에서는 ZONE으로 거점을 켜고 끕니다. SPEED로 경기 속도를 0.25배에서 2배까지 바꿉니다.
- AERIAL → FREE CAM → GROUND 순으로 전환합니다. 자유 카메라에서는 WASD 이동, E 상승, Q 하강, 마우스 오른쪽을 누른 채 회전, Shift 가속입니다.
- 도보 상태에서 FILM은 종료 시점의 상승 경로를 미리 보여 준 뒤 플레이어 시점으로 돌아옵니다. OVERHEAD는 마지막 항공 시점을 유지합니다. 같은 버튼이나 GROUND를 누르면 미리 보기를 닫습니다. 이때 경기 시간과 NPC 행동은 계속되며 결과는 확정하지 않습니다.
- WIN, LOSS, DRAW, END는 결과를 강제합니다. ABORT는 경기 중단입니다. RESTART는 첫 출격 진영과 역할, 장비로 다시 출발을 시도합니다.
- 결과표에서 F10을 누르면 **FINAL SNAPSHOT**에 확정된 승패, 점수, 남은 병력과 장비, 마지막 티켓 변동과 카메라 좌표가 표시됩니다. 읽기 전용이며 F10, Esc 또는 BACK TO REPORT로 결과표에 돌아옵니다.

## 검증 담당자용

Windows 플레이어에 다음 인수를 붙입니다. `<out>`은 실행마다 따로 만드는 빈 결과 폴더의 절대경로입니다. 결과는 해당 폴더의 `player.log`와 `Match-*.png`로 확인합니다.

```text
--index-review <out> --campaign 54 --match-review --mode Conquest --match-npcs 5 --match-seconds 12 --match-end tickets --match-lens -logFile <out>/player.log
--index-review <out> --campaign 54 --match-review --mode Conquest --match-npcs 18 --match-natural --match-watch --match-minutes 3 --match-no-images -logFile <out>/player.log
```

첫 번째 예시는 티켓을 강제로 조절합니다. 두 번째는 양팀 각 18명 관전이며 촬영을 끕니다. 자연전 두 판은 `--match-replay 1`, 다른 맵은 `--upper-block`, 반대 본진은 `--north-east`를 사용합니다. 장시간 관측은 `--match-minutes` 값을 5, 15, 30으로 바꿉니다. 자연전에서는 `--match-seconds`를 생략합니다. 본경기와 연장전, 구역별 추가 시간을 포함한 관찰 한도가 자동으로 정해집니다. 종료 강제나 시험용 배치 개입 옵션을 섞지 마세요.

### 출고·선두·호송 검사

아래 각 행은 공통 인수 `--index-review <out> --campaign 54 --match-review -logFile <out>/player.log`에 한 줄씩 붙여 실행합니다. `--match-no-images`를 추가하면 출고 버튼의 지도 투영과 선택 범위를 계산합니다. 이 경우 실제로 그려진 화면은 확인하지 않습니다. 창을 숨긴 상태에서 모든 이미지가 똑같거나 `MATCH BAYS entries=0`이 나오면 렌더링 여부부터 점검합니다.

|추가 인수|확인할 결과|
|---|---|
|`--mode Conquest --match-npcs 2 --match-seconds 1 --match-depot-audit --match-shop --match-site A --match-depot bike --match-end tickets`|화양 A에서 점령, 양쪽 현지·팀 한도 소진, 보급 단절, 1점 부족 거절과 정가 구매, 출고로 중복 예약 방지, 주인 변경을 검사합니다. 반대쪽은 `--north-east`를 붙이고 D와 `car`로 바꿉니다.|
|`--upper-block --mode Conquest --match-npcs 2 --match-seconds 1 --match-depot-audit --match-shop --match-site A --match-depot scout --match-end tickets`|상단·하단 블록 A의 정찰차를 확인합니다. 반대쪽은 `--north-east`를 붙이고 E로 바꿉니다.|
|`--mode Conquest --match-npcs 3 --match-seconds 3 --match-site A --match-field-order bike --match-end tickets`|화양 A에서 도보로 출발한 플레이어가 자전거를 현장 구매합니다. `--north-east`를 붙이고 D와 `car`로 바꾸면 반대 본진의 장갑차를 확인합니다. `--match-field-npc`를 추가하면 아군 NPC가 구매합니다.|
|`--upper-block --mode Conquest --match-npcs 3 --match-seconds 3 --match-site E --north-east --match-field-order scout --match-field-npc --match-end tickets`|블록 E에서 NPC의 정찰차 현장 구매를 확인합니다. 반대쪽은 A로 바꾸고 `--north-east`를 뺍니다. 현장 구매 시험은 재배치용 `--match-depot`과 따로 실행합니다.|
|`--mode Conquest --match-npcs 16 --match-minutes 2 --match-natural --match-watch --match-no-images`|기본 350으로 양 진영의 첫 교전, 구매 가능 잔액 도달과 첫 출고를 추적합니다. 각 맵에서 같은 인원과 시간을 사용합니다.|
|`--mode Conquest --match-npcs 16 --match-minutes 2 --match-natural --match-watch --match-vanguard --match-funds 900 --match-patrol --match-no-images`|900점으로 양쪽의 탑승과 선착, 주행 중 공격과 전복을 확인합니다. 같은 명령에 `--upper-block`을 추가해 아파트 단지에서 비교합니다.|
|`--upper-block --mode Conquest --match-npcs 5 --match-seconds 1 --match-sight --match-end tickets`|실제 수관의 가림, 벽 뒤 인식 중단과 재인식 지연을 `MATCH CANOPY`, `MATCH SIGHT`로 확인합니다.|
|`--mode Conquest --match-npcs 5 --match-seconds 1 --match-pass-drill --match-end tickets`|네 명의 선두가 주행 중 사격, 투척, 곤봉, 검을 차례로 시도합니다. `MATCH PASS`에서 요술봉과 왼손의 거리, 핸들과 오른손의 거리, 근접 타격과 탑승 유지를 확인합니다.|
|`--mode Conquest --match-npcs 12 --match-natural --match-watch --match-minutes 2 --match-vanguard --match-funds 2500 --match-bicycle-pct 40 --match-no-images`|고액 시작 조건의 관전입니다. `MATCH ARRIVAL`, `MATCH VANGUARD`에서 진영별 선착 시점, 선회, 공격별 횟수와 관측 최고 속도를 읽습니다.|
|`--mode Breakthrough --match-npcs 2 --match-seconds 1 --match-end sector`|모든 구역에서 점령과 경합을 주입합니다. 실제 판정으로 전선 이동, 잠금, 티켓·시간 보너스와 최종 승리를 확인합니다. `Siege`로 바꿔 실행하면 경합 시 최종 유지 시간 초기화와 그 후의 연속 점령 시간도 확인합니다.|
|`--mode Escort --match-npcs 3 --match-seconds 1 --match-token --match-corner 3 --match-end clock`|검문소의 점수·시간 보너스와 회전 구간 후퇴를 `MATCH CART BONUS`, `MATCH TOKEN`으로 확인합니다.|
|`--mode Conquest --match-npcs 2 --match-seconds 1 --match-board-flow --match-replay 2 --loadout-check remember --match-end tickets`|전적표의 재시작과 재경기에서 장비 유지, 점수와 인원 초기화를 검사합니다.|

호송전의 MATCH CART PLAN은 양측 근접조와 앞쪽 엄호 인원을 확인합니다. 깃발·보물전의 MATCH CARGO PLAN은 호위 인원과 후방 경계 인원을, MATCH SIGNAL은 적 운반자 위치 보고가 중단된 동안 마지막 공개 좌표만 유지하는지 확인합니다. 자연전에서는 MATCH CART DUTY와 MATCH CARGO DUTY가 1초 간격으로 실제 위치와 맡은 임무를 집계합니다.

|추가 판정 검사|확인할 결과|
|---|---|
|`--mode Conquest --match-npcs 5 --match-seconds 1 --match-aid --match-end tickets`|MATCH KITS에서 진영별 가방 배치를 봅니다. 약 6m 떨어진 아군의 체력을 42로 설정한 뒤 MATCH AID에서 보유자의 접근, 구급 가방 배치, 치료와 점수·크레딧 지급을 확인합니다.|
|`--mode Sandbox --match-npcs 2 --match-funds 350 --match-desk --match-controls --match-seconds 2 --match-end draw --match-lens`|MATCH DESK와 MATCH PREVIEW로 시점 3종과 종료 미리 보기 후 복귀를 확인합니다. MATCH DESK ARMOR와 MATCH CONTROLS에서 시험 장갑차 재고 복구, 탑승 중 철거 거부, NPC 복귀와 증원을 확인합니다. MATCH DESK PADS로 후보와 실제 위치 일치, MATCH DESK CLOCK으로 시간 설정, MATCH SNAPSHOT과 Match-05-Snapshot으로 결과 고정과 열람을 검사합니다. 실제 무승부와 종료 경로는 MATCH LENS, MATCH QA로 봅니다.|
|`--north-east --mode Tag --match-npcs 3 --match-seconds 5 --match-tag --match-tag-turn --match-end clock`|MATCH TAG TURN에서 펄스, 실제로 본 지점의 추적, NPC와 플레이어의 술래 전환, 중복 점수 방지를 검사합니다. `--match-board-flow --match-replay 1`을 더하면 술래가 된 뒤 RESTART해도 원래 도망자 진영에서 출발하는지 MATCH RESET으로 봅니다.|
|`--mode Conquest --match-npcs 4 --match-seconds 1 --match-occupy --match-rate --match-end tickets`|24와 72fps 설정에서 실제 관측한 프레임 수와 시뮬레이션 틱을 각각 읽습니다. MATCH RATE 3회와 MATCH OCCUPY의 점령·동수 정지·중립화·재점령을 확인합니다.|
|`--mode Territory --match-npcs 4 --match-seconds 6 --match-land --match-end clock`|MATCH LAND ORDERS의 접근 가능한 전선 수와 분산, MATCH LAND의 차단·복구·유지·만료를 확인합니다.|
|`--mode MultiFaction --match-npcs 3 --match-team3 --match-seconds 3 --match-end tickets`|세 번째 진영으로 출발해 MATCH RETIRE의 탈락자가 1명 이상, ghosts=0, spans=True인지 봅니다. 종료 방식을 `depletion`으로 바꾸면 모든 진영이 동시 탈락합니다.|
|`--north-east --mode CaptureTheFlag --match-npcs 4 --match-seconds 3 --match-token --match-end clock`|MATCH TRACK의 상대 진영 위치 보고 26/120틱과 MATCH TOKEN에서 운반·드롭·회수·반납과 returned=1, MATCH RETURNS에서 실제 회수 기록과 수상 결과를 확인합니다.|

평지의 공용 구동계만 별도로 시험하려면 위 공통 인수 없이 `--valley-bicycle-slopes <out> --open-pace -logFile <out>/player.log`를 사용합니다. ROAD HULL 16종과 ROAD CYCLE의 일반·가속 주행, ROAD VERDICT를 읽습니다. 실제 도로에서 NPC가 달성하는 속도는 교차 통행과 제동거리, 회전과 경사에 영향을 받습니다.

### 두 단지 층간 검사

공통 옵션에 `--upper-block --mode Conquest --match-npcs 4 --match-funds 350 --match-minutes 10 --match-seconds 2 --match-lens`를 붙입니다. 아래 줄은 별도 경기로 확인합니다. 인수를 주지 않은 일반 경기의 시작점이나 승패에는 영향을 주지 않습니다.

|추가 인수|기록과 판정|
|---|---|
|`--match-levels ramp`|건물 목록과 현관 경로를 모두 대조하고, 두 차량 경사로의 가장자리에서 각각 지상과 주차장 쪽으로 걸어 나갑니다. 193판에서 `MATCH LEVEL SUMMARY`의 `registry=True`, `listed=26`, `doors=26`과 `MATCH RAMP SUMMARY`의 `lanes=2`, `attempts=4`, `success=4`가 목표입니다.|
|`--match-level-trip 306:2 --match-floor-stairs --match-floor-return`|306동 현관에서 2층까지 걸어간 뒤 지상으로 복귀합니다. 출발점과 경유지는 동 번호로 조회합니다.|
|`--match-levels --match-level-trip H --match-floor-stairs --match-floor-return --match-floor-capture --match-level-end H`|각 주소의 지지면과 계단, 승강장, 인접 층 배제, 실내 거점 재배치 후보를 점검합니다. 병사가 현관에서 H까지 계단으로 올라가 점령한 뒤 지상으로 돌아옵니다.|
|`--match-level-trip K --match-floor-lift --match-floor-return --match-level-end K:ride`|승강기 호출·승차·하차 횟수와 왕복 이동을 확인합니다. 이동 중인 승강기 안에서 종료 연출을 점검합니다.|
|`--match-level-trip M --match-floor-stairs --match-level-end M`|주차장 지하 접근, 지상과 높이 구분, 지하 종료 촬영을 확인합니다.|
|`--match-level-trip 801:2 --match-floor-stairs --match-level-end L:top`|활성 거점이 없는 상가 2층에 도달하는지 검사합니다.|

`--match-level-trip`은 검사용 병사 한 명을 입구에 배치한 후 실제 보행과 승강기 이동을 측정합니다. `--match-level-end`는 연출 직전 검사용 플레이어의 시작 위치를 지정합니다. `H:stairs`, `I:lift`, `301:top`도 가능합니다. 이 검사들은 자연전과 분리하세요. `MATCH LEVEL SUMMARY`, `TRIP`, `END`, `MATCH LENS`와 마지막 `MATCH QA`를 함께 확인합니다.

### 승패·전술 기록 검사

아래 표도 앞의 공통 `--index-review`와 `--match-review` 인수를 사용합니다. 검사 출력 폴더는 새로 만드세요. 전술 기록은 같은 라운드 파일을 덮어쓰지 않습니다.

|실행 옵션|확인할 항목|
|---|---|
|`--mode Conquest --match-npcs 4 --match-seconds 3 --match-end tickets --match-ledger --match-balance --match-timeline --match-no-images`|별도 시험 팀의 점유 시간·동점·증감·소진·장기 계산을 `MATCH LEDGER`에서 봅니다. 설정 파일의 정상값과 잘못된 값 복구, 메뉴와 실제 구매 가격 일치는 `MATCH BALANCE`에서 봅니다. 이 판의 종료 조건은 시험으로 지정됩니다.|
|`--mode Conquest --match-npcs 16 --match-minutes 20 --match-tickets 240 --match-funds 350 --match-natural --match-watch --match-timeline --match-vanguard --match-no-images`|기본 규칙의 32명 관전입니다. 성능 비교에 쓴 2분·2,800티켓 경기와 구별합니다. 같은 시드와 양측 시작금으로 `--upper-block` 유무만 바꿔 봅니다. `--match-replay 2 --match-seed-step 97`을 추가하면 시드를 달리해 세 판을 기록합니다.|
|`--mode Conquest --match-npcs 16 --match-minutes 3 --match-natural --match-watch --match-timeline --match-moments`|목표 기여, 첫 적중, 첫 처치가 관측되면 해당 병사를 따라 관전 장면을 저장합니다. `MATCH MOMENT`에서 발생·관측 틱과 카메라 대상이 일치했는지 확인합니다. 종료와 동시에 일어난 사건은 장면이 남지 않을 수 있습니다. 이미지 저장 시간은 프레임 비교에서 제외하세요.|

`--match-timeline`은 15개 모드의 절차 검사에 사용할 수 있고, 관전 가능한 모드에서는 자연전에도 사용할 수 있습니다. 관전 전용 자연전은 개인전과 술래잡기에서 사용할 수 없습니다. 기본 제한 시간이 없는 자유전투는 절차 검사로 확인합니다. 자연전에서 `--match-end`로 승패를 지정하지 마세요.

- `Tactics-0.log`부터 재경기 순으로 저장됩니다. `MATCH TACTIC INPUT`의 `natural`, `watch`와 `cadence`를 먼저 확인합니다. 한 틱은 0.1초입니다. 2~8팀은 5초, 개인전 등 더 많은 팀이 있으면 팀 8개 단위로 간격을 5초씩 늘립니다.
- `FRAME`은 그 시점의 팀 점수·티켓·생존·발사·보급·탑승·임무 분포입니다. `duties`는 `roleOrder` 순이며 살아 있는 NPC만 집계합니다. `enemyM`은 가장 가까운 상대까지의 물리적 거리입니다. 벽이나 수풀을 뚫고 볼 수 있다는 의미는 없습니다. `frontM`은 첫 공통 목표를 지시받은 인원의 최단 거리입니다. 해당 인원이 없으면 -1입니다.
- `ROUTE`는 첫 배치 때 본진과 목표의 직선거리(m), 보행과 운전 비용, 5초 시점의 인원, 최초 진입과 소유 틱을 기록합니다. 실내는 `roadCost=-1`입니다. 보행 비용은 통행·지형 가중치에 층간 예상 시간을 보행 거리로 바꾼 값을 합칩니다. `FINAL`의 `flights`는 계단 이동 층수이며 `liftCalls`, `boarded`, `leftLift`는 호출·승차·하차 횟수입니다.
- `--match-classic-orders`는 첫 출격 시 양 진영의 소수 선행조 지시를 끄고, `--match-ground-only`는 두 단지의 추가 실내 거점을 끕니다. 같은 `--campaign` 시드와 인원으로 하나씩 적용해 비교합니다.
- `SITE`는 거점 소유권 변경, `CARGO`는 운반자 변경, `TAG`는 술래 전환, `CUT`은 관전 대상 변경입니다. `FINAL`은 실제 참가자의 마지막 전적입니다. `END complete=True`와 `MATCH TIMELINE`의 행 수를 대조합니다. 온전한 시계열이 있어도 해당 경기의 승패·카메라 검사는 `MATCH QA`에서 별도로 확인합니다.
- 거점 차감은 각 0.1초에 열세인 거점 수를 정수로 합산합니다. 5거점에서 1개 차이가 10초 이어지면 기본 감소율에서 6장입니다. 첫 배치는 무료이며 일반 재배치는 사망 뒤 실제로 배치될 때 1장입니다. 지점 수나 감소율이 바뀌면 그 전까지의 차감을 먼저 정산합니다.


### 기록 읽기

|관찰할 기록|판정 범위|
|---|---|
|MATCH QA PASS, natural, MATCH INJECT, MATCH LOCK|지정 절차 통과, 개입 유무, 판정 후 추가 피해·점수 차단을 따로 읽습니다.|
|MATCH FIELD POLICY, CANCEL, SALE|소유권·점령 상태·보급·금액·모드·출구 제약, 플레이어 입력 취소, 재배치나 중복 결제 없이 탑승했는지 확인합니다. NPC 구매 직후 MATCH FIELD CAMERA에서 `framed=True`이면 Match-03-FieldRide에 실제 구매 차량이 보입니다.|
|MATCH STREETS|아파트 단지의 기본 경로 연결은 connected, 시설물 파괴로 열린 길을 NPC가 실제로 선택한 횟수와 검사 횟수는 opened로 봅니다. `0/0`은 파괴 지점을 향하는 경로를 검사하지 않았다는 뜻입니다. `python -B tools/unity/upper_lanes.py --check`는 경로 파일을 바꾸지 않고 지도 연결만 검사합니다.|
|MATCH CONTACTS, MATCH FUNDS|진영별 첫 발사·적중·처치 시각과 구매 가능한 점수에 도달한 NPC, 실제 구매자와 현장 출고 수를 비교합니다. 시각 -1은 해당 사건이 없었다는 뜻입니다. at80m과 at25m은 첫 공통 목표로부터 80m·25m 이내의 첫 표본, arrived는 실제 거점 진입 표본입니다. detoursToBay는 보급소 방문 시도, aliveBuy는 재배치 없이 구매한 횟수입니다.|
|MATCH START LINE, MATCH RIDE DEPOT, MATCH RIDE ROLE|경기 시작 전 이동 거리와 고정 상태, 출발·후진·주차·강제 하차 여부를 봅니다. 역할은 0 사격, 1 요술봉, 2 곤봉, 3 검입니다. 자세 표본과 공격 횟수는 별개입니다.|
|MATCH RIDE BALANCE|regained는 기울임에서 회복, rolled는 전복, stoppedTilt는 기운 채 정지, water는 수몰, otherForced는 피격 등을 포함한 기타 강제 하차입니다. 경로 문제로 멈춘 횟수는 MATCH RIDE DEPOT의 stalled와 함께 봅니다.|
|MATCH AGENT|가장 오래 걸린 NPC 갱신 중 step은 보급·시야·경로 같은 이동 판단의 세부 구간, stepMs는 그중 가장 오래 걸린 시간입니다. 작동시키려면 자연전에 `--match-patrol`을 추가합니다.|
|MATCH SEATED, MATCH HALT|문으로 걷는 중인 인원을 제외해 착석 후 위치 차이를 확인합니다. 종료 후에는 자동 후진 시간, 추가 파손 차단, 정찰차 등 정지와 좌석 오차를 확인합니다. mounted·cars가 0이면 해당 유형의 탑승 검사는 별도로 실행해야 합니다.|
|MATCH FRAME, MATCH LENS, Match-04-Film, Match-05-Board|거점이 화면 밖에 없는지, 렌즈 충돌과 카메라 전환, 마지막 지도와 집계값을 확인합니다. 물리 검사만으로 나뭇잎·구름 가림은 판정되지 않습니다.|
|MATCH ENTRY, MATCH CAPTURE, MATCH END COST, VALLEY HITCH|진입 지연, 이미지 저장, 종료 장부, 일반 프레임을 분리합니다. 저장 프레임과 다음 프레임은 같은 비용으로 합산하지 않습니다.|

172motor 자연전 180초는 10,306프레임, 평균 57.16FPS, 프레임 시간 P95 24.875ms, P99 37.875ms, 최대 374.012ms입니다. 마지막 값은 경기 179.9초의 한 구간입니다. 173scoutC에서는 지상 촬영 다음 프레임에 1,431ms가 관측됐습니다. 기종과 실행 조건이 달라 전체 성능 향상을 입증하지 않습니다. 173armorF·scoutBare는 디스크 백업과 겹쳐 비교 대상에서 제외했습니다. 174 계측은 업데이트 구간을 더 나눴으며 재시험 전입니다.

### 191~194판 보병 정체와 사격 검사

자연전에 `--match-idle`을 더하면 경기 종료 후 팀별 기록이 남습니다. 아래 예시는 화양의 양 진영에 16명씩 배치합니다. 아파트 단지는 `--upper-block`을 덧붙입니다. 기본 자금으로 보병 행동을 비교한 다음, 별도 경기에서 `--match-funds 2500`을 지정하면 차량 조우 기회가 늘어납니다. 실제 첫 출격 자금과 차량 수는 해당 경기의 설정·구매 기록에서 확인하세요.

```text
--index-review <out> --campaign 54 --match-review --mode Conquest --match-npcs 16 --match-natural --match-watch --match-minutes 5 --match-timeline --match-idle --match-no-images -logFile <out>/player.log
```

- **MATCH IDLE**은 살아 있는 보병이 지상에서 보낸 시간을 모두 합산합니다. `footSec`은 사람·초 단위입니다. 한 병사가 발사나 투척 없이 반경 0.65m 안에 연속 4초를 넘겨 머무르면 초과분만 `idleSec`에 쌓입니다. `idlePct`는 이를 `footSec`으로 나눈 백분율입니다. 점령지 도착 대기·초소 경계·정상 재장전·발사 대기·승강기 탑승을 구별합니다. 191판은 승강장 문 대기를 정체로 셀 수 있고 계단 구간을 제외합니다. 192판은 문 대기와 탑승을 `liftSec`으로 분리해 `serviceSec`에 포함하며, 계단에서 진행하지 못한 시간도 검사합니다.
- `stalledAimSec`은 정체 중 공격 자세였던 시간, `stalledLowSec`은 그와 겹칠 수 있는 저자세 정체 시간입니다. `proneSec`은 그중 엎드림만 집계합니다. `routeSec`은 공격 자세가 아닌 정체 시간입니다. `worst`는 가장 긴 연속 구간 전체 길이입니다. `id`, `pos`, `goal`, `phase`, `stop`으로 해당 병사와 위치·목표·행동·사격 거절 이유를 찾습니다.
- **MATCH FIRELANE**은 사격 조건을 검사한 횟수입니다. `recognise`는 표적 식별 대기, `cone`은 사각, `smoke`와 `canopy`는 연막과 수목, `line`은 발사점에서 표적까지의 차폐입니다. `muzzle`은 총을 내미는 구간의 별도 검사입니다. 한 병사가 여러 프레임에 걸쳐 대기할 수 있으므로 거절 횟수만으로 정지율을 추산할 수 없습니다. `rises`, `shifts`, `resume`은 각각 일어서기, 옆길 선택, 임무 복귀 시도입니다. `shotAfter`는 이 행동 후 4~5초 내 실제 발사·투척이 이어진 사례입니다.
- **MATCH MARKSMAN**은 192판부터 50m 이상 저격을 집계합니다. `aim50_85`, `aim85_115`, `aim115plus`는 발사 순간 총구와 조준점의 직선거리로 구간을 나눕니다. `hit`으로 시작하는 같은 구간은 피해가 들어간 발사체의 실제 누적 비행거리를 씁니다. 경계에서 두 구간의 표본이 달라질 수 있습니다. `oneHit`은 체력 100에서 한 발 사살, `twoHits`는 같은 사수의 연속 두 발이 8초 안에 같은 상대의 한 생명에서 100→50→0을 만든 횟수입니다. `vsPlayer`는 플레이어 명중 수이므로 관전 시 0이 정상입니다.
- **MATCH COUNTER**는 192판부터 차량을 본 병사의 지원 요청을 받은 횟수(`called`), 국기함 발사(`case`), 시한폭탄 설치(`planted`), 원격 폭탄 투척(`thrown`), 적 차량을 겨냥한 주포·로켓 발사(`cannon`, `rocket`)를 기록합니다. `hullContacts`는 NPC의 모든 공격으로 실제 차량 피해가 접수된 횟수입니다. 폭발 한 번으로 여러 차량을 맞힐 수 있고 목표가 아니었던 차체도 포함하므로 발사별 명중률로 해석하지 마세요.

기본 자금전과 고액 자금전은 이동 수단 구성이 다릅니다. 같은 지도·인원·자금·시간 안에서 `MATCH CONTACTS`의 실제 발사·명중, `MATCH MOVEMENT`의 점령 변동과 함께 읽으세요. 짧은 경기에서 해당 차량이나 사거리의 표본이 없으면 해당 전술은 미검증으로 남습니다.

**MATCH FOOTPATH**는 192판의 보행 회복 기록입니다. `recovery`는 실제 발자취를 따라 물러나고 빈 방향으로 우회하는 시도, `movedAfter5s`는 5초 뒤 시작점에서 2.5m 이상 떨어진 경우입니다. 경기 종료나 탑승으로 검사 전에 끝난 시도도 있습니다. `noExit`는 모든 후보 방향이 막힌 횟수입니다. `firstPin`, `at`, `bed`, `near`는 팀 내 첫 고립자의 번호, 월드 위치, 발밑과 주변에서 감지된 물체입니다. 근처 물체가 원인이라고 단정할 수 없습니다. `stepDenied`, `bodyDenied`, `zoneDenied`는 발걸음·몸통 여유·구역 조건에서 탈락한 후보 수이고 `apart`는 이미 접촉한 수직 상자에서 멀어지는 방향 판정 횟수입니다.

#### 191판 Windows 자연전 결과

두 경기 모두 정복전 관전으로 180초씩 실행했습니다. 각 팀의 수치는 0팀과 1팀 순입니다.

| 지도 | 전체 NPC | 출발 자금 | 정체 비율 | 공격 자세 정체 | 저자세 정체 | 발사 / 명중 |
| --- | ---: | ---: | --- | --- | --- | ---: |
| 화양 | 40 | 900 | 2.579% / 4.216% | 0초 / 0초 | 0초 / 0초 | 333 / 51 |
| 아파트 | 32 | 350 | 0.288% / 8.111% | 0초 / 0.2초 | 0초 / 0초 | 1329 / 160 |

두 경기 모두 이동 중 정체가 남았습니다. 화양에서 23번 병사가 최장 71.62초, 단지에서는 15번 병사가 놀이터 부근에서 176.79초 정체했습니다. 표는 192판의 우회 동작과 저격·대차량 변경을 적용하기 전 결과입니다.

#### 192판 Windows 자연전 결과

정복전 관전 두 경기는 모두 `--campaign 4029 --north-east --match-npcs 16`으로 시작해 제한 시간에 끝났습니다. 팀별 정체율은 0팀과 1팀 순입니다. 전체 정체율은 두 팀의 정체 시간을 합쳐 전체 보병 시간으로 나눴습니다.

| 지도 | 시간 | 출발 자금 | 팀별 정체율 | 전체 정체율 | 첫 적 명중 | 전체 발사 / 명중 | 50m 이상 저격 발사 / 명중 / 사살 |
| --- | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| 화양 | 300초 | 2500 | 0.132% / 8.394% | 3.72% | 97.9초 | 882 / 192 | 122 / 16 / 12 |
| 아파트 | 180초 | 350 | 1.535% / 10.347% | 5.94% | 32.0초 | 969 / 184 | 25 / 2 / 2 |

- 화양에서는 체력 100인 상대를 저격 한 발로 7회, 연속 두 발로 2회 쓰러뜨렸고 최장 명중 거리는 139.2m였습니다. 양 팀에서 두 발 사살이 한 번씩 나왔습니다. 대차량 지원 요청 11회, 원격 폭탄 투척 2회, 차체 피해 접수 0회였습니다.
- 아파트에서는 장거리 명중 두 건 모두 한 발 사살이었으며 최장 명중 거리는 61.5m였습니다. 대차량 지원 요청 25회, 국기함 3회, 원격 폭탄 투척 4회, 주포 1회, 차체 피해 접수 8회였습니다. 두 경기에서 시한폭탄 설치와 대차량 로켓 발사는 관측하지 못했습니다. 관전 모드라 플레이어 상대 결과도 없습니다.
- 두 경기 모두 저자세 정체가 0초였습니다. 화양 1번 병사는 자갈톱의 바위 근처에서 135.75초, 아파트 5번은 주차장 진입 경사로에서 69.07초, 20번은 같은 동의 한 층 아래를 목표로 35.53초 정체했습니다. 건물과 지급 조건이 다른 판끼리 이 수치만으로 개선 폭을 산정하기는 어렵습니다.

#### 193판 보행과 사격 재검사

자연전의 `--match-idle`에 다음 항목을 추가했습니다. 위 192판 경기에는 적용되지 않았습니다.

- `MATCH WAIT8`은 제자리 대기가 8초를 처음 넘을 때 팀당 최대 12건을 남깁니다. `order`는 임무 위치, `pin`은 층간 이동 중인 경우 다음 경유지, `address`는 동·층·공간, `edge`는 최근 회피 후보가 막힌 이유입니다.
- `MATCH FOOTPATH`의 `touching`과 `ahead`는 각각 시작부터 접촉한 경우와 진행 중 장애물을 만난 후보 수입니다. `noSupport`, `slope`, `ledge`는 발판 없음, 과한 경사, 단차 거절입니다. 첫 고립 시 `firstStop`은 마지막으로 거절한 후보의 사유와 물체, 거리(m)를 기록하며 거리 미측정은 -1입니다. `meshChecks`와 `meshApart`는 정적 표면에 이미 닿아 있을 때 분리를 검사한 횟수와 판정을 통과한 횟수입니다. 한 번의 이탈에 여러 판정이 들어갈 수 있습니다. `ramps`, `rampClear`, `rejoined`는 경사로 경로 생성, 경사로 끝 통과, 층 불일치 경로 재설정 횟수입니다.
- `MATCH MARKSMAN`의 `steady`는 이동 속도가 0.3m/s 미만인 발사, `leading`은 추정 표적 속도가 0.65m/s를 넘을 때의 발사, `aboveCover`는 엄폐물 위로 보이는 부분을 겨냥한 발사입니다. 세 조건은 겹칠 수 있습니다. `MATCH COUNTER`의 `scoutCalls`는 정찰차가 받은 요청, `remoteSignals`는 차량을 겨냥해 원격 폭탄을 던진 뒤 실제 기폭 신호가 전달된 횟수입니다.

자연전과 분리한 보행 검사는 `--match-foot-probe` 뒤에 월드 좌표 `x,y,z`를 넣습니다. 쉼표 뒤에 목적지 좌표 세 개를 더 주면 해당 지점으로 출발합니다. 생략하면 월드 +Z 방향 16m를 사용합니다. 아래 명령은 192판 화양의 1번 병사 위치와 당시 임무 지점을 사용합니다.

```text
--index-review <out> --campaign 4029 --match-review --mode Conquest --match-npcs 4 --match-funds 350 --match-minutes 10 --match-seconds 2 --match-foot-probe -231.20,0.35,-389.74,-57.99,2.58,-197.93 --match-no-images -logFile <out>/player.log
```

`MATCH FOOT PROBE`는 현장에 배치한 보병 한 명이 15초 안에 수평으로 2.5m 이상 이동하는지 확인합니다. 이동 중 위치 연속성(`continuous`)과 몸통 중심부의 고체 통과(`crossed`)를 매 프레임 따로 검사합니다. `initialFree=0/24`는 최초 24방향의 짧은 걸음이 모두 막혔다는 뜻입니다. 시작부터 출구가 열려 있고 `recovery=0`이면 고립 회복은 미검증입니다. 좌표가 소수 둘째 자리로 반올림돼 있거나 지도 배치·주변 차량이 달라지면 시작 상태가 달라질 수 있습니다.

#### 193판 Windows 자연전 결과

세 판 모두 `--campaign 4029 --north-east` 관전으로 제한 시간까지 진행했습니다. 화양 첫 경기와 아파트는 진영별 16명, 화양 두 번째 경기는 진영별 20명입니다. 첫 명중은 팀별 `MATCH CONTACTS firstHostileHit` 중 빠른 시각입니다. `MATCH NATURAL RESULT firstHit`는 초 단위로 반올림합니다.

| 지도 | 시간 | 시작금 | 팀별 정체율 | 합계 정체 시간 / 보병 시간 | 첫 적 명중 | 발사 / 명중 | 50m 이상 저격 발사 / 명중 / 사살 |
| --- | ---: | ---: | --- | --- | ---: | ---: | ---: |
| 화양 32명 | 300초 | 2500 | 1.982% / 5.387% | 223.5 / 6447.0초 (3.47%) | 104.6초 | 482 / 134 | 3 / 0 / 0 |
| 아파트 32명 | 180초 | 350 | 0.812% / 0.976% | 44.8 / 5011.3초 (0.89%) | 56.5초 | 399 / 121 | 20 / 4 / 3 |
| 화양 40명 | 300초 | 900 | 0.311% / 10.813% | 419.5 / 8525.7초 (4.92%) | 87.9초 | 1471 / 171 | 148 / 19 / 16 |

- 화양 32명 경기는 전체 검사를 통과했습니다. 공격 자세 정체 1.2초, 저자세 정체 0초였습니다. 10번 병사가 정지 장갑차 뒤에서 64.58초, 13번이 주차 차량 도장면에서 81.61초 멈췄습니다. 장거리 저격 3발은 모두 115m 이상에서 이동 표적을 향했습니다. 대차량 지원 요청 32회, 국기함 5회, 주포 9회, 로켓 4회, 차체 피해 26건을 기록했습니다.
- 아파트는 경기를 끝까지 진행했지만 도로 연결 검사에서 `connected=False`가 나와 **전체 판정은 실패**했습니다. 공격 자세와 저자세 정체는 모두 0초였습니다. 6번의 화분 위 정체와 7·21·31번의 지하 주차장 계단 교행 정체를 확인했습니다. 50m 이상 저격 중 두 건이 남은 체력 100에서 한 발 사살이었고 최장 명중은 79.8m였습니다. 대차량 지원 요청 10회, 국기함 5회, 투척 3회, 원격 신호 1회, 주포 4회, 차체 피해 12건이었습니다. 이 두 경기에서 시한폭탄 설치는 관측되지 않았습니다.
- 화양 40명 경기는 전체 검사를 통과했으나 진행 중 보병 정체가 419.5초 누적됐습니다. 모두 이동 경로에서 발생했고 공격 자세와 저자세 정체는 각각 0초였습니다. 39번이 바위 옆에서 230.41초 멈췄고, 17번도 같은 거점 인근 바위에서 8초 넘게 멈췄습니다. 50m 이상 저격 사살 16건 중 온전한 체력에서 한 발 사살 12건, 두 발 사살 0건을 기록했습니다. 최장 명중은 132.3m였습니다. 대차량 지원 요청 9회, 로켓 8회, 차체 피해 8건 외에 국기함·폭탄·주포 사용은 관측되지 않았습니다.
- 단지 경사로 양방향 4회와 306동 2층 왕복 이동 자체는 통과했습니다. 193판은 F 거점 표식에 가장 가까운 3m 격자칸이 차량용으로 막혀 있으면 연결 실패를 냈습니다. 실제 차량 도착칸은 표식에서 2m 떨어져 있고 설계상 점령 구역 안에 있습니다. 그 지점의 높이·차폐 조건은 194판에서 별도로 검사합니다. 지도를 바꾼 판이나 서로 다른 전투의 수치 차이만으로 개선 원인을 확정할 수 없습니다.

#### 194판 추가 검사 방법

아래는 193판 실행 결과를 바탕으로 만든 검증 절차입니다. 194판 실제 실행 통과 여부는 해당 실행본에서 생성한 로그로 판정합니다. 공통 옵션은 다음과 같습니다.

```text
--index-review <out> --campaign 4029 --match-review --mode Conquest --match-minutes 10 --match-seconds 2 --match-no-images -logFile <out>/player.log
```

각 행을 별도 출력 폴더에서 한 번에 하나씩 실행합니다. 이 검사는 배치나 진행 조건을 통제하므로 `--match-natural`과 함께 사용할 수 없습니다.

| 추가 인수 | 판정 방법 |
| --- | --- |
| `--upper-block --match-npcs 6 --match-funds 350 --match-levels stairs-meet` | 실제 주차장 계단에서 하행 보병과 상행 보병을 로비 쪽과 계단 중간에서 차례로 만나게 합니다. `MATCH PASSING WALK`의 최소 수평 간격 `separation`, 양보 `yields`, 층간 도착 `finish`, 중단 `aborts`, 이동 연속성 `continuous`를 확인합니다. `MATCH PASSING SUMMARY success=2/2`가 필요합니다. |
| `--upper-block --match-npcs 4 --match-funds 350 --match-foot-probe 1341.44,13.15,411.83,1436,12.06,422` | 화분 위에 있던 6번의 위치입니다. 출발 지지면과 `perched`, `dropSteps`를 함께 확인합니다. |
| `--match-npcs 4 --match-funds 350 --match-foot-probe -160.33,3.74,-319.97,-146.69,20.87,-53.84` | 13번의 주차 차량 위 위치입니다. `shape`와 `parked`로 실제 지지면과 하차 동작을 확인합니다. |
| `--match-npcs 4 --match-funds 350 --match-foot-probe -231.20,0.35,-389.74,-57.99,2.58,-197.93` | 193판에서 바위에 몸통이 이미 닿아 15초간 1cm밖에 움직이지 못한 위치입니다. `startTouch`, `separated=True`, `continuous=True`, `crossed=-`를 대조합니다. 최초 접촉이 유지되는 동안의 수평 이동은 실패입니다. |
| `--match-npcs 4 --match-funds 350 --match-foot-probe -226.78,0.25,-403.42,-57.99,2.58,-197.93` | 화양 40명 경기의 39번 위치입니다. `WAIT8`의 `Slope@Flag_granite`와 지지면을 대조합니다. |
| `--match-npcs 4 --match-funds 350 --match-foot-probe -233.67,0.53,-396.77,-146.69,20.87,-53.84` | 화양 40명 경기의 17번 위치입니다. `Sweep@Granite_cover` 접촉 후 경로 복귀를 확인합니다. |
| `--match-npcs 12 --match-funds 2500 --match-start car --match-counter yield` | 아군 보행자가 정지한 장갑차 뒷면에 닿은 채 출발합니다. 실제 접촉 깊이 `overlapM`와 `peakM`, 이탈 시각 `clear`, 측면 통과 `outside`, 목적지 오차 `gap`을 봅니다. 차체가 움직여 접촉이 해제됐거나 더 깊이 파고들면 실패입니다. |
| `--match-npcs 12 --match-funds 2500 --match-start car --match-counter case` | 탑승한 플레이어를 상대하는 적 보병 한 명을 배치합니다. 마지막 단어를 `remote`, `timer`로 바꿔 원격 투척과 시한폭탄 설치를 각각 확인합니다. `MATCH COUNTER CHECK`에서 식별·사용·차체 피해 순서와 `other=0`, `hullContacts`를 확인합니다. 폭탄은 실제 폭발 프레임에 차체 내구도가 줄어야 하고 시한폭탄은 기폭 순간 설치자와 폭탄 사이가 9.6m 이상이어야 합니다. |
| `--match-npcs 16 --match-funds 350 --match-marksman 70` | 55~130m 사이의 정수 거리에서 적 저격수와 보행 플레이어를 배치합니다. `MATCH MARKSMAN CHECK`는 직접 식별 후 실제 탄착으로 체력이 100→0 또는 100→50→0이 되는지 봅니다. 두 발은 같은 생명에 8초 안에 연속 탄번으로 명중해야 합니다. `shots`는 발사 수, `hits`는 플레이어 피격 수이며 `atKill`은 사망 시점까지 발사된 수로 비행 중인 탄도 포함할 수 있습니다. |

- 단지의 `MATCH STREET LINKS`는 실제 도착칸부터 도착칸까지 보행 1,225경로와 차량 81경로의 진행 방향·비용·모서리를 대조합니다. 차량의 건물 진입 금지 234개 조합도 따로 확인합니다. `MATCH STREET REACH`에서 `footOffsetM`과 `wheelOffsetM`은 설계점과 도착칸의 거리입니다. `footInside`, `wheelInside`는 활성 거점의 높이·차폐·구역 판정입니다. 193판 도로 데이터에서 F 주변 16m 안의 차량 통행 가능 49칸 중 40칸은 도착칸까지 직선 통행이 어려워 우회가 필요했습니다. `local`과 `bends`는 이 격자 검사 수입니다. `MATCH STREETS closeTurn`, `closeAim`, `closeInside`는 각각 실제 우회 명령, 마지막 접근 명령, 점령 가능 위치 확인 횟수입니다. 같은 병사가 여러 번 집계될 수 있습니다.
- 자연전 `--match-idle`의 `MATCH FOOTPATH`에서 `lowContacts`, `lowBlocked`는 저단차 접촉과 머리 위 공간 부족, `liftTests`, `liftPads`, `lowSteps`는 후보 방향·착지 후보·실행한 이탈 동작입니다. `dropSteps`는 단차 하차이고 `parked`, `uneven`은 각각 고정 주차 차량과 불규칙한 지면에서의 하차입니다. `stairPasses`는 우측 교행 위치를 잡은 횟수입니다. `traffic`, `trafficApart`, `trafficClear`는 정차 차량 양보 시작, 접촉이 감소하는 이동의 충돌 검사 통과, 1.5m 이동 뒤 차체 밖으로 벗어난 횟수입니다. `WAIT8`의 `shape`는 지지면 충돌체의 형식, 물체 종류, 크기(m), 법선 Y를 표시합니다. 전투 중 기록은 프레임 보고서에 보관했다가 출력할 수 있습니다.
- `MATCH MARKSMAN footSec`은 저격총을 든 보병의 활동 시간입니다. `verifiedSec`은 식별을 마치고 0.25초 이내에 직접 본 비차량 표적이 있는 시간이며 `verified50Sec`은 그중 최종 관측 거리가 50m 이상인 시간입니다. `openWatch`는 아군이 전진 중인 거점을 엄폐점 없이 직접 조망해 짧게 지원하도록 배치한 횟수입니다. 이 값은 발사·명중 기록과 구분합니다.

### 176 Windows 실행 결과

- 176aSW·dNE·aUB·eLB의 지도 출고 검사에서 화양 A 자전거 600, D 장갑차 985, 블록 A와 E 정찰차 800을 한 차례씩 차감했습니다. 1점 부족할 때는 거절했습니다. 1280×960에서 화양 9개, 블록 11개 버튼의 겹침과 잘림은 없었습니다. 177에서 추가한 현장 출고는 별도 검사 대상입니다.
- 176again은 세 경기와 두 번의 화면 전환에서 배치, 시간, 장비 유지를 확인했습니다. 개인전과 최대 인원에서의 장기 반복과 메모리 추이는 미확인입니다.
- 176metric·metricU는 각 16명씩 120초 관전입니다. 첫 피해 시각은 화양 106초와 블록 43초, 평균은 각각 44.43·59.48fps, P95는 35.875·20.313ms입니다. 176patrol은 2,500 시작 조건으로 200초까지 경합이 이어져 지정한 검사용 시간 안에 승패를 확인하지 못했습니다.
- 176pass는 사격과 두 근접 무기 접촉에는 성공했고 요술봉 투척 전에 하차해 전체 검사는 실패했습니다.

176 소스에서는 개인전의 첫 출격 간격, 호송 검문소 보너스, 운전석이 빈 차량의 전황도 표시를 수정했습니다. 재시험 때 개인전 초반 3초의 사망 수는 `MATCH INDIVIDUAL`로 확인합니다. 건물·수관·구름의 화면 가림, 일부 복장과 장비의 접촉, HUD 겹침, 15분 이상 경기 및 3회를 넘는 연속 재시작도 추가 점검 대상입니다. 예컨대 173interior는 실내 조준경에서 후면과 항공으로 전환된 565개 렌즈 표본에서 물리 충돌이 없었지만 구름이 전황을 가렸습니다.

### 177 Windows 실행 결과

- 177again은 세 경기 모두 통과했습니다. 첫 배치 재사용과 재선택 후 모두 무기 5칸과 선택한 무기를 유지했습니다.
- 177pass의 요술봉 투척은 21개 표본에서 왼손 그립 오차 0.0mm, 오른손 핸들 오차 0.2mm였습니다. 곤봉과 검은 각각 한 차례 직접 타격했습니다. 소총 담당은 5회 발사 후 6.07m에서 하차해 전체 검사는 실패했습니다. 178bpassNoPic에서 사격 7회·9.09m, 왼손 투척, 곤봉·검 타격이 모두 탑승 상태로 통과했습니다.
- 177outA·outD에서 화양 A 자전거 600점과 D 장갑차 900점, 177outAU·outEU에서 아파트 단지 A·E 정찰차 각 800점의 현장 출고를 확인했습니다. 두 지도 모두 남서 진영 플레이어와 북동 진영 NPC가 재배치 없이 탑승했습니다. 중복 결제는 0회였습니다. 소유권·교전 상태·금액·허가·진입로 검사는 네 경우에, 조작 취소 검사는 플레이어 두 경우에 통과했습니다.

- 177metric·metricU의 기본 350점 관전은 모두 120초 시간 종료였습니다. 화양에서는 양쪽 최고 잔액이 480점이었고 자전거와 차량을 출고하지 못했습니다. 아파트 단지에서는 자전거 7대와 차량 1대를 재배치 때 받았습니다. 두 판에서 재배치 없이 출고한 NPC는 없었습니다.
- 177patrol은 아파트 단지 양측 자금 2,500점으로 120초간 진행했습니다. 자전거는 각 5대 출발했고 강제 하차는 남서 13회, 북동 6회였습니다. 178에서 순간적인 기울임과 전복 판정을 분리하고 후속 검사용 통계를 추가했습니다.

### 178b Windows 실행 결과

- 화양 A의 자전거 600점과 D의 장갑차 900점, 두 단지 A·E의 정찰차 각 800점을 검사했습니다. 남서 플레이어와 북동 NPC는 재배치 없이 탑승했고 각 1회만 결제했습니다.
- 32명·120초 영토전쟁에서 기본 자금 350점으로 화양은 끝까지 적중이 없었고, 두 단지는 43.8초에 첫 적중이 나왔습니다. 화양에서 시작금 900점은 생존 중 전방 구매 3건을 만들었지만 첫 적중까지 110.0초 걸렸습니다. 같은 난수 값으로 각 설정을 한 차례 시험한 결과입니다. 이 기록은 179 층간 전투 변경 전의 측정입니다.
- [두 지도 자연전과 검수 결과](MATCH_VERIFICATION.md#windows-자연전-비교)에 측정 조건, 실제 수치와 미확인 항목을 함께 정리했습니다.

### 179 Windows 층간 검증

두 단지 영토전쟁에서 병사 한 명이 현관부터 계단으로 317동 4층 H까지 올라가 점령한 뒤 지상으로 복귀했습니다. 플레이어의 900 지하주차장 왕복과 M 거점 점령 시작도 확인했습니다. [층간 검사 기록](MATCH_VERIFICATION.md#179-windows-층간-검증)에 경로·점령 판정과 미확인 항목을 정리했습니다.

### 179 Windows 검증 이후의 표식 변경

179의 317동 복도와 801 상가에서는 다른 층이나 먼 거리의 거점이 벽을 통해 보였습니다. 일부 표식은 상단 점수판과 목표, 미니맵을 가렸습니다. 승강기 안에서는 외부 거점이 조작반과 겹쳤습니다.

180 소스에서 두 지도 모두 거점 표시와 거리 표시를 한 묶음으로 배치합니다. 가까운 목표와 교전 중인 거점을 우선합니다. 점수판·점령 막대·미니맵·조준선·조작 안내와 겹치면 같은 가로 방향에서 빈자리를 찾습니다. 자리가 없을 때는 해당 표식을 생략합니다. F10으로 항공·자유 관전 중에는 플레이어의 조준선과 체력·장비 안내를 숨깁니다. 자유 관전에서 돌아오거나 먼 곳으로 재배치되면 첫 화면에 새 목표 거리를 표시합니다.

- 아파트·상가·지하주차장에서는 같은 건물과 층에 있고 시야가 열린 거점을 보여 줍니다. 승강기 객실에서는 외부 거점 표식을 숨깁니다. 화양 실내는 머리 위의 지붕과 시야를 기준으로 합니다.
- 상단 목표의 `^`와 `v`는 목적지가 각각 현재 위치보다 위, 아래라는 뜻입니다. 미니맵에서 현재 층을 확인하고 **M** 또는 **N**으로 전체 지도를 열어 다른 층의 거점과 아군을 찾을 수 있습니다. 먼 아군과 다른 층의 아군은 작은 표식으로 구분합니다.
- 검사용 실행에는 `--match-hud-check`를 더합니다. `HUD ROOM`에는 건물·층·화면 크기, `HUD WORLD`에는 위치·거리 오류(`coords`), 겹침(`overlap`), 화면 이탈(`edge`)과 표시한 거점 수(`posts`), 점령 중심을 지도로 투영한 표본 수(`mapped`)와 최대 오차(`mapErrorPx`)가 남습니다. `strip`, `map`, `capture`, `inside`는 각 상황이 발생한 프레임 수입니다. 해당 값이 0이면 그 상황의 검증은 남아 있습니다. 모드 시험 때 `--match-review`와 함께 쓰면 표식 검사도 마지막 경기 판정에 포함됩니다.

### 관련 파일

Unity 프로젝트의 `Assets/Valley/Runtime` 기준입니다.

- 규칙과 메뉴는 `ValleyMatchRules.cs`, `ValleyMatchMenu.cs`, `ValleyMatchDeveloper.cs`, 기본값은 `../Resources/ZulyMatchBalance.json`에 있습니다.
- 경기 진행과 승패는 `ValleyBattle.cs`, `ValleyBattlePosts.cs`, `ValleyBattleRoster.cs`, `ValleyBattleObjects.cs`, `ValleyBattleTerritory.cs`에서 처리합니다.
- NPC와 탑승장비는 `ValleyBattleTactics.cs`, `ValleyBattleAssignments.cs`, `ValleyBattleDepots.cs`, `ValleyBattleFleet.cs`, `ValleyEncounters.cs`, `ValleyCycleVanguard.cs`를 확인합니다.
- 표시와 결산은 `ValleyBattleGUI.cs`, [월드 표식](../unity/Assets/Valley/Runtime/ValleyWorldLabels.cs), `ValleyBattleFilm.cs`, `ValleyBattleBoard.cs`입니다.
- 두 단지의 [층별 거점](../unity/Assets/Valley/Runtime/ValleyBattleLevels.cs), [NPC 동선](../unity/Assets/Valley/Runtime/ValleyFloorOrders.cs), [실내 지도](../unity/Assets/Valley/Runtime/ValleyFloorMap.cs), [층간 검사](../unity/Assets/Valley/Runtime/ValleyLevelReview.cs), [전술 기록](../unity/Assets/Valley/Runtime/ValleyMatchTimeline.cs)은 공통 경기 실행 흐름에 연결됩니다.
- 검증은 `ValleyMatchReview.cs`, `ValleyMatchDepotReview.cs`, `ValleyMatchNatural.cs`, `ValleyMatchLensReview.cs`, `ValleyEntryReview.cs`, `ValleyEntryTail.cs`에서 시작합니다.

