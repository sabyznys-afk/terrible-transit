from common import *
NAME="04_npc_reviews"; T=TL(); GRADE=dict(lift=1.1,con=1.07,sat=1.12,vig=.14); V=[]; R_=[]; cy=1420
a=T.shot("r_ext",0.2,2.3,z=(1,1.25),cy=.5); V.append(("r0",a+.05,"We let our NPCs leave reviews.",WHITE,cy))
def rev(c,a,d,name,stars,line,text,col,at=.15,**k):
    t=T.shot(c,a,d,**k); R_.append(review(name,stars,t,d)); V.append((line,t+at,text,col,cy)); return t
b=rev("r_karen",0.3,3.3,"Karen",1,"r1","I asked the driver to slow down. He took it personally.",ORG,shake=[(0,10,.4)])
c=rev("r_bag",0.7,2.9,"Tina",2,"r2","My suitcase got off before I did.",SKY,shake=[(2.0,26,5)])
d=rev("r_chad",0.9,2.6,"Chad",5,"r3","No seats left. So I upgraded myself.",YEL,z=(1.0,1.12),cx=.5,cy=.5)
e=rev("r_ram",3.9,2.72,"Frank",3,"r4","Very smooth ride. Until the building.",MINT,at=.0,shake=[(2.65,40,4)])
e2=T.shot("r_ramx",6.0,1.5,z=(1.3,1.3),cx=0.0,cy=.5,shake=[(.55,46,4)])
f=rev("r_sally2",0.75,2.9,"Sally",5,"r5","Best nap of my life.",PINK,at=.65,z=(1,1.15),cy=.45,shake=[(.3,16,3)])
g=rev("r_gert",1.6,2.9,"Gertrude",5,"r6","Faster.",PINK,at=.95,z=(1.05,1.45),cx=.56,cy=.53)
h=T.shot("i_fb3b",1.5,3.2); V.append(("r7",h+.2,"Thank you for your feedback. Nothing will change.",WHITE,cy))
SHOTS=T.S; VOICE=V
TEXT=[dict(t=0,d=b,s="we let our NPCs\nleave reviews",y=300)]+R_+[dict(t=f+.1+x,d=.75,s="z"*(1+i),style="small",y=820-40*i,size=70+16*i) for i,x in enumerate((0,.75,1.5))]+[endtag(h,3.2,300)]
SFX=[("engine_city",0,-16,e2+.5)]+[("pop",t+.02,-9) for t in (b,c,d,e,f,g)]+[("whoosh",t-.1,-13) for t in (b,c,d,e,f,g)]+[("tire_screech",a+.3,-13),("tire_screech",b+.9,-12),("luggage_thump",b+2.2,-9),("tire_screech",c+.1,-9),("luggage_thump",c+1.3,-6),("thud",c+2.0,-3),("crash",e2+.55,0),("boom",e2+.55,-4),("tire_screech",f+.2,-8),("thud",f+.8,-6),("luggage_thump",f+1.2,-7),("engine_loop",g,-9,2.9),("riser",g,-14),("scream",h+.05,-15),("cash_ding",h+2.75,-8)]
MUSIC=[("Monkeys_Spinning_Monkeys",0,0,e2+.5,-7,.02,.03),("Gymnopedie_No_1",f+.9,0,2.0,-7,.2,.05),("Hall_of_the_Mountain_King",g,118,2.9,-5,.05,.05),("Local_Forecast_-_Elevator",h+.5,0,2.7,-8,.1,.3)]
