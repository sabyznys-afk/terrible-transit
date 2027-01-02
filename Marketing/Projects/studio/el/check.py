"""lines must not overlap or run past the end; takes must be long enough; every sound must exist"""
import sys,os,json,glob,csv,importlib.util
R="C:/tt-studio"; os.chdir(R); sys.path[:0]=[R,R+"/projects"]; D=json.load(open("durations.json"))
from concurrent.futures import ThreadPoolExecutor
import subprocess
ps=[]
for f in ("v8_quiet","v9_tutorial","v10_apology","v11_last_bus_2","v12_driver_replies"):
    s=importlib.util.spec_from_file_location(f,f"projects/{f}.py"); P=importlib.util.module_from_spec(s); s.loader.exec_module(P); ps.append(P)
cl=sorted({s["c"] for P in ps for s in P.SHOTS}); ln=lambda c:float(subprocess.run(["ffprobe","-v","error","-show_entries","format=duration","-of","csv=p=0",f"footage/{c}.mp4"],capture_output=True,text=True).stdout)
with ThreadPoolExecutor(6) as e: L=dict(zip(cl,e.map(ln,cl)))
for P in ps:
    T=sum(s["d"] for s in P.SHOTS); print("==",P.NAME,round(T,2),"s")
    v=sorted((x[1],x[1]+D[x[0]],x[0]) for x in P.VOICE)
    for a,b in zip(v,v[1:]):
        if a[1]>b[0]+.02: print("  overlap",a[2],b[2],round(a[1]-b[0],2))
    if v[-1][1]>T: print("  past end",v[-1][2],round(v[-1][1]-T,2))
    for s in P.SHOTS:
        if s["a"]+s["d"]*s.get("sp",1)>L[s["c"]]-.03: print("  take too short",s["c"],round(s["a"]+s["d"]*s.get("sp",1),2),L[s["c"]])
    m=sorted({x[0] for x in P.SFX if not os.path.exists(f"assets/el/{x[0]}.wav")}|{"music_"+x[0] for x in P.MUSIC if not os.path.exists(f"assets/el/music_{x[0]}.wav")}); print("  sounds missing:",len(m))
