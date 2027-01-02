from common import *
NAME="12_the_driver_replies"; EL=True; T=TL(); GRADE=dict(lift=1.12,con=1.07,sat=1.12,vig=.13); V=[]; R_=[]; cy=1440
def reply(t,d):
    """the driver's answer, hanging under the review card"""
    def fn(im,dr,u):
        dr.rounded_rectangle((190,432,990,552),32,fill=(20,110,105,250)); dr.ellipse((214,446,306,538),fill=(255,222,64,255)); dr.text((260,492),"D",font=F("TTRubik-Black.ttf",58),fill=(16,18,22,255),anchor="mm")
        dr.text((334,492),"Driver replied",font=F("TTRubik-Black.ttf",46),fill="white",anchor="lm")
    return dict(t=t,d=d,style="draw",fn=fn,y=492)
a=T.shot("p_ext",0.5,2.4,z=(1,1.2),cy=.42); V.append(("p0",.05,"Our driver replies to your reviews.",WHITE,cy))
def rev(name,stars,line,text,col,take,ans,atext,shots):
    t=T.shot(*take[0],**take[1]); V.append((line,t+.1,text,col,cy)); r=T.t
    for s,k in shots: T.shot(*s,**k)
    V.append((ans,r+.1,atext,WHITE,cy)); V.extend([("p7b",t+2.85,"Nice house.",PINK,cy)] if line=="p7" else []); R_.extend([review(name,stars,t,T.t-t),reply(r,T.t-r)]); return t,r
b,b2=rev("Brad",2,"p1","Too many stops.",ORG,(("p_ext",2.7,1.85),dict(z=(1.25,1.3),cy=.42)),"p2","Hi Brad. Fixed.",[(("p_brad",1.2,2.5),dict(cy=.5))])
c,c2=rev("Tina",1,"p3","There was nowhere to sit.",SKY,(("p_tina",0.3,1.85),dict(shake=[(0,10,.6)])),"p4","Hi Tina. We have a floor.",[(("p_tina",2.15,2.5),dict(z=(1,1.2),cy=.6))])
d,d2=rev("Frank",1,"p5","The driver never talks to us.",MINT,(("p_frank",2.6,2.15),dict(z=(1,1.06))),"p6","Hi Frank. I did say, hold on.",[(("p_hold",4.05,2.6),dict(z=(1,1.1),cy=.4)),(("p_frank",6.5,1.6),dict(shake=[(.1,50,3.5)]))])
e,e2=rev("Gertrude",5,"p7","Lovely driver.",PINK,(("p_gert",0.8,4.15),dict(cy=.45)),"p8","Hi Gertrude. How do you know my house?",[(("p_drv",1.5,2.75),dict(z=(1,1.2),cy=.42))])
f=T.shot("p_gert",3.4,1.5,z=(1.1,1.4),cy=.42)
SHOTS=T.S; VOICE=V
TEXT=[dict(t=0,d=a+2.4,s="our driver replies\nto your reviews",y=300)]+R_+[endtag(f,1.5,300)]
SFX=[("engine_city",0,-17,d2+2.7)]+[("pop",t+.02,-9) for t in (b,c,d,e)]+[("stamp",t,-9) for t in (b2,c2,d2,e2)]+[("tire_screech",.3,-12),("whoosh",b2+.75,-3),("engine_loop",b2+.5,-9,1.2),("crickets",b2+1.75,-17,.7),("tire_screech",c,-9),("thud",c+.5,-5),("luggage_thump",c2+.4,-6),("thud",c2+1.4,-6),("engine_loop",d2,-12,2.68),("crash",d2+2.68,0),("boom",d2+2.68,-3),("scream",d2+2.75,-9),("luggage_thump",d2+3.4,-7),("heart",e2+.2,-10,2.4),("sting",f,-7)]
MUSIC=[("comedy",0,0,d2+2.68,-8,.02,.02),("calm",e,0,4.15,-8,.1,.05),("ghost",e2,0,T.t-e2,-7,.05,.25)]
