from common import *
NAME="08_ten_quiet_seconds"; EL=True; T=TL(); GRADE=dict(lift=1.14,con=1.07,sat=1.1,vig=.16); V=[]; cy=1440; G=[]
def timer(t,d,a=0.0,rate=1.0,stop=None,ok=False):
    """counts quiet seconds; turns red where the quiet ends"""
    def fn(im,dr,u):
        bad=stop is not None and u>=stop; x=min(10.0,a+rate*(min(u,stop) if stop is not None else u)); done=ok and x>=10
        dr.rounded_rectangle((250,190,830,440),44,fill=(14,16,20,235)); dr.text((540,240),"QUIET SECONDS",font=F("TTRubik-Bold.ttf",40),fill=(170,176,186,255),anchor="mm")
        dr.text((540,350),f"{x:.1f} / 10",font=F("TTRubik-Black.ttf",120),fill=(255,92,80,255) if bad else (150,245,190,255) if done else "white",anchor="mm")
    return dict(t=t,d=d,style="draw",live=True,fn=fn,y=315)
# first try: 2.3 s
a=T.shot("q_ext",0.53,0.95); b=T.shot("q_in1",0.95,3.40,shake=[(1.75,24,3)]); V.append(("q0",.05,"All we want is ten quiet seconds.",WHITE,cy)); G.append(timer(0,T.t,0,1,2.7))
# second try: 4.4 s, then the corner
c=T.shot("q_in2",0.6,4.4,z=(1,1.14),cx=.6,cy=.35); d=T.shot("q_sw",0.7,2.0,shake=[(0,26,3),(.9,16,3)]); V.append(("q1",c+.35,"Okay. Nobody touch anything.",WHITE,cy)); G.append(timer(c,T.t-c,0,1,4.4))
# third try: nearly
# the jump to 5 skips the boring part; contact is 6.58 s into the take
e=T.shot("q_ramin",1.9,1.5); f=T.shot("q_ram",3.15,5.0,shake=[(3.43,50,3.5)]); V.append(("q2",f+.5,"Seven... eight... nine...",WHITE,cy,2.5)); G.append(timer(e,T.t-e,4.95,1,f+3.43-e))
g=T.shot("q_ramin",6.5,1.5,shake=[(.05,40,3)])
G.append(timer(g,1.5,9.9,0,0))
# the quiet after
h=T.shot("q_pile",1.15,3.5,sp=.5,z=(1,1.1),cy=.65); G.append(timer(h,3.5+1.9,0,10/3.3,None,True)); V.append(("q3",h+3.45,"Ten. We did it.",WHITE,cy))
i=T.shot("q_pile",2.9,3.8,sp=.22,z=(1.1,1.3),cy=.7); V.append(("q4",i+1.95,"They've never been so quiet.",WHITE,cy))
SHOTS=T.S; VOICE=V
TEXT=G+[dict(t=0,d=a+2.2,s="goal: 10 quiet seconds on our bus",y=560,size=50),dict(t=c,d=1.6,s="attempt 2",y=560,size=50),dict(t=e,d=1.6,s="attempt 3",y=560,size=50),endtag(i+2.4,1.4,640)]
SFX=[("engine_city",0,-20,2.7),("record_scratch",2.65,-8),("tire_screech",2.7,-6),("thud",3.1,-4),("luggage_thump",3.45,-6),("engine_city",c,-27,4.4),("crickets",c+2.3,-24,2.2),("tire_screech",d,-4),("scream",d+.1,-7),("thud",d+.5,-4),("luggage_thump",d+1.0,-6),("engine_city",e,-20,1.5),("engine_loop",f,-22,3.4),("heart",f+.3,-16,3.0),("crash",f+3.43,0),("boom",f+3.43,-3),("thud",g+.3,-6),("luggage_thump",g+.7,-7),("crickets",h+.2,-14,3.0),("tick",h,-16,3.3),("cash_ding",h+3.3,-8),("crickets",i+.2,-20,3.2)]
MUSIC=[("calm",0,0,2.65,-6,.05,.02),("calm",c,0,4.4,-9,.05,.02),("calm",e,0,f+3.4-e,-9,.05,.02),("calm",h,0,T.t-h,-10,.5,.3)]
