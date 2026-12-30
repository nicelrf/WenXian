// Repack the approved YouthWardrobe05 layers. Only needed when the source artwork changes.
// Run with the art toolchain (@napi-rs/canvas, sharp) on NODE_PATH.
const fs=require('node:fs'), path=require('node:path'), assert=require('node:assert/strict')
const project=path.resolve(__dirname,'..')
const studio=path.resolve(project,'../Checks/PortraitReview/Anatomy/Masters/YouthWardrobe05/制作')
process.chdir(studio)
const {root,names,sharp,createCanvas}=require(path.join(studio,'kit.cjs'))
const {curve,measure,allowed}=require(path.join(studio,'fit.cjs'))
const {list,parts}=JSON.parse(fs.readFileSync(root+'图层索引.json','utf8').replace(/^\uFEFF/,''))
const target=path.join(project,'Data/Youth.wxa')
const files={}, fits={}, tasks=[]
// The two coverage channels are the original face and inner-robe clips.
// Full-width because the chin can extend beyond the collar at a steep angle.
const clipTop=q=>Math.floor(Math.min(q.T-4,q.Y-84)/2)
function mask(p,q){
 const canvas=createCanvas(543,124), c=canvas.getContext('2d')
 c.fillStyle='black';c.fillRect(0,0,543,124)
 c.scale(.5,.5);c.translate(0,-2*clipTop(q))
 c.globalCompositeOperation='lighter'
 for(const face of [true,false]){
  c.save();curve(c,p,q,face)
  c.fillStyle=face?'red':'#00ff00'
  c.fillRect(0,0,1086,1448);c.restore()
 }
 return canvas.toBuffer('image/png')
}
function layer(key,file,full=true){
 tasks.push([key,async()=>{
  const img=sharp(root+file)
  if(full)img.resize({width:543})
  return img.webp({quality:96,alphaQuality:100,smartSubsample:true,effort:3}).toBuffer()
 }])
}
assert.equal(list.length,20);assert.equal(parts.length,400)
for(const r of list){
 const id=r.i+'/'
 for(const k of ['head','front','rear'])r[k].forEach((f,i)=>layer(id+k+i,f))
 layer(id+'lining',r.lining)
 if(r.lapel)layer(id+'lapel',r.lapel)
 const pool=parts.filter(p=>allowed(r,p))
 assert.equal(pool.length,200)
 for(const p of pool){
  const q=measure(r,p),key=id+p.key
  assert(q.T<q.Y && q.Y+144<=2*clipTop(q)+248)
  // Signed width encodes a whole-garment mirror. Preserve the source aspect ratio.
  fits[key]=[Math.round(q.L/2),Math.round(q.T/2),q.d*Math.round(q.s*p.w/2),clipTop(q),q.innerFront?1:0]
  tasks.push([key,()=>mask(p,q)])
 }
}
for(const p of parts)names.forEach((n,i)=>layer(p.key+'/'+i,'衣装/'+n+'/'+p.key+'.png',false))
async function pack(){
 const buffers=[]
 let offset=0
 for(let i=0;i<tasks.length;i+=8){
  if(i%800===0)console.log(i,'/',tasks.length)
  const batch=tasks.slice(i,i+8)
  const chunk=await Promise.all(batch.map(t=>t[1]()))
  chunk.forEach((b,k)=>{
   const id=batch[k][0];assert(!files[id]);files[id]=[offset,b.length]
   offset+=b.length;buffers.push(b)
  })
 }
 const index=Buffer.from(JSON.stringify({files,fits})),header=Buffer.alloc(8)
 header.write('WXY1');header.writeUInt32LE(index.length,4)
 const output=fs.openSync(target+'.tmp','w')
 try{for(const buf of [header,index,...buffers])fs.writeFileSync(output,buf)}
 finally{fs.closeSync(output)}
 fs.renameSync(target+'.tmp',target)
 console.log(target,fs.statSync(target).size,'bytes',buffers.length,'layers')
}
pack().catch(e=>{console.error(e);process.exitCode=1})

