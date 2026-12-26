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

## 동작 다양화

- 시트: `Units/이름_idle2`(두리번거리기), `_attack2`(근접은 회전 베기나 뛰어 찍기, 원거리는 무릎 앉아 쏘기), `_death2`(돌며 앞으로 쓰러짐). 관절이 있는 유닛 31종에 있고, 굽기는 `ArtSource/variants.py`.
- 실행 중 동작(`LTMotion.cs`, `UnitSkin.Juice`): 등장 튀어나오기, 돌진과 반동, 피격 흔들림과 조각, 걸음 먼지, 비행 유닛 떠다니기, 사망 먼지와 가라앉기, 건물 흔들림과 연기/불.
- 그림만 움직이며 위치, 판정, 수치는 바꾸지 않는다. 끄려면 `LTMotion.Enabled = false`(새 시트 선택은 그대로).
- 2차: 원거리 공격은 화살, 작살, 마법 탄, 광선이 실제로 날아가 꽂힌다(대상은 바라보는 방향의 가까운 적). 근접은 타격 불꽃.
- 건물은 땅에서 올라오며 지어지고 완공 때 반짝이며, 수리 중에는 초록 빛, 파괴되면 주저앉는 잔해가 남는다. 길목 건물도 같다.
- 일꾼은 짓거나 고칠 때 망치질을 하고, 이긴 쪽 유닛은 제자리에서 뛰며 기뻐한다. 탈것과 기계에도 두리번거리기와 두 번째 쓰러짐(`ArtSource/rigvar.py`).
- 3차: 타격 섬광, 강타와 광선의 충격파와 그을음, 자폭병과 열기구의 큰 폭발, 종족별 소환 빛과 사망 빛, 감시탑 점령 빛, 자원 채굴 흔들림, 걸음 기울기, 구름 그늘과 날리는 잎(`LTMotion.Ambient`).
- 4차: 순간 이동 잔상, 질주 잔상, 회복 빛, 보호막 물결과 파편, 화상·독·기절 입자, 부서져 가는 기계의 연기, 일꾼이 지고 가는 자원과 납품 반짝임, 연구 완료 빛, 승리 색종이와 패배 재.
- 6차: 탈것·기계·비행 유닛에도 두 번째 공격(`ArtSource/rigatk.py`), 새 연구 4종 아이콘.
- 5차(다듬기): 방향 전환에 여유를 두어 깜빡임 제거, 걷기 판정과 발 빠르기를 실제 이동에 맞춤, 화면 밖 효과는 만들지 않음, 붐비거나 멀리 볼 때 꾸밈 효과 생략, 매 프레임 글자 생성 제거.
- 관전 아이콘: `Symbols/army, squad, iron, oil, base, worker`(`ArtSource/staticons.py`). 버티기 상태 해제 효과는 `LineTacticsArt.LTMotion.Recover(건물 위치)`, 체력·보호막이 서서히 차는 동안의 십자 표시와 균열·입성 효과는 자동.

## 크리스마스 스킨

- 종족마다 하나: 휴머닉 산타 마을, 데모닉 순록 뿔 도깨비, 엔젤릭 눈꽃 화환. 유닛 42종과 건물 6종(`Resources/LTArt/Units/Xmas`, `Buildings/Xmas`). 굽기 `ArtSource/xmas.py`, `xmas_bld.py`.
- 동작이 다르다. 걷기: 산타는 깡총, 데모닉은 뒤뚱, 엔젤릭은 떠서 미끄러짐. 죽으면 눈사람, 선물 상자, 별과 눈송이가 남는다.
- 켜고 끄기: `LineTacticsArt.Skins.Set(race, "xmas" 또는 "")` / `Skins.On(race)`(PlayerPrefs `lt.skin.on.<종족 번호>`). 미리보기: `Skins.UnitSprite`, `Skins.BuildingSprite`, `Skins.Has`. 내 편에만 적용, 수치 변화 없음. 멀티에서 상대의 선택은 `Skins.Show(tag, race, skin)`, 판 사이에는 `Skins.ClearShown()`. 해금 판단은 게임 코드의 몫. 에디터 메뉴 `LineTactics Art > 크리스마스 스킨 켜기 (시험용)`.
- 길목 건물(목책, 포탑, 신전)도 같은 스킨을 쓴다(`ArtSource/xmas_works.py`).

## 군주 ("나를 지켜라!")

- 국왕 `King`, 마왕 `DemonKing`, 천신 `SkyGod` 전용 시트(`ArtSource/lords.py`). 원래 모습, 크리스마스(`Units/Xmas`), 설날(`Units/Seol`).
- 동작: 대기, 걷기, 공격, 기술(Special), 겁먹음(Scared), 달아남(Flee), 심심함(Idle2), 쓰러짐. `UnitController.monarch` 와 `Protect` 의 상태를 읽어 자동으로 바꾼다.
- 초상 `Icons/Lord_*`(`ArtSource/lord_icons.py`): `Skins.MonarchPortrait(race, skin)`. 정보창에는 자동으로 뜬다.
- 옷장 미리보기: `LineTacticsArt.Skins.MonarchSprite(race, skin, anim, direction, frame)`.

## 설날 스킨

- 휴머닉 갓과 고름(죽으면 복주머니), 데모닉 도깨비 뿔과 색동 갈기(윷가락), 엔젤릭 족두리와 고름(방패연). 걷기는 어깨춤, 사자춤, 부채춤. 수치 변화 없음.
- 유닛 `Units/Seol`(`ArtSource/seol.py`), 건물과 길목 건물 `Buildings/Seol`(`ArtSource/seol_bld.py`): 청사초롱, 오방색 깃발, 복주머니, 방패연.

## 대전 준비(VS) 화면 그림
`Runtime/LTStage.cs`: `Stage.Draw(정사각 영역, 종족, 스킨, 고른 뒤 지난 초, 좌우 뒤집기)`, `Stage.Monarch(...)`(Sprite), `Stage.Backdrop / Vs / Shadow`.
그림은 `Resources/LTArt/Stage`, 굽기는 `ArtSource/stage.py`(군주 9종), `ArtSource/vsart.py`(VS 글자, 그림자, 배경). 설정 창은 오른쪽.

## 건설 단계 그림
`Resources/LTArt/Buildings[/Xmas|/Seol]/{이름}_build.png`(4칸: 터 닦기, 1/4, 절반, 3/4). 굽기 `ArtSource/construct.py bake base|xmas|seol`. 새 건물은 NAMES 에 넣고 굽는다.

## 옷장 정면 그림
`Resources/LTArt/Front[/Xmas|/Seol]/{이름}_{동작}.png`(한 줄). 굽기 `ArtSource/front.py bake base|xmas|seol 이름...`. 새 유닛을 추가하면 함께 굽는다.

## 범위 효과 그림
`Resources/LTArt/Area`(용암, 폭발 2종, 악취, 수정 파열, 내려찍기, 검기, 보호막, 점선 범위). 굽기 `ArtSource/areafx.py`, 연결 `Runtime/LTArea.cs`(AreaFx). 칸 끝이 효과 범위이므로 판정 반지름을 그대로 넘긴다. 도형을 새로 그리지 말고 여기에 추가한다.

## 앱 아이콘
`AppIcon/`(기본, 둥근, 적응형 배경·앞). 굽기 `ArtSource/appicon.py`. `Editor/LTAppIcon.cs`가 기본 아이콘이 비어 있으면 Player Settings 에 넣는다(메뉴 LineTactics Art > 앱 아이콘 적용).

## 팀 색
내 편 파랑, 상대 빨강(색약 모드 주황). `Runtime/LTTeam.cs`(TeamLook)와 `Resources/LTArt/Team/LTTeam.shader`가 그림의 정해 둔 색상만 바꾼다. 원래 모습은 종족 대표 색(휴머닉 파랑, 엔젤릭 하늘, 데모닉 빨강)과 `team` 색(#2f45ff), 스킨은 `team` 색 부분만. 새 그림은 팀이 드러날 곳을 `team` 색으로 칠할 것.

## 바캉스 스킨, 스킨 굽기
`Skins.Summer`. 유닛 `ArtSource/skinbake.py bake summer 이름`(xmas, seol 도 같은 방식, 두 번째 동작 포함), 군주 `lordbake.py`, 건물 `summer_bld.py`. 전체 순서는 `bake2.sh`(이어서 굽기). 스킨 유닛 시트는 0.8 배(군주 0.75). 팀 색은 소품에만(`team`).

## 그림 크기 규칙

- 시트의 가로와 세로는 4의 배수여야 Unity 가 압축한다(아니면 RGBA32 로 남아 메모리를 4배 쓴다). 그림을 구운 뒤에는 항상 `python ArtSource/mult4.py` 를 실행한다.
