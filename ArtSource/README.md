# 그래픽 원본 (굽기 스크립트)

`Assets/LineTacticsArt`의 스프라이트를 만드는 코드입니다. Unity는 이 폴더를 읽지 않습니다.

- 필요: Python 3.13, `bpy`, `numpy`, `pillow`
- 유닛 굽기: `python all.py bake Swordman` (모양 확인은 `test`)
- 건물: `python props.py Castle color`
- 아이콘: `python icons.py`, `python icons2.py`
- 시트 묶기: `python export.py`

스크립트 안의 `/home/user/art` 경로는 사용하는 위치에 맞게 바꿔야 합니다.
