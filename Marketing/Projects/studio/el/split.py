"""split.py <mp3> [gap]: spoken stretches between pauses"""
import sys,subprocess,numpy as np
def load(f): return np.frombuffer(subprocess.run(["ffmpeg","-v","error","-i",f,"-f","f32le","-ac","1","-ar","48000","-"],capture_output=True,check=True).stdout,np.float32)
def parts(x,gap=.6,thr=.012):
    w=480; e=np.sqrt(np.add.reduceat(x[:len(x)//w*w]**2,np.arange(0,len(x)//w*w,w))/w)>thr; i=np.flatnonzero(e); out=[]; s=p=i[0]
    for k in i[1:]:
        if (k-p)*.01>gap: out.append((s*.01,(p+1)*.01)); s=k
        p=k
    return [(a,b) for a,b in out+[(s*.01,(p+1)*.01)] if b-a>.12]
if __name__=="__main__":
    x=load(sys.argv[1])
    for g in map(float,sys.argv[2:] or ["0.6"]): q=parts(x,g); print(g,len(q),[(round(a,2),round(b-a,2)) for a,b in q])
