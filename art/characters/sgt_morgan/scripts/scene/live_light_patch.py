"""patch.py <hangar.json in> <out>: the live scene's rack and floor light. Only the "live" (played) entries change; --film sees the old lamps and three of energy 0."""
import json,sys
src,dst=sys.argv[1:3]; d=json.load(open(src)); L={l['name']:l for l in d['lights']}
CHANGE={'BenchFill':{'light_energy':13.0,'specular':.05,'direction':[.38,-.5,-.8],'up':[0,1,0],'spot_angle_deg':42.0,'range':6.0},
        'RailFill':{'light_energy':.8,'specular':3.0},
        'FarFloor':{'off':True}}
NEW={'FloorRight':dict(mask=4,colour=[.76,.87,1.0],position=[3.9,8.0,-4.6],direction=[0,-1,-.12],up=[0,0,-1],light_energy=130.0,spot_angle_deg=46.0,range=22.0,specular=0.0),
     'RackWarm':dict(mask=1,colour=[1.0,.72,.45],position=[-.7,2.6,-3.8],direction=[-.2,-.85,.1],up=[0,0,-1],light_energy=4.0,spot_angle_deg=50.0,range=4.5,specular=.8),
     'RedChest':dict(mask=1,colour=[.8,.92,1.0],position=[2.4,2.6,-.6],direction=[.27,-.42,-.86],up=[0,1,0],light_energy=18.0,spot_angle_deg=20.0,range=7.5,specular=.4)}
if len(sys.argv)>3: CHANGE,NEW=(lambda e:(e.get('CHANGE',CHANGE),e.get('NEW',NEW)))(json.load(open(sys.argv[3])))
for n,c in CHANGE.items(): L[n].setdefault('live',{}).update(c)
for n,c in NEW.items():
    assert n not in L; c=dict(c); m,col=c.pop('mask'),c.pop('colour')
    d['lights'].append({'name':n,'type':'live only','colour_linear':col,'godot':{**{k:c[k] for k in('position','direction','up','spot_angle_deg','range','specular')},'node':'SpotLight3D','shadow':False,'light_size_m':0.0,'light_energy':0.0},'cull_mask':m,'on':'floor' if m==4 else 'set','live':{'light_energy':c['light_energy']}})
json.dump(d,open(dst,'w'),indent=1)
