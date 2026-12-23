# HALE-9's photo album (2026-12-23)

Ivo, for the night: "make use of it. Be creative like you were with the main menu". The idea (the coordinator's, not Ivo's): HALE-9 quietly takes a
picture when something worth remembering happens, and keeps it with one dry line.

SOUL line: "Watch the base grow and your design hum." You look back at sol 1 on sol 300.

## How it works

- `data/album.json` holds all of it: which moments count (`when`), what the picture is of (`about`), how it is framed (`shots`: lens, height, light,
  how many people), the lines, how long HALE-9 waits for a good one. `src/Data/Album.cs` reads it. A new moment is a line there.
- `game/GameSession.Album.cs` sees the moment in the snapshot, waits for the light, and asks for an angle every 0.3 s of real time.
- `Composer.cs` walks round the subject: 24 sides, two heights. It asks what a photographer would: is a wall in the way, who is in it and are they big
  enough, where is the Sun, what stands behind, is there junk in the corner. Under the mark: no picture. It works on boxes near by, on another thread.
- `PhotoEye.cs` draws the scene once off the screen, then looks at the result: too dark, too bright, nothing to see, a dead pixel: thrown away.
- Group portraits are staged. The colonists line up (`PhotoCast.cs`) only in the hidden camera's frame; in the run they never left their work. Everybody
  keeps their place, so after a death the next portrait has a gap.
- `PhotoBook.cs` keeps the prints as jpgs beside the saves (`albums/<start>-<seed>/`, 60 a colony, 12 colonies). An older save shows only the pictures that
  fit its log. No save format change.
- `AlbumScreen.cs`: the print that slides in, the album (F2, the Log tab, or a photo line in the log), "Go there", and the row on the end screen.

## Checked

- Both starts with the hint player to sol 300 on the merged code: 0 deaths, ledgers balanced. Build check and save check pass.
- Every logged moment of runs on both starts was photographed and looked at. Pictures into rooms with the roof off were poor and are gone.
- 1000 people, 4,000 buildings: a look costs the frame about 1 ms (the first 8); taking a picture about 30 ms of layer work on a busy cloud machine, plus the
  drawing. That is a skipped frame or two, once every few sols. Not measured on Penka.

## Not checked

- No colony in any run had a baby, so the birth picture was only tried by forcing it.

## To try it

- `--album-check DIR` photographs every save in DIR (made with the runner's `--save-moments DIR`) without drawing the window; `--only TEXT`,
  `--album-moment ID,...`. `--album-log` prints what HALE-9 thinks of its angles.
