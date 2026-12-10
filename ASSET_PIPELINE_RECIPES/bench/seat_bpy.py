from bpy_lib import *

reset()
steel = mat('steel', (0.171, 0.187, 0.214), 0.9, 0.35)
fabric = mat('fabric', (0.01, 0.033, 0.171), 0, 0.9)
plastic = mat('plastic', (0.004, 0.004, 0.004), 0, 0.6)
part('plate', steel, box((0.3, 0.3, 0.012), (0, 0, 0.006)))
part('pedestal', steel, cyl(0.035, 0.36, (0, 0, 0.192)))
part('bolts', steel, *[cyl(0.012, 0.008, (x, y, 0.016), 6) for x in (-0.12, 0.12) for y in (-0.12, 0.12)])
part('pan', fabric, box((0.44, 0.42, 0.07), (0, 0, 0.407), bevel=0.02))
part('back', fabric, box((0.44, 0.07, 0.55), (0, 0.215, 0.7), (-8, 0, 0), bevel=0.02))
part('handle', plastic, tube([(-0.16, 0.255, 0.93), (-0.16, 0.265, 1.02), (0.16, 0.265, 1.02), (0.16, 0.255, 0.93)], 0.014))
export()
