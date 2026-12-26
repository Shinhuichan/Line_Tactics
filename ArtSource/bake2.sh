#!/bin/sh
# resumable queue of every sheet, four processes. a job is one line: "<marker> <command...>"
cd /home/user/art
{
 for n in $(python3 -c "exec(open('accents.py').read().split('LOW=')[1].split(chr(10))[0].join(['LOW=',''])) ; print(*LOW)"); do echo "base_$n accents.py bake $n"; done
 echo "lord_base_King lordbake.py base King"; echo "lord_base_SkyGod lordbake.py base SkyGod"
 for s in summer xmas seol; do
   for n in King DemonKing SkyGod; do echo "lord_${s}_$n lordbake.py $s $n"; done
   for n in $(cat units.txt); do echo "${s}_$n skinbake.py bake $s $n"; done
 done
 echo "bld_xmas xmas_bld.py bake"; echo "works_xmas xmas_works.py bake"; echo "bld_seol seol_bld.py bake"
 echo "bld_summer summer_bld.py bake"; echo "works_summer summer_bld.py works bake"
 for s in summer xmas seol; do for n in $(cat units.txt) King DemonKing SkyGod; do echo "front_${s}_$n front.py bake $s $n"; done; done
 echo "icons lord_icons.py xmas seol summer"
} | while read m rest; do [ -f done2/$m ] || echo "$m $rest"; done |
 xargs -P4 -I{} sh -c 'set -- {}; m=$1; shift; case $m in bld_*|works_*) export RICH=1;; esac; v/bin/python "$@" > logs2/$m 2>&1 && touch done2/$m'
echo ALL; ls done2 | wc -l
