from common import *
NAME="10_the_apology"; EL=True; T=TL(); GRADE=dict(lift=1.05,con=1.06,sat=.82,vig=.3); LOUD=dict(lift=1.1,sat=1.15,vig=.1); V=[]; cy=1400
a=T.shot("a_drv",0.5,2.5,z=(1,1.06),cy=.35); V.append(("a1",.1,"You may have seen some videos of our buses.",WHITE,cy))
b=T.shot("a_roof",1.6,1.3,g=LOUD)
c=T.shot("a_cu",0.6,2.35,z=(1,1.05),cy=.35); V.append(("a2",c+.25,"This is not who we are.",WHITE,cy))
d=T.shot("a_pass",1.25,3.65); V.append(("a3",d+.1,"Let me be clear. Nobody was driving too fast.",WHITE,cy))
e=T.shot("a_cu",2.6,2.25,z=(1.05,1.25),cy=.33); V.append(("a4",e+.55,"Nobody was driving.",WHITE,cy))
f=T.shot("c_seat",1.0,1.5,g=LOUD)
g=T.shot("a_drv",3.5,2.1,z=(1.05,1.1),cy=.35); V.append(("a5",g+.1,"Every passenger gets a seat.",WHITE,cy))
h=T.shot("a_seat",1.0,1.5,g=LOUD,shake=[(0,14,1)])
i=T.shot("a_cu",3.9,1.25,z=(1.1,1.12),cy=.33); V.append(("a6",i+.2,"Or a roof.",WHITE,cy))
j=T.shot("a_roof",2.9,1.5,g=LOUD)
k=T.shot("a_drv",5.9,3.05,z=(1,1.1),cy=.35); V.append(("a7",k+.1,"We promise to do better. Starting Monday.",WHITE,cy))
l=T.shot("a_two",1.15,3.5,z=(1,1.0)); V.append(("a8",l+.35,"It is Monday.",ORG,cy))
SHOTS=T.S; VOICE=V
TEXT=[dict(t=0,d=2.5,s="A message to our passengers",y=280,size=56),dict(t=c,d=2.35,s="Statement 1 of 3",style="small",y=260,size=46),dict(t=g,d=2.1,s="Statement 2 of 3",style="small",y=260,size=46),dict(t=k,d=3.0,s="Statement 3 of 3",style="small",y=260,size=46),endtag(l+2.2,1.3,300)]
cam=lambda t:[("freeze_frame_shutter",t,-14)]
LO=lambda t,d:[("engine_loop",t,-8,d),("tire_screech",t,-6)]
SFX=cam(.3)+cam(1.5)+LO(b,1.3)+[("scream",b+.2,-10)]+cam(c+1.6)+[("engine_loop",d+1.2,-14,2.2),("bus_horn",d+2.1,-10)]+cam(e+.1)+[("crickets",e+1.5,-18,.6),("boom",f,-5),("engine_loop",f,-10,1.5)]+cam(g+1.8)+LO(h,1.5)+[("thud",h+.4,-4),("luggage_thump",h+.9,-6)]+LO(j,1.5)+cam(k+.9)+[("record_scratch",l,-9),("engine_loop",l+.3,-12,2.0),("bus_horn",l+1.35,-7),("crash",l+2.75,-3),("boom",l+2.75,-6)]
MUSIC=[("calm",0,0,b,-6,.1,.02),("calm",c,4,f-c,-6,.03,.02),("calm",g,14,h-g,-6,.03,.02),("calm",i,18,1.25,-6,.03,.02),("calm",k,22,3.05,-6,.03,.02)]+[("chase",t,x,d_,-5,.01,.02) for t,x,d_ in ((b,2,1.3),(h,5,1.5),(j,8,1.5))]
