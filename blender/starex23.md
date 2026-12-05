# 스타렉스 FBX·사진 기반 모델

현재 외관은 제공된 FBX의 실제 메시와 원본 UV를 사용한다. 원본을 미터 단위로 보정한 뒤 Blender에서 게임용으로 줄이고, 문·보닛·뒷문·유리·바퀴를 분리했다. 이전 R18의 분석적 차체 변형은 현재 외관에 적용하지 않는다.

원본 FBX SHA-256: 9137f78c12ede2d062a0d2a3aa980ac55002027b6af7d5ab1cd09867caaa7ae4

실내는 사진 7–33의 연속 우드 패널, 순정 계기·오디오·공조 표시, 도어 트림, 자동변속기, 두 종류의 컵홀더, 4열 12인승 좌석과 접이식 통로 좌석, 바닥·천장 장치를 기준으로 제작했다. 엔진룸은 사진 34에서 확인되는 인터쿨러·에어클리너·배터리·저장탱크·브레이크 계통·냉각팬·라디에이터·배관·배선·고정부를 별도 형상으로 구성한다. 사진 정면 기준 에어클리너는 왼쪽, 배터리와 냉각수 탱크는 오른쪽이다.

번호판은 게임의 소나타와 같은 초록색 표지 아틀라스, 342×171 mm 크기와 등록 문구를 공유한다.

## 편집과 출력

- starex.blend: 편집 가능한 부품·재질·피벗. 프레임 1은 닫힘, 70은 문·보닛·뒷문 개방과 통로 좌석 접기.
- ../assets/models/starex.fbx: 원본 UV와 재질을 포함한 조립체.
- ../starex-models.js: Blender에서 생성한 게임용 부품.
- starex-surface23.json: 원본 출처, 보정, 부품 이름과 사진 아틀라스 영역.
- ../starex-surface23.js: 기존 렌더러의 2D 텍스처 단위를 공유하고 그리기 후 원래 바인딩을 복원한다.

## 재생성

저장소 루트에서 Windows PowerShell로 실행한다. 입력 ZIP과 사진은 저장소 외부에 보관한다.

~~~powershell
& 'C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe' -b --python blender/rebuild-starex23.py -- --fbx-zip 'C:/Users/jupit/Downloads/스타렉스.zip' --photos 'C:/Users/jupit/OneDrive/바탕 화면/스타렉스' --work-dir 'tmp/starex23'
node tools/unity/starex-export.cjs
node --test --test-concurrency=2 tests/starex.test.cjs tests/starex-export.test.cjs tests/vehicles.test.cjs tests/vehicle-locks.test.cjs
~~~

rebuild-starex23.py가 원본을 검사하고 작업 폴더를 준비한다. starex-partition23.py는 원본 UV를 보간하며 부품 경계를 절단한다. build-starex23.py와 starex-detail23.py가 실내·엔진룸 및 게임/Blender/FBX 출력을 생성한다.

Unity는 Valley/Starex Reference Surface 셰이더와 Source/Textures/Starex23* 이미지를 사용한다. tools/unity/rebuild-landscape.cjs --starex-review로 실제 조립체의 개폐·잠금·파손·좌석·충돌 변형을 확인한다. 내보내기는 기존 소나타·맵 객체 식별자와 번호판 UV를 보존한다.

## 검증 범위

기하·UV·출처, 부품 개폐와 복귀, 잠금·파손·타이어·변형의 차량 간 격리, 좌석 접힘, 사진의 엔진룸 좌우 배치, 웹/Unity 데이터 일치, FBX 왕복 가져오기와 닫힌 보닛 간섭을 검사한다. 검토 화면은 실제 메시 렌더이며 원본 사진은 비교 자료다.
