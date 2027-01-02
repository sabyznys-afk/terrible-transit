from common import *
NAME="11_the_last_bus_part_2"; EL=True; T=TL(); GRADE=dict(lift=1.5,con=1.1,sat=1.05,tint=(.95,1,1.07),vig=.35); V=[]; cy=1420; K=SKY
a=T.shot("m_drv1",0.3,2.95,z=(1,1.06),cy=.4); V.append(("m1",.15,"Control? The old lady is back.",WHITE,cy))
V.append(("m2",a+2.65,"Which old lady?",K,cy)); b=T.shot("m_ext",1.0,1.15)
c=T.shot("m_drv1",1.7,1.25,z=(1.08,1.12),cy=.4); V.append(("m3",c+.1,"The Tuesday one.",WHITE,cy))
d=T.shot("m_mir1",0.9,1.6,z=(1.0,1.5),cx=.5,cy=.44,fx=["mirror"])
e=T.shot("m_drv1",3.0,2.5,z=(1.12,1.16),cy=.4); V.append(("m4",e+.15,"Don't look at her. Just drive.",K,cy,3))
f=T.shot("m_mir0",0.5,1.5,fx=["mirror","flicker"])
g=T.shot("m_drv2",1.7,2.9,z=(1,1.05),cy=.4); V+=[("m5",g+.1,"Okay. She's gone.",WHITE,cy),("m6",g+1.75,"Good. That's good.",K,cy,4)]
h=T.shot("m_drv2",4.85,4.1,z=(1.1,1.4),cy=.36); V.append(("m7",h+.75,"Wait. Control closes at ten.",WHITE,cy))
V.append(("m8",h+4.0,"I know.",PINK,cy)); i=T.shot("m_ext",3.1,1.45)
j=T.shot("m_rev",1.0,2.6,z=(1,1.1),cx=.45,cy=.45)
k=T.shot("m_gert",1.9,2.7,z=(1,1.12),cy=.38); V.append(("m9",k+.15,"Next stop, please.",PINK,cy))
SHOTS=T.S; VOICE=V
def clock(t,d):
    def fn(im,dr,u):
        dr.rounded_rectangle((400,200,680,300),24,fill=(10,12,16,235)); dr.text((540,250),"02:47" ,font=F("TTRubik-Black.ttf",66),fill=(255,92,80,255),anchor="mm")
    return dict(t=t,d=d,style="draw",fn=fn,y=250)
TEXT=[dict(t=0,d=2.9,s="the last bus, part 2",y=270,size=58),clock(h+.3,3.8),endtag(k+1.5,1.2,1640)]
SFX=[("drone",0,-20,j),("engine_city",0,-20,h),("zap",a+2.57,-20),("zap",e+.05,-20),("boom",d,-9),("heart",d,-10,1.6),("heart",e,-21,2.5),("zap",f,-13),("zap",g+1.67,-20),("heart",h,-9,4.0),("zap",h+3.92,-16),("boom",j,-2),("sting",j,-4),("heart",j+.6,-10,1.9),("stop_chime",k+1.55,-8)]
MUSIC=[("ghost",0,0,h+.6,-10,.1,.4),("ghost",j,20,T.t-j,-7,.02,.4)]
