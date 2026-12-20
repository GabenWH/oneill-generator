"""blender -b -t 6 -P tools/port/review.py -- quay (or baths, streetcar)"""
import bpy,struct,sys,math,gzip
import numpy as np
from mathutils import Vector
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=16
scene.cycles.max_bounces=2
scene.cycles.use_denoising=False
scene.render.resolution_x=1105
scene.render.resolution_y=671
scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Sky')
scene.world.color=(.75,.85,.65)
scene.view_settings.view_transform='Standard'
bpy.ops.object.light_add(type='SUN',location=(0,0,100))
sun=bpy.context.object
sun.rotation_euler=Vector((-1400,-1100,-1900)).to_track_quat('-Z','Y').to_euler()
sun.data.energy=2.25
sun.data.angle=.08
name=sys.argv[-1]
eye,aim={'quay':((536,143,2.50),(544,178,3.87)),'baths':((185,182.3,3.07),(209,193,1.41)),
         'streetcar':((547,269,3.3),(536,276,2.8)),'local':((547,269,3.3),(536,276,2.8))}[name]
def point(x,s,h):
    return np.array([(4000-h)*np.sin((81-s)/4000),x-549,4000-(4000-h)*np.cos((81-s)/4000)])
def file(key):return open('Assets/Resources/Harbor'+key+'.bytes','rb')
verts=[];colors=[]
def records(data,typ):
    b=np.frombuffer(data,dtype=[('v',typ,(3,3)),('c','<u4')])
    return b['v'].reshape(-1,3),b['c']&0xffffff
def add(v,c):
    verts.append(v);colors.append(c)
def prop(mesh,x,s,h,yaw=0,a=1,b=1,c=1):
    v,col=mesh
    angle=math.radians(yaw)
    dx,dy,dz=(v*np.array([a,b,c])).T
    across=dx*np.cos(angle)+dz*np.sin(angle)
    along=dz*np.cos(angle)-dx*np.sin(angle)
    q=(81-s)/4000
    add(point(x,s,h)+np.stack([across*np.cos(q)-dy*np.sin(q),along,dy*np.cos(q)+across*np.sin(q)],axis=1),col)
with file('District') as f:
    while header:=f.read(36):
        level,n,size,*bounds=struct.unpack('<3i6f',header)
        d=np.linalg.norm(np.mean(np.array(bounds).reshape(2,3),axis=0)-eye)
        buf=f.read(size)
        if (level==1 and d>=228) or (level==2 and d>=140) or (level==3 and d<228): continue
        v,c=records(gzip.decompress(buf),'<i4')
        add(point(*(v*.001).T).T,c)
with file('Ferns') as f:
    while row:=f.read(12):
        radius,n,m=struct.unpack('<3i',row)
        mesh=records(f.read(40*n),'<f4')
        for line in struct.iter_unpack('<7f',f.read(28*m)):
            if math.dist(line[:3],eye)<radius:prop(mesh,*line)
models={}
for key in ['Fleet','Collector']:
    with file(key) as f:
        while row:=f.read(8):
            k,n=struct.unpack('<2i',row)
            models[k]=records(f.read(40*n),'<f4')
for k,x,s,r in struct.iter_unpack('<i3f',file('Pots').read()):
    size=np.ptp(models[k][0],axis=0)
    scale=min(1,(r-.15)*2/math.hypot(size[0],size[2]))
    if math.dist(eye,(x,s,.495))<78:prop(models[k],x,s,.495,0,scale,scale,scale)
with file('Rail') as f:
    data=np.frombuffer(f.read(24*struct.unpack('<i',f.read(4))[0]),'<f8').reshape(-1,3)
    x,s,d=data.T
    u=np.interp(536,x,d)
    yaw=math.degrees(math.atan2(*[-np.diff(np.interp([u-3.6,u+3.6],d,s))[0],np.diff(np.interp([u-3.6,u+3.6],d,x))[0]]))
    for k in ((1,) if name=='local' else (5,6)):
        if math.dist(eye,(536,276,.59))<360:prop(models[k],536,276,.59,yaw)
verts=np.concatenate(verts).astype('f')
colors=np.concatenate(colors)
m=bpy.data.meshes.new('Packed district')
m.vertices.add(len(verts));m.vertices.foreach_set('co',verts.ravel())
m.loops.add(len(verts));m.loops.foreach_set('vertex_index',np.arange(len(verts),dtype='i'))
m.polygons.add(len(colors));m.polygons.foreach_set('loop_start',np.arange(0,len(verts),3,dtype='i'))
m.update()
obj=bpy.data.objects.new(m.name,m)
scene.collection.objects.link(obj)
idx,indices=np.unique(colors,return_inverse=True)
for color in idx:
    mat=bpy.data.materials.new(hex(color))
    mat.diffuse_color=tuple(((int(color)>>j&255)/255)**2.2 for j in [16,8,0])+(1,)
    m.materials.append(mat)
m.polygons.foreach_set('material_index',indices.astype('i'))
bpy.ops.object.camera_add()
cam=bpy.context.object
scene.camera=cam
cam.data.clip_end=2500
cam.location=point(*eye)
cam.rotation_euler=Vector(point(*aim)-point(*eye)).to_track_quat('-Z','Y').to_euler()
cam.data.lens=36*671/1105/2/math.tan(math.radians(27))
scene.render.filepath=str(Path('docs/waterfront/'+name+'.png').resolve())
bpy.ops.render.render(write_still=True)
