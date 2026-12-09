"""Parse V2 board + tracker markdown into JSON. Used by the validator."""
import re, json, sys, pathlib
def rows(text, first_col_regex):
    out=[]
    for line in text.splitlines():
        if line.startswith('|'):
            cells=[c.strip() for c in line.strip().strip('|').split('|')]
            if re.fullmatch(first_col_regex, cells[0]): out.append(cells)
    return out
def parse(pkg):
    pkg=pathlib.Path(pkg)
    board=(pkg/'V2_30_DAY_EXECUTION_BOARD.md').read_text(encoding='utf-8')
    trk=(pkg/'V2_FULL_SCOPE_FEATURE_TRACKER.md').read_text(encoding='utf-8')
    tasks={}
    for c in rows(board, r'[A-Z]\d{2}[a-d]?|T00\d'):
        if len(c)!=10: continue
        tid=c[0]
        deps=[] if c[3] in('-','') else [d.strip() for d in c[3].split(',')]
        sd=int(re.match(r'D(\d+)',c[4]).group(1)); dd=int(re.match(r'D(\d+)',c[5]).group(1))
        tasks[tid]=dict(id=tid,name=c[1],lane=c[2],deps=deps,start=sd,done=dd,output=c[6],accept=c[7],verify=c[8],integ=c[9],start_txt=c[4],done_txt=c[5])
    feats={}
    for c in rows(trk, r'F-\d{3}'):
        if len(c)!=9: continue
        tasks_ref=[t.strip() for t in c[6].split(',')]
        feats[c[0]]=dict(id=c[0],cat=c[1],name=c[2],v2ms=c[3],plan=c[4],lever=c[5],tasks=tasks_ref,due=c[7],status=c[8])
    return tasks,feats
if __name__=='__main__':
    t,f=parse(sys.argv[1]); print(len(t),len(f))
    json.dump(dict(tasks=t,features=f),open(sys.argv[2],'w'),indent=1)
