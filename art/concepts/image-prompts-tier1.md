# Tier 1 concept art prompts (for local image models)

Written for Qwen-Image and Z-Image Turbo, but plain enough for any modern text-to-image model. Use each model's recommended sampler, step and guidance settings.

Paste the **style block** at the start of every prompt so the assets share one look. Generate each asset on its own: game assets need clean edges for cut-outs, and separate images make the scale and detail easier to control.

The isometric sketches (`01`–`04`) show the intended proportions. If your setup supports image-to-image or structure guidance, use a sketch as the guide image at moderate strength.

---

## Style block (shared)

> Isometric game asset, 3/4 top-down view at 30 degrees, orthographic camera, hard sci-fi realism, near-future NASA-style engineering, clean hand-painted concept art with crisp edges, soft daylight from the upper left, light dust on surfaces, muted rust-red Mars regolith ground patch only under the object, plain light grey background, no text, no logos

## Negative prompt (shared, if the model supports one)

> text, letters, logos, watermark, people's faces, fantasy, glowing neon, cartoon, toy, perspective distortion, fisheye, cropped object, cluttered background, flags, brand names

---

## 1. Lander: command centre, living space and reactor housing

> [style block], a tall stainless-steel cylindrical crew lander about 9 metres wide and 50 metres tall standing upright on six angled landing legs with round foot pads, pointed nose cone, a band of small dark windows near the top marking the crew cabin, a dark shielding ring low on the hull above the reactor section, four large flat white radiator panels fanning out from the lower hull, a small boxy hatch module on one side near the windows, scorch marks around the base, two tiny astronauts in white suits near one leg for scale

## 2. Habitat module H1

> [style block], a horizontal white cylindrical habitat module 4.6 metres in diameter and 11 metres long resting on four splayed legs with round pads, shallow domed end caps, a rust-orange insulation band around the middle, two pairs of small square windows on the side, a short grey tunnel connector with a dark docking ring on one end, a round dark hatch port on the side for a future airlock, a small grey equipment box on the ground with a cable running up to the hull, one astronaut in a white suit beside it for scale

## 3. Tank farm (now tier 2, T2-01; in tier 1 the gas cylinders sit inside the lander)

> [style block], a small industrial gas storage yard on a 6 by 4 metre grey concrete-like pad: two rows of A-frame steel racks, each row holding two horizontal high-pressure gas cylinders, one row sage-green (nitrogen and argon) and one row white with blue end bands (oxygen), a dark manifold rail along one edge with two red valve boxes, a thin pipe running off towards a habitat out of frame, a small yellow fill station with a hose at the other side

## 4. Utility rover

> [style block], a six-wheeled open-frame utility rover about 6 metres long with big black mesh-tread wheels, a flat off-white chassis deck, two open seats with tall backrests, a small white oxygen bottle behind the seats, a large orange drum-shaped soil oven at the rear, a small blue water tank on the deck, a dark angled bulldozer-style scoop on the front on two hydraulic arms, a flat green radar sled under the nose, a thin comms mast with a small dish, one astronaut in a white suit standing beside it for scale

---

## Approved images

- `04_rover_v1.png`: rover v1, made with GPT image and then edited (radar sled moved under the chassis, oven given a hopper lid). It is the **style reference** for every later asset.

## Lander v1 prompt: rejected

The v1 prompt (four flaps plus four hull radiators, "ogive nose", scale given as a ratio) gave a stubby retro rocket with eight fin shapes and astronauts far too big. Not kept.

## Lander v2 prompt (next to run; GPT image, rover v1 attached as style reference)

Open design question: this version moves the radiators off the hull and into their own ground-mounted rack (a separate sprite). To keep them on the hull instead, add: "four flat white radiator panels hang down from the hull just above the shielding band".

> Using the attached image as the style reference, create a new isometric game asset in exactly the same art style: same 3/4 top-down orthographic camera at about 30 degrees, same soft daylight from the upper left, same realistic weathering and fine mechanical detail, the same rust-red regolith patch under the object and the same plain light grey background.
>
> The subject is a modern, near-future Mars crew lander standing upright after landing: a very tall, very slender brushed stainless-steel cylinder shaped like a grain silo, its height about five and a half times its width. The cylinder runs straight and parallel almost all the way up, and only the top sixth narrows into a short, smooth, gently rounded nose cone. It is not a 1950s rocket: no tail fins, no bulbous nose, no pointed spike.
>
> The camera mostly sees the bare stainless-steel side of the hull. The black hexagonal heat-shield tiles cover the far side, which faces away from the camera, and show only as a dark band along one edge of the silhouette. There are four thin, flat control flaps, all mounted on that far edge: two small ones just below the nose and two larger ones just above the base. They lie almost flush against the hull, like folded wings, and barely stick out.
>
> On the visible steel side, a single row of small square windows runs around the hull just below the nose, and a small boxy airlock module sits below the windows. Near the base there is a dark band of thicker shielding plates. Six slim landing legs with round foot pads splay out from the base, and the regolith around the base is blackened by engine scorch marks.
>
> Scale is critical: the lander towers over everything. Two astronauts in white spacesuits, matching the one in the reference image, stand next to one foot pad and are barely taller than the foot pad itself. The lander is about 28 astronauts tall. Show the whole lander from nose tip to foot pads in a tall portrait image, not cropped. No text, no logos, no flags, no national markings, and not a copy of any real rocket.

## Tips

- **Consistency:** keep the style block word-for-word; change only the object description.
- **Scale:** the astronaut is the scale reference (1.8 m). If the model makes the lander too small, add "towering, dwarfing the astronauts".
- **Cut-outs:** "plain light grey background" makes background removal easy. Remove the "regolith ground patch" phrase if you want a fully isolated object.
- **Real hardware:** nothing here names a real company or vehicle. The lander is a generic stainless-steel design so it stays fictional.
