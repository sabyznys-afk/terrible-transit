import sys,os,subprocess,json
import soundfile as sf
from kokoro_onnx import Kokoro
k=Kokoro(r"D:\GameStudioTools\kokoro\kokoro-v1.0.onnx",r"D:\GameStudioTools\kokoro\voices-v1.0.bin")
OUT=r"C:\tt-studio\assets\voice"; os.makedirs(OUT,exist_ok=True)
# voice, speed, pitch (ffmpeg rubberband), lang
CH={"driver":("bm_lewis",1.0,0.94,"en-gb"),"gert":("bf_lily",0.84,1.12,"en-gb"),"karen":("af_bella",1.08,1.06,"en-us"),"carl":("am_puck",1.0,1.05,"en-us"),
"hr":("bm_daniel",1.0,1.0,"en-gb"),"doc":("bm_george",0.84,0.95,"en-gb"),"chad":("am_fenrir",1.05,0.98,"en-us"),"frank":("am_santa",0.95,0.95,"en-us"),
"sally":("af_nicole",0.85,1.0,"en-us"),"tina":("af_sky",1.1,1.1,"en-us"),"host":("am_michael",1.15,1.03,"en-us"),"sid":("am_onyx",0.95,0.9,"en-us")}
L=json.load(open(r"C:\tt-studio\lines.json",encoding="utf-8"))
only=set(sys.argv[1:]); D={}
for i,(ch,t) in L.items():
    f=os.path.join(OUT,i+".wav")
    if not only or i in only or not os.path.exists(f):
        v,sp,pi,la=CH[ch]; x,sr=k.create(t,voice=v,speed=sp,lang=la); sf.write(f+".raw.wav",x,sr)
        subprocess.run(["ffmpeg","-v","error","-y","-i",f+".raw.wav","-af",f"rubberband=pitch={pi},silenceremove=start_periods=1:start_threshold=-45dB,areverse,silenceremove=start_periods=1:start_threshold=-45dB,areverse,highpass=f=80,acompressor=threshold=-20dB:ratio=3:attack=5:release=80,loudnorm=I=-16:TP=-1.5","-ar","48000","-ac","1",f],check=True); os.remove(f+".raw.wav")
    D[i]=round(sf.info(f).duration,2)
json.dump(D,open(r"C:\tt-studio\durations.json","w"),indent=0); print(D)
