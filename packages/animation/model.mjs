import * as T from './three.module.js';
// Orthographic coordinates in twelfths of a pixel in the 1536 x 1024 turnaround.
// Y is up. The camera is on +Z. These rings are shared by every viewing angle.
// [height, lateral radius, centre of depth, sagittal radius]
const rings=[
 [-16.2,.05,.5,.05],[-15.6,5,.4,6],[-13.8,10,.4,11],[-10,14.4,.4,15.6],[-5,16.7,.6,18.1],
 [1,17.45,.75,19.05],[6,17.15,.96,18.95],[11,16.2,.56,17.8],[16,14.6,-.15,15.6],
 [21,12.4,-.78,12.65],[25,10.05,-.9,10.4],[28,8.64,-.15,9.2],
 [31,8.02,1.05,8.95],[33,7.91,2.3,9.67],[34.3,7.86,2.78,9.82],
 [36,7.65,3.05,9.33],[39,6.87,3.08,7.96],[41.4,5.35,3.1,6.1],
 [43,3.14,3.02,3.82],[43.72,.09,3,.09]];
const PI=Math.PI,TAU=2*PI,V=(...a)=>new T.Vector3(...a), color=c=>new T.Color(c),
 clamp=n=>Math.max(0,Math.min(1,n)),ease=x=>clamp(x)**2*(3-2*clamp(x)),pulse=(x,a,b,c,d)=>ease((x-a)/(b-a))*(1-ease((x-c)/(d-c)));
const canvas=document.createElement('canvas'),out=document.createElement('canvas'),ctx=out.getContext('2d');
const renderer=new T.WebGLRenderer({canvas,antialias:true,alpha:true,preserveDrawingBuffer:true});
renderer.setSize(464,464,false);
renderer.setClearColor(0,0);renderer.shadowMap.enabled=true;renderer.shadowMap.type=T.PCFSoftShadowMap;
const scene=new T.Scene(), camera=new T.OrthographicCamera(-62,62,62,-62,1,450);
camera.position.set(0,0,200);
// Keep the same scale at the pelvis, but let a straight punch come towards
// the viewer. Using a real lens also keeps the forearm's foreshortening intact.
const ringside=new T.PerspectiveCamera(2*Math.atan(62/114)*180/PI,1,1,450);
ringside.position.z=114;
const key=new T.DirectionalLight(0xfff6e7,1.8);
key.position.set(56,98,75);key.castShadow=true;
Object.assign(key.shadow.camera,{left:-60,right:60,top:60,bottom:-60,near:1,far:250});
key.shadow.mapSize.set(768,768);key.shadow.bias=-.00055;key.shadow.normalBias=.10;key.shadow.radius=3;
const fill=new T.DirectionalLight(0xfff8ef,.46);fill.position.set(-60,25,90);
const bounce=new T.HemisphereLight(0xfffffa,0xffdebe,1.65);
const rim=new T.DirectionalLight(0xfff1c6,1.52);rim.position.set(-20,45,-90);
scene.add(key,fill,bounce,rim);
const base=0xffc63c, cream=0xf8d69a, brown=0xab762e, toe=0x996829;
const unitBall=new T.SphereGeometry(1,24,18),box=new T.BoxGeometry(1,1,1);
const mats=new Map();
function mat(c){
 if(!mats.has(c))mats.set(c,new T.MeshStandardMaterial({color:c,roughness:.78,side:T.DoubleSide}));
 return mats.get(c);
}
const vertexMat=new T.MeshStandardMaterial({vertexColors:true,roughness:.8,side:T.DoubleSide});
let root,spin,fig,body,leadFinger;
function group(parent){const g=new T.Group();parent.add(g);return g;}
function mesh(parent,geom,material){
 const m=new T.Mesh(geom,material);parent.add(m);m.castShadow=true;m.receiveShadow=true;return m;
}
function ball(parent,pos,scale,c){
 const m=mesh(parent,unitBall,mat(c));m.position.set(...pos);m.scale.set(...scale);return m;
}
function cube(parent,pos,scale,c){const m=mesh(parent,box,mat(c));m.position.set(...pos);m.scale.set(...scale);return m}
function surface(parent,rows,cols,fn){
 const positions=[],colors=[],indices=[];
 for(let i=0;i<=rows;i++)for(let j=0;j<=cols;j++){
  const [x,y,z,col]=fn(i/rows,j/cols);positions.push(x,y,z);colors.push(col.r,col.g,col.b);
  if(i&&j){const a=i*(cols+1)+j,b=a-(cols+1);indices.push(b-1,b,a-1,b,a,a-1);}
 }
 const g=new T.BufferGeometry();g.setIndex(indices);
 g.setAttribute('position',new T.Float32BufferAttribute(positions,3));
 g.setAttribute('color',new T.Float32BufferAttribute(colors,3));g.computeVertexNormals();
 // Smooth the seam on the back of a closed tube.
 const n=g.attributes.normal;
 for(let i=0;i<=rows;i++){
  let a=i*(cols+1),b=a+cols;
  const avg=V().fromBufferAttribute(n,a).add(V().fromBufferAttribute(n,b)).normalize();
  n.setXYZ(a,...avg);n.setXYZ(b,...avg);
 }
 return mesh(parent,g,vertexMat);
}
function profile(y){
 let i=0;while(i<rings.length-2 && y>rings[i+1][0])i++;
 const a=rings[Math.max(i-1,0)],b=rings[i],c=rings[i+1],d=rings[Math.min(i+2,rings.length-1)];
 const h=c[0]-b[0],q=clamp((y-b[0])/h);
 return [1,2,3].map(k=>b[k]*(1-q*q*(3-2*q))+c[k]*q*q*(3-2*q)+(c[k]-a[k])/(c[0]-a[0])*h*q*(1-q)**2-(d[k]-b[k])/(d[0]-b[0])*h*q*q*(1-q));
}
function skinZ(x,y){
 const [rx,z,rz]=profile(y);return z+rz*Math.sqrt(Math.max(0,1-x*x/rx/rx));
}
function tube(parent,points,rads,c,tip=c,cap=true){
 let curve=new T.CatmullRomCurve3(points.map(p=>V(...p)));
 let frame=curve.computeFrenetFrames(18,false),a=color(c),b=color(tip);
 const pts=curve.getSpacedPoints(18);
 surface(parent,18,16,(s,r)=>{
   const i=Math.round(s*18),j=s*(rads.length-1),f=Math.min(rads.length-2,Math.floor(j));
   const rad=rads[f]+(rads[f+1]-rads[f])*(j-f);
   let p=pts[i].clone().addScaledVector(frame.normals[i],rad*Math.cos(r*TAU)).addScaledVector(frame.binormals[i],rad*Math.sin(r*TAU));
   return [p.x,p.y,p.z,a.clone().lerp(b,ease((s-.62)/.38))];
 });
 if(cap)for(let i of [0,points.length-1]){let r=i?rads.at(-1):rads[0];ball(parent,points[i],[r,r,r],i?tip:c);}
}
function cord(parent,points,r,c){
 const geom=new T.TubeGeometry(new T.CatmullRomCurve3(points.map(p=>V(...p))),14,r,8,false);
 mesh(parent,geom,mat(c));
 for(const pt of [points[0],points.at(-1)])ball(parent,pt,[r,r,r],c);
}
// Bend only the upper neck around the same joint as the eyes and jaw.
// The pear-shaped belly remains fixed to the pelvis.
function bend(y,z,q){
 const angle=q.neck*ease((y-15)/10),cs=Math.cos(angle),sn=Math.sin(angle);
 return [24+cs*(y-24)-sn*z,sn*(y-24)+cs*z];
}
function torso(q){
 const yellow=color(base),belly=color(cream);
 surface(body,95,116,(s,r)=>{
   let y=rings[0][0]+s*59.92,[rx,cz,rz]=profile(y);
   const ph=TAU*(r-.5);
   let x=rx*Math.sin(ph),z=cz+rz*Math.cos(ph);
   const skin=yellow.clone();
   const oval=(x/14.8)**2+((y-4.8)/15.1)**2;
   skin.lerp(belly,ease((1.10-oval)/.23)*ease((Math.cos(ph)-.08)*8));
   skin.multiplyScalar(.81+.19*ease((y+17)/15));
   if(y>25) {
     z+=.12*q.huff;
     const cheek=Math.exp(-(((Math.abs(x)-5)/3.25)**2+((y-33.1)/3.85)**2))*ease(Math.cos(ph)*4);
     skin.lerp(color(0xf47954),cheek*q.blush*.96);
     x+=Math.sign(x)*q.blush*cheek*.85;
     z+=q.blush*cheek*1.25;
   }
   const [Y,Z]=bend(y,z,q);
   return [x,Y,Z,skin];
 });
}
function face(q){
 const head=group(body);
 head.position.set(0,24-24*Math.cos(q.neck),.12*q.huff-24*Math.sin(q.neck));head.rotation.x=q.neck;
 for(let s of [-1,1]){
  const x=s*4.72,y=38.56,z=skinZ(x,y);
  const eye=group(head);eye.position.set(x,y,z);eye.rotation.y=s*.61;
  if(q.close>.63){
   const lids=[-1,-.5,0,.5,1].map(j=>{
    const xx=x+j*1.94, yy=y+.11+1.32*(1-j*j);
    return [xx,yy,skinZ(xx,yy)+.13];
   });
   cord(head,lids,.49,0x462a12);
  }else{
   eye.scale.y=1-q.close*.77;
   if(q.blush>.2){
     const brow=[-.9,0,.9].map(i=>{let xx=x+i*1.58,yy=40.25-i*s*.65;return [xx,yy,skinZ(xx,yy)+.28]});
     cord(head,brow,.28,0x895620);
   }
   ball(eye,[0,0,0],[2.45,2.56,2.04],0xb1cb75);
   const look=q.look;
   ball(eye,[look*.74,-q.phone*.83,1.82],[1.15,1.25,.40],0x151019);
   ball(eye,[look*.74-.24,.36-q.phone*.83,2.22],[.19,.20,.09],0xfffcdf);
  }
 }
 let w=3.12+3.00*q.laugh-1.32*q.huff,h=q.laugh*(9.05+1.22*q.vib);
 if(h<.24){
  cord(head,[-1,-.5,0,.5,1].map(k=>[k*w,34.39+(.08+.8*q.huff)*(1-k*k)-q.huff*.86,skinZ(k*w,34.4)+.2+.32*q.huff]),.28,0x6d391d);
 }else{
  const mouth=group(head);
  // The teeth and tongue follow the jaw on the curved front surface.
  const patch=(lo,hi,offset,material)=>{
   let rows=10,cols=32,positions=[],indices=[];
   for(let i=0;i<=rows;i++)for(let j=0;j<=cols;j++){
    const k=j/cols*2-1,mix=lo+(hi-lo)*i/rows;
    const x=w*k,side=Math.pow(Math.max(0,1-k*k),.61);
    const y=34.32+.38*k*k+(.95*q.laugh-h*mix)*side;
    positions.push(x,y,skinZ(x,y)+offset);
    if(i&&j){const a=i*(cols+1)+j,b=a-(cols+1);indices.push(b-1,b,a-1,b,a,a-1);}
   }
   let geo=new T.BufferGeometry();geo.setIndex(indices);geo.setAttribute('position',new T.Float32BufferAttribute(positions,3));geo.computeVertexNormals();
   let m=mesh(mouth,geo,mat(material));m.castShadow=false;
  };
  patch(0,1,.29,0x360f12); if(q.laugh>.3)patch(.02,.19,.49,0xfff8ed);
  patch(.79,.968,.50,0xca5357);
 }
}
// One periodic stride, sampled with smooth velocities across the seam.
// The near knee rises as the opposite elbow drives forward.
function cycle(keys,t){
 const f=(t%1+1)%1*keys.length,i=Math.floor(f),u=f-i;
 const get=j=>keys[(i+j+keys.length)%keys.length];
 return get(0).map((b,n)=>{
  const a=get(-1)[n],c=get(1)[n],d=get(2)[n];
  return b+.5*u*((c-a)+u*((2*a-5*b+4*c-d)+u*(3*(b-c)+d-a)));
 });
}
function mix3(p,v,f){for(let j=0;j<3;j++)p[j]+=(v[j]-p[j])*f;}

// One six-second combination. Time, hip shift/drop, roll/yaw/pitch in degrees,
// then the two knuckle positions in ring coordinates (screen left, screen right).
// Depth is independent of height. A high guard and a jab can cross the same
// screen position while the wrist travels more than one forearm length.
const boxingKeys=[
 // Reach over the brow, cross, then pull both fists in close.
 [0,     0,0,   0,  0,  0,    -9, 4,19,   9, 4,19],
 [.10,   0,3,  -4, 17, -5,    -6,34,17,  31,22, 2],
 [.23,   1,3,  -7, 31, -5,     9,24,46,  25,17,-4],
 [.34,   1,3,  -7, 29, -4,    12,25,45,  23,16,-2],
 [.46,   0,4,  -2,  8,  4,    -4,29,24,  17,21, 8],
 [.55,  -1,4,   6,-13,  5,   -15,22,10,  12,25,19],
 [.72,  -3,6,  16,-32, 11,   -19,14, 2, -18,19,41],
 [.80,  -3,6,  16,-32, 10,   -18,16, 4, -18,19,40],
 [.98,  -2,4,   7, -9,  1,   -14,28,13,   2,26,27],
 [1.22, -1,4,   4, -6,  1,   -13,29,16,   7,22,20],
 // Give ground, raise the right guard, weave under and come up on the left.
 [1.47,  2,8,  -8,  7,  8,    -4,23,11,  14,14,12],
 [1.68,  4,7, -12, 14,  3,     6,29,14,  15,15,14],
 [1.82,  4,12, -5,  7, 28,     4, 9,28,  19, 8, 9],
 [1.94, -2,13, 14,-10, 35,    -9, 1,22,  -6, 7,29],
 [2.08, -5, 8, 23,-20, 13,   -25, 6, 3, -13,15,23],
 [2.21, -5, 4, 21, -4, -7,   -18,17,14,  11,14, 9],
 // A hook and a rising punch, then the same rhythm on the opposite side.
 [2.35, -3, 5, 17,-18,  5,   -23, 8, 4,   8,21,26],
 [2.47,  2, 5, -6,  6,  5,   -21,20,17,  14, 9,19],
 [2.57,  5, 8,-20, 31, 17,    26,10,29,  26, 3, 1],
 [2.70,  4, 7,-16, 18, 11,    12,13,24,  11, 9,15],
 [2.84,  2, 2, -5,-19,-10,   -20,17, 1,  -3,37,24],
 [2.96,  4, 4,-17,  3,  2,   -19,16, 0,  11,14,21],
 [3.13,  5, 7,-23, 26, 15,    26, 1,24,  24, 9, 2],
 [3.26, -2, 6, 13, -9,  8,   -19,11,14,  24,16, 5],
 [3.39, -5, 9, 26,-32, 23,   -26, 3, 0, -27, 7,26],
 [3.47, -5, 8, 23,-14, 13,   -19,11,18,  -6, 5,20],
 [3.57, -4, 3, 19, 11,-11,     1,37,24,  11,17, 6],
 [3.68, -5, 5, 22, -5, -1,   -13,18,18,  13,18, 8],
 [3.83, -6, 9, 28,-32, 22,   -25, 2, 1, -29, 6,25],
 // Accelerate the alternating swings. The deepest duck precedes the finish.
 [3.98,  0, 4,  4, -4,  0,   -29,12, 6,   6,11,19],
 [4.10,  4, 4,-17, 18, -2,    -4,32,28,  20,11, 9],
 [4.21,  6, 9,-24, 30, 21,    27,-1,28,  20, 9, 2],
 [4.33,  2, 3, -5,  7,  1,   -10,34,18,   0, 8,19],
 [4.44,  3, 2, -9,-12,-10,   -15,26, 6,  -2,37,24],
 [4.55,  6, 7,-24, 19, 16,    17,24,27,  23, 1, 7],
 [4.68,  6,13,-22, 22, 44,    25,-6,27,  26, 0, 3],
 [4.81,  0,14,  6,  0, 58,    -7,-9,29,  11,-6,30],
 [4.92, -5,11, 27,-16, 36,   -26,-2, 6, -19, 8,26],
 [5.04, -5, 4, 25,-25, -7,   -22, 7, 2,  -4,36,26],
 [5.15, -5, 4, 22,  1, -9,   -10,15,26,  12,15, 7],
 [5.25, -4, 5, 21,-14,  4,   -23,11, 3,  16,23,19],
 [5.35, -3, 6, 16,-29, 11,   -23,10, 2, -19,20,38],
 [5.44,  1, 4,  1,  4, -3,   -25,23,13,   8,12,18],
 [5.53,  3, 5,-17, 27, 10,    22,23,33,  20,11, 5],
 [5.66,  0, 4,  2, -8,  0,   -12,31,13,  36,20, 5],
 [5.82,  0, 4,  2, -7,  0,   -12,31,14,  36,20, 5],
 [6,     0, 0,  0,  0,  0,    -9, 4,19,   9, 4,19]
];
function combination(t){
 const time=clamp(t)*6;
 let i=0;
 while(i<boxingKeys.length-2 && boxingKeys[i+1][0]<time)i++;
 const a=boxingKeys[Math.max(0,i-1)],b=boxingKeys[i],c=boxingKeys[i+1],d=boxingKeys[Math.min(i+2,boxingKeys.length-1)];
 const dt=c[0]-b[0], u=(time-b[0])/dt, f=u*u*(3-2*u);
 // Limit tangents at reversals to keep held poses still and avoid overshooting.
 const tangent=(p,q,r,k)=>{
   if((q[k]-p[k])*(r[k]-q[k])<=0)return 0;
   return (r[k]-p[k])/(r[0]-p[0]);
 };
 const row=b.map((v,k)=>v+(c[k]-v)*f+
    dt*u*(1-u)*((1-u)*tangent(a,b,c,k)-u*tangent(b,c,d,k)));
 const deg=PI/180;
 return {shift:row[1],drop:row[2],lean:row[3]*deg,yaw:row[4]*deg,pitch:row[5]*deg,
         left:row.slice(6,9),right:row.slice(9),weight:pulse(time,0,.12,5.82,6)};
}
function punch(q,s){
 const b=q.boxing;
 const shoulder=V(s*10.6,17.4,2).applyMatrix4(body.matrix);
 const wrist=V(...(s<0?b.left:b.right));
 // Solve the elbow in the plane of the shoulder, knuckle and outside pole.
 // Extending the chain straightens the arm while the free arm stays folded.
 const axis=wrist.clone().sub(shoulder), reach=axis.length();
 axis.normalize();
 const bendDir=V(s*.91,-1,-.15);
 bendDir.addScaledVector(axis,-bendDir.dot(axis)).normalize();
 const angle=Math.sqrt(Math.max(0,15*15-reach*reach*.25));
 const elbow=shoulder.clone().lerp(wrist,.47).addScaledVector(bendDir,angle);
 const control=elbow.clone().lerp(shoulder,.25);
 const mitten=0x77532d;
 tube(fig,[shoulder.toArray(),control.toArray(),elbow.toArray(),wrist.toArray()],
      [4.35,4.35,4.2,3.85,3.9],base,mitten);
 const hand=group(fig);
 hand.position.copy(wrist);
 hand.quaternion.setFromUnitVectors(V(0,0,1),wrist.clone().sub(elbow).normalize());
 hand.scale.setScalar(1+.13*b.weight+.19*clamp((wrist.z-20)/20));
 ball(hand,[0,0,0],[4.05,4.15,4.25],mitten);
 for(let j=-1;j<=1;j++)ball(hand,[.12*s,1.79*j,2.57],[3.25,1.52,1.8-.35*j*j],mitten);
 ball(hand,[-2.99*s,.49,1.1],[1.74,2.8,1.97],mitten);
}
function legs(q,s){
 const foot=[s*8.35,-30.5,-2.15],knee=[s*9,-19,0];
 let pitch=0,turn=s*.22;
 if(q.gait){
   const [ky,kz,ay,az,ankle]=cycle([
    [-12,13,-19,4,1.00],[-12.6,12.5,-23,13,.13],
    [-16,9,-27,17,-.42],[-19,5,-30.4,7,-.06],
    [-20,.7,-30,-5,.17],[-18.8,-5,-25,-15,.79],
    [-17.9,-8,-18,-19,1.39],[-15,2,-17,-11,1.45]
   ],q.clock+(s<0?.5:0));
   Object.assign(knee,[s*9.9,ky,kz]);Object.assign(foot,[s*9.6,ay,az]);
   pitch=ankle;turn=s*.045;
 }
 if(q.stance){
   mix3(knee,[s*21,-14.7,5.8-s*3.3],q.stance);
   mix3(foot,[s*19.3,-23.5,-1.7-s*4.8],q.stance);
   turn+=s*q.stance*.79-q.stance*.30;
 }
 const hip=[s*8,-8,-.8];
 if(q.boxing){
   const b=q.boxing,weight=b.weight;
   // Feet plant before the crosses. Load one bent knee at a time.
   const lead=s*b.shift/6;
   hip[0]+=b.shift*.74;hip[1]-=b.drop*.73;
   knee[0]+=s*(6.7+lead*1.5)*weight+b.shift*.62;
   knee[1]-=b.drop*.42;knee[2]+=b.drop*.78+(4.4+s*3.5)*weight;
   foot[0]+=s*7.9*weight;foot[2]+=s*4.4*weight;
   turn+=s*.34*weight+b.yaw*.35;
   pitch=.17*Math.max(0,-lead);
 }
 tube(fig,[hip,knee,foot],[6.6,5.45,2.12],0xfabf40,0xae7526);
 const leg=group(fig);leg.position.set(...foot);leg.rotation.y=turn;leg.rotation.x=pitch;
 ball(leg,[0,-1.96,1.5],[4.68,2.73,6],0xad772c);
 for(let i=-1;i<=1;i++)
  ball(leg,[i*2.78,-3.03,5.2-.72*i*i],[1.94,1.9,2.9],toe);
}
function arm(q,s){
 const elbow=[s*15.05,9.6,7.4],wrist=[s*(8.1+q.vib*1.4*q.laugh),4.3+q.vib*q.laugh*2.1,18.96];
 const move=(f,x,y,z)=>{for(let i=0;i<3;i++)wrist[i]+=([x,y,z][i]-wrist[i])*f;};
 move(q.huff,s*5.2,2.5,20.2);
 move(q.phone,s*6.2,15+q.vib*(s>0?1.6:0),18);
 elbow[1]-=q.huff*1.1;
 const shoulder=[s*10,18,1.1];
 if(q.laugh && !q.phone){
   mix3(wrist,[s*(8.85+q.vib*.86),6.45+q.vib*1.55,18.85],q.laugh);
   mix3(elbow,[s*16.4,12.4+q.vib*1.38,6.55],q.laugh);
 }
 if(q.gait){
   const [ey,ez,wy,wz]=cycle([
    [6,-9,-7,-12],[8,-12,-4,-14],
    [10,-13,-1,-10],[7,-8,-4,1],
    [5,1,.2,13],[7,8,5,20],
    [9,12,15,22],[6,5,4.5,16]
   ],q.clock+(s<0?.5:0));
   Object.assign(elbow,[s*16.9,ey,ez]);Object.assign(wrist,[s*16.3,wy,wz]);
 }
 if(q.stance){
   mix3(elbow,s>0?[20,16,8]:[-16,9,7],q.stance);
   mix3(wrist,s>0?[25,23.7,16.8]:[-9,9.3,16.6],q.stance);
 }
 tube(body,[shoulder,elbow,wrist],[4.25,4.22,3],base,0xba8433);
 const hand=group(body);hand.position.set(...wrist);
 hand.rotation.y=s*.26;
 if(q.stance>.01 && s>0){
   hand.rotation.z=-2.10;hand.rotation.y=-.46;hand.scale.setScalar(1.13);
   ball(hand,[0,0,0],[3.62,3.42,1.65],brown);
   for(let j=-1;j<=1;j++){
    const finger=ball(hand,[-3.07+.56*j*j,j*2.01,0],[3.4-.5*j*j,1.15,1.41],brown);
    finger.rotation.z=-.11*j;
    if(j===0)leadFinger=finger;
   }
   ball(hand,[-.35,-3.04,.34],[2.73,1.24,1.43],brown).rotation.z=.52;
   return;
 }
 if(q.gait || q.stance>.2){
   hand.rotation.z=s*.12;hand.rotation.y=s*.32;
   ball(hand,[0,0,0],[3.1,3.65,3],brown);
   for(let j=-1;j<=1;j++) ball(hand,[.54,j*1.92,2.24],[2.23,1.23,1.12],brown);
   ball(hand,[-s*1.7,2.22,1.26],[2.5,1.42,1.42],brown).rotation.z=-s*.59;
   return;
 }
 ball(hand,[0,0,0],[3.32,3.4,2.5],brown);
 for(let j=-1;j<=1;j++){
  let digit=ball(hand,[-s*(2.45-.37*j*j),j*1.91-.54,.43],[3.12,1.17,1.49],brown);
  digit.rotation.z=.20*s;
 }
 let thumb=ball(hand,[-s*1.7,2.88,.35],[2.76,1.25,1.44],brown);
 thumb.rotation.z=-s*.34;
}


// Normalized pose intensity, one key per frame. Both laugh directions share this curve.
const laughIntensity = [
  0.16213807978288283, 0.9318147210987606, 0.9036025391515313, 0.8569728837678083, 0.8173165336897349,
  0.8342733831590416, 0.8824867163645645, 0.7867237058117942, 0.7352498138010826, 0.9285601204176441,
  0.9232949558126017, 0.5725603841892132, 0.7897345705297399, 0.8092090761296072, 0.9839998069725631,
  0.99780826894892, 0.6396948402964675, 0.6935618367860258, 0.7029702264947056, 0.9263669249679396,
  0.7815278654547441, 0.6009985550384327, 0.7338125590449718, 0.843758637415794, 0.8256250029317039,
  0.9671315999642491, 0.5766358638023453, 0.7991605343783189, 0.8029473423539026, 0.957427825743996,
  1, 0.6753452042749175, 0.8397648423281978, 0.8666946383851819, 0.7425473069323896,
  0.947420607987471, 0.9949703036884535, 0.8905900141991668, 0.8166007019287532, 0.9219413177770895,
  0.8188420534185733, 0.8772244755705012, 1, 0.701017553966329, 0.7333794890197985,
  0.5702496174500454, 0.809079124771201, 0.9105215470652621, 0.8830986308286576, 0.7659599410965595,
  0.735704440744323, 0.7261600615363077, 0.7521091689528383, 0.809729826040596, 0.724548218809099,
  0.5848098484201267, 0.6227768933973901, 0.7605649022486801, 0.57057730188471, 0.8788493516395282,
  0.9602325433996944, 0.5040561182486876, 0.7266172499350029, 0.7017263932922143, 0.6119524644952213,
  0.5731996570559968, 0.8725510524856337, 0.6990411302086401, 0.4625766092996422, 0.6431904747724563,
  0.6423205123087261, 0.5018252944171546, 0.6151322630212265, 0.8497771465540088, 0.47222986563200603,
  0.47495606142933006, 0.5513418608436069, 0.43751566577193324, 0.3271572394423309, 0.5597057188423946,
  0.9908622461096863, 0.3449362523162537, 0.4992295433010609, 0.4952694540840053, 0.3438112761200221,
  0.34271908023712344, 0.7465127183073806, 0.3675864193262272, 0.4344156116173358, 0.37948170591221053,
  0.24123148935638689, 0.2721053277361479, 0.8184584318934138, 0.4384603759557801, 0.3946973655002529,
  0.39922242498134813, 0.3322492769113819, 0.2456985757202242, 0.2920581475866502, 0.6690636702168142,
  0.37235518387995903, 0.35923718276374117, 0.29569500847366803, 0.28102337146694917, 0.23808655163361703,
  0.8323963923902776, 0.397252516660805, 0.44148646848630463, 0.44968259013586653, 0.324225044313679,
  0.24637889818710831, 0.48398094002445247, 0.8835711625562682, 0.3455343287713501, 0.4477803295540158,
  0.29069925267010677, 0.2632352615327232, 0.24357373782519348, 0.20757805050754954, 0.08624923953442297,
];

function pose(a,t,angle){
 const q={clock:t,neck:0,stance:0,blush:0,gait:0,laugh:0,vib:Math.sin(t*TAU*5),huff:0,phone:0,look:0,close:0};
 let s=Math.sin(TAU*t),rise=0,tilt=0,turn=angle,bodyPitch=0;
 switch(a){
 case 0:q.look=pulse(t,.19,.27,.56,.63)*1.23;q.close=pulse(t,.68,.715,.725,.77);break;
 case 1:{
   // Click cuts straight to the open palm and closed fist. The feet spread
   // during a single hop. No striking, kicking or second combination.
   const land=ease(t/.21),impact=pulse(t,.14,.23,.24,.38);
   q.stance=.63+.37*land;turn=.27+.22*land;
   rise=4.5*Math.sin(PI*clamp(t/.21))-7*q.stance-1.04*impact;
   bodyPitch=.055*impact;tilt=.044*impact;
   q.look=.28;break;
 }
 case 2:
   q.gait=1;turn=angle+.065*s;
   rise=.65+4.35*(1+Math.cos(2*TAU*(t-.115)))/2;
   bodyPitch=.037+.019*Math.cos(TAU*t*2);q.neck=-.045;break;
 case 3:case 5:{
   const down=a===3;
   const amp=laughIntensity[Math.round(t*(laughIntensity.length-1))];
   const heave=pulse(t,0,.045,.94,1);
   const beat=Math.cos(TAU*(21.7*t-1.75*t*t)-1.10);
   q.vib=(.43*beat+.57*Math.max(-1,Math.min(1,(amp-.63)*3.8)))*heave;
   q.close=1;
   q.laugh=.32+heave*(.51+.16*amp);
   const lift=(.90+.13*q.vib)*heave;
   q.neck=down?.13+.15*lift:-.085-.34*lift;
   bodyPitch=down?.20+.26*lift:-.10-.138*lift;
   turn=-.59-.085*Math.sin(TAU*t*2);tilt=heave*(.026*q.vib-.037);
   rise=heave*(.72*q.vib+(down?-.57:.77));break;
 }
 case 4:{
   const flush=pulse(t,.015,.36,.72,.85),burst=pulse(t,.71,.82,.92,1);
   q.huff=flush;q.blush=flush*1.13;q.close=.42*flush+.92*burst;q.laugh=burst;
   tilt=.019*q.vib*flush;bodyPitch=flush*(.09+q.vib*.013)-.16*burst;
   q.neck=.08*flush-.30*burst;turn=-.14*burst;break;
 }
 case 6:{
   // Keep the eyes on the screen until the device has been lowered.
   const reading=pulse(t,.05,.23,.81,.98);
   q.phone=pulse(t,0,.18,.78,1);
   q.look=.6*reading*Math.sin(TAU*t*2);
   q.close=pulse(t,.45,.48,.49,.53);
   bodyPitch=.08*reading;q.neck=.31*reading;
   turn=-.59*reading;tilt=-.025*reading;break;
 }
 case 7:{
   const b=q.boxing=combination(t);
   q.neck=-.47*b.pitch+.04*b.weight;
   q.look=-.95*b.yaw-.4*b.lean;
   q.close=pulse(t*6,4.63,4.76,4.84,4.98);
   break;
 }
 default:throw new Error('Missing pose for action '+a);
 }
 root=group(scene);spin=group(root);fig=group(spin);body=group(fig);
 root.position.y=rise;root.rotation.z=tilt;
 spin.rotation.y=turn;
 body.scale.set(1+.037*q.laugh*q.vib+.007*s,1-.044*q.laugh*q.vib+.013*Math.sin(TAU*t*2),1+.022*q.laugh*q.vib);
 body.rotation.x=bodyPitch;
 if(q.boxing){
   const b=q.boxing;
   body.position.set(b.shift,-b.drop,.16*b.drop);
   body.rotation.set(b.pitch,b.yaw,b.lean,'ZXY');
   body.updateMatrix();
 }
 torso(q);face(q);
 for(const side of [-1,1]){legs(q,side);if(q.boxing)punch(q,side);else arm(q,side);}
 if(q.phone>.035){
  let cell=group(body);cell.position.set(0,16.4,19.6);cell.rotation.x=-.22;
  cell.scale.setScalar(q.phone);
  cube(cell,[0,0,0],[10,16,1.58],0x342f4b);
  cube(cell,[0,0,.82],[9.5,15.5,.32],0x646792);
  for(const y of [3.1,5.9])ball(cell,[-3,y,1.03],[1.15,1.15,.32],0x161522);
 }
}
function draw(a,t,angle,n=270,stroke=true){
 pose(a,t,angle);renderer.render(scene,a===7?ringside:camera);
 if(a===1){
   // Outer end of the central finger in the fixed, orthographic camera.
   // Save the anchor before disposing the meshes, in Art's local coordinates.
   const tip=leadFinger.localToWorld(V(-1,0,0)).project(camera);
   window.finger=[tip.x*62,-tip.y*62];
 }
 out.width=out.height=n;
 ctx.imageSmoothingQuality='high';ctx.imageSmoothingEnabled=true;
 if(stroke){
   const rad=n*1.3/124;
   for(let i=0;i<12;i++)ctx.drawImage(canvas,rad*Math.cos(TAU*i/12),rad*Math.sin(TAU*i/12),n,n);
   ctx.globalCompositeOperation='source-in';ctx.fillStyle='white';ctx.fillRect(0,0,n,n);
   ctx.globalCompositeOperation='source-over';
 }
 ctx.drawImage(canvas,0,0,n,n);
 root.traverse(o=>{if(o.geometry&&o.geometry!==unitBall&&o.geometry!==box)o.geometry.dispose()});scene.remove(root);
 return out;
}
window.turnaround=()=>{
 const sheet=document.createElement('canvas');sheet.width=1290;sheet.height=650;
 const g=sheet.getContext('2d');g.fillStyle='#F6F5F1';g.fillRect(0,0,1290,650);
 renderer.setSize(1050,1050,false);
 [0,-PI/2,-PI].forEach((ang,i)=>{const y=575;
  const m=draw(0,0,ang,801,true);
  g.save();g.translate(215+430*i,y);g.scale(1,.14);
  const shadow=g.createRadialGradient(0,0,10,0,0,145);shadow.addColorStop(0,'#271a0a25');shadow.addColorStop(1,'#271a0a00');
  g.fillStyle=shadow;g.fillRect(-146,-146,292,292);g.restore();g.drawImage(m,i*430-185,-54);
 });renderer.setSize(464,464,false);return sheet.toDataURL();
};
window.renderNaiwa=(a,t,angle)=>{
  draw(a,t,angle);
  return out.toDataURL('image/png');
};
window.study=actions=>{
 const sheet=document.createElement('canvas');sheet.width=1330;sheet.height=200*actions.length;
 const g=sheet.getContext('2d');g.fillStyle='#ecebe6';g.fillRect(0,0,sheet.width,sheet.height);
 actions.forEach((a,j)=>{
  for(let i=0;i<7;i++){
   let t=a===1?[0,.075,.15,.21,.3,.62,.99][i]:a===2?i/7:a===4?[0,.3,.5,.68,.76,.86,.98][i]:i/6;
   if(a===7)t=[.24,.76,1.25,2.57,3.56,4.8,5.7][i]/6;
   const img=draw(a,t,a===2?TAU*i/7:0,243,true);
   const x=190*i-26,y=200*j-8;
   if(a===1){
    // The registration circle and the pose share the same reflected coordinates.
    const f=window.finger;
    g.save();g.translate(x+img.width,y);g.scale(-1,1);
    g.drawImage(img,0,0);
    g.strokeStyle='#db5432';g.lineWidth=1.45;g.beginPath();
    g.arc(img.width*(.5+f[0]/124),img.height*(.5+f[1]/124),4.6,0,TAU);g.stroke();
    g.restore();
   }else g.drawImage(img,x,y);
  }
 });
 return sheet.toDataURL();
};
