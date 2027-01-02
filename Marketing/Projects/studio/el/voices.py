"""cut the ElevenLabs takes into one wav per line (parallel), update durations.json. Missing takes are skipped and listed."""
import glob,json,os,subprocess,sys
from concurrent.futures import ThreadPoolExecutor
import numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from split import load,parts
R=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); SR=48000
RADIO="highpass=f=380,lowpass=f=3000,volume=6dB,acompressor=threshold=-24dB:ratio=8,"
# voice: (file word, pause length, [(line, number of spoken stretches it is made of)], ...)
M={"driver":("Night Bus",.4,[("a1",1),("a2",1),("a3",2),("a4",1),("a5",1),("a6",1),("a7",2),("m1",1),("m3",1),("m5",1),("m7",2),("p2",1),("p4",1),("p6",1),("p8",1)]),
"host":("Liam",.35,[("q0",1),("q1",2),("q2",3),("q3",2),("q4",1),("p0",1)]),
"tut":("Jessica",.45,[(f"t{i}",1) for i in range(1,10)]),
"ctrl":("Daniel",.6,[("m2",1),("m4",2),("m6",2)]),"gertr":("Grandma",.6,[("m8",1),("m9",1),("p7",1)]),
"karen":("Matilda",.5,[("a8",1),("t10",1),("-",1)]),"brad":("Chris",.5,[("p1",1),("-",1)]),"tina":("Laura",.5,[("p3",1),("-",1)]),"frank":("Bill",.5,[("p5",1),("-",1)])}
GAP=json.load(open(os.path.join(R,"el","gap.json"))) if os.path.exists(os.path.join(R,"el","gap.json")) else {}
def one(j):
    i,x,rad=j; x=x.copy(); n=480; x[:n]*=np.linspace(0,1,n); x[-n*3:]*=np.linspace(1,0,n*3); o=os.path.join(R,"assets","voice",i+".wav")
    subprocess.run(["ffmpeg","-v","error","-y","-f","f32le","-ar","48000","-ac","1","-i","-","-af",(RADIO if rad else "")+"loudnorm=I=-16:TP=-2:LRA=11,aresample=48000","-ac","1",o],input=x.tobytes(),check=True)
    return i,round(len(x)/SR,3)
jobs=[]; bad=[]
for k,(word,gap,L) in M.items():
    f=sorted(glob.glob(os.path.join(R,"el","raw","**","*"+word+"*.mp3"),recursive=True))
    if not f: bad.append(k+": no file yet"); continue
    x=load(f[-1]); p=parts(x,GAP.get(k,gap)); need=sum(n for _,n in L)
    if len(p)!=need: bad.append(f"{k}: {len(p)} stretches, expected {need}: {[(round(float(a),2),round(float(b-a),2)) for a,b in p]}"); continue
    c=0
    for i,n in L:
        a,b=p[c][0],p[c+n-1][1]; c+=n
        if i!="-": jobs.append((i,x[max(0,int((a-.03)*SR)):int((b+.1)*SR)],i in("m2","m4","m6","m8")))
d=json.load(open(os.path.join(R,"durations.json"))); 
for i,x,r in [j for j in jobs if j[0]=="p7"]:        # the giggle ends at 2.6 s; "Nice house." gets its own caption
    jobs=[j for j in jobs if j[0]!="p7"]+[("p7",x[:int(2.6*SR)],r),("p7b",x[int(2.75*SR):],r)]
with ThreadPoolExecutor(6) as e: new=dict(e.map(one,jobs))
print({k:(d.get(k),v) for k,v in new.items()}); d.update(new); json.dump(d,open(os.path.join(R,"durations.json"),"w"),indent=1); print("\n".join(bad))
