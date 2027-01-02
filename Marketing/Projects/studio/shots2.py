from lib import *
C=[]; add=lambda *a,**k: C.append(clip(*a,**k))
S=dict(at="straight",weather="sunny")
# 06 INSURANCE: the driver is on the phone in the aisle, nobody is at the wheel
PH=[A("crew0","bus",x=0.0,z=0.30,pose="idle",look="cam",id=1)]
add("c_drv","actor",9,drive="cruise",speed=30,noDriver=True,riders=5,cast=PH,from_=(0.15,1.5,1.75),to=(0,1.35,0),fov=46,hand=1.0,cues=[Q(0,"idle",0,"Phone",20),Q(2,"look",0,"point",x=-35,y=0),Q(4,"look",0,"cam"),Q(6.5,"face",0,"Scared")],**S)
add("c_drv2","actor",9,drive="cruise",speed=30,noDriver=True,riders=5,cast=PH,from_=(-0.35,1.45,1.3),to=(0,1.42,0),fov=46,hand=1.0,cues=[Q(0,"idle",0,"Phone",20),Q(4,"face",0,"Scared"),Q(4,"look",0,"point",x=40,y=0)],**S)
add("c_seat","mounted",6,drive="swerve",value=0.35,speed=38,noDriver=True,riders=0,from_=(0.35,1.6,0.90),to=(-0.66,1.1,0.86),fov=66,hand=1.5,**S)
add("c_away","chase",6,drive="swerve",value=0.7,speed=45,noDriver=True,traffic=True,riders=10,from_=(0.8,2.3,15),to=(0,1.6,4),fov=54,lag=0.25,**S)
add("c_back","chase",6,drive="swerve",value=0.9,speed=55,noDriver=True,riders=10,from_=(1.5,3.4,-17),to=(0,1.6,0),fov=56,lag=0.3,**S)
add("c_ram","chase",9,at="wall",value=60,drive="ram",riders=10,weather="rain",from_=(-8,4,-9),to=(0,2,9),fov=62,lag=0.1)
add("c_ram2","chase",9,at="wall",value=60,drive="ram",riders=10,weather="golden_hour",from_=(6,3,-12),to=(0,2,9),fov=60,lag=0.1)
add("c_lie","mounted",6,drive="swerve",value=1.0,speed=45,riders=16,allStand=True,from_=(0.0,2.0,0.5),to=(0,0.4,-0.1),fov=72,**S)
# 07 THE SLEEPER
Z=lambda **k:[A("sally","bus",**{**dict(x=0.0,z=0.3,pose="sleep",face="Asleep"),**k})]
DUSK=dict(at="straight",weather="golden_hour")
add("s_wide","actor",6,drive="cruise",speed=35,riders=6,cast=Z(),from_=(0.35,1.7,3.0),from2=(0.2,1.6,2.4),to=(0,1.0,0),fov=58,**DUSK)
add("s_brake","actor",6,drive="cruise",speed=52,riders=16,cast=Z(),from_=(0.0,1.5,1.9),to=(0,1.05,0),fov=60,cues=[Q(1.0,"brake",value=7)],**DUSK)
add("s_ram","actor",9,at="wall",value=60,drive="ram",riders=14,weather="golden_hour",cast=Z(),from_=(0.3,1.6,2.0),to=(0,1.0,-0.2),fov=64)
add("s_cu","actor",6,drive="cruise",speed=30,riders=4,cast=Z(),from_=(0.25,0.95,1.25),to=(0,1.05,0),fov=44,fov2=36,**DUSK)
add("s_wake","actor",7,drive="roll",riders=0,cast=Z(pose="idle",face="Asleep",look="none"),from_=(0.1,1.45,1.5),to=(0,1.38,0),fov=44,fov2=38,cues=[Q(1.0,"face",0,"Calm"),Q(2.0,"look",0,"point",x=50,y=0),Q(3.4,"look",0,"cam"),Q(4.2,"face",0,"Scared")],**DUSK)
write("shots2.json",C)
