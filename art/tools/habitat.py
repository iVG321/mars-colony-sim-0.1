import math
from iso import Scene

WHITE = (232, 228, 218)
BAND = (196, 112, 52)
DARK = (70, 72, 78)
GLASS = (40, 60, 85)

s = Scene(1200, 820, 44, (640, 540))
R, L, Z = 2.3, 11.0, 2.9          # radius, length, axis height: 2.3² × π × 11 ≈ 183 m³
x0 = -L / 2
# legs and footpads
for xx in (x0 + 1.5, x0 + L - 1.5):
    for yy in (-1.5, 1.5):
        s.beam((xx, yy, Z - 1.6), (xx + (0.4 if xx > 0 else -0.4), yy * 1.3, 0.1), 0.25, DARK)
        s.cyl((xx + (0.4 if xx > 0 else -0.4), yy * 1.3, 0), 'z', 0.45, 0.15, DARK, n=16)
# hull
s.cyl((x0, 0, Z), 'x', R, L, WHITE, n=48)
# end domes (shallow)
s.cyl((x0 + L, 0, Z), 'x', R, 0.9, WHITE, r1=1.2, n=48)
s.cyl((x0, 0, Z), 'x', R, -0.0001, WHITE, n=48, caps=False)
s.cyl((x0 - 0.9, 0, Z), 'x', 1.2, 0.9, WHITE, r1=R, n=48, caps=False)
# insulation band
s.cyl((x0 + 4.6, 0, Z), "x", R + 0.03, 1.8, BAND, n=48, caps=False, bias=0.4)
# windows (visible +y side)
for xx in (x0 + 1.6, x0 + 2.6, x0 + 8.0, x0 + 9.0):
    a = math.radians(75)
    yy, zz = (R + 0.02) * math.sin(a), Z + (R + 0.02) * math.cos(a) - 1.6
    s.panel([(xx, R + 0.03, Z + 0.1), (xx + 0.6, R + 0.03, Z + 0.1), (xx + 0.6, R + 0.03, Z + 0.8), (xx, R + 0.03, Z + 0.8)], GLASS, bias=3)
# connector tunnel toward the lander (-x end) and docking ring
s.cyl((x0 - 0.9 - 3.0, 0, Z), 'x', 0.9, 3.0, (205, 205, 200), n=32)
s.cyl((x0 - 0.9 - 3.4, 0, Z), 'x', 1.1, 0.4, DARK, n=32)
# future airlock port on +y side
s.cyl((x0 + 6.5, R - 0.3, Z - 0.6), 'y', 0.75, 0.6, DARK, n=28)
# small external equipment box (habitat systems)
s.box(x0 + 8.6, R + 0.6, 0, 1.4, 0.9, 1.0, (150, 152, 158))
s.beam((x0 + 9.3, R + 1.0, 1.0), (x0 + 9.3, R * 0.6, Z - 1.8), 0.15, DARK)
# person for scale
s.human(x0 + 4.0, 4.6)

s.label((x0 + 3.0, 0.5, Z + R), "Pressurised module, 180 m³; habitat systems 2 kW inside", dx=60, dy=-50, bold=True)
s.label((x0 + 5.5, R * 0.7, Z + R * 0.7), "Insulated shell, U = 0.3 W/m²K", dx=150, dy=-40)
s.label((x0 + 9.3, R + 0.03, Z + 0.45), "Windows", dx=90, dy=-10)
s.label((x0 - 3.2, 0, Z + 0.9), "Connector to the lander cabin", dx=20, dy=-80)
s.label((x0 + 6.5, R + 0.3, Z - 0.6), "Port for a future airlock", dx=130, dy=60)
s.label((x0 + 9.3, R + 1.0, 1.0), "Power and data junction", dx=90, dy=40)
s.label((x0 + 4.0, 4.6, 1.9), "1.8 m", dx=60, dy=10)
s.render("../concepts/02_habitat_h1.png", "Habitat module H1 (concept sketch)",
         "Pre-deployed by robots. 4.6 m diameter, 11 m long; leaks 1% of its air per sol")
print("ok")
