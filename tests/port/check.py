"""Validate the stored geometry, world wrapping and pre-frustum render budget."""
import gzip,struct,math,collections
from pathlib import Path
def asset(k):return Path('Assets/Resources/Harbor'+k+'.bytes').read_bytes()
views={'start':(522,117,2.215),'quay':(536,143,2.5),'baths':(185,182.3,3.07),'car':(536,276,2.39)}
def point(x,s,h):
    return (x,(4000-h)*math.sin((81-s)/4000),(4000-h)*math.cos((81-s)/4000))
def near(v,p,r):return math.dist(point(*v),point(*p))<r
stats=collections.Counter()
unique=0
def submit(k,n,instances=1):
    if instances:
        stats[k,'triangles']+=n*instances
        stats[k,'batches']+=1
b=asset('District');off=0
levels=collections.Counter()
hits=collections.Counter()
while off<len(b):
    level,n,size,*bounds=struct.unpack_from('<3i6f',b,off);off+=36
    data=gzip.decompress(b[off:off+size]);off+=size
    assert len(data)==40*n
    levels[level]+=n
    if level==4:continue
    unique+=n
    centre=[(a+b)/2 for a,b in zip(bounds,bounds[3:])]
    for k,v in views.items():
        if near(v,centre,[2300,228,140,1900][level]) and (level!=3 or not near(v,centre,228)):submit(k,n)
    if level==0:
        for x,s,h,a,b1,h1,u,w,h2,c in struct.iter_unpack('<9iI',data):
            assert (a-x)*(w-s)-(b1-s)*(u-x)<=3000
            for k,(xx,ss,_) in views.items():
                if min(x,a,u)<=xx*1000<=max(x,a,u) and min(s,b1,w)<=ss*1000<=max(s,b1,w):
                    def side(x,s,a,b):return (a-x)*(ss*1000-s)-(b-s)*(xx*1000-x)
                    if max(side(x,s,a,b1),side(a,b1,u,w),side(u,w,x,s))<=0:hits[k]+=1
assert all(hits[k] for k in ('quay','baths','car')),hits
renderers={k:stats[k,"batches"] for k in views}
shore=asset('Shore')
assert len(shore)==1560*620 and not shore[740+1560*10]
for x,s in [(536,143),(536,276),(185,182)]:assert shore[x+240+1560*s]
b=asset('Ferns');off=0
trees=grass=0
while off<len(b):
    r,n,m=struct.unpack_from('<iii',b,off);off+=12+40*n
    if r==18:grass+=m
    else:trees+=m
    assert 0<m<=1023
    unique+=n
    rows=list(struct.iter_unpack('<7f',b[off:off+28*m]));off+=28*m
    for k,v in views.items():submit(k,n,sum(near(v,p[:3],r) for p in rows))
assert trees==3206 and grass==3857
pots=list(struct.iter_unpack('<i3f',asset('Pots')))
assert {p[0] for p in pots}=={117,118,122}
for name in ('Fleet','Collector'):
    b=asset(name);off=0
    while off<len(b):
        i,n=struct.unpack_from('<ii',b,off);off+=8+40*n
        if i==1:assert n==4496;continue
        unique+=n
        for k,v in views.items():
            if i in (5,6):
                visible=int(near(v,(536,276,.59),360))
                submit(k,n,visible)
                renderers[k]+=visible
            else:submit(k,n,sum(near(v,(x,s,.495),78) for key,x,s,_ in pots if key==i))
    assert off==len(b)
print('ground hits',hits,'layers',levels,'unique',unique)
for k in views:
    print(k,stats[k,'triangles'],renderers[k],stats[k,'batches'])
    assert 0<stats[k,'triangles']<500000 and stats[k,'batches']<200
