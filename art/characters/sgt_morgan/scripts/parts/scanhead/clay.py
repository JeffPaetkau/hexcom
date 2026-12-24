"""The head's bare form at rest, one row a head, and how far the hair roots stand from the skin (a few seconds, no GPU).

  "$SGT_BLENDER" -b --python scripts/parts/scanhead/clay.py -- <out.png, full path> old=<head.blend> new=<other.blend> ...

Any change of shape is judged here first: stubble and colour hid a pinched jaw that clay showed at once (scanhead.md, second round).
"""
import bpy,sys,math,numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; tiles=[]
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
sc.render.engine='BLENDER_WORKBENCH'; sh=sc.display.shading; sh.light='STUDIO'; sh.color_type='SINGLE'; sh.single_color=(.62,.60,.57); sh.show_cavity=True; sh.cavity_type='WORLD'; sh.show_shadows=True
sc.render.resolution_x=sc.render.resolution_y=560; sc.world=bpy.data.worlds.new('w'); sc.world.color=(.9,.9,.9)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); cam.data.lens=85; sc.collection.objects.link(cam); sc.camera=cam
for arg in a[1:]:
    n,f=arg.split('=',1)
    with bpy.data.libraries.load(f,link=False) as (s,d): d.objects=[o for o in s.objects if o in('Head.Skin',) or 'Hair' in o or 'Eye' in o and 'Game' not in o]
    objs=[o for o in d.objects if o]; sk=next(o for o in objs if o.name.startswith('Head.Skin'))
    co=np.empty(len(sk.data.vertices)*3,np.float32); sk.data.vertices.foreach_get('co',co); co=co.reshape(-1,3); kd=KDTree(len(co)); [kd.insert(c,i) for i,c in enumerate(co)]; kd.balance()
    for o in objs:
        if o.type=='CURVES':
            p=np.empty(len(o.data.points)*3,np.float32); o.data.points.foreach_get('position',p); p=p.reshape(-1,3); fi=np.empty(len(o.data.curves),np.int32); o.data.curves.foreach_get('first_point_index',fi); r=p[fi][::37]; dd=np.array([kd.find(x)[2] for x in r])*1000
            print('[clay]',n,o.name,'curves',len(fi),'root to skin mm: median %.1f 99%% %.1f max %.1f'%(np.median(dd),np.percentile(dd,99),dd.max()),'matrix is identity:',np.allclose(np.array(o.matrix_basis),np.eye(4)))
    for o in list(objs):
        if o is not sk and not(o.type=='MESH' and 'Eye' in o.name): objs.remove(o)
    for o in objs: 
        for m in list(o.modifiers): 
            if m.type=='ARMATURE': o.modifiers.remove(m)
        o.parent=None; sc.collection.objects.link(o)
        for q in o.data.polygons: q.use_smooth=True
    top=co[:,2].max(); mid=Vector(((co[:,0].min()+co[:,0].max())/2*0,co[co[:,2]>top-.2][:,1].mean(),top-.150))
    for t,(az,el) in enumerate([(-22,-6),(0,0),(40,-4),(90,0),(-90,0)]):
        A=math.radians(az); E=math.radians(el); v=Vector((math.sin(A)*math.cos(E),-math.cos(A)*math.cos(E),math.sin(E))); cam.location=mid+v*.75; cam.rotation_euler=(-v).to_track_quat('-Z','Y').to_euler(); f2=bpy.app.tempdir+f'{n}{t}.png'; sc.render.filepath=f2; bpy.ops.render.render(write_still=True); im=bpy.data.images.load(f2); px=np.empty(560*560*4,np.float32); im.pixels.foreach_get(px); tiles.append(px.reshape(560,560,4))
    for o in objs: bpy.data.objects.remove(o)
r=[np.concatenate(tiles[i:i+5],1) for i in range(0,len(tiles),5)]; g=np.concatenate(r[::-1],0); im=bpy.data.images.new('o',g.shape[1],g.shape[0]); im.pixels.foreach_set(g.ravel()); im.filepath_raw=out; im.file_format='PNG'; im.save()
