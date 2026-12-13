// Console Mode • Press Play V4
// Run with Node 24, from the project directory. See README.md for rendering.
const { createCanvas, loadImage, GlobalFonts } = require('@napi-rs/canvas')
const fs = require('node:fs')
const { once } = require('node:events')
const { spawn } = require('node:child_process')

process.chdir(__dirname)
fs.mkdirSync('out', { recursive: true })
GlobalFonts.registerFromPath('fonts/InterVariable.ttf', 'Inter')
GlobalFonts.registerFromPath('C:/Windows/Fonts/seguibl.ttf', 'Black')
GlobalFonts.registerFromPath('C:/Windows/Fonts/seguisb.ttf', 'Semi')
const W = 1920, H = 1080, fps = 60
const video = createCanvas(W, H), g = video.getContext('2d')
const mint = '#69f5cb', pearl = '#f5f9fa', ink = '#05090c'
const clamp = x => Math.max(0, Math.min(1, x))
const smooth = x => clamp(x) ** 2 * (3 - 2 * clamp(x))
const ramp = (t, a, b) => smooth((t - a) / (b - a))
const mix = (a, b, p) => a + (b - a) * p
let logo, cleanHeader

// Recorded JPEG sequences are sampled by timestamp. Hold the final image between actions.
const recent = new Map()
async function shot(name, t) {
  const ms = require('./shots/' + name + '.json')
  let i = 0
  while (i + 1 < ms.length && ms[i + 1] - ms[0] <= t * 1000) ++i
  const key = name + i
  if (!recent.has(key)) {
    if (recent.size >= 5) recent.delete(recent.keys().next().value)
    recent.set(key, await loadImage('shots/' + key + '.jpg'))
  }
  return recent.get(key)
}
function sequence(t, list) {
  const [offset, name] = list.findLast(([at]) => at <= t)
  return shot(name, t - offset)
}
function layer(alpha, fn) {
  if (alpha <= 0) return
  g.save()
  g.globalAlpha *= clamp(alpha)
  fn()
  g.restore()
}
function fill(color, x = 0, y = 0, w = W, h = H) {
  g.fillStyle = color
  g.fillRect(x, y, w, h)
}
function type(str, x, y, size, color = pearl, face = 'Black', align = 'center') {
  g.font = size + 'px ' + face
  g.textAlign = align
  g.textBaseline = 'middle'
  g.fillStyle = color
  const width = g.measureText(str).width
  if (width > W - 82 || (align === 'left' && width + x > W - 46)) throw Error('Title overflow: ' + str)
  g.fillText(str, x, y)
}
const homeFrame = createCanvas(W,H)
function cleanHome(im) {
  const ctx = homeFrame.getContext('2d')
  ctx.drawImage(im,0,0)
  ctx.drawImage(cleanHeader,0,0,550,145,0,0,550,145)
  return homeFrame
}

// Camera moves are defined in source pixels. The white focus border belongs to the app.
function crop(im,x,y,w,h,dx,dy,dw) {
  g.drawImage(im,x,y,w,h,dx,dy,dw,dw*h/w)
}
function center(im,x,y,w,h,width,cy=540) {
  crop(im,x,y,w,h,(W-width)/2,cy-width*h/w/2,width)
}
function push(im,from,to,p) {
  const [x,y,w]=from.map((v,i)=>mix(v,to[i],smooth(p)))
  crop(im,x,y,w,w*9/16,0,0,W)
}
async function boot(t){
  if(t<.5)return
  const im=await shot('opening',Math.max(.5,t-.32))
  // Original intro with the pointer masked using the clean opposite side.
  layer(ramp(t,.5,.9),()=>{
    g.translate(960,540)
    const z=1.38+.27*ramp(t,0,4)
    g.scale(z,z)
    g.drawImage(im,-960,-540)
    g.beginPath();g.rect(65,-90,110,143);g.clip()
    g.scale(-1,1);g.drawImage(im,-960,-540)
  })
}
async function pick(t){
  const n=await sequence(t,[[0,'launch'],[1,'up'],[2,'right'],[3,'custom'],[4,'right']])
  const im=cleanHome(n)
  if(t<1)push(im,[0,0,1550],[0,0,1520],t)
  else if(t<4)push(im,[0,0,950],[0,9,821],(t-1)/3)
  else center(im,222,151,197,208,710+110*ramp(t,4,6))
}
async function screens(t){
  if(t<2)push(await shot('wall',t),[0,0,1810],[0,0,1620],t/2)
  else if(t<4.5)push(await sequence(t,[[2,'role'],[3.5,'roleB']]),[455,246,1010],[529,285,860],(t-2)/2.5)
  else {
    const im=await sequence(t,[[4.5,'screens'],[5,'monitor'],[6,'big']])
    push(im,[0,36,1240],[512,125,751],ramp(t,5.55,7.85))
  }
}
async function tv(t){
  const im=await sequence(t,[[0,'tizen'],[2.5,'android']])
  center(im,0,0,774,312,1370+180*ramp(t,0,6),487)
  layer(ramp(t,.45,1),()=>type('Compatible TV and network setup required',960,907,33,pearl,'Semi'))
}
async function modes(t){
  if(t<5.5){
    const im=await sequence(t,[[0,'down'],[2,'audio'],[4,'rate']])
    center(im,520,547,721,276,1600+140*ramp(t,0,5.5))
  } else if(t<6.5)push(await shot('hdr',t-5.5),[909,445,650],[996,502,544],t-5.5)
  else {
    const im=await shot('fps',t-6.5)
    center(im,561,175,798,724,935,482)
    type('Requires RTSS',960,990,32,mint,'Semi')
  }
}
async function controls(t){
  if(t<4){
    const im=await sequence(t,[[0,'layout'],[1.5,'xbox'],[3,'ps']])
    center(im,0,0,774,312,1320+260*ramp(t,0,4))
  } else {
    const im=await shot('keys',t-4)
    center(im,295,312,1330,433,1650+110*ramp(t,4,7))
  }
}
async function menu(t){
  const im=await sequence(t,[[0,'volume'],[3,'display'],[7,'volume']])
  const z=1.16+.10*ramp(t,0,6)
  // Show only the left-hand preview. Never include the running-app list.
  layer(1,()=>{
    g.filter='brightness(165%)'
    center(im,0,0,565,800,565*z)
  })
  if(t>=1.5&&t<3){fill(ink);center(im,46,360,516,110,1380+80*ramp(t,1.5,3));type("Session menu preview",960,800,37,mint,"Semi")}
  if(t>=5&&t<7){fill(ink);center(im,45,437,518,286,1380+80*ramp(t,5,7));type("Session menu preview",960,983,35,mint,"Semi")}
}
async function finish(t){
  const im=cleanHome(await shot('start',t))
  if(t<2)push(im,[0,0,1500],[0,0,1460],t/2)
  else if(t<4)push(im,[0,330,886],[0,388,787],(t-2)/2)
  else center(im,36,712,319,99,1150+230*ramp(t,4,5.75))
}
function end(t){
  layer(ramp(t,0,.2),()=>{
    g.drawImage(logo,830,224,260,252)
    type('Console Mode',960,590,118)
  })
  layer(ramp(t,.47,.94),()=>type('YOUR PC. YOUR CONSOLE.',960,748,51,mint,'Semi'))
}
const timeline=[[0,boot],[4,pick],[10,screens],[18,tv],[25,modes],[33,controls],[40,menu],[49,finish],[55,end]]
async function frame(t){
  fill('#090a0d')
  const [start,draw]=timeline.findLast(([s])=>t>=s)
  await draw(t-start)
  layer(1-ramp(60-t,.02,.56),()=>fill('black'))
}
async function preview(){
  fill('#090a0d')
  const im=cleanHome(await shot('right',.44))
  center(im,10,42,798,340,1630,400)
  type('Console Mode',960,738,48,pearl,'Semi')
  type('PRESS PLAY',960,892,172,mint)
  fs.writeFileSync('out/Press-Play-Thumbnail.jpg',video.toBuffer('image/jpeg',96))
  const grid=createCanvas(1600,1350)
  for(const [i,t] of [3.7,4.7,6,9.3,11,13,16.9,19,23,26,29.4,31,32.4,35,38,41,42,44,46,48,50,52,54,58].entries()){
    await frame(t)
    grid.getContext('2d').drawImage(video,(i%4)*400,Math.floor(i/4)*225,400,225)
  }
  fs.writeFileSync('out/Review.jpg',grid.toBuffer('image/jpeg',94))
}
async function encode() {
  const ff = process.env.FFMPEG || 'ffmpeg'
  const child = spawn(ff,[
    '-hide_banner','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgba',
    '-s','1920x1080','-r',String(fps),'-i','-',
    '-f','s16le','-ar','48000','-ac','2','-i','out/score.pcm',
    '-vf','scale=out_color_matrix=bt709,format=yuv420p',
    '-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709',
    '-c:v','libx264','-preset','veryfast','-crf','15','-g','120',
    '-c:a','aac','-b:a','256k','-af','volume=0dB',
    '-metadata','title=Console Mode | Press Play','-metadata:s:a:0','language=eng',
    '-movflags','+faststart','out/ConsoleMode-Press-Play-V4.mp4'
  ],{stdio:['pipe','inherit','inherit'],windowsHide:true})
  const done = once(child,'close')
  try {
    for(let i=0;i<60*fps;i++){
      await frame(i/fps)
      if(!child.stdin.write(Buffer.from(video.data()))) await once(child.stdin,'drain')
      if(i%300===0) console.log('Rendered',i,'/ 3600')
    }
  } finally { child.stdin.end() }
  const [status] = await done
  if(status!==0) throw Error('Encoding failed ('+status+')')
}

async function main(){
  logo=await loadImage('logo.png')
  cleanHeader=await shot('launch',.065)
  g.imageSmoothingQuality='high'
  if(process.argv[2]==='render')await encode()
  else await preview()
}
main().catch(e=>{console.error(e);process.exitCode=1})

