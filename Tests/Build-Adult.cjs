// Run with the portrait toolchain (sharp) only when the approved adult layers change.
const fs=require('node:fs'), path=require('node:path'), assert=require('node:assert/strict')
const sharp=require('sharp')
sharp.cache(false)
sharp.concurrency(1)
const game=path.resolve(__dirname,'..')
const art=path.resolve(game,'../Checks/PortraitReview/Anatomy/Masters')
const closet=path.join(art,'Wardrobe100/配色版/试衣')
const heads=path.join(art,'Iris01/十二瞳色/头颈')
const elderOutfits={B:'B090',D:'D068',C:'C077',P:'P066'}
const target=path.join(game,'Data/Adult.wxa')
const hair=['原色','赤茶','墨青','烟紫','霜银'], dyes=['原色','朱砂','碧潭','霁蓝','藤紫']
const files={}, items=[]
for(const type of 'BDCP'){
 for(const [age,layer] of [['成年','head'],['老年','elder']]){
  const dir=path.join(heads,type,age)
  const eyes=fs.readdirSync(dir).filter(s=>s.endsWith('.png')).sort()
  assert.equal(eyes.length,13)
  eyes.forEach((file,i)=>{
   assert(file.startsWith(String(i).padStart(2,'0')))
   items.push([type+'/'+layer+i,path.join(dir,file)])
  })
 }
 // These four original-colour robes have separate, aligned elderly versions.
 const code=elderOutfits[type]
 items.push([code+'/elderRobe0',path.join(art,'Elder02/四型老年/分层',type,code+'-老年衣装.png')])
 for(let i=1;i<=100;i++){
  const n=String(i).padStart(3,'0'),key=type+n
  for(let k=0;k<5;k++){
   items.push([key+'/robe'+k,path.join(closet,dyes[k],type,'衣装',n+'.png')])
   items.push([key+'/front'+k,path.join(closet,hair[k],type,'前发',n+'.png')])
   items.push([key+'/rear'+k,path.join(closet,hair[k],type,'后发',n+'.png')])
  }
 }
}
async function pack(){
 let offset=0
 const buffers=[]
 for(let i=0;i<items.length;i+=16){
  if(i%400===0)console.log(i,'/',items.length,Math.round(offset/1048576),'MiB')
  const batch=items.slice(i,i+16)
  const chunk=await Promise.all(batch.map(async ([key,file])=>{
   const img=sharp(file)
   const meta=await img.metadata()
   assert(meta.width===1086&&meta.height===1448&&meta.hasAlpha,file)
   return img.resize({width:543}).webp({quality:96,alphaQuality:100,smartSubsample:true,effort:3}).toBuffer()
  }))
  chunk.forEach((buf,j)=>{
   const key=batch[j][0];assert(!files[key]);files[key]=[offset,buf.length]
   buffers.push(buf);offset+=buf.length
  })
 }
 assert.equal(Object.keys(files).length,6108)
 const index=Buffer.from(JSON.stringify({files,fits:{}})),header=Buffer.alloc(8)
 header.write('WXA1');header.writeUInt32LE(index.length,4)
 const output=fs.openSync(target+'.tmp','w')
 try{for(const buf of [header,index,...buffers])fs.writeFileSync(output,buf)}
 finally{fs.closeSync(output)}
 fs.renameSync(target+'.tmp',target)
 console.log(target,fs.statSync(target).size,'bytes',buffers.length,'layers')
}
pack().catch(e=>{console.error(e);process.exitCode=1})

