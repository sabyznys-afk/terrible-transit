from common import *
NAME="01_the_last_bus"; T=TL(); GRADE=dict(lift=1.38,con=1.12,sat=1.12,tint=(.97,1.0,1.07),vig=.42)
V=[];X=[]; cy=1330
a=T.shot("n_ext",0.3,1.5,z=(1,1.06)); 
b=T.shot("n_drv1",0.4,2.15,z=(1,1.05)); V.append(("n1",b+.15,"Empty bus. Easy night.",WHITE,cy))
c=T.shot("n_mir0",0.5,1.35,fx=["mirror"]); 
e=T.shot("n_drv1",2.9,1.0); 
m1=T.shot("n_mir1",0.5,1.45,fx=["mirror"],z=(1,1.35),cx=.5,cy=.42)
r1=T.shot("n_drv2",0.3,1.5,z=(1,1.1)); V.append(("n2",r1+.35,"Nobody got on.",WHITE,cy))
m2=T.shot("n_mir2",0.5,1.3,fx=["mirror","flicker"],z=(1,1.12))
r2=T.shot("n_drv2",1.7,1.35,z=(1.12,1.2)); V.append(("n3",r2+.45,"Hello?",WHITE,cy))
m3=T.shot("n_mir0",1.3,1.25,fx=["mirror"])
r3=T.shot("n_drv2",4.1,1.75,z=(1,1)); V.append(("n4",r3+.1,"Okay. Long shift. That's all it is.",WHITE,cy))
v1=T.shot("n_rev",0.05,2.6,punch=[(0,1.0)]); 
g1=T.shot("n_gert",1.0,2.05,z=(1,1.08),shake=[(0,16,7)]); V.append(("n5",g1+.2,"You missed my stop.",PINK,cy))
v2=T.shot("n_rev",4.6,1.3,z=(1.25,1.3),cx=.8,cy=.45); V.append(("n6",v2+.45,"When?",WHITE,cy))
g2=T.shot("n_gert",2.9,2.15,z=(1.1,1.35),cy=.28); V.append(("n7",g2+.55,"Tuesday.",PINK,cy))
d2=T.shot("n_drv2",1.75,1.1,z=(1.25,1.3),cx=.6)
al=T.shot("n_all",1.2,2.0,z=(1,1.1),shake=[(0,22,6)])
k=T.shot("n_karen",0.5,1.35,z=(1,1.1)); V.append(("n8",k+.25,"Mine was Monday.",ORG,cy))
f=T.shot("n_flee",1.9,2.3,sp=1.25)
SHOTS=T.S; VOICE=V; E_=T.t
TEXT=[dict(t=0,d=3.6,s="the last bus is never\nactually empty",y=300),dict(t=0,d=1.5,s="3:07 AM",style="small",y=1330,size=72,col=YEL),endtag(f+.9,1.4)]
SFX=[("engine_city",0,-17,f+.3),("drone",0,-15,v1),("sting",m1+.15,-8),("heart",r1,-9,m2-r1),("zap",m2,-12),("sting",m2+.1,-5),("riser",r3+.2,-9),("boom",v1+1.45,-3),("heart",v2,-9,1.3),("crickets",g2+1.35,-16,.8),("boom",al,-1),("sting",al,-4),("record_scratch",k-.05,-9),("tire_screech",f,-6),("scream",f+.15,-9),("bus_horn",f+.9,-12)]
MUSIC=[("Ghost_Processional",0,0,v1,-5,.3,.15),("Ghost_Processional",g1,20,al-g1,-8,.1,.05),("Run_Amok",f,2,E_-f,-3,.01,.3)]
