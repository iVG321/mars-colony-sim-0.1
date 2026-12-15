import math
from iso import Scene

STEEL = (196, 200, 206)
DARK = (70, 72, 78)
RAD = (236, 236, 232)
GOLD = (205, 160, 60)
GLASS = (40, 60, 85)

s = Scene(1100, 1450, 21, (560, 1290))
R = 4.5
# reactor section (bottom) with shadow shield ring
s.cyl((0, 0, 3.0), 'z', R, 7.0, (150, 150, 155))
s.cyl((0, 0, 10.0), 'z', R + 0.25, 1.2, DARK)                  # shadow shield band
# propellant / tank section
s.cyl((0, 0, 11.2), 'z', R, 24.0, STEEL)
# crew section
s.cyl((0, 0, 35.2), 'z', R, 8.0, (214, 217, 222))
# nose cone
s.cyl((0, 0, 43.2), 'z', R, 9.0, STEEL, r1=0.6)
s.cyl((0, 0, 52.2), 'z', 0.6, 0.6, STEEL, r1=0.0)
# engine skirt
s.cyl((0, 0, 1.6), 'z', R * 0.85, 1.4, DARK, r1=R)

# windows on the crew section, on the visible side
for k, ang in enumerate([20, 35, 50, 65, 80]):
    a = math.radians(ang)
    cx, cy = (R + 0.02) * math.cos(a), (R + 0.02) * math.sin(a)
    tx, ty = -math.sin(a), math.cos(a)
    for zz in (38.0, 40.6):
        w, h = 0.55, 1.1
        s.panel([(cx - tx * w, cy - ty * w, zz), (cx + tx * w, cy + ty * w, zz),
                 (cx + tx * w, cy + ty * w, zz + h), (cx - tx * w, cy - ty * w, zz + h)], GLASS, bias=2)

# radiator fins (reactor waste heat) on two sides
for ang in (0, 90, 180, 270):
    a = math.radians(ang)
    ux, uy = math.cos(a), math.sin(a)
    r0, r1 = R + 0.1, R + 5.5
    for z0, z1 in ((3.5, 9.5),):
        s.panel([(ux * r0, uy * r0, z0), (ux * r1, uy * r1, z0 + 1.0), (ux * r1, uy * r1, z1 + 4.0), (ux * r0, uy * r0, z1 + 4.0)], RAD, bias=0.5)

# landing legs
for ang in (30, 90, 150, 210, 270, 330):
    a = math.radians(ang)
    top = (R * math.cos(a), R * math.sin(a), 6.0)
    foot = ((R + 3.2) * math.cos(a), (R + 3.2) * math.sin(a), 0.15)
    s.beam(top, foot, 0.45, DARK)
    s.cyl((foot[0], foot[1], 0.0), 'z', 0.9, 0.25, DARK, n=20)

# hatch and connector stub toward the habitat (+x side)
s.box(R - 0.2, -1.0, 36.0, 0.5, 2.0, 2.4, (120, 125, 135))
s.box(R + 0.3, -0.6, 36.4, 2.2, 1.2, 1.6, (205, 205, 200))
# antenna dish on the nose

# people for scale
s.human(9.5, 3.0)
s.human(10.3, 4.2)

s.label((0, 2.0, 52.0), "Nose: comms and avionics", dx=60, dy=-10)
s.label((R * math.cos(0.8), R * math.sin(0.8), 40.0), "Crew cabin 300 m³ (sealed, shelter)", dx=70, dy=-40, bold=True)
s.label((R * math.cos(0.8), R * math.sin(0.8), 22.0), "Tank section (empty after landing)", dx=80, dy=0)
s.label((R * math.cos(1.4), R * math.sin(1.4), 10.6), "Shadow shield", dx=-60, dy=-40)
s.label((0.5, R + 3.0, 8.0), "Radiators (reactor waste heat)", dx=-80, dy=60)
s.label((R * math.cos(0.4), R * math.sin(0.4), 6.0), "Reactor 10 kWe in the hull", dx=120, dy=40, bold=True)
s.label((9.9, 3.6, 1.9), "Crew, 1.8 m", dx=80, dy=-20)
s.render("../concepts/01_lander.png", "Wayfarer lander (concept sketch)",
         "Command centre, living space and reactor housing. About 9 m wide, 52 m tall")
print("ok")
