from common import *
NAME="02_the_interview"; T=TL(); GRADE=dict(con=1.05,sat=1.1,vig=.12); V=[]; cy=1400
G=dict(lift=1.12); HG=dict(lift=1.3)
a=T.shot("i_two",0.5,2.05,z=(1.0,1.1),cy=.55); V.append(("i1",a+.1,"Any experience driving a bus?",YEL,cy))
b=T.shot("i_drv",2.5,1.0,z=(1.05,1.05)); V.append(("i2",b+.15,"Loads.",WHITE,cy))
c1=T.shot("i_fb1out",0.4,.9); c2=T.shot("i_fb1in",0.6,1.5,shake=[(0,20,1.2)],g=G)
d=T.shot("i_hr",0.8,1.45,g=HG); V.append(("i3",d+.15,"Any accidents?",YEL,cy))
e=T.shot("i_drv",4.7,2.2,z=(1,1.16),cy=.3); V.append(("i4",e+.55,"Define, accident.",WHITE,cy))
f=T.shot("i_fb2",5.35,2.0,shake=[(1.2,46,4)])
g=T.shot("i_hr",3.2,1.5,g=HG,z=(1.06,1.06)); V.append(("i5",g+.12,"And the passengers?",YEL,cy))
h=T.shot("i_drv",1.9,2.2); V.append(("i6",h+.1,"Never heard a single complaint.",WHITE,cy))
i=T.shot("i_fb3b",0.8,2.0,g=G)
j=T.shot("i_two",3.2,2.3,z=(1.08,1.14),cy=.55); V.append(("i7",j+.1,"So why did you leave your last job?",YEL,cy))
k=T.shot("i_drv",5.3,2.25,z=(1.05,1.12),cy=.3); V.append(("i8",k+.2,"I haven't. I'm on my break.",WHITE,cy))
l=T.shot("i_hr2",0.2,1.9,g=HG,z=(1.1,1.25),cy=.3); V.append(("i9",l+.65,"Where's the bus?",YEL,cy))
m=T.shot("i_reveal",0.6,2.5,z=(1,1.06),cy=.5)
n=T.shot("i_trap",1.2,2.0,z=(1.05,1.25),cx=.35,cy=.4,g=G)
o=T.shot("i_hr2",2.9,1.5,g=HG,z=(1.0,1.0))
p=T.shot("i_hr2",4.4,1.55,g=HG,z=(1.3,1.34),cy=.3); V.append(("i10",p+.05,"You're hired.",YEL,cy))
SHOTS=T.S; VOICE=V
TEXT=[dict(t=0,d=c1,s="POV: the bus company\nis desperate",y=300),endtag(p+.35,1.2,1640)]
amb=lambda a,b:("amb_oldtown",a,-22,b-a)
SFX=[amb(a,c1),("whoosh",c1-.08,-10),("engine_city",c1,-8,c2+1.5-c1),("tire_screech",c1+.1,-7),("luggage_thump",c2+.3,-6),("boing",c2+.8,-12),("hard_cut_hit",d-.03,-12),amb(d,f),("engine_loop",f,-9,1.2),("crash",f+1.2,0),("boom",f+1.2,-4),amb(g,i),("engine_city",i,-16,2.0),("scream",i,-4),("tire_screech",i+.1,-10),("record_scratch",j-.05,-12),amb(j,p+1.5),("crickets",l,-20,.6),("record_scratch",m-.05,-8),("pax_murmur",n,-8,2.0),("bus_horn",n+.9,-13),("tick",o+.4,-12),("tick",o+.9,-12),("cash_ding",p+.75,-6)]
MUSIC=[("Scheming_Weasel_faster",0,0,c1,-9,.05,.05),("Run_Amok",c1,2,d-c1,-5,.01,.05),("Scheming_Weasel_faster",d,6,f-d,-10,.05,.03),("Scheming_Weasel_faster",g,12,i-g,-10,.05,.03),("Scheming_Weasel_faster",j,20,m-j-.05,-10,.05,.02),("Scheming_Weasel_faster",p,28,T.t-p,-6,.05,.3)]
