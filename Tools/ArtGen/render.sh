#!/bin/bash
# 사용: Tools/ArtGen/render.sh  → Assets/_Project/Art/Dream/ 에 부품 PNG 생성 (Google Chrome 필요)
cd "$(dirname "$0")"
CH="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
OUT="$(cd ../.. && pwd)/Assets/_Project/Art/Dream"; mkdir -p "$OUT"
render(){ name=$1; w=$2; h=$3; sc=$4
 "$CH" --headless=new --disable-gpu --hide-scrollbars --default-background-color=00000000 --force-device-scale-factor=$sc --window-size=$w,$h --allow-file-access-from-files --virtual-time-budget=3000 --screenshot="$OUT/$name.png" "file://$PWD/parts.html?part=$name" >/dev/null 2>&1
 echo "$name: $(file "$OUT/$name.png" | sed 's/.*: //')"; }
render bg 1920 1080 1
render board_color 1040 700 2
render board_gray 1040 700 2
render furn_color 1040 700 2
render furn_gray 1040 700 2
for n in r open close dc; do render item_$n 126 126 3; done
render goal 168 168 3
render beam 84 420 2
render start 84 84 3
render player 168 168 3
render hint_box 84 84 2
render hint_arrow 40 40 3
for k in 0 1 2; do render note_$k 110 80 3; done
