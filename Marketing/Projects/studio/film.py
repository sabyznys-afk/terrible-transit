"""film.py <shots.json> <outdir> [--stills] [--only a,b] [--jobs 2]: runs the filming player hidden (batch mode), split over jobs, with a watchdog."""
import shutil,sys,json,subprocess,time,os,argparse
p=argparse.ArgumentParser(); p.add_argument("shots"); p.add_argument("out"); p.add_argument("--stills",action="store_true"); p.add_argument("--only",default=""); p.add_argument("--jobs",type=int,default=2); a=p.parse_args()
R=r"C:\tt-studio"; out=os.path.join(R,a.out); os.makedirs(out,exist_ok=True)
names=[c["name"] for c in json.load(open(os.path.join(R,a.shots)))["clips"]]
if a.only: names=[n for n in names if n in a.only.split(",")]
jobs=[names[i::a.jobs] for i in range(a.jobs)]; run=[]
for i,j in enumerate(jobs):
    if not j: continue
    d=os.path.join(out,f"_j{i}"); os.makedirs(d,exist_ok=True); lg=os.path.join(d,"log.txt")
    if os.path.exists(lg): os.remove(lg)
    cmd=[R+r"\Game\Build\TerribleTransit.exe","-batchmode","-ttCapture",d,"-ttShots",os.path.join(R,a.shots),"-ttFfmpeg",shutil.which("ffmpeg"),"-logFile",d+".player.log","-ttOnly",",".join(j)]+(["-ttStills"] if a.stills else [])
    run.append([subprocess.Popen(cmd,creationflags=0x4000),d,time.time()])
t0=time.time()
def newest(d): return max([os.path.getmtime(os.path.join(d,f)) for f in os.listdir(d)]+[0])
while any(r[0].poll() is None for r in run):
    time.sleep(1)
    for r in run:
        if r[0].poll() is None and time.time()-max(newest(r[1]),r[2])>100: r[0].kill(); print("watchdog stopped",r[1])
for r in run:
    for f in os.listdir(r[1]):
        if f!="log.txt": os.replace(os.path.join(r[1],f),os.path.join(out,f))
    print(open(os.path.join(r[1],"log.txt")).read() if os.path.exists(os.path.join(r[1],"log.txt")) else "no log "+r[1])
print("seconds",round(time.time()-t0))
