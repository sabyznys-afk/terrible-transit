from common import *
NAME="09_the_driving_tutorial"; EL=True; T=TL(); GRADE=dict(lift=1.14,con=1.07,sat=1.12,vig=.12); V=[]; B=[]; cy=1440; U=YEL
def step(t,d,n,s,ok=None):
    """a friendly tutorial box; `ok` seconds in, the tick appears whether it was earned or not"""
    def fn(im,dr,u):
        dr.rounded_rectangle((90,200,990,390),40,fill=(255,255,255,250)); done=ok is not None and u>=ok
        dr.rounded_rectangle((124,234,246,356),30,fill=(40,170,90,255) if done else (255,200,40,255))
        if done: dr.line([(152,296),(178,324),(220,266)],fill="white",width=16,joint="curve")
        else: dr.text((185,294),str(n),font=F("TTRubik-Black.ttf",80),fill=(16,18,22,255),anchor="mm")
        dr.text((280,258),f"TUTORIAL {n}/4",font=F("TTRubik-Bold.ttf",34),fill=(130,134,142,255),anchor="lm"); dr.text((280,322),s,font=F("TTRubik-Black.ttf",50),fill=(16,18,22,255),anchor="lm")
    return dict(t=t,d=d,style="draw",live=True,fn=fn,y=295)
a=T.shot("t_idle",2.2,1.95,z=(1,1.08)); V.append(("t1",.05,"Welcome, driver! Gently press the accelerator.",U,cy))
b=T.shot("t_go",0.0,2.4,z=(1.05,1.0),shake=[(0,16,1)]); c=T.shot("t_drv",1.0,1.9); V.append(("t2",c+.35,"Gently.",U,cy)); B.append(step(0,T.t,1,"Press the accelerator",c+.5))
d=T.shot("t_stop",0.05,3.0); V.append(("t3",d+.0,"Great! Now stop for the waiting passenger.",U,cy)); e=T.shot("t_sad",0.5,2.45); V.append(("t4",e+.35,"That's okay! He can walk.",U,cy)); B.append(step(d,T.t-d,2,"Pick up a passenger",e-d+.3))
f=T.shot("t_drv",3.0,1.5); V.append(("t5",f+.0,"Now, softly, press the brake.",U,cy,2)); g=T.shot("t_brake",0.85,3.75,shake=[(.25,24,3)]); V.append(("t6",g+1.25,"Softly was the important word.",U,cy)); B.append(step(f,T.t-f,3,"Brake softly",g-f+.9))
h=T.shot("t_ram",4.9,4.05,shake=[(1.68,46,4)]); V+=[("t7",h+.1,"And avoid the building.",U,cy),("t8",h+2.45,"There was only one building.",U,cy)]; B.append(step(h,T.t-h,4,"Avoid the building",2.3))
i=T.shot("q_pile",1.3,4.0,sp=.45,z=(1,1.1),cy=.65,g=dict(tint=(.97,1,1.04))); V.append(("t9",i+.05,"Tutorial complete! Next time, we use real passengers.",U,cy))
j=T.shot("t_end",1.0,2.15,z=(1,1.35),cy=.3,cx=.5); V.append(("t10",j+.65,"Next time?",ORG,cy))
SHOTS=T.S; VOICE=V
TEXT=B+[dict(t=i+.1,d=3.9,s="TUTORIAL COMPLETE",style="big",y=290,size=88,col=YEL),endtag(j+.9,1.25,300)]
SFX=[("pop",0,-10),("engine_city",0,-20,b),("engine_loop",b,-8,3.2),("tire_screech",b+.1,-5),("bus_horn",b+1.3,-9),("cash_ding",c+.5,-9),("engine_loop",d+.3,-10,1.6),("whoosh",d+1.1,-5),("sad_trombone",e+.1,-15),("cash_ding",e+.3,-10),("engine_city",f,-23,1.6),("tire_screech",g+.2,-3),("thud",g+.5,-3),("luggage_thump",g+.9,-6),("scream",g+.25,-10),("cash_ding",g+.9,-10),("engine_loop",h,-9,1.68),("crash",h+1.68,0),("boom",h+1.68,-3),("cash_ding",h+2.3,-9),("stars",i,-7),("crickets",i+1.0,-20,2.9),("record_scratch",j,-9),("sting",j+.55,-12)]
MUSIC=[("tutorial",0,0,h+1.68,-9,.02,.02),("tutorial",i,8,4.0,-8,.05,.02)]
