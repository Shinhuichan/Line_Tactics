# Line Tactics 자동 대전

Unity 6000.3.2f1을 활성화한 신뢰할 수 있는 전용 작업 사본에서 실행한다. 로컬과 Actions는 각자 다른 폴더를 쓴다. 같은 사본을 Unity에서 열어 둔 채 배치 실행하지 않는다. 일반 게임 빌드에는 실험 코드가 포함되지 않는다.

## 첫 점검

1. Unity에서 Assets/1. Scenes/RTS.unity만 열고 저장한 상태로 Line Tactics → Lab → Smoke match를 선택한다. Console에서 LT_LAB JSON을 확인한다. 이 단일 경기는 Humanic, 시드 42, 600초다.
2. 에디터를 닫고 Python 3.12 환경에서 UNITY_EDITOR를 Unity 실행 파일의 절대 경로로 지정한다. Windows PowerShell 예시는 다음과 같다.

```powershell
$env:UNITY_EDITOR = 'C:\Program Files\Unity\Hub\Editor\6000.3.2f1\Editor\Unity.exe'
python Tools/lab.py --seed 42 --pairs 1 --limit 600
```

3. Library/LineTacticsLab 아래 작업 ID별 JSON과 로그를 확인한다. 두 판 모두 completed이고 종족이 뒤바뀌며 전략과 승자가 기록되어야 passed다. timeout은 무승부로 집계하지 않는다. 오류는 실험을 중단하고 시간 초과는 다음 경기로 진행한다. 각 판은 독립 프로세스다. 시드는 종족 선택 직전 설정하며 물리·프레임·초기화 순서까지 동일해진다는 보장은 없다. 한 번에 1~10쌍, 경기당 30~1800 게임 초다. 먼저 한 쌍으로 소요 시간을 측정한다.

## 로컬 MCP

전용 가상환경에서 python -m pip install mcp==1.29.0 실행 후 stdio 지원 클라이언트에 아래 예시의 경로를 조정해 등록한다. 클라이언트별 설정 형식은 다를 수 있다.

```json
{"mcpServers":{"line-tactics":{
  "command":"C:/venvs/lt/Scripts/python.exe",
  "args":["C:/src/Line_Tactics/Tools/lab.py","--mcp"],
  "env":{"UNITY_EDITOR":"C:/Program Files/Unity/Hub/Editor/6000.3.2f1/Editor/Unity.exe"}
}}}
```

run_pair(seed=42, pairs=1, limit=600) 반환값을 match_status(job=작업ID)에 전달한다. 작업 중 클라이언트를 유지한다. pending or interrupted가 지속되면 로컬 로그를 확인한다. 이 서버는 전용 배치 실행 및 결과 조회만 제공한다. 현재 클라우드 채팅과 PC의 표준 입출력은 자동 연결되지 않는다.

## GitHub Actions

검토 후 기본 브랜치 main에 워크플로를 포함해야 수동 실행할 수 있다. 신뢰한 코드 전용으로 격리된 self-hosted 러너에 line-tactics-unity 라벨을 지정한다. 러너 계정에도 Unity 라이선스, UNITY_EDITOR, Python 3.12 (python), Git LFS와 Bash가 필요하다. CI에는 MCP 패키지가 필요 없다. 개인 작업 PC를 공개 저장소의 공유 러너로 등록하지 않는다.

Actions → Line Tactics Lab → Run workflow → main에서 동일한 입력을 사용한다. PR 자동 실행은 없다. 180분 제한이므로 큰 실험은 나눠 실행한다. 결과 JSON과 상태 파일만 7일 보관하며 전체 로그는 러너 작업 폴더에서 확인한다. 로컬과 동일한 커밋으로 비교한다.
