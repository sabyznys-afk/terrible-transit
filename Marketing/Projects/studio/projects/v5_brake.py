from common import *
NAME="05_gentle_braking"; T=TL(); GRADE=dict(lift=1.16,con=1.07,sat=1.1,vig=.12); V=[]; C=[]; cy=1420
a=T.shot("b_in40",1.15,1.15,shake=[(.2,18,3)]); a2=T.shot("b_drv",0.9,2.05,z=(1,1.1)); V.append(("b0",.15,"Trying to brake so gently that nobody falls over.",WHITE,cy))
def test(n,label,line,text,ai,di,ao=None,**k):
    t=T.t
    if ao is not None: T.shot(f"b_out{n}",ao,1.0)
    t2=T.shot(f"b_in{n}",ai,di,**k); V.append((line,t+.1,text,WHITE,500)); f=falls(f"b_in{n}",ai); off=t2-t
    C.append(counter(label,lambda u,f=f,off=off: f(u-off) if u>=off else 0,t,T.t-t)); return t2
b=test(40,"40 km/h","b1","Forty.",.75,3.6,.6,shake=[(.45,22,3)])
c=test(20,"20 km/h","b2","Okay, twenty.",.75,2.5,None,shake=[(.6,16,3)])
d=test(10,"10 km/h","b3","Ten.",.75,2.6)
e=test(5,"5 km/h","b4","Five. This is walking speed.",.35,2.9,.3)
s=T.shot("b_drv",2.0,1.3,z=(1.1,1.2),cx=.6)
g=test(0,"parked","b5","Fine. Parked. Engine off.",1.25,3.9)
h=T.shot("b_drv",3.0,1.7,z=(1.15,1.3),cx=.6); V.append(("b6",h+.45,"How?",WHITE,cy))
SHOTS=T.S; VOICE=V
TEXT=[dict(t=0,d=b-1.0,s="trying to brake gently enough\nthat nobody falls over",y=300,size=50)]+C+[endtag(h+.5,1.2,300)]
hit=lambda t:[("tire_screech",t,-8),("thud",t+.35,-5),("luggage_thump",t+.7,-6),("thud",t+1.1,-8)]
SFX=[("engine_city",0,-17,g-.02)]+hit(0.05)+hit(b+.3)+hit(c+.3)+[("sfx_game_brake_hiss",d+.3,-8),("thud",d+.8,-5),("thud",d+1.3,-7),("boing",d+1.5,-14),("sfx_game_brake_hiss",e+.7,-9),("thud",e+1.3,-6),("crickets",s,-18,1.3),("thud",g+2.35,-1),("record_scratch",g+2.3,-30),("crickets",g+2.7,-16,1.1),("sad_trombone",h+.2,-11)]+[("pop",t,-12) for t in (b-1,c,d,e-1,g)]
MUSIC=[("Sneaky_Snitch",0,0,s,-8,.03,.05),("Sneaky_Snitch",g,8,2.2,-12,.05,.02)]
