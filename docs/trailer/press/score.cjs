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
// 120 BPM. Track grows from the sound of focus changes, then cuts out for Play now.
const roots=[38,38,34,36,38,41,36,33]
for(let i=0;i<200;i++){
 const a=4+i/4,bar=Math.floor(i/8),q=i%8,m=roots[bar%8],drop=a>=25&&a<40
 if(a>=53)break
 const w=T*F(m),duck=a>=40&&a<49?.6:1
 if(q===0)for(let [n,p] of [[12,-.55],[19,.55],[26,.2]]){
  const k=T*F(m+n)
  add(a,2.1,p,t=>.055*duck*Math.min(1,t*3,(2.1-t)*2)*(sin(k*t)+.55*sin(k*t*1.004)))
 }
 if(a>=8 && (q%4===0||drop&&q%2===0||q===7&&bar%2)){
  add(a,.43,0,t=>.57*duck*exp(-9*t)*sin(T*(48*t+2.7*(1-exp(-40*t)))))
 }
 if(a>=10&&q%4===2){
  let prev=0
  add(a,.18,.04,t=>{let n=noise(),x=n-prev;prev=n;return duck*(.125*x*exp(-22*t)+.15*sin(1190*t)*exp(-25*t))})
 }
 if(a>=14&&q%2===1)add(a,.07,q===3?-.46:.42,t=>.065*noise()*exp(-60*t))
 if(a>=18&&[0,3,4,6].includes(q)){
  const freq=w*(q===6?1.5:1)
  add(a,.34,0,t=>duck*(drop?.36:.23)*Math.min(1,t*29)*exp(-5*t)*tanh(1.7*sin(freq*t)+.38*sin(freq*2*t)))
 }
 if(q%2||drop){
  let note=m+[24,31,36,38,31,29,26,31][q]
  ping(a,note,drop?.10:.054,(q-4)/8);ping(a+.375,note,.025,.5)
 }
}
for(let a of [10,18,25,33,40,49]){
 let low=0
 add(a-.74,1.1,0,t=>{low+=.11*(noise()-low);return .4*low*exp(-7*Math.abs(t-.74))})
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

cue('boot',[.51],.86)
cue('move',[.5,4,5,6,7,8,10,13.5,14.5,15,16,20.5,25,27,29,30.5,34.5,36,41.5,43,45,47,51,53],1)
cue('confirm',[12,18,31.5,33,37,40,55],1)
cue('back',[49],.93)
for(let [i,m] of [50,57,62,69,76].entries())ping(55.06+i*.095,m,.25,(i-2)*.24)
add(55,4.7,0,t=>.25*exp(-1.38*t)*sin(T*73.42*t))
let out=Buffer.alloc(N*4)
for(let i=0;i<N;i++){
 let g=28400*Math.min(1,i/900,(N-i)/65000)
 out.writeInt16LE(Math.round(g*tanh(L[i]*1.17)),4*i);out.writeInt16LE(Math.round(g*tanh(D[i]*1.17)),4*i+2)
}
fs.writeFileSync('out/score.pcm',out)
