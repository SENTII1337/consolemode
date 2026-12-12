// Original stereo score, 120 BPM. Time in seconds, pitches in MIDI notes.
process.chdir(__dirname)
const fs=require('fs'),R=48000,N=60*R,L=new Float32Array(N),D=new Float32Array(N)
const {sin,exp,PI,tanh}=Math,T=2*PI,F=m=>440*2**((m-69)/12)
fs.mkdirSync('out',{recursive:true})
let seed=55
function noise(){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/2147483648-1}
function add(at,len,pan,fn){
 let start=Math.round(at*R),end=Math.min(N,start+Math.floor(len*R))
 for(let i=start;i<end;i++){let t=(i-start)/R,x=fn(t)*Math.min(1,(end-i)/160)
 L[i]+=x*(1-pan);D[i]+=x*(1+pan)}
}
function ping(a,m,g,p){
 let w=T*F(m)
 add(a,1.3,p,t=>g*Math.min(1,t*280)*exp(-6*t)*(sin(w*t+1.6*exp(-16*t)*sin(w*2*t))+.24*sin(w*t*2.002)))
}
let chords=[[38,45,53,60,64],[34,41,53,57,62],[36,43,52,55,62],[33,40,52,57,60]]
for(let bar=0;bar<=28;bar++){
 let a=2*bar,notes=chords[bar===28?0:bar%4],drop=a>=8&&a<52,last=a===56
 if(a===54)continue
 notes.forEach((m,j)=>{
 let w=T*F(m),dur=last?3.9:2.55
 add(a,dur,(j-2)*.27,t=>.065*Math.min(1,t*4,(dur-t)*1.6)*(drop?.52+.48*Math.min(1,(t%.5)*4):1)*(sin(t*w)+.5*sin(t*w*1.004)+.27*sin(t*w*2)))
 })
 for(let q=0;q<16;q++){
 let b=a+q/8
 if(b>56||b>=7&&b<8)continue
 if((drop||q%4===0)&&!(a===52&&q>4)){
 let m=notes[[1,2,4,3,2,3,1,2][q%8]]+(q%3?12:24)
 if(!drop||q%2===0||a>=28&&a<40){
 ping(b,m,q%4?.061:.096,(q%5-2)*.24);ping(b+.375,m,.032,.5);ping(b+.75,m,.014,-.5)}
 }
 if(q===0||drop&&q%4===0){
 add(b,.49,0,t=>.68*exp(-8*t)*sin(T*(49*t+2.6*(1-exp(-44*t))))+.14*noise()*exp(-480*t))
 }
 if(drop&&q%8===4){
 let prev=0
 add(b,.32,.06,t=>{let n=noise(),x=n-prev;prev=n;return .16*x*exp(-17*t)+.21*exp(-24*t)*sin(T*189*t)})
 }
 if(drop&&q%2===1){
 let prev=0
 add(b,.12,q%4===1?.37:-.37,t=>{let n=noise(),x=n-prev;prev=n;return .047*x*exp(-43*t)})
 }
 if(drop&&[0,3,6,8,11,14].includes(q)||q===0){
 let w=T*F(notes[0]-12+(q===11?12:0)),dur=drop?(q%8?.22:.35):1.88
 add(b,dur,0,t=>.33*Math.min(1,t*55,(dur-t)*16)*exp(-1.6*t)*tanh(1.6*sin(w*t)+.55*sin(2*w*t)+.33*sin(3*w*t)))
 }
 }
}
for(let a of [4,8,14,20,28,36,40,46,50,52,56]){
 let l=0,h=0
 add(a-.89,1.96,0,t=>{l+=.08*(noise()-l);h+=.007*(l-h);return .42*(l-h)*exp(-5*Math.abs(t-.89))})
 add(a,1.2,0,t=>.24*sin(T*(36*t+3*(1-exp(-17*t))))*exp(-4*t))
}
// Time the original application UI sounds to the recorded navigation.
const {execFileSync} = require('node:child_process')
function cue(name, times, gain) {
  const pcm = execFileSync(process.env.FFMPEG || 'ffmpeg',[
    '-loglevel','error','-i','sound/'+name+'.wav','-f','f32le','-ac','1','-ar',String(R),'-'
  ], {windowsHide:true})
  const samples = new Float32Array(pcm.buffer,pcm.byteOffset,pcm.byteLength/4)
  for(const time of times) {
    const start = Math.round(time*R)
    for(let i=0;i<samples.length && start+i<N;i++) {
      L[start+i] += samples[i]*gain
      D[start+i] += samples[i]*gain
    }
  }
}
cue('boot',[.17],.95)
cue('move',[9,10.5,12,15.5,17,22.5,28,30.5,33,41.5,43.5],.86)
cue('confirm',[14,20,36,40,46],.62)
cue('back',[50.84],.96)
for(let a of [4,56]) [62,69,76,77,81].forEach((m,i)=>ping(a+i*.132,m,.19,(i-2)*.19))
ping(52.14,69,.085,-.33)
ping(52.38,76,.085,.33)
let out=Buffer.alloc(N*4)
for(let i=0;i<N;i++){
 let g=28400*Math.min(1,i/900,(N-i)/65000)
 out.writeInt16LE(Math.round(g*tanh(L[i]*1.17)),4*i);out.writeInt16LE(Math.round(g*tanh(D[i]*1.17)),4*i+2)
}
fs.writeFileSync('out/score.pcm',out)
