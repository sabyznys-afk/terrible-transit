from common import *
NAME="06_the_insurance_call"; T=TL(); GRADE=dict(lift=1.16,con=1.07,sat=1.1,vig=.15); V=[]; cy=1400; I=SKY
def call(t,d):
    def fn(im,dr,u):
        s=int(t+u+134); dr.rounded_rectangle((200,210,880,350),44,fill=(16,18,22,235)); dr.ellipse((228,232,324,328),fill=(40,170,90,255))
        dr.text((276,280),"I",font=F("TTRubik-Black.ttf",58),fill="white",anchor="mm"); dr.text((352,258),"Insurance",font=F("TTRubik-Black.ttf",46),fill="white",anchor="lm"); dr.text((352,312),f"on call  {s//60:02d}:{s%60:02d}",font=F("TTRubik-Bold.ttf",32),fill=(150,245,190,255),anchor="lm")
    return dict(t=t,d=d,style="draw",live=True,fn=fn,y=280)
a=T.shot("c_drv",0.3,3.05,z=(1,1.08),cy=.35); V+=[("c1",a+.1,"Insurance. Please describe the accident.",I,cy),("c2",a+2.3,"Which one?",WHITE,cy)]
b=T.shot("c_ram",5.9,1.5,shake=[(.68,46,4)])
c=T.shot("c_drv",3.4,1.95,z=(1.1,1.16),cy=.35); V+=[("c3",c+.15,"Today's.",I,cy),("c4",c+1.1,"Which one?",WHITE,cy)]
d=T.shot("c_ram2",6.0,1.5,shake=[(.58,46,4)])
e=T.shot("c_drv2",0.6,1.35); V.append(("c5",e+.1,"Was anybody hurt?",I,cy))
f=T.shot("c_lie",2.6,1.9,z=(1,1.08)); V.append(("c6",f+.35,"They're just lying down.",WHITE,cy))
g=T.shot("c_drv2",2.0,2.25,z=(1,1.05)); V+=[("c7",g+.1,"And where are you now, sir?",I,cy),("c8",g+1.4,"On the bus.",WHITE,cy)]
h=T.shot("c_drv",5.2,1.55,z=(1.1,1.25),cy=.33); V.append(("c9",h+.1,"So... who is driving?",I,cy))
i=T.shot("c_drv2",3.65,1.3,z=(1.2,1.35),cy=.33)
j=T.shot("c_seat",0.8,2.3,z=(1,1.15),cy=.6)
k=T.shot("c_drv2",5.2,1.35,z=(1.3,1.35),cy=.33); V.append(("c10",k+.15,"I'll call you back.",WHITE,cy))
l=T.shot("c_away",1.0,1.3); m=T.shot("c_back",1.6,1.9)
SHOTS=T.S; VOICE=V
TEXT=[call(0,b),call(c,d-c),call(e,f-e),call(g,j-g),dict(t=b,d=1.5,s="this one?",style="small",y=300,size=70),dict(t=d,d=1.5,s="or this one?",style="small",y=300,size=70),endtag(m+.5,1.4,1560)]
SFX=[("engine_city",0,-20,j),("rain_roof",b,-16,1.5),("engine_loop",b,-9,.7),("crash",b+.68,0),("boom",b+.68,-4),("engine_loop",d,-9,.6),("crash",d+.58,0),("boom",d+.58,-4),("pax_murmur",f,-12,1.9),("crickets",i+.15,-14,1.1),("boom",j,-4),("sting",j,-9),("engine_loop",j,-10,2.3),("record_scratch",i,-12),("tire_screech",l,-6),("scream",l+.1,-7),("bus_horn",m+.1,-9),("tire_screech",m+.5,-10)]
MUSIC=[("Local_Forecast_-_Elevator",0,0,b,-10,.05,.03),("Local_Forecast_-_Elevator",c,4,d-c,-10,.02,.03),("Local_Forecast_-_Elevator",e,8,i-e,-10,.02,.02),("Run_Amok",l,2,T.t-l,-3,.01,.3)]
