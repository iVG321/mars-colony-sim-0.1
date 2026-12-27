#!/bin/bash
# The card pictures, taken from the game's own models: tools/thumbs.sh GODOT OUT [KIND...]
# Writes OUT/raw/KIND.png (512 px), then game/art/thumbs/MODEL.png (128) and MODEL@2x.png (256). Needs ImageMagick. Without kinds: every model.
set -e
G=$1; OUT=$2; shift 2; cd "$(dirname "$0")/.."; mkdir -p "$OUT"
python3 - "$OUT" "$@" > "$OUT/list.txt" <<'P'
import glob, json, sys
want, seen = sys.argv[2:], {}
for f in sorted(glob.glob('data/buildings/*.json')):
    d = json.load(open(f))
    for k, b in (d.get('buildings') or d).items():
        m = isinstance(b, dict) and ((b.get('header') or {}).get('model') or b.get('model'))
        if m and m not in seen and (not want or k in want or m in want): seen[m] = k
for k, v in json.load(open('data/vehicles.json'))['kinds'].items():
    if not want or k in want: seen[v['header']['model']] = k
for m in ('lander', 'drop_capsule', 'site_sky_crane', 'site_backshell', 'site_heat_shield', 'site_meteorite', 'site_outcrop'):
    if not want or m in want: seen[m] = m
seen.pop('cable', None)   # drawn as a line between two points, it has no model
close = {'kilopower': ',0,0,3.4,0.9', 'charging_pad': ',0,-11,4.5', 'reactor_radiator': ',0,-6,3.4', 'wind_turbine': ',0,0,11.5,31', 'wind_spiral': ',0,0,12.5,18'}
for m, k in seen.items(): print(k + close.get(m, ''), m)
P
steps="wait:6"; first=""
while read -r kind model; do first=${first:-$kind}; steps="$steps;thumb:$kind;shot:$model"; done < "$OUT/list.txt"
"$G" --path game --audio-driver Dummy --resolution 512x512 -- --play --seed 7 --skip-to 0.11 --speed 0 --thumb "$first" --shots "$OUT" --press "$steps;quit"
while read -r kind model; do
  convert "$OUT/$model.png" -resize 256x256 -unsharp 0x0.6+0.5 "game/art/thumbs/$model@2x.png"
  convert "$OUT/$model.png" -resize 128x128 -unsharp 0x0.6+0.5 "game/art/thumbs/$model.png"
done < "$OUT/list.txt"
