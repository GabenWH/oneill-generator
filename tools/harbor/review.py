"""blender -b -t 6 -P tools/harbor/review.py -- /tmp/harbor.bin /tmp/harbor.png"""
import bpy,struct,sys,math
from mathutils import Vector
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=16
scene.cycles.max_bounces=3
scene.cycles.use_denoising=False
scene.render.resolution_x=1440
scene.render.resolution_y=960
scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Sky')
scene.world.color=(.45,.59,.76)
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
bpy.ops.object.light_add(type='SUN',location=(0,0,100))
sun=bpy.context.object
sun.rotation_euler=(.56,-.57,-.22)
sun.data.energy=3.8
sun.data.angle=.105
def readmesh(f,n):
    return [struct.unpack('<9fi',f.read(40)) for i in range(n)]
props={}
with open('Assets/Resources/HarborProps.bytes','rb') as f:
    for _ in range(3):
        key,n=struct.unpack('<ii',f.read(8))
        props[key]=readmesh(f,n)
verts=[];colors=[]
def point(x,h,z):
    return (math.sin(x/4000)*(4000-h),z,4000-math.cos(x/4000)*(4000-h))
def add(faces,offset=(0,0,0)):
    x,y,z=offset
    for record in faces:
        for i in [6,3,0]:
            a,b,c=record[i:i+3]
            verts.append(point(x+a,y+b,z+c))
        colors.append(record[9])
with open(sys.argv[-2],'rb') as f:
    add(readmesh(f,struct.unpack('<i',f.read(4))[0]))
    for key,x,y,z in struct.iter_unpack('<ifff',f.read()):add(props[key],(x,y,z))
for x in range(-700,700,5):
    a=(x,0,-600);b=(x,0,600);c=(x+5,0,600);d=(x+5,0,-600)
    add([a+b+c+(0x327e82,),a+c+d+(0x327e82,)])
m=bpy.data.meshes.new('Generated district')
m.from_pydata(verts,[],[(i,i+1,i+2) for i in range(0,len(verts),3)])
obj=bpy.data.objects.new(m.name,m)
scene.collection.objects.link(obj)
idx={}
for color in set(colors):
    mat=bpy.data.materials.new(hex(color))
    mat.diffuse_color=tuple(((color>>j&255)/255)**2.2 for j in [16,8,0])+(1,)
    idx[color]=len(m.materials);m.materials.append(mat)
m.polygons.foreach_set('material_index',[idx[i] for i in colors])
bpy.ops.object.camera_add()
cam=bpy.context.object
scene.camera=cam
cam.data.clip_end=2500
def render(eye,target,lens,path):
    cam.location=eye
    cam.rotation_euler=(Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=lens
    scene.render.filepath=path
    bpy.ops.render.render(write_still=True)
render((78,-319,257),(0,-4,0),36,sys.argv[-1])
render((31,-87,26),(1,-23,4),35,sys.argv[-1].replace('.png','-street.png'))
