from bpy_lib import *

reset()


def ring(n, r, z):
    return [(r * cos(2 * pi * i / n), r * sin(2 * pi * i / n), z) for i in range(n)]


axle = (0, 90, 0)
tire = revolve([(0.29, -0.11), (0.31, -0.137), (0.44, -0.137), (0.48, -0.11), (0.48, 0.11), (0.44, 0.137),
                (0.31, 0.137), (0.29, 0.11)], 48)
part('tire', mat('rubber', (0.005, 0.005, 0.005), 0, 0.9), place(tire, rot=axle))
rim = boolean(cyl(0.29, 0.23, segs=48), [cyl(0.265, 0.3, segs=48)])
boolean(rim, [cyl(0.27, 0.02, (0, 0, 0.04), 48)], 'UNION')
boolean(rim, [cyl(0.11, 0.1, (0, 0, 0.04))]
        + [cyl(0.016, 0.1, p, 16) for p in ring(10, 0.145, 0.04)]
        + [cyl(0.04, 0.1, p, 24) for p in ring(8, 0.215, 0.04)])
part('rim', mat('aluminium', (0.448, 0.477, 0.507), 1, 0.35), place(rim, rot=axle))
part('hub', mat('steel', (0.1, 0.107, 0.119), 0.9, 0.45), place(cyl(0.108, 0.08, (0, 0, 0.07), r2=0.07), rot=axle))
part('nuts', mat('chrome', (0.692, 0.711, 0.748), 1, 0.15),
     *[place(cyl(0.022, 0.03, p, 6), rot=axle) for p in ring(10, 0.145, 0.065)])
export()
