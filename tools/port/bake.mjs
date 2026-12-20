// Run with node 24 and read-only paths to the three pinned dist directories.
import fs from 'node:fs';
import {createHash} from 'node:crypto';
import {resolve} from 'node:path';
const [water,beauty,tide,out]=process.argv.slice(2).map(p=>resolve(p));
const mod=name=>import(beauty+'/'+name);
const T=await mod('vendor/three.module.min.js');
const {townGroundH,createHarborLandscape}=await mod('harbor-landscape.mjs');
// Keep each whole building, including its rooftop details, in a single LOD cell.
const architectureCode=fs.readFileSync(beauty+'/harbor-architecture.mjs','utf8')
 .replace('Math.floor(x/280),Math.floor(s/255)','Math.floor(x/120),Math.floor(s/120)');
const {createHarborArchitecture}=await import('data:text/javascript;base64,'+Buffer.from(architectureCode).toString('base64'));
// Replace alternate empty planters with catalog vessels. Keep every orchard tree basin.
const realm=fs.readFileSync(beauty+'/harbor-public-realm.mjs','utf8')
 .replaceAll("from './","from 'file://"+beauty+"/")
 .replace('function inCourtGeometry(b,{x,s,type},i,family){',"$& if(type==='herb'||(type==='planter'&&i%2))return;");
const {createPublicRealm}=await import('data:text/javascript;base64,'+Buffer.from(realm).toString('base64'));
const {createBathingLawn,bathingLawnPlan}=await mod('bathing-lawn.mjs');
const {createFernVegetation}=await mod('fern-vegetation.mjs');
const {createTramElectrics}=await mod('beauty-tram.mjs');
const {makeNetwork,trainAt,along}=await mod('tram-model.mjs');
const bytes=fs.readFileSync(water+'/assets/town.json');
if(!bytes.equals(fs.readFileSync(beauty+'/assets/town.json'))||
   createHash('sha256').update(bytes).digest('hex')!=='634c21f2b07136664e29359b9f5f3af1a880022d4a654937b12ed8cb930e3d49')throw Error('Plan revision mismatch');
const data=JSON.parse(bytes),R=data.radius,height=townGroundH(data);
const V=(x,s,h=0)=>new T.Vector3(-x,R-(R-h)*Math.cos(s/R),(R-h)*Math.sin(s/R));
const radialUp=s=>new T.Vector3(0,Math.cos(s/R),-Math.sin(s/R));
const parent=new T.Group(),args={T,data,height,V,radialUp,parent};
createHarborLandscape(args);
const architecture=createHarborArchitecture(args);
createBathingLawn(args);
const courts=createPublicRealm(args);
const line=makeNetwork(data).local;
const electrical=createTramElectrics({...args,height:height+.12,town:data,line});
const trees=data.trees.filter(t=>!bathingLawnPlan.contains(t.x,t.s)).concat(courts.orchardTrees);
const fern=JSON.parse(fs.readFileSync(beauty+'/assets/ferns/geometry.json'));
// Expose the original placement rows before the view-dependent draw limit.
const vegetationCode=fs.readFileSync(beauty+'/fern-vegetation.mjs','utf8')
 .replace('return {group,ready,update};','return {group,ready,update,buckets};')
 .replace("new URL('./assets/ferns/geometry.json', import.meta.url)","'unused'");
const {createFernVegetation:makeTrees}=await import('data:text/javascript;base64,'+Buffer.from(vegetationCode).toString('base64'));
const plants=makeTrees({...args,parent:new T.Group(),data:{...data,trees,areas:[...data.areas,{kind:'plaza',points:bathingLawnPlan.bounds}]},read:()=>fern});
console.log(await plants.ready,architecture.stats,courts.features.length);
parent.updateMatrixWorld(true);
import {gzipSync} from 'node:zlib';
import {createRequire} from 'node:module';
const play=createRequire(import.meta.url)(tide+'/game.js');
const save=(name,b)=>fs.writeFileSync(out+'/'+name+'.bytes',b);
const ints=(...a)=>Buffer.from(new Int32Array(a).buffer);
const floats=(...a)=>Buffer.from(new Float32Array(a).buffer);
const doubles=(...a)=>Buffer.from(new Float64Array(a).buffer);
save('HarborRail',Buffer.concat([ints(line.points.length),...line.points.map((p,i)=>doubles(...p,line.cumulative[i])),
 ints(line.stops.length),...line.stops.map(p=>Buffer.concat([ints(p.name.length),Buffer.from(p.name),doubles(p.distance)])),
 ints(line.phases.length),...line.phases.map(p=>Buffer.concat([doubles(p.end),ints(line.stops.indexOf(p.from),line.stops.indexOf(p.to),p.direction)]))]));
const samples=[];
for(let i=-3;i<=555;i++){
 const a=trainAt(line,i);
 samples.push([i,...a.point,line.stops.findIndex(s=>s.name===a.station),a.direction].join('\t'));
}
fs.writeFileSync('tests/port/schedule.tsv',samples.join('\n')+'\n');
console.log('Tideglass',play.rail.length,play.stops,play.interaction({x:0,z:4},{},{pos:[0,0],stop:0}));
const mask=Buffer.alloc(1560*620);
function raster(v){
 const ys=v.map(p=>p[1]);
 for(let j=Math.max(0,Math.floor(Math.min(...ys)));j<Math.min(620,Math.ceil(Math.max(...ys)));j++){
  const y=j+.5,hits=[];
  v.forEach(([x1,y1],i)=>{
   const [x2,y2]=v[(i+1)%3];
   if((y1>y)!=(y2>y))hits.push(x1+(x2-x1)*(y-y1)/(y2-y1));
  });
  if(hits.length===2){
   const l=Math.max(0,Math.ceil(Math.min(...hits)+239.5)),r=Math.min(1560,Math.ceil(Math.max(...hits)+239.5));
   if(l<r)mask.fill(255,j*1560+l,j*1560+r);
  }
 }
}
const groups=new Map(),vec=new T.Vector3(),c=new T.Color();
function emit(level,v,rgb,anchor=v[0]){
 const x=Math.floor(anchor[0]/120),s=Math.floor(anchor[1]/120);
 const key=[level,x,s].join('/');
 if(!groups.has(key))groups.set(key,{level,x,s,list:[]});
 const b=Buffer.allocUnsafe(40);
 let k=0;
 for(const p of v.slice().reverse())for(const f of p)b.writeInt32LE(Math.round(f*1000),4*k++);
 b.writeUInt32LE(rgb,36);
 groups.get(key).list.push(b);
}
const chart=p=>[-p.x,R*Math.atan2(p.z,R-p.y),R-Math.hypot(R-p.y,p.z)-height+.47];
function triangles(o,m,callback){
 const g=o.geometry,a=g.attributes,n=g.index?.count??a.position.count;
 for(let i=0;i<n;i+=3){
  const ids=[i,i+1,i+2].map(j=>g.index?g.index.getX(j):j);
  const col=a.color?c.fromBufferAttribute(a.color,ids[0]):o.material.color;
  callback(ids.map(j=>vec.fromBufferAttribute(a.position,j).applyMatrix4(m).clone()),col.getHex(),ids);
 }
}
parent.traverse(o=>{
 if(!o.isMesh)return;
 const name=o.name;
 const level=/scenic-water/.test(name)?4:/close|surface-detail/.test(name)||o.isInstancedMesh?2:
 /architecture|Garden courts/.test(name)||o.parent.name.includes('Bathing')?1:0;
 for(let j=0;j<(o.isInstancedMesh?o.count:1);j++){
  const m=new T.Matrix4();
  if(o.isInstancedMesh)o.getMatrixAt(j,m);
  m.premultiply(o.matrixWorld);
  triangles(o,m,(points,rgb)=>{
   const v=points.map(chart);
   if(name.includes('terrain'))raster(v);
   // Unity front faces are clockwise. Make the ground raycastable from above.
   const [[x,s],[a,b],[u,w]]=v;
   if(level===0 && ((a-x)*(w-s)-(b-s)*(u-x))<0)v.reverse();

   const anchor=name.includes('architecture')?name.split(' ')[2].split(':').slice(1).map(k=>Number(k)*120):undefined;
   emit(level,v,rgb,anchor);
  });
 }
});
for(const b of architecture.models){
 const v=b.points.map(([x,s])=>[x,s,.59+b.eave+b.rise*.5]);
 for(let i=0;i<v.length;i++){
  const p=v[i],q=v[(i+1)%v.length],a=[p[0],p[1],.3],d=[q[0],q[1],.3];
  emit(3,[a,p,q],parseInt(b.paint.slice(1),16),b.center);emit(3,[a,q,d],parseInt(b.paint.slice(1),16),b.center);
  if(i>0&&i+1<v.length)emit(3,[v[0],p,q],parseInt(b.roofColor.slice(1),16),b.center);
 }
}
save('HarborShore',mask);
const chunks=[];
for(const {level,x,s,list} of groups.values()){
 const body=gzipSync(Buffer.concat(list));
 const min=[1e9,1e9,1e9],max=[-1e9,-1e9,-1e9];
 for(const b of list)for(let i=0;i<9;i++){
  const f=b.readInt32LE(i*4)*.001;
  min[i%3]=Math.min(min[i%3],f);max[i%3]=Math.max(max[i%3],f);
 }
 // Share LOD boundaries between the base and its silhouette replacement.
 if(level>=1&&level<=3){
  min.splice(0,3,x*120,s*120,0);max.splice(0,3,x*120+120,s*120+120,0);
 }
 chunks.push(ints(level,list.length,body.length),floats(...min,...max),body);
}
save('HarborDistrict',Buffer.concat(chunks));
const flora=[];
for(const bucket of plants.buckets.filter(b=>b.kind!=='treeFar')){
 const pieces=[],mesh=bucket.mesh;
 triangles(mesh,new T.Matrix4(),(v,rgb,ids)=>{
  const wind=mesh.geometry.attributes.fernWind;
  pieces.push(floats(...v.reverse().flatMap(p=>[-p.z,p.y,-p.x])),ints(rgb|(Math.round(255*Math.min(1,Math.max(0,wind.getX(ids[2]))))<<24)));
 });
 flora.push(ints(bucket.kind==='grassNear'?18:106,pieces.length/2,bucket.rows.length),...pieces);
 for(const row of bucket.rows){
  const scale=new T.Vector3().setFromMatrixScale(row.m);
  flora.push(floats(...chart(row.pos),-row.phase*360,scale.z,scale.y,scale.x));
 }
}
save('HarborFerns',Buffer.concat(flora));
const planters=courts.features.filter((f,i)=>f.type==='herb'||(f.type==='planter'&&i%2));
save('HarborPots',Buffer.concat(planters.map((p,i)=>Buffer.concat([ints(p.type==='herb'?117:[118,122][i%2]),floats(p.x,p.s,p.radius)]))));
console.log('Planters',planters.length,'tiles',groups.size,'height',height,line.phases[4],data.paths?.filter(p=>p.id.includes('jetty')));
// Bake the original collector in its Glasshouse dwell pose.
const car=new T.Group(),actor=trainAt(line,137);
const rail=q=>V(...q,height+.12);
car.position.copy(rail(actor.point));
car.up.copy(radialUp(actor.point[1]));
const forward=rail(along(line,actor.distance+3.6).point).sub(rail(along(line,actor.distance-3.6).point));
car.lookAt(car.position.clone().add(forward));
electrical.attach(car);electrical.update(actor);car.updateMatrixWorld(true);
const inv=car.matrixWorld.clone().invert(),rig=[];
car.traverse(o=>{
 if(o.isMesh)triangles(o,inv.clone().multiply(o.matrixWorld),(v,rgb)=>{
  rig.push(floats(...v.reverse().flatMap(p=>[-p.x,p.y,p.z])),ints(rgb));
 });
});
save('HarborCollector',Buffer.concat([ints(6,rig.length/2),...rig]));
