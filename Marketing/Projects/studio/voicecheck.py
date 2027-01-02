import importlib.util,sys,numpy as np,os
sys.path.insert(0,'.');sys.path.insert(0,'projects'); import edit
f=sys.argv[1]; s=importlib.util.spec_from_file_location('p',f);P=importlib.util.module_from_spec(s);s.loader.exec_module(P)
mix=edit.decode(f'out/{P.NAME}.mix.wav'); res=[]
for v in P.VOICE:
    x=edit.decode(f'assets/voice/{v[0]}.wav'); a=max(0,int(v[1]*48000)-2400); m=mix[a:a+len(x)+4800]; n=1<<(len(m)+len(x)).bit_length()
    c=np.fft.irfft(np.fft.rfft(m,n)*np.conj(np.fft.rfft(x,n)),n)[:4801]; l=int(np.argmax(c)); y=m[l:l+len(x)]; q=x[:len(y)]
    g=(y*q).sum()/(q*q).sum(); rest=y-g*q; res.append((v[0],round(float(10*np.log10(g*g*(q*q).mean()/max((rest*rest).mean(),1e-9))),1)))
print(P.NAME,res)
