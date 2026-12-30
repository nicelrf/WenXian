// node Tests/ImportPatrol.cjs [source Rig]. Preserve the actual skinned mesh and keyed clips.
// Choose extremal vertices per dominant joint for dynamic picking, occlusion and centring.
const fs=require('fs'),path=require('path');
const source=process.argv[2]||path.resolve(__dirname,'../../Checks/WildBeastModels/Combat/Rig');
const output=path.resolve(__dirname,'../Art/GreatWildBeasts/Rigged');
for(const key of ["dhole","mill","toad","stump","mantis","watchman","shanxiao","gatherer","lotus","kite"]){
  const m=JSON.parse(fs.readFileSync(path.join(source,key+'.json')));
  const buf=fs.readFileSync(path.join(source,key+'.glb'));
  const n=buf.readUInt32LE(12),json=JSON.parse(buf.toString('utf8',20,20+n)),start=28+n;
  const skin=json.skins[0],samples={};
  function read(index,count){
    const a=json.accessors[index],view=json.bufferViews[a.bufferView];
    const [bytes,type]=({5121:[1,'readUInt8'],5123:[2,'readUInt16LE'],5126:[4,'readFloatLE']})[a.componentType];
    const offset=start+(view.byteOffset||0)+(a.byteOffset||0);
    return (i,j)=>buf[type](offset+i*(view.byteStride||count*bytes)+j*bytes);
  }
  for(const prim of json.meshes[0].primitives){
    const attr=prim.attributes,pos=read(attr.POSITION,3),bone=read(attr.JOINTS_0,4),weight=read(attr.WEIGHTS_0,4);
    for(let i=0;i<json.accessors[attr.POSITION].count;i++){
      let k=0;for(let j=1;j<4;j++)if(weight(i,j)>weight(i,k))k=j;
      const part=json.nodes[skin.joints[bone(i,k)]].name;
      (samples[part]??=[]).push([0,1,2].map(j=>Number(pos(i,j).toFixed(5))));
    }
  }
  const hull={};
  for(const [part,pts] of Object.entries(samples)){
    const keep=new Set();
    for(let i=0;i<72;i++){
      const z=(i+.5)/36-1,r=Math.sqrt(1-z*z),x=r*Math.cos(i*2.39996),y=r*Math.sin(i*2.39996);
      let best=-Infinity,p;
      for(const v of pts){const f=v[0]*x+v[1]*y+v[2]*z;if(f>best){best=f;p=v}}
      keep.add(JSON.stringify(p));
    }
    hull[part]=Array.from(keep,s=>JSON.parse(s));
  }
  const dest=path.join(output,key);
  fs.writeFileSync(dest+'.glb',buf);
  fs.writeFileSync(dest+'.hull.json',JSON.stringify(hull));
  const clips=Object.fromEntries(Object.entries(m.clips).map(([k,x])=>[k,{seconds:x.seconds}]));
  fs.writeFileSync(dest+'.json',JSON.stringify({key,name:m.name,scale:m.scale,bones:m.bones,clips},null,2));
  console.log(key,buf.length,Object.keys(hull).length);
}
