from iso import Scene

BODY = (226, 222, 210)
DARK = (62, 64, 70)
TYRE = (52, 52, 56)
ORANGE = (214, 120, 40)
O2 = (235, 238, 242)
BLUE = (70, 120, 180)

s = Scene(1200, 820, 82, (600, 430))
# wheels: 6 x r 0.5 m
for x in (-1.7, 0.0, 1.7):
    for y in (-1.45, 1.1):
        s.cyl((x, y, 0.5), 'y', 0.5, 0.35, TYRE, n=28)
        s.cyl((x, y - 0.01, 0.5), 'y', 0.22, 0.37, (150, 150, 155), n=16, caps=True, bias=0.05)
# chassis
s.box(-2.3, -1.1, 0.75, 4.6, 2.2, 0.35, BODY)
s.box(-2.3, -1.1, 0.55, 4.6, 2.2, 0.2, DARK)                 # battery tray, 50 kWh
# seats with backrests (2 crew)
for y in (-0.75, 0.15):
    s.box(0.0, y, 1.1, 0.7, 0.6, 0.15, DARK)
    s.box(-0.1, y, 1.1, 0.12, 0.6, 0.8, DARK)
# suit oxygen bottle (5 kg O2) behind seats
s.cyl((-0.55, -0.25, 1.25), 'z', 0.18, 0.75, O2, n=20)
s.cyl((-0.55, -0.25, 2.0), 'z', 0.18, 0.12, O2, n=20, r1=0.06)
# soil oven drum and condenser at the rear
s.cyl((-2.1, -0.7, 1.55), 'y', 0.42, 1.4, ORANGE, n=28)
s.box(-2.2, -0.9, 1.1, 0.9, 1.8, 0.1, DARK)
s.cyl((-1.25, 0.85, 1.25), 'x', 0.2, 0.8, BLUE, n=18)            # 50 kg water tank
# front scoop
s.panel([(2.3, -1.0, 0.95), (2.3, 1.0, 0.95), (3.0, 1.0, 0.25), (3.0, -1.0, 0.25)], DARK)
s.panel([(3.0, -1.0, 0.25), (3.0, 1.0, 0.25), (3.25, 1.0, 0.1), (3.25, -1.0, 0.1)], (110, 112, 118))
s.beam((1.9, -0.8, 1.1), (2.6, -0.8, 0.7), 0.1, DARK)
s.beam((1.9, 0.8, 1.1), (2.6, 0.8, 0.7), 0.1, DARK)
# ground-penetrating radar sled under the nose
s.box(1.6, -0.6, 0.3, 0.6, 1.2, 0.12, (90, 140, 90))
# comms mast
s.beam((-1.6, 0.6, 1.1), (-1.6, 0.6, 2.6), 0.06, DARK)
s.cyl((-1.6, 0.6, 2.6), 'z', 0.25, 0.08, (225, 225, 220), n=16, r1=0.05)
s.human(-0.8, 3.4)

s.label((0.3, 0.45, 1.25), "2 seats: crew ride in suits (unpressurised)", dx=170, dy=-40, bold=True)
s.label((-0.55, -0.25, 1.9), "Suit O₂ top-up: 5 kg bottle (~140 person-hours)", dx=20, dy=-140)
s.label((-2.4, -0.4, 1.9), "Soil oven: up to 10 kg water per sol", dx=-90, dy=-60)
s.label((-1.25, 0.85, 1.45), "Water tank, 50 kg", dx=-140, dy=40)
s.label((2.9, 0.0, 0.5), "Scoop: up to 500 kg regolith per sol", dx=40, dy=-60)
s.label((1.9, 0.0, 0.36), "Ground-penetrating radar (finds ice)", dx=80, dy=110)
s.label((0.0, -1.1, 0.65), "Battery 50 kWh", dx=-150, dy=110)
s.render("../concepts/04_rover.png", "Utility rover (concept sketch)",
         "Pre-deployed. Six wheels, about 6.5 m long with the scoop; transport, prospecting and rudimentary water mining")
print("ok")
