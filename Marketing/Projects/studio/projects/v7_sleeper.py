from common import *
NAME="07_the_sleeper"; T=TL(); GRADE=dict(lift=1.1,con=1.08,sat=1.1,vig=.25); V=[]; cy=1400
a=T.shot("s_wide",1.2,3.05,z=(1,1.12)); V.append(("s1",a+.05,"The sleeper. A master of survival.",WHITE,cy))
b=T.shot("s_brake",0.7,3.1,shake=[(.35,20,3)]); V.append(("s2",b+.45,"Sudden braking does not wake her.",WHITE,cy))
c=T.shot("s_ram",5.85,2.6,shake=[(.73,50,3)]); V.append(("s3",c+.95,"Neither does a building.",WHITE,cy))
d=T.shot("s_cu",1.0,2.7); V.append(("s4",d+.15,"Scientists believe nothing can.",WHITE,cy))
e=T.shot("s_wake",0.05,2.95,z=(1,1.06)); V.append(("s5",e+.1,"And yet... she senses something.",WHITE,cy))
f=T.shot("s_wake",3.0,1.9,z=(1.05,1.1)); V.append(("s6",f+.15,"Was that my stop?",MINT,cy))
g=T.shot("s_wake",4.9,2.0,z=(1.25,1.4),cy=.35); V.append(("s7",g+.1,"It was. Yesterday.",WHITE,cy))
SHOTS=T.S; VOICE=V
TEXT=[dict(t=0,d=b,s="nature documentary: the girl\nwho always sleeps on the bus",y=300,size=54),dict(t=d+.1,d=2.5,s="Passengera unconscia",style="small",y=250,size=58,col=MINT),endtag(g+.9,1.1,1620)]
SFX=[("engine_city",0,-17,e),("tire_screech",b+.3,-7),("thud",b+.8,-5),("luggage_thump",b+1.15,-6),("crash",c+.73,0),("boom",c+.73,-3),("luggage_thump",c+1.2,-8),("heart",d,-16,2.6),("sfx_game_stop_chime",e+.55,-8),("crickets",e+2.35,-18,.6),("record_scratch",g-.03,-10),("sad_trombone",g+1.05,-11)]
MUSIC=[("Morning",0,0,b+.35,-8,.1,.03),("Morning",b+1.5,10,c+.7-b-1.5,-10,.3,.03),("Morning",d,24,e+2.3-d,-8,.3,.1)]
