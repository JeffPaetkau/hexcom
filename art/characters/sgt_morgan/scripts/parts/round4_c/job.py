"""job.py out views [parts] [k=v json ...]: hand a job to the running look loop and wait for it."""
import sys,json,time,os
E=os.environ['JOBE']
G='E:/hexcom/art/characters/sgt_morgan/cache/round4_c/scanhead/src/godot/'


a=sys.argv[1:]; j={"out":"E:/hexcom/art/characters/sgt_morgan/renders/head_engine/r4/"+a[0],"views":a[1].split(','),"n":int(time.time()*100)%100000000}
for x in a[2:]:
    if x=="parts": j["parts"]=True
    else: k,v=x.split('=',1); j[k]=json.loads(v)
f=E+'job.json.new'; json.dump(j,open(f,'w')); os.replace(f,E+'job.json'); t=time.time()
while time.time()-t<100:
    try:
        if open(E+'done.json').read()==str(j["n"]): break
    except OSError: pass
    time.sleep(.2)
else: print("TIMEOUT")
print(round(time.time()-t,1),"s")
L=open(E+'serve.log',encoding='utf-8',errors='replace').read().splitlines()
bad=[l for l in L if 'ERROR' in l or 'error' in l.lower()]
print("\n".join(bad[-6:]))
