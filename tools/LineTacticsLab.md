# Line Tactics 관전 자동 대전

Unity 6000.5.10f1, Python 3.12, Git LFS를 사용한다. 별도 작업 사본에서 Unity를 닫고 UNITY_EDITOR를 Unity.exe 절대 경로로 지정한다. 기록 전송 주소가 없는 사본을 사용한다. 로컬 설정과 전적 보호를 위해 전용 OS 계정을 권장한다.

python tools/lab.py --seed 42 --pairs 1 --limit 600

휴매닉과 데모닉을 양쪽으로 교환한다. 보통 난이도, 무작위 전략, 4배속 설정이다. 시드는 시작 직전에 설정하며 완전한 재현성은 보장하지 않는다. 출력된 작업 폴더에서 JSON, 로그, state.txt를 확인한다. timeout은 승패에서 제외한다.

stdio 클라이언트는 mcp==1.29.0을 설치한 Python과 tools/lab.py 절대 경로, --mcp 인자 및 UNITY_EDITOR 환경 변수를 사용한다. run_pair 호출 후 match_status로 조회한다. 완료까지 연결을 유지한다.

Actions는 기본 브랜치에 워크플로를 통합한 후 main에서 수동 실행한다. 전용 격리 러너에 line-tactics-unity 라벨, Unity 라이선스, UNITY_EDITOR, Python, Git LFS, Bash가 필요하다. 20판은 pairs=10이다. 180분 초과 예상 시 시드 구간을 나눠 실행한다.
