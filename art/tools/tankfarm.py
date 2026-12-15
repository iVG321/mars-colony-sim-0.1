from iso import Scene

PAD = (150, 146, 140)
FRAME = (88, 90, 96)
N2 = (120, 132, 118)     # buffer gas cylinders
O2 = (228, 232, 238)     # oxygen cylinders
BLUE = (60, 110, 175)
VALVE = (190, 60, 50)

s = Scene(1200, 820, 74, (660, 450))
# pad 6 m x 4 m
s.box(-3, -2, 0, 6, 4, 0.12, PAD)
# rack: two A-frames per row
for y in (-1.2, 1.2):
    for x in (-2.2, 2.2):
        s.beam((x, y - 0.5, 0.12), (x, y, 1.3), 0.08, FRAME)
        s.beam((x, y + 0.5, 0.12), (x, y, 1.3), 0.08, FRAME)
    s.beam((-2.4, y, 1.3), (2.4, y, 1.3), 0.08, FRAME)
# cylinders: 0.2 m3 each (r 0.22 m, 1.3 m long) at 20 MPa
rows = [(-1.2, N2, "N2"), (1.2, O2, "O2")]
for y, col, name in rows:
    for x in (-1.6, 0.2):                       # two 0.2 m3 cylinders per gas = 0.4 m3
        s.cyl((x, y, 1.0), 'x', 0.22, 1.3, col, n=24)
        s.cyl((x + 1.3, y, 1.0), 'x', 0.22, 0.12, col, n=24, r1=0.08)
        s.cyl((x, y, 1.0), 'x', 0.225, 0.1, BLUE if name == "O2" else (80, 90, 80), n=24, caps=False, bias=0.1)
# manifold and valves
s.box(2.55, -1.6, 0.12, 0.35, 3.2, 0.25, FRAME)
s.beam((2.6, -1.2, 1.0), (2.75, -1.2, 0.37), 0.06, (170, 170, 175))
s.beam((2.6, 1.2, 1.0), (2.75, 1.2, 0.37), 0.06, (170, 170, 175))
s.box(2.55, -0.55, 0.37, 0.4, 0.4, 0.35, VALVE)    # buffer valve
s.box(2.55, 0.25, 0.37, 0.4, 0.4, 0.35, VALVE)     # emergency O2 valve
# line toward the habitat, and rover fill point
s.beam((2.9, 0.0, 0.3), (5.5, 2.5, 0.3), 0.1, (170, 170, 175))
s.box(-3.6, 1.6, 0.0, 0.5, 0.5, 0.9, (205, 150, 40))
s.beam((-3.35, 1.85, 0.9), (-2.2, 1.2, 1.0), 0.05, (170, 170, 175))
s.human(-4.4, 3.4)

s.label((-1.0, -1.2, 1.22), "Buffer gas: 120 kg N₂/Ar in 2 cylinders", dx=-40, dy=-90, bold=True)
s.label((0.8, 1.2, 1.22), "O₂ reserve: 100 kg in 2 cylinders, ~25 sols", dx=150, dy=-120, bold=True)
s.label((2.75, -0.35, 0.72), "Buffer valve: holds 81 kPa", dx=20, dy=-70)
s.label((2.75, 0.45, 0.72), "Emergency O₂ valve: opens below 145 mmHg", dx=-40, dy=150)
s.label((5.0, 2.0, 0.3), "Line to the habitat", dx=40, dy=40)
s.label((-3.35, 1.85, 0.9), "Rover suit-oxygen fill point", dx=30, dy=110)
s.render("../concepts/03_tank_farm.png", "T2-01 Tank Farm (early concept sketch, tier 2)",
         "Moved to tier 2. Shown at tier 1 scale; in tier 1 these cylinders sit inside the lander")
print("ok")
