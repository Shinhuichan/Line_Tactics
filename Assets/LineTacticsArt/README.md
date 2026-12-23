# LINE TACTICS 새 그래픽

유닛 27종(8방향, 대기/이동/공격/특수/사망), 건물과 자원 6종, 아이콘 52개입니다.
기존 코드, 씬, 데이터는 바꾸지 않았습니다. 플레이를 시작하면 유닛과 건물에 자동으로 붙습니다.

**Unity에서 아직 실행해 보지 않았습니다.** 스텁을 써서 C# 컴파일만 확인했습니다.

- 끄기: `Runtime/LTArtBootstrap.cs`의 `Art.Enabled`를 `false`로 바꾸거나 이 폴더를 지웁니다.
- 크기 조절: 같은 파일의 `Art.WorldPerModelUnit` (전체), `Runtime/LTArtTable.cs` (유닛별).
- 아이콘: 메뉴 `LineTactics Art > 새 아이콘 적용`을 누르면 UnitData/UpgradeData의 아이콘이 바뀝니다. 누르기 전에는 바뀌지 않습니다.
- UI: 화면의 판, 버튼, 제목 띠, GameHUD 를 실행 중에 카툰 모양으로 바꿉니다. 끄려면 `Runtime/LTUITheme.cs` 의 `LTUITheme.Enabled` 를 `false` 로 둡니다.
- 바닥: 실행 중에 `Field` 자리에 풀밭과 가운데 길을 깝니다(`Runtime/LTGround.cs`).
- 로비 그림, 거점 구역(흰색은 빈 곳, 파랑 아군, 빨강 적), 자원 정보창 그림: `Runtime/LTWorld.cs`. 구역 크기는 `ZoneDiameter`.
- 성채 유닛: 가까운 아군 성채나 움막 위에 세워 그립니다(자리와 크기는 `Runtime/LTUnitSkin.cs` 의 `...Spots`, `DefenderSize`). 게임 판정 위치는 그대로입니다.
- 엔젤릭: 그림만 준비돼 있습니다. `UnitType` 에 `AngelServant, Warden, Radiant, Bulwark, Phantom, SkyBlade, Ark, Seraph, Choir, Guardian, Sentinel` 이름을 추가하면 자동으로 붙습니다(초상은 `Icons/Unit_<이름>`). 종족이 Angelic 인 성채와 움막은 전용 그림을 씁니다.
- 팀 구분: 발밑 고리 색으로 표시합니다. 유닛 색은 종족 색입니다.
- `.meta` 파일은 Unity에서 처음 열 때 생깁니다. 생긴 뒤 함께 커밋해 주세요.

## 건물 프로필과 단추 그림

`Runtime/LTSymbols.cs` 가 실행 중에 붙입니다. 메뉴를 누르지 않아도 게임 화면에는 나옵니다.

- 성채와 움막의 프로필: `Resources/LTArt/Icons/Building_*.png`
- 명령, 종족, 업그레이드 단추와 자원 표시, 깃발과 화살표: `Resources/LTArt/Symbols/`
- 굽는 스크립트: `ArtSource/uiicons.py`

`LineTactics Art > 새 아이콘 적용` 은 건물 데이터의 아이콘도 바꿉니다. 이전 버전은 데모닉 움막에 검사 그림을 잘못 넣었는데, 다시 누르면 바로잡힙니다.

## 전투 효과

`Runtime/LTEffects.cs` 가 전투 중 글자 팝업(피해 숫자, Stunned! 등)을 그려지기 전에 치우고 `Resources/LTArt/Fx/` 의 그림 효과를 대신 띄웁니다.
기절, 수면, 석화, 중독, 화상, 감전, 둔화는 풀릴 때까지 머리 위에 표시합니다. 명령, 건설, 채집량 안내 글자는 남깁니다.
글자 내용으로 효과를 고르므로 `ShowText` 의 문구를 바꾸거나 새로 추가하면 `looks` 표도 고쳐야 합니다. 굽는 스크립트는 `ArtSource/fx.py` 입니다.
