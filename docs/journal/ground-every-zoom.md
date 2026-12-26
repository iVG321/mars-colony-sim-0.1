# The ground at every zoom (branch task/ground-every-zoom)

Ivo, 25 December 2026: far zoom is slow, the ground's detail goes too early, paths look too dark from high up, rover tracks shimmer, and a storm
looks painted on. Pictures and films: `docs/shots/ground-zoom` (left main, right new). Distances are the zoom's own metres: the game opens at 46,
five notches out is 140, the furthest is 2,500.

## What it costs

Card milliseconds a frame, RX 6800, 1920x1080, vsync off, full clock.

| zoom, m | 20 | 46 | 80 | 140 | 220 | 400 | 700 | 1000 | 1500 | 2500 |
|---|---|---|---|---|---|---|---|---|---|---|
| 1,000 people, main | 4.0 | 4.4 | 5.5 | 7.0 | 6.8 | 5.7 | 5.6 | 6.0 | 7.9 | 3.8 |
| 1,000 people, new | 4.0 | 4.7 | 5.8 | 4.6 | 4.8 | 4.6 | 3.6 | 2.8 | 2.7 | 2.8 |
| 4 people, main | 3.4 | 3.9 | | 5.3 | | 4.3 | | 5.4 | | 3.2 |
| 4 people, new | 3.2 | 3.5 | 3.8 | 3.4 | 3.0 | 3.5 | 2.8 | 2.2 | 2.2 | 2.3 |

The new 4-people row is from just before the last path and track numbers. Opening a colony builds the ground in about 1.85 s, was 1.0.

## Why far zoom was slow

1. Triangles two or three pixels wide: the card shades such a one several times over (2 to 3 ms). Now squares of 2, 4, 8 and 16 m, and the metre
   squares about buildings only close by. The coarse levels take light and colour from a picture of the land (`GroundSheets`), so craters stay crisp.
2. The corner shade (SSAO) made the card draw all ground twice (1.1 ms) for a shade a few pixels wide. It fades from 80 to 135 m and is then off.
3. Sun shadows were looked up where none could reach (1.2 ms). Off once even the nearest ground in the picture is past 1,500 m.
4. A dozen broad noises on every pixel. Baked once into three sheets with mipmaps.

**The slow spells** are the card's power saving. It drops from 2,265 MHz to 600 to 900, and frames alternate between short and long. With vsync on it
sits there from the start, as 60 frames a second need a third of the card. At 1,000 people and 1,000 m main then averaged 22 ms a frame, now 17.
In the middle zooms the average is better too (140 m: 22 to 19 ms, 400 m: 21 to 18), but the card still drops and frames are still uneven, as at
46 m on main (18, new 19). A frame queue of 3 (project setting `rendering_device/vsync/frame_queue_size`) gives 17 on average at 46, 140 and 400 m, no more even, for a frame
of delay on the mouse. Not switched on.

## What changed in the look

Numbers in `data/stones.json`, `from_high_up` and `ripples`; distances and the storm's pace in `ViewStyle`.

- **Detail**: clumps of stones take over from the grit as it gets too small, in the same drifts; half the mottling stays from far out.
- **Ripples**: two sizes (1.9 and 6.4 m), one wind, in patches: open ground, crater floors, lee of rocks. None on stones, bedrock, cracked ground or
  the base. The old ripples on thick sand turned to the same wind. Two strengths, `pick` 1 soft (now) or 2 strong; `--ripples 2` shows the other.
- **Paths** ease from high up as the ground calms down. **Tracks**: lit and shaded edges go first, a soft dark line stays, faint ones a bit darker.
- **Storm**: plumes hundreds of metres long at some 30 m/s, from the first day; the land's fixed bands fade meanwhile. It stands still on pause and
  goes up to three times as fast with the game.

## Shimmer

Two frames of a slow move, the move taken out, what is left as a share of the contrast (less is steadier):

| | main sunny | new sunny | main low sun | new low sun |
|---|---|---|---|---|
| pan at 80 m | 0.188 | 0.176 | 0.182 | 0.163 |
| pan at 160 m | 0.110 | 0.143 | 0.127 | 0.148 |
| zoom 60 to 260 m | 0.257 | 0.278 | 0.281 | 0.292 |

At 160 m there is more to see than on main's bare ground, and a little more left over, still less than main at 80 m. It comes from the clumps, none of it from the
ripples. No dashes in the tracks. The 80 m row is from just before the last path and track numbers.

## A trap

Without SSAO the engine lays a building's depth down with a plain shader of its own when the material does not write `VERTEX`; it came out a hair
nearer and walls had black holes from 135 m out. `VERTEX *= 1.0` in `parts`, `grate`, `signs` and `yard_post` makes it use the same shader. A new
opaque building shader needs the line too.

## One frame, part by part

`docs/shots/ground-zoom/flame-far.png` (2,500 m) and `flame-140m.png`: graphics card time of one frame, 1,000 people, main (26003bd) above, da52f8d below,
same scale. RX 6800, 1080p, frame rate unlimited, full clock.

- **Timed by the card**: the whole frame, painting the scene, the first look, corner shade, shadows, final touches, sky and marks, HUD.
- **Estimated (dashed, ≈)**: everything inside painting and the first look, from the same view with that part switched off. Parts share work, so they do not
  add up exactly; the rest is hatched as not accounted for (0.20 to 0.50 ms of the painting).
- **Weakest number**: the ground at 2,500 m on the branch. With the ground off the frame is so cheap that the card drops its clock, so it was taken in
  16 short bursts and scaled by the parts that never change (final touches, HUD).

## Next to the painting

`play-height.jpg` and `play-height-vs-painting.jpg`, about the painting's height and angle, sunny. What still differs, ground only:

- **Roads**: the painting's are wide, paler than the ground, with crisp twin ruts and raised edges. Ours are thin, darker, soft, without ruts from here.
- **Relief**: the painting has long low swells with lit crests and shaded sides, and many small lit stones. Ours is flatter and more even.
- **Colour**: the painting is redder and varies more; ours is browner, and darker around the base.
