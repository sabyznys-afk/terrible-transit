from PIL import Image, ImageDraw, ImageFont
import os
R=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); F=lambda n,s: ImageFont.truetype(os.path.join(R,"..","..","Assets","Graphics","fonts",n),s)
W,H=1080,1920
WHITE=(255,255,255,255); YEL=(255,222,64,255); PINK=(255,150,190,255); MINT=(150,245,190,255); SKY=(150,215,255,255); ORG=(255,178,92,255); RED=(255,92,80,255)
def star(d,x,y,r,fill):
    import math
    d.polygon([(x+(r if i%2==0 else r*.45)*math.sin(i*math.pi/5),y-(r if i%2==0 else r*.45)*math.cos(i*math.pi/5)) for i in range(10)],fill=fill)
def review(name,stars,t,d,y=300):
    """an in-game passenger's review card; stars tick in one after another"""
    def fn(im,dr,u):
        dr.rounded_rectangle((90,y-112,990,y+112),38,fill=(255,255,255,255))
        dr.ellipse((124,y-66,256,y+66),fill=(20,110,105,255)); dr.text((190,y),name[0],font=F("TTRubik-Black.ttf",84),fill="white",anchor="mm")
        dr.text((290,y-42),name,font=F("TTRubik-Black.ttf",54),fill=(16,18,22,255),anchor="lm")
        for i in range(5): star(dr,318+i*74,y+46,33,(255,184,0,255) if i<stars and u>.18+i*.07 else (214,216,222,255))
        dr.text((950,y-42),"passenger",font=F("TTRubik-Bold.ttf",34),fill=(130,134,142,255),anchor="rm")
    return dict(t=t,d=d,style="draw",live=True,fn=fn,y=y)
def counter(speed,falls_fn,t,d,y=300):
    """speed of the test and the game's own count of falls"""
    def fn(im,dr,u):
        n=falls_fn(u); dr.rounded_rectangle((110,y-100,970,y+100),36,fill=(14,16,20,235))
        dr.text((160,y-40),"BRAKING FROM",font=F("TTRubik-Bold.ttf",34),fill=(170,176,186,255),anchor="lm"); dr.text((160,y+34),speed,font=F("TTRubik-Black.ttf",76),fill="white",anchor="lm")
        dr.text((920,y-40),"FELL OVER",font=F("TTRubik-Bold.ttf",34),fill=(170,176,186,255),anchor="rm"); dr.text((920,y+34),f"{n}/16",font=F("TTRubik-Black.ttf",76),fill=(255,92,80,255) if n else (150,245,190,255),anchor="rm")
    return dict(t=t,d=d,style="draw",live=True,fn=fn,y=y)
def endtag(t,d,y=1560):
    def fn(im,dr,u):
        s="TERRIBLE TRANSIT"; f=F("TTSign-Black.ttf",74); w=f.getlength(s)
        dr.rounded_rectangle((W/2-w/2-40,y-62,W/2+w/2+40,y+62),26,fill=(12,62,60,245)); dr.text((W/2,y),s,font=f,fill=(255,222,64,255),anchor="mm")
    return dict(t=t,d=d,style="draw",fn=fn,y=y)
def falls(clip,a,sp=1.0):
    import csv
    r=[int(float(x["falls"])) for x in csv.DictReader(open(os.path.join(R,"..","..","Recordings","first_five",clip+".csv")))]
    return lambda u: r[min(len(r)-1,max(0,int((a+u*sp)*60)))]-r[0]
class TL:
    """running clock for a cut: shot() returns its start time"""
    def __init__(s): s.S=[]; s.t=0
    def shot(s,c,a,d,**k): s.S.append(dict(c=c,a=a,d=d,**k)); t=s.t; s.t+=d; return t
