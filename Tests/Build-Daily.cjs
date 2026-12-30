// Packs the approved DailyWear01 plates into transparent, intact clothing layers.
// Coordinates below describe occlusion boundaries only, in the 543 x 724 art frame.
// Invoke with the same NODE_PATH as Build-Adult.cjs. No resampling of individual features.
const fs=require('node:fs'),path=require('node:path'),sharp=require('sharp'),assert=require('node:assert/strict')
const game=path.resolve(__dirname,'..'),art=path.resolve(game,'../Checks/PortraitReview/Anatomy/Masters')
const dir=path.join(art,'DailyWear01'),school=path.join(dir,'校服十色')
const {frames}=require(dir+'/work/catalog.json'),{sets}=require(school+'/制作/catalog.json')
const W=543,H=724,raw={width:W,height:H,channels:4}
sharp.cache(false)
const female=[
 [140,410,165,350,181,327,195,316,236,296,245,282,253,262],
 [135,423,166,366,174,333,184,321,207,310,235,295,244,283,251,265],
 [137,444,160,407,173,353,183,330,196,316,235,296,244,283,255,262],
 [138,431,175,355,192,323,212,310,238,293,249,267],
 [135,419,166,357,190,322,209,309,231,298,242,284,252,261],
 [135,425,167,351,190,320,233,299,243,278,249,276],
 [137,421,168,351,187,325,207,311,234,296,249,268],
 [136,407,173,351,201,321,211,304,226,295,241,255,255,251]]
const cloud=[
 [361,240,379,277,425,304,455,315],[360,237,380,272,426,300,456,324],
 [353,236,361,250,376,275,412,296,451,310],[359,243,377,278,412,295,451,318],
 [359,240,378,274,415,296,453,317],[361,247,377,272,417,294,458,320],
 [359,239,376,274,407,293,457,314],[357,230,374,235,386,256,398,261,426,296,460,309]]
const mountain=[
 [119,304,174,275,194,251,201,241],[124,290,181,277,193,250,207,241],
 [129,297,196,268,219,242],[125,297,184,275,206,247],
 [128,292,190,261,204,241],[128,293,198,251,212,247],
 [125,294,194,260,206,241],[125,290,162,269,189,233,207,233]]
const lad=[
 [326,235,341,258,357,279,413,310,428,322,440,355,460,405],
 [320,231,349,273,378,291,414,303,437,319,456,369,476,430],
 [328,237,340,265,353,280,421,318,440,348,456,397],
 [329,239,340,271,356,284,418,317,431,334,455,400],
 [324,233,344,267,354,277,423,315,439,338,458,390],
 [326,241,343,272,419,306,437,327,453,372,476,429],
 [327,235,337,262,352,277,421,312,444,344,459,390],
 [323,230,336,232,353,241,364,261,386,271,405,299,427,306,454,353,469,404]]
const girl=[
 [139,363,158,325,171,315,216,295,229,285,248,254],
 [140,366,160,319,190,305,218,288,233,252,244,244],
 [136,399,151,351,166,323,194,303,222,286,240,258,248,255],
 [139,366,155,327,176,312,220,293,241,257],
 [131,384,161,320,180,308,224,289,242,256],
 [136,369,155,331,187,310,226,289,245,258],
 [134,373,157,331,174,312,225,288,242,251],
 [135,375,159,321,197,299,215,286,229,252,240,246]]
function border(j,i){
 switch(i){
 case 0:case 1:return [0,409,...female[j],257,254,263,230,311,242,324,251,325,270,356,299,415,316,543,317]
 case 2:return [0,305,193,279,239,265,262,244,274,239,340,211,347,216,...cloud[j],543,335]
 case 3:return [0,302,...mountain[j],226,237,235,217,286,239,313,251,317,260,379,280,543,314]
 case 4:return [0,339,178,302,233,277,249,274,255,267,263,252,297,238,322,223,324,257,347,274,389,303,543,333]
 case 5:return [0,368,194,291,228,281,241,268,249,256,251,231,311,240,317,262,352,290,543,328]
 case 6:return [0,328,207,280,236,244,246,234,259,222,311,199,318,204,...lad[j],543,412]
 case 7:return [0,377,...girl[j],251,241,253,207,312,233,315,248,362,286,543,312]
 }
}
function line(a,x){
 let k=2
 while(k<a.length-2&&a[k]<x)k+=2
 return a[k-1]+(a[k+1]-a[k-1])*Math.max(0,Math.min(1,(x-a[k-2])/(a[k]-a[k-2])))
}
const clamp=x=>Math.max(0,Math.min(1,x))
const arms=[
 [300,235,317,201,330,190,355,181,388,176,425,174,450,171,510,155,548,143,580,124],
 [300,232,318,194,330,184,353,176,390,169,428,163,463,157,506,147,543,126,566,109],
 [300,228,317,193,337,181,360,176,382,172,410,165,428,163,453,154,476,150,486,155,497,151,529,140,542,126],
 [300,221,316,195,332,185,360,178,394,171,437,163,480,153,515,144,550,122],
 [300,230,317,198,337,188,376,176,424,169,475,155,512,140,562,126,580,107],
 [300,238,316,199,332,184,356,175,401,169,438,165,464,159,491,148,512,141,557,114],
 [300,226,318,194,340,184,379,172,407,168,451,165,480,159,513,146,552,121],
 [300,213,314,197,344,180,368,172,408,168,440,162,474,149,508,131,547,109]]
const gap2=[480,232,232,505,226,239,538,218,250,561,212,247,588,205,231,612,195,218,641,181,202]
const gap3=[480,235,235,502,229,246,530,219,256,558,213,259,577,210,252,602,188,239,628,172,222,643,165,211]
const gap5=[498,244,244,526,242,255,543,240,250,561,238,258,583,234,253,615,228,233]
const gap7=[491,226,226,513,224,232,547,226,242,558,223,243,581,210,231,608,208,226,630,199,210,660,179,198,680,165,187,707,148,179,723,142,174]
const shoulder=[
 [0,336,125,336,140,329,158,318,180,305,214,291,230,279,248,252],
 [0,345,131,337,145,320,164,305,203,289,229,267,243,246],
 [0,379,134,391,151,352,160,333,173,318,219,288,236,272,247,256],
 [0,352,132,345,153,326,170,312,220,292,233,274,246,256],
 [0,360,136,345,157,323,170,314,220,292,233,271,246,256],
 [0,360,140,343,159,324,180,306,232,283,246,256],
 [0,356,133,335,150,319,178,302,219,286,243,253],
 [0,362,128,357,154,328,185,307,214,297,222,266,238,249]]
// Classify the connected paper background, not the bright highlights inside
// the sleeves. Enclosed negative space between sleeves is seeded separately.
function paper(p){
 const a=Buffer.alloc(W*H),queue=new Int32Array(W*H)
 let front=0,end=0
 function offer(n){
  if(n<0||n>=a.length||a[n])return
  const k=n*4
  if(p[k]<235||p[k+1]<233||p[k+2]<229)return
  a[n]=1;queue[end++]=n
 }
 for(let n=0;n<a.length;n+=1){
  if(n%W===0||n%W===W-1||n>=W*(H-1)||(p[4*n]>242&&p[4*n+1]>239&&p[4*n+2]>233&&p[4*n+2]<p[4*n]))offer(n)
 }
 while(front<end){
  const n=queue[front++];offer(n-1);offer(n+1);offer(n-W);offer(n+W)
 }
 return a
}
function cut(p,j,i){
 const m=Buffer.alloc(W*H),edge=border(j,i)
 const bg=paper(p)
 for(let x=0;x<W;x++)for(let y=Math.floor(line(edge,x)),limit=line(edge,x);y<H;y++){
  const n=W*y+x,k=n*4,r=p[k],g=p[k+1],b=p[k+2]
  if(bg[n])continue
  let a=clamp(y+0.5-limit)
  if(i<2&&y>=300&&x<265){
   if(y<=arms[j].at(-2))a*=clamp(x+.5-line(arms[j],y))
   const gap=j===6?gap7:i!==1?null:j===1?gap2:j===2?gap3:j===4?gap5:null
   if(gap&&y>=gap[0]&&y<=gap.at(-3)&&x>140){
    let u=3
    while(u<gap.length-3&&gap[u]<y)u+=3
    const t=(y-gap[u-3])/(gap[u]-gap[u-3])
    const side=h=>gap[u+h-3]*(1-t)+gap[u+h]*t
    a*=clamp(Math.max(side(1)-x,x-side(2))+.5)
   }
  }
  if(i===3&&y<300&&x<225&&j!==7)a*=clamp(y-line([134,296,176,278,194,273,205,256,216,243,225,237],x))
  if(i===7&&x<=shoulder[j].at(-2))a*=clamp(y+.5-line(shoulder[j],x))
  if(i===7&&x<176&&j!==2&&j!==7&&y>310&&y<430){
   const arm=j===0?[310,178,336,156,360,149,397,139,427,134]:
       j===1?[310,177,337,157,361,150,391,143,427,135]:
       j===6?[310,170,331,157,361,149,391,141,415,133,429,127]:
       [310,178,339,155,369,145,395,137,429,126]
   a*=clamp(x+.5-line(arm,y))
  }
  if(i===6&&x>335&&y<406&&j!==2&&j!==7)a*=clamp(y-line([335,257,345,272,358,284,397,305,420,318,431,331,441,353,455,403],x))
  if(i===2&&x>347&&y<245&&b>192&&r>209)a=0
  m[n]=Math.round(a*255)
 }
 return m
}
async function source(j,i,t){
 const f=j<4?path.join(school,sets[j].files[i][t]):path.join(dir,frames[j][i].file)
 return sharp(f).ensureAlpha().resize({width:W}).raw().toBuffer()
}
const names={}
for(let row of fs.readFileSync(art+'/Wardrobe100/设计库/设计索引.tsv','utf8').trim().split(/\r?\n/).slice(1)){
 const [,type,num,,name]=row.split('\t')
 names[type+num]=name
}
assert.equal(Object.keys(names).length,400)
// Neck centres and jaw heights for the twenty heads. Fit by whole-layer placement,
// mirroring the two reverse-facing boys. Negative width denotes a horizontal flip.
const poses=[[296,281],[305,267,1],[290,281],[291,266],[300,255],
 [300,273],[282,282],[290,261],[299,264],[285,257],
 [294,249],[300,245,1],[286,249],[301,236,1],[304,248],
 [295,256],[282,253],[289,238],[302,223],[293,237]]
const reference=[[287,271],[282,262],[282,239],[283,246]]
function placement(j,k){
 const [x,y,flip]=poses[k],g=Math.floor(k/5),[cx,cy]=reference[g]
 const anchor=cy+((j===1||j===6)&&g<2?9:0)
 const w=Math.ceil(W*Math.max(1,(H-y+2)/(H-anchor)))
 return [Math.round(x-(flip?W-cx:cx)*w/W),Math.round(y-anchor*w/W),flip?-w:w,y]
}
const files={},fits={},parts=[]
async function pack(){
 let pos=0
 for(let j=0;j<8;j++){
  for(let k=0;k<20;k++)fits[k+'/'+j]=placement(j,k)
  for(let i=0;i<8;i++){
   const base=await source(j,i,0),mask=cut(base,j,i)
   const colours=j<4?11:1
   for(let t=0;t<colours;t++){
    const p=t?await source(j,i,t):base
    assert.equal(p.length,W*H*4)
    for(let k=0;k<mask.length;k++)p[4*k+3]=mask[k]
    const bytes=await sharp(p,{raw}).webp({quality:95,alphaQuality:100,smartSubsample:true,effort:3}).toBuffer()
    files[i+'/'+j+'/'+t]=[pos,bytes.length];parts.push(bytes);pos+=bytes.length
   }
  }
  console.log('DailyWear01',j+1,pos)
 }
 assert.equal(parts.length,384)
 const b=Buffer.from(JSON.stringify({files,fits,names})),head=Buffer.alloc(8)
 head.write('WXD1');head.writeUInt32LE(b.length,4)
 const target=path.join(game,'Data/Daily.wxa')
 fs.writeFileSync(target+'.tmp',Buffer.concat([head,b,...parts]))
 fs.renameSync(target+'.tmp',target)
}
if(require.main===module)pack().catch(e=>{console.error(e);process.exitCode=1})
module.exports={source,cut,placement,raw}
