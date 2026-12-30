# Line Tactics 밸런스 실험

Windows x64, Python 3.10 이상, Git, Unity 6000.5.10f1과 Windows Build Support를 사용한다.
Unity를 닫은 별도 작업본에서 실행한다. UNITY_EDITOR로 Unity.exe 위치를 지정할 수 있다.
추적 소스 및 Assets, Packages, ProjectSettings에 커밋하지 않은 변경이 있으면 빌드 전에 멈춘다.
일반 릴리스 업로더와 분리되어 있다. 실험용 실행 파일은 배포하지 않는다.
일반 사용자 설정과 일부 PlayerPrefs를 공유할 수 있으므로 테스트용 Windows 계정을 권장한다.

## 첫 실행

smoke.cmd를 실행하면 길목 1.5배 어려움 BOT 6판을 시도한다. Builds/BalanceReports 아래 새 폴더를 만든다.
실험 빌드는 기존 BuildPlayer를 사용한다. 일반 게임과 비교해 인트로, 전적 저장, 전송, 업데이트 확인을 생략한다.
각 판은 별도 프로세스에서 그래픽 없이 30프레임/게임 초를 목표로 처리한다. 실제 소요 시간은 PC에 따라 다르다.
라이브 대전과 일치한다고 가정하지 않는다. 먼저 일반 관전과 양측 생산, 첫 피해, 승패 종료, 팀원 동작을 대조한다.

## 본 실험 예시

저장소 루트에서 실행한다. 각 호출은 새 폴더와 별도 빌드를 사용한다. 병렬 실행하지 않는다.

~~~powershell
python tools/balance/test_balance.py
python tools/balance/balance.py Builds/old --scale 1 --pairs 32 --seed 401
python tools/balance/balance.py Builds/new --scale 1.5 --pairs 32 --seed 401
python tools/balance/compare.py Builds/old Builds/new
python tools/balance/balance.py Builds/team --mode 2v2 --pairs 4 --seed 901
python tools/balance/balance.py Builds/new --audit
~~~

1대1은 쌍 수 × 6판, 2대2는 쌍 수 × 72판이다. 위 팀전 288판은 탐색용이다.
--level Easy/Normal/Hard, --scale 1/1.5/2, --limit 게임 초(기본 1800), --wall 프로세스 초(기본 900).
배율 1은 현재 소스에서 길목 길이만 복원한 대조군이다. 과거 버전 전체를 재현하지 않는다.
모든 종족과 주·부 역할을 바꾼 조합을 포함하되 같은 편성 간 미러전은 제외한다. 팀의 주력 차선은 4쌍 주기로 교차한다.
무작위 전략은 동일 시드라도 종족과 순서에 따라 달라진다. 보고되는 전략은 종료 시점 이름이다.

## 감사

manifest.json에 편성·시드·버전·제한을 저장하고, 000000.json부터 개별 결과와 같은 번호의 .log를 보존한다.
report.md는 실패·중단 시에도 생성을 시도한다. 강제 종료 시 --audit로 다시 집계한다.
오류 3연속이면 중지한다. 미완료·빌드 혼합은 종료 코드 2 또는 실행 오류로 처리한다.
비교는 동일 리비전과 동일 편성의 두 완전한 실험만 허용하며 두 번째 폴더에 comparison.md를 남긴다.
판정 규칙은 report.md에 명시한다. 30쌍은 하한이며 정밀도 보장이 아니다. 상성별 구간이 넓으면 불확실로 남긴다.
검증할 주 가설과 표본 수를 먼저 고정한다. 3개 배율을 동시에 검토할 경우 사후 선택한 비교로 확정하지 않는다.
로그에는 로컬 경로 등이 포함될 수 있으므로 외부 공유 전 검토한다.
