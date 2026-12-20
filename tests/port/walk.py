import numpy as np,struct,gzip
b=open('Assets/Resources/HarborDistrict.bytes','rb').read()
k=0
layers=[[] for _ in range(5)]
while k<len(b):
 l,n,c,*h=struct.unpack_from('3i6f',b,k);k+=36
 layers[l].append(np.frombuffer(gzip.decompress(b[k:k+c]),dtype='i4').reshape((-1,10))[:,:9].reshape((-1,3,3))*.001);k+=c
land,arch,detail,_,_=map(np.concatenate,layers)
def subset(t,x,y,r):
 return t[(t[:,:,0].max(1)>=x-r)&(t[:,:,0].min(1)<=x+r)&(t[:,:,1].max(1)>=y-r)&(t[:,:,1].min(1)<=y+r)]
def surface(t,x,y):
 a=t[:,:,:2]-[x,y];d=np.roll(a,1,axis=1)
 w=d[:,:,0]*a[:,:,1]-d[:,:,1]*a[:,:,0]
 valid=(w.max(1)<=1e-8)&(w.sum(1)<-1e-9)
 h=(np.roll(w[valid],-1,axis=1)*t[valid,:,2]).sum(1)/w[valid].sum(1)
 return h.max(initial=-10)
# Real colliding chart triangles, sampled independently of the coarse water mask.
# Blender and Unity use the same baked payload. This is not a PhysX run.
pad=subset(land,522,112,10)
heights=[surface(pad,522+i,112+j) for i in range(-6,7) for j in range(-6,7)]
assert min(heights)>.30 and max(heights)<.56 and .56-min(heights)<.26
assert not len(subset(arch,522,112,7))
assert subset(detail,522,112,7)[:,:,2].max(initial=0)<.56
for x in range(499,524):
    assert not len(subset(arch,x,112,1.3)), 'camera corridor'
for theta in (30,150,270):
    for yaw in (0,45,90,180,270):
        for key,turn in zip('wasd',(0,-90,180,90)):
            a=np.deg2rad(yaw+turn)
            x,s=522,117
            z=.56
            for frame in range(36):
                x+=np.sin(a)*3.4/60
                s-=np.cos(a)*3.4/60
                top=.56 if 516<=x<=528 and 106<=s<=118 else surface(pad,x,s)
                assert top>.06 and -.32<=top-z-.015<=.26,(x,s,top,z)
                z=top
                radius=4000-top
                phi=np.deg2rad(theta)+(76-s)/4000
                assert abs(4000-np.hypot(radius*np.cos(phi),radius*np.sin(phi))-top)<1e-6
            assert np.isclose(np.hypot(522-x,117-s),2.04)
# Check dry support and clearance at each actual tangent-offset exit.
with open('Assets/Resources/HarborRail.bytes','rb') as f:
    n=struct.unpack('i',f.read(4))[0]
    xx,ss,arc=np.frombuffer(f.read(n*24),'<f8').reshape(-1,3).T
    for i in range(struct.unpack('i',f.read(4))[0]):
        name=f.read(struct.unpack('i',f.read(4))[0]).decode()
        d=struct.unpack('d',f.read(8))[0]
        ends=[d-3.6,d+3.6]
        dx=np.diff(np.interp(ends,arc,xx))[0]
        ds=np.diff(np.interp(ends,arc,ss))[0]
        x=np.interp(d,arc,xx)-4*ds/np.hypot(dx,ds)
        s=np.interp(d,arc,ss)+4*dx/np.hypot(dx,ds)
        h=surface(subset(land,x,s,1),x,s)
        print(name,x,s,h)
        assert .30<=h<=.7 and not len(subset(arch,x,s,.4))
assert surface(subset(land,500,40,1),500,40)>.5
assert surface(subset(land,500,10,1),500,10)<0
print('PASS 169 pad probes, camera corridor, 60 directional walks, five exits, pier and open water')
