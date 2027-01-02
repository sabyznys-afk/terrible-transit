from common import *
NAME="03_the_commuter"; T=TL(); GRADE=dict(lift=1.2,con=1.1,sat=1.12,tint=(.99,1.0,1.03),vig=.3); V=[]; cy=1400
B=dict(fx=[])
a=T.shot("d_wide",0.3,3.45,z=(1,1.35),cx=.52,cy=.5); V.append(("d1",a+.1,"The commuter. In its natural habitat.",WHITE,cy))
b=T.shot("d_cu",0.6,3.35,z=(1,1.08)); V.append(("d2",b+.1,"It has been waiting for 47 minutes.",WHITE,cy))
c=T.shot("d_ear",0.5,2.45,z=(1,1.12)); V.append(("d3",c+.05,"But then... movement.",WHITE,cy))
d=T.shot("d_hailf",0.25,1.9); d2=T.shot("d_hail",0.3,2.0); V.append(("d4",d+.1,"It raises both limbs. The ancient signal.",WHITE,cy))
e=T.shot("d_cab",0.9,1.7); V.append(("d5",e+.0,"The driver has seen it.",WHITE,cy))
f=T.shot("d_cab",2.75,2.0,z=(1.08,1.14),cx=.6); V.append(("d6",f+.28,"The driver does not care.",WHITE,cy))
g=T.shot("d_hail",2.9,2.4,sp=1.15)
h=T.shot("d_sad",0.15,1.15,z=(1.15,1.2),cy=.3)
h2=T.shot("d_sad",1.9,1.9,z=(1,1.1),cy=.3); V.append(("d7",h2+.3,"Magnificent.",WHITE,cy))
i=T.shot("d_second",3.55,3.55,sp=1.0); V.append(("d8",i+.05,"A second bus arrives almost immediately.",WHITE,cy))
j=T.shot("d_second",7.2,3.3,z=(1.0,1.5),cy=.47); V.append(("d9",j+.05,"The commuter is listening to a podcast.",WHITE,cy))
k=T.shot("d_second",11.2,4.0,sp=1.5)
l=T.shot("d_second",17.3,1.7,z=(1.0,1.08),cy=.45)
SHOTS=T.S; VOICE=V
TEXT=[dict(t=0,d=b,s="nature documentary\nbut it's public transport",y=300),dict(t=b+.1,d=2.9,s="Commuterus patientis",style="small",y=300,size=58,col=MINT),endtag(k+2.0,T.t-k-2.0,1640)]
SFX=[("rain_roof",0,-20,T.t),("road_wet",d2,-14,2.0),("tick",b+1.0,-16),("tick",b+2.0,-16),("heart",c+.9,-12,1.5),("whoosh",d-.05,-12),("engine_city",e,-16,3.7),("engine_loop",g,-8,2.4),("road_wet",g,-5,2.4),("whoosh",g+.75,-4),("bus_horn",g+1.1,-12),("record_scratch",h,-8),("crickets",h2,-20,1.8),("engine_city",i,-13,3.5),("air_brake_hiss",i+2.7,-9),("door_open_air",j+.3,-7),("stop_chime" if 0 else "sfx_game_stop_chime",j+.9,-10),("door_close_air",k+1.6,-8),("engine_loop",k+2.1,-11,1.9),("sad_trombone",l+.05,-9)]
MUSIC=[("Morning",0,0,g,-8,.2,.05),("Gymnopedie_No_1",h+.5,0,i-h-.5,-7,.2,.2),("Morning",i,28,l-i,-9,.2,.05)]
