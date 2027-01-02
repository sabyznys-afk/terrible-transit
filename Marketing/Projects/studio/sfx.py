import numpy as np, soundfile as sf, subprocess, os
from scipy.signal import butter,sosfilt
S=48000; O=r"C:\tt-studio\assets\sfx\\"; r=np.random.default_rng(7)
t=lambda d:np.arange(int(S*d))/S
def bp(x,lo,hi): return sosfilt(butter(2,[lo,hi],"band",fs=S,output="sos"),x)
def lp(x,f): return sosfilt(butter(4,f,fs=S,output="sos"),x)
def w(n,x,p=.85): x=np.asarray(x); sf.write(O+n+".wav",(x/np.abs(x).max()*p).astype(np.float32),S)
T=t(1.9); f=46+55*np.exp(-T*16); b=np.sin(2*np.pi*np.cumsum(f)/S)*np.exp(-T*2.3); b=np.tanh(b*3)+.35*lp(r.normal(size=T.size),300)*np.exp(-T*9); w("boom",b)
T=t(3.2); w("riser",(bp(r.normal(size=T.size),300,5000)*.5+np.sin(2*np.pi*np.cumsum(80+500*(T/3.2)**2)/S)*.5)*(T/3.2)**2.4)
T=t(1.2); s=sum(np.sin(2*np.pi*q*T+i) for i,q in enumerate([740,785,831,1108,1174,1480])); w("sting",s*np.exp(-T*2.6)*(1-np.exp(-T*300))+.4*np.sin(2*np.pi*55*T)*np.exp(-T*3))
T=t(.9); h=np.sin(2*np.pi*52*T)*np.exp(-T*22); h[int(.26*S):]+=.7*(np.sin(2*np.pi*46*T)*np.exp(-T*22))[:len(h)-int(.26*S)]; w("heart",h)
T=t(4); d=sum(np.sin(2*np.pi*q*T*(1+.0006*np.sin(T*i)))/i**.6 for i,q in enumerate([41,61.5,82.6,123,87.3],1)); w("drone",d*np.minimum(1,np.minimum(T,4-T)*2)+.15*lp(r.normal(size=T.size),220))
T=t(.5); w("pop",np.sin(2*np.pi*np.cumsum(300+900*np.exp(-T*40))/S)*np.exp(-T*30))
T=t(.35); w("tick",np.sin(2*np.pi*1900*T)*np.exp(-T*60)+.5*np.sin(2*np.pi*900*T)*np.exp(-T*45))
T=t(.7); w("zap",np.sign(np.sin(2*np.pi*100*T))*(r.random(T.size)>.35)*np.exp(-T*5)*(np.sin(T*60)>-.3))
T=t(3); c=np.zeros(T.size)
for k in np.arange(0,3,.55):
    for j in range(3):
        i=int((k+j*.045)*S); q=t(.035); c[i:i+q.size]+=(np.sin(2*np.pi*4300*q)*np.sin(np.pi*q/.035))[:max(0,c.size-i)]
w("crickets",c,.5)
# crowd scream: many voices, spread
from kokoro_onnx import Kokoro
k=Kokoro(r"D:\GameStudioTools\kokoro\kokoro-v1.0.onnx",r"D:\GameStudioTools\kokoro\voices-v1.0.bin")
mix=np.zeros(int(S*2.6))
for i,(v,l) in enumerate([("af_bella","Aaaaaah!"),("am_puck","Whoaaaaa!"),("bf_lily","Aaaaah!"),("am_fenrir","Waaaaaah!"),("af_sky","Eeeeeek!"),("bm_lewis","Nooooooo!"),("am_onyx","Aaaaargh!")]):
    x,sr=k.create(l,voice=v,speed=.62); f=O+"tmp.wav"; sf.write(f,x,sr)
    subprocess.run(["ffmpeg","-v","error","-y","-i",f,"-af",f"rubberband=pitch={1.15+.07*(i%4)},silenceremove=start_periods=1:start_threshold=-40dB","-ar","48000","-ac","1",O+"tmp2.wav"],check=True)
    y,_=sf.read(O+"tmp2.wav"); a=int(.05*i*S); n=min(y.size,mix.size-a); mix[a:a+n]+=y[:n]/np.abs(y).max()
    print(v,round(y.size/S,2))
os.remove(O+"tmp.wav"); os.remove(O+"tmp2.wav"); w("scream",np.tanh(mix*.8),.8)
