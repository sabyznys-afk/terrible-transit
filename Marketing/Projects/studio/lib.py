import json
from pathlib import Path
def v(x,y,z): return {"x":x,"y":y,"z":z}
def A(who,on="seat",x=0,y=0,z=0,yaw=0,pose="",face="Calm",look="none",id=0):
    return {"who":who,"on":on,"pos":v(x,y,z),"yaw":yaw,"pose":pose,"face":face,"look":look,"id":id}
def Q(t,action,who=0,arg="",value=0,x=0,y=0,z=0): return {"t":t,"action":action,"who":who,"arg":arg,"value":value,"x":x,"y":y,"z":z}
def clip(name,kind,seconds,**kw):
    c={"name":name,"kind":kind,"seconds":seconds,"weather":"sunny","drive":"idle","walk":"none","bus":"city","at":"","target":"","only":"","fov":55,"fov2":0,"hand":0,"speed":0,"lag":0,"orbit":0,"offset":0,"value":0,
       "from":v(0,0,0),"to":v(0,0,0),"from2":v(0,0,0),"to2":v(0,0,0),"crew":1,"fill":0,"riders":0,"pick":0,"events":False,"hideTags":True,"empty":True,"traffic":False,"noLife":False,"batter":False,"allStand":False,"noDriver":False,"settle":0,"cues":[],"cast":[]}
    for k,val in kw.items():
        k={"from_":"from"}.get(k,k); assert k in c or k in("preroll","hud","uiEvery","route","roles","breakdowns","scene","depot","station"),k
        c[k]=v(*val) if isinstance(val,tuple) else val
    return c
def write(path,clips): Path(path).write_text(json.dumps({"clips":clips},indent=1),encoding="utf-8"); print(len(clips),"clips ->",path)
