from lib import *
C=[]; add=lambda *a,**k: C.append(clip(*a,**k))
# ---------------- V1 LAST BUS
N=dict(weather="night",at="straight",noLife=True)
add("n_ext","chase",5,drive="cruise",speed=30,from_=(-7,2.2,15),from2=(-6,2.0,12),to=(0,1.6,0),fov=50,hand=1.2,**N)
DR=dict(from_=(0.35,1.5,1.0),to=(-0.66,1.28,0.80),fov=46,hand=1.0)
add("n_drv1","mounted",6,drive="cruise",speed=24,cues=[Q(3.2,"driverlook",x=38,y=-10),Q(4.9,"driverlook",x=0,y=0)],**DR,**N)
add("n_drv2","mounted",6,drive="cruise",speed=24,cues=[Q(0.5,"driverlook",x=38,y=-10),Q(1.6,"driverface",arg="Scared"),Q(4.2,"driverlook",x=0,y=6),Q(4.4,"driverface",arg="Calm")],**DR,**N)
MI=dict(from_=(0.1,1.95,0.66),to=(0,1.0,-0.5),fov=52)
G=lambda **k:[A("gertrude","bus",yaw=0,pose="idle",look="cam",**k)]
add("n_mir0","mounted",3,drive="cruise",speed=24,**MI,**N)
add("n_mir1","mounted",3,drive="cruise",speed=24,cast=G(x=0,z=-0.72),**MI,**N)
add("n_mir2","mounted",3,drive="cruise",speed=24,cast=G(x=0,z=-0.02),**MI,**N)
add("n_rev","mounted",9,drive="cruise",speed=18,cast=[A("gertrude","bus",x=-0.06,z=0.69,yaw=-20,pose="idle",look="cam")],from_=(0.22,1.5,1.02),to=(-0.5,1.2,0.70),fov=66,hand=1.0,
    cues=[Q(1.2,"driverlook",x=72,y=4),Q(1.6,"driverface",arg="Scared"),Q(1.2,"look",0,"driver")],**N)
add("n_gert","actor",5,drive="cruise",speed=18,cast=[A("gertrude","bus",x=0.05,z=0.40,yaw=0,pose="idle",look="cam")],from_=(0.0,1.35,1.5),to=(0,1.2,0),fov=44,fov2=33,**N)
crowd=["karen","chad","carl","brad","tina","zed","sid","stan","ian","cathy","frank","gertrude"]
crowd=["gertrude","tina","ian","karen","carl","cathy","zed","sid","frank","stan","brad","chad"]
CR=[A(n,"bus",x=[-0.42,0.42,0.0][i%3],z=0.34-0.085*i,pose="idle",look="cam",id=9000+i*4) for i,n in enumerate(crowd)]
add("n_all","mounted",5,drive="cruise",speed=18,cast=CR,from_=(0.05,2.02,0.72),to=(0,1.05,0.0),fov=64,fov2=54,**N)
add("n_karen","actor",4,drive="cruise",speed=18,cast=[CR[3]],pick=0,from_=(0.05,1.5,1.0),to=(0,1.42,0),fov=50,**N)
add("n_flee","planted",5,drive="swerve",value=0.5,speed=50,from_=(-4,1.3,22),to=(0,1.5,0),fov=48,hand=2,**N)
# ---------------- V2 INTERVIEW (the pavement, the bus parked behind the interviewer)
I=dict(at="300",drive="roll",noLife=True,weather="sunny")
IV=[A("stan","road",x=4.7,y=0.15,z=11,yaw=0,pose="idle",look="actor1"),A("crew0","road",x=4.7,y=0.15,z=12.5,yaw=180,pose="idle",look="actor0")]
add("i_two","road",7,cast=IV,from_=(0.5,1.55,11.75),from2=(1.0,1.5,11.75),to=(4.7,1.15,11.75),fov=54,cues=[Q(0.6,"flourish",0,"Nod",1.2)],**I)
add("i_hr","actor",8,cast=IV,pick=0,from_=(-0.4,1.55,1.75),to=(0.02,1.33,0),fov=40,hand=0.8,cues=[Q(1,"flourish",0,"Nod",1.2),Q(4,"flourish",0,"ShakeHead",1.2)],**I)
add("i_drv","actor",8,cast=IV,pick=1,from_=(0.4,1.5,1.75),to=(-0.02,1.35,0),fov=40,hand=0.8,cues=[Q(0.3,"flourish",1,"Nod",1.0),Q(2.5,"face",1,"Delighted"),Q(4,"face",1,"Calm"),Q(5,"look",1,"point",x=-25,y=0)],**I)
add("i_reveal","road",9,cast=IV,batter=True,noDriver=True,riders=16,allStand=True,from_=(6.0,2.1,15.6),from2=(5.9,2.0,15.1),to=(2.0,1.5,4),fov=54,cues=[Q(1.2,"turn",0,x=-165,value=0.9),Q(1.2,"look",0,"bus")],**I)
add("i_trap","road",5,batter=True,noDriver=True,riders=22,allStand=True,from_=(1.6,1.9,11.5),from2=(1.2,1.9,10.4),to=(0.2,1.8,5),fov=50,**I)
add("i_hr2","actor",6,cast=IV,pick=0,batter=True,from_=(-0.4,1.55,1.75),to=(0.02,1.33,0),fov=40,fov2=34,cues=[Q(3.0,"flourish",0,"Nod",1.0)],**I)
IN=dict(from_=(0.0,2.0,0.72),to=(0,0.75,-0.25),fov=78)
add("i_fb1in","mounted",5,at="straight",drive="swerve",value=1.0,speed=45,riders=16,allStand=True,hand=3,cues=[Q(0,"crowdface",arg="Scared")],**IN)
add("i_fb1out","chase",5,at="straight",drive="swerve",value=0.9,speed=50,traffic=True,riders=8,from_=(5,3.2,17),to=(0,1.4,0),fov=58,lag=0.2)
add("i_fb2","chase",9,at="wall",value=60,drive="ram",riders=12,from_=(7,6.0,-15),to=(0,2.0,9),fov=64,lag=0.1,hand=1)
add("i_fb3","mounted",7,at="straight",drive="swerve",value=0.25,speed=45,riders=16,allStand=True,from_=(0.0,2.1,0.05),to=(0,0.3,0.62),fov=76,weather="golden_hour")
add("i_fb3b","mounted",7,at="straight",drive="swerve",value=0.25,speed=45,riders=16,allStand=True,from_=(0.0,2.05,0.98),to=(0,0.2,0.45),fov=78,weather="golden_hour")
# ---------------- V3 THE COMMUTER (nature documentary)
D=dict(at="stop1",weather="rain",noLife=True)
K=lambda **k:[A("zed","road",**{**dict(x=4.4,y=0.15,z=0,yaw=-90,pose="idle",look="none"),**k})]
add("d_wide","road",5,offset=-120,cast=K(),from_=(-4.5,1.5,9),from2=(-4.0,1.5,8),to=(4.6,1.5,0),fov=29,**D)
add("d_cu","actor",6,offset=-120,cast=K(),from_=(0.4,1.6,1.7),from2=(0.3,1.6,1.5),to=(0,1.45,0),fov=42,cues=[Q(1,"idle",0,"Watch",3.5)],**D)
add("d_ear","actor",6,offset=-120,cast=K(),from_=(0.3,1.6,1.6),to=(0,1.5,0),fov=40,cues=[Q(0.8,"look",0,"point",x=60,y=-4),Q(2.0,"face",0,"Delighted")],**D)
add("d_hail","road",7,offset=-62,drive="cruise",speed=34,cast=K(x=3.9,yaw=-150,look="bus",face="Delighted"),from_=(4.9,1.7,3.4),from2=(4.7,1.65,2.9),to=(2.4,1.6,-8),fov=52,cues=[Q(0.3,"play",0,"react_cheer",2.4),Q(2.8,"play",0,"react_cheer",2.4),Q(5.3,"play",0,"react_cheer",2.0)],**D)
add("d_hailf","actor",5,offset=-120,cast=K(x=3.9,yaw=-120,look="none",face="Delighted"),from_=(0.5,1.3,2.5),to=(0,1.4,0),fov=50,cues=[Q(0.3,"play",0,"react_cheer",2.4),Q(2.8,"play",0,"react_cheer",2.0)],**D)
add("d_cab","mounted",5,offset=-62,drive="cruise",speed=34,cues=[Q(1.0,"driverlook",x=62,y=0),Q(2.6,"driverlook",x=0,y=0)],**DR,**D)
add("d_sad","actor",6,offset=-120,cast=K(),from_=(0.0,1.55,1.7),to=(0,1.45,0),fov=44,fov2=38,cues=[Q(0,"face",0,"Scared"),Q(1.4,"face",0,"Calm"),Q(1.4,"look",0,"down")],**D)
add("d_second","road",20,offset=-45,drive="visit",value=2.2,speed=28,riders=10,settle=4,cast=K(x=4.6,z=6.5,yaw=80),from_=(8.0,1.7,7.3),from2=(7.7,1.7,7.2),to=(3.6,1.4,6.2),fov=54,cues=[Q(0,"idle",0,"Phone",16)],**D)

# ---------------- V4 REVIEWS
S=dict(at="straight",weather="day:0.62")
add("r_karen","mounted",5,drive="swerve",value=1.0,speed=48,riders=14,allStand=True,cast=[A("karen","bus",x=-0.1,z=0.36,pose="angry_idle",face="Angry",look="cam")],from_=(0.1,1.75,0.56),to=(0,1.25,0.0),fov=66,hand=4,**S)
add("r_ext","chase",5,drive="swerve",value=1.0,speed=52,riders=10,from_=(0.8,2.4,17),to=(0,1.6,4),fov=56,lag=0.3,**S)
add("r_bag","mounted",5,drive="cruise",speed=48,riders=8,cast=[A("tina","bus",x=0.1,z=-0.15,pose="idle",face="Scared",look="cam")],from_=(0.1,0.7,0.62),to=(0,0.5,-0.3),fov=72,cues=[Q(0.8,"brake",value=4)],**S)
add("r_chad","chase",6,drive="swerve",value=0.35,speed=45,riders=10,cast=[A("chad","roof",x=0,z=0.35,yaw=0,pose="idle",face="Delighted",look="cam")],from_=(2.6,4.6,9.5),from2=(2.2,4.4,8.4),to=(0,4.0,2.4),fov=52,lag=0.35,cues=[Q(1.0,"play",0,"react_cheer",2.4),Q(3.6,"play",0,"react_cheer",2.4)],**{**S,"weather":"golden_hour"})
add("r_ram","mounted",10,at="wall",value=60,drive="ram",riders=12,allStand=True,cast=[A("frank","bus",x=0.0,z=0.36,pose="idle",face="Calm",look="cam")],from_=(0.1,1.8,0.6),to=(0,1.2,-0.1),fov=66)
add("r_ramx","chase",9,at="wall",value=60,drive="ram",riders=10,weather="golden_hour",from_=(9,3.4,-7),to=(0,2.0,10),fov=62,lag=0.1)
add("r_sally2","actor",7,drive="cruise",speed=52,riders=16,cast=[A("sally","bus",x=0.0,z=0.3,pose="sleep",face="Asleep")],from_=(0.0,1.5,1.9),to=(0,1.05,0),fov=60,cues=[Q(1.0,"brake",value=6)],**S)
add("r_gert","chase",6,drive="cruise",speed=62,riders=6,cast=[A("gertrude","roof",x=0,z=0.72,yaw=0,pose="idle",face="Delighted",look="none")],from_=(1.5,4.5,10.2),from2=(1.0,4.5,8.6),to=(0,4.3,4.6),fov=50,lag=0.6,**{**S,"weather":"golden_hour"})
# ---------------- V5 BRAKE TEST
T=dict(at="straight",weather="sunny",riders=16,allStand=True)
for kph in (40,20,10,5):
    add(f"b_in{kph}","mounted",6,drive="cruise",speed=kph,from_=(0.25,1.95,0.98),to=(0,1.0,0.1),fov=72,cues=[Q(1.0,"brake",value=6)],**T)
    add(f"b_out{kph}","chase",4,drive="cruise",speed=kph,from_=(-6.5,1.5,15),to=(0,1.5,3),fov=50,lag=0.25,cues=[Q(1.2,"brake",value=6)],**T)
add("b_in0","mounted",7,drive="roll",from_=(0.25,1.95,0.98),to=(0,1.0,0.1),fov=72,cues=[Q(3.5,"knock",1,value=3.0,x=2)],**T)
add("b_drv","mounted",5,drive="roll",from_=(0.35,1.5,1.0),to=(-0.66,1.28,0.80),fov=46,cues=[Q(1.0,"driverlook",x=38,y=-4)],**T)
write("shots.json",C)
