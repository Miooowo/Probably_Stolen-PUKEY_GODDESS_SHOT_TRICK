'use strict';
const cp=require('child_process');
// Run from the project directory with Node and FFmpeg. The pristine source is read-only.
const ffmpeg=process.env.FFMPEG||'ffmpeg';
const src=cp.execFileSync(ffmpeg,['-v','error','-xerror','-i','Sounds/pgst_demons_shot.mp3','-vn','-ar','44100','-ac','2','-f','f32le','pipe:1'],{maxBuffer:160000000});
const x=new Float32Array(src.buffer,src.byteOffset,src.length/4);
const sr=44100,n=x.length/2,offset=73*sr,twopi=Math.PI*2;
const clip=(v)=>Math.max(0,Math.min(1,v));
const smooth=v=>(v=clip(v),v*v*(3-2*v));
function env(t,a,b,r=.012,f=.027){return smooth((t-a)/r)*smooth((b-t)/f)}
function gauss(t,a,w){let q=(t-a)/w;return Math.exp(-q*q)}
function at(j,c){const i=Math.floor(j),p=j-i,k=2*i+c,a=x[k-2],b=x[k],u=x[k+2],d=x[k+4];return b+.5*p*((u-a)+p*((2*a-5*b+4*u-d)+p*(3*(b-u)+d-a)))}
const drops=[
 [0,1.96,2.24,.975],[0,2.265,2.35,.67],[1,4.52,4.635,.83],[1,4.69,5.04,.99],
 [0,6.83,6.93,.77],[1,7.035,7.22,.81],[0,7.27,7.61,.96],
 [1,9.52,9.8,.99],[0,9.65,9.76,.64],[1,9.83,9.945,.73],
 [0,12.13,12.50,.98],[0,12.54,12.685,.90],[1,14.20,14.39,.94],[1,14.43,14.56,.60]];
// Retain the auditioned timing from 1:13 to 1:29. Elsewhere, vary the
// length, channel and spacing of individual wear marks, never loop the music.
const bends=[[3.54,.18,.00265],[8.35,.245,.00375],[13.42,.155,.00232]];
let seed=94856;
function draw(){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296}
function wear(start,stop){
 let ch=draw()<.5?0:1;
 for(let a=start+1.6;a<stop-.85;a+=1.75+draw()*1.45){
   let end=a+.13+draw()*.23;
   drops.push([ch,a,end,.925+.065*draw()]);
   if(draw()<.73)drops.push([ch,end+.035,end+.11+draw()*.085,.61+draw()*.24]);
   if(draw()<.22)drops.push([1-ch,end+.24,end+.4,.79]);
   ch=1-ch;
 }
 for(let a=start+2;a<stop-1;a+=3.8+draw()*2.9)
   bends.push([a,.14+draw()*.12,.0021+draw()*.00165]);
}
wear(-73,0);wear(16,n/sr-73);
drops.sort((a,b)=>a[1]-b[1]);bends.sort((a,b)=>a[0]-b[0]);
console.log(n,'frames,',drops.length,'dropouts,',bends.length,'bends');
const Q=f=>1-Math.exp(-twopi*f/sr);
function make(mode){
 let rng=238191; const rand=()=>((rng=(Math.imul(rng,1664525)+1013904223)>>>0)/2147483648)-1;
 let y=new Float32Array(2*n),d=mode===2;
 let drop=0,bend=0;
 let channels=[0,1].map(()=>({hi:0,tone:0,bass:0,noise:0,dc:0,sm:0}));
 for(let i=0;i<n;i++){
 if(i===offset)rng=238191;
 let t=(i-offset)/sr;
 let drift=.00061*Math.sin(twopi*.103*t+.15)+.00031*Math.sin(twopi*.59*t)+.000030*Math.sin(twopi*6.2*t+.25*Math.sin(t*9))+.000012*Math.sin(twopi*9.31*t+.45);
 while(bend+1<bends.length && bends[bend][0]+2<t)bend++;
 let [center,width,depth]=bends[bend];
 let ripple=gauss(t,center,width)*depth;
 let head=Math.max(1,Math.min(n-3,i-(d?1.48:1)*sr*(drift+ripple)));
 let fl=0,fr=0;
 while(drop<drops.length && drops[drop][2]<t)drop++;
 if(d)for(let k=drop;k<drops.length && drops[k][1]<=t;k++){let [ch,a,b,m]=drops[k];if(t<a||t>=b)continue;let w=m*env(t,a,b,.007,.023);if(ch)fr+=w;else fl+=w}
 let left=at(head,0),right=at(head,1);
 for(let c=0;c<2;c++){
 let j=i*2+c;
 let s=channels[c],loss=c?fr:fl,other=c?fl:fr;
 let z=c?right:left;
 z+=((c?left:right)-z)*(d?.061:.027);
 s.bass+=Q(d?62:36)*(z-s.bass); z-=s.bass*(d?.82:.61);
 let hf=(d?7050:10100)*(1-.86*loss)*(1-.032*Math.sin(t*5.2));
 s.hi+=Q(hf)*(z-s.hi);s.tone+=Q(hf*.85)*(s.hi-s.tone);
 let v=Math.tanh((.89+(d?.28:0))*s.tone);
 let white=(rand()+rand()+rand())*.61;
 s.noise+=Q(d?7850:10300)*(white-s.noise);
 s.dc+=Q(1080)*(s.noise-s.dc);
 let hiss=(s.noise-s.dc)*(d?.017:.0078)*(1+.09*Math.sin(t*8+c)+loss*1.72+other*.25);
 let a=1-loss-(.035*other);v=v*Math.max(.008,a)*(1-.014*Math.sin(t*14.1+c));
 y[j]=v+hiss;
 }
 }
 let energy=0,peak=0;for(let v of y){energy+=v*v;peak=Math.max(peak,Math.abs(v))}
 let gain=Math.min(.79/peak,.237/Math.sqrt(energy/y.length));console.log(mode,'rms',20*Math.log10(gain*Math.sqrt(energy/y.length)),'peak',gain*peak);
 for(let i=0;i<n;i++){let f=gain*env(i/sr,0,n/sr,.012,.16);y[i*2]*=f;y[i*2+1]*=f}
 return Buffer.from(y.buffer)
}
function encode(buf,name){cp.execFileSync(ffmpeg,['-v','error','-y','-f','f32le','-ar','44100','-ac','2','-i','pipe:0','-c:a','libmp3lame','-b:a','256k','-metadata','title='+name,'-metadata','artist=Aiobahn +81 feat. DEMONDICE','Sounds/'+name+'.mp3'],{input:buf});}
encode(make(1),'pgst_demons_shotl');
encode(make(2),'pgst_demons_shotd');
