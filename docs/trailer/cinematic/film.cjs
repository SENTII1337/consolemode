// Console Mode • Cinematic Trailer V3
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
let lounge, desk, pair, logo, cleanHeader

// Recorded JPEG sequences are sampled by timestamp. Hold the final image between actions.
const recent = new Map()
async function shot(name, t) {
  const ms = require('./shots/' + name + '.json')
  let i = 0
  while (i + 1 < ms.length && ms[i + 1] - ms[0] <= t * 1000) ++i
  const key = name + i
  if (!recent.has(key)) {
    if (recent.size >= 8) recent.delete(recent.keys().next().value)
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
function gradient(x, y, X, Y, ...colors) {
  const f = g.createLinearGradient(x, y, X, Y)
  colors.forEach((v, i) => f.addColorStop(i / (colors.length - 1), v))
  return f
}
function radiance(x, y, r, color) {
  const f = g.createRadialGradient(x, y, 0, x, y, r)
  f.addColorStop(0, color)
  f.addColorStop(1, color.slice(0,7) + '00')
  fill(f, x - r, y - r, 2*r, 2*r)
}
function background(t) {
  fill(ink)
  radiance(1050 + Math.sin(.5*t)*460, 110, 1170, '#12585270')
  radiance(320, 960, 940, '#0f325054')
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
function caption(t, big, small, size = 83) {
  const a = ramp(t, .05, .43)
  layer(a, () => {
    g.translate(0, 27 * (1-a))
    type(big, 960, 848, size)
    type(small, 960, 949, 39, mint, 'Semi')
  })
}
function lowerFade(y = 650) {
  fill(gradient(0, y, 0, H, '#02050900', '#020509c5', '#020509fa'), 0, y, W, H-y)
}
function windowCrop(im, src, dest, radius = 23) {
  g.save()
  g.beginPath()
  g.roundRect(...dest, radius)
  g.clip()
  g.drawImage(im, ...src, ...dest)
  g.lineWidth = 2
  g.strokeStyle = '#d7fff630'
  g.stroke()
  g.restore()
}
function framed(im, src, cx, cy, width, radius) {
  const h = width * src[3] / src[2]
  windowCrop(im, src, [cx - width/2, cy - h/2, width, h], radius)
}

// Exact inner bezel in the lounge photograph. Fit a crop without stretching any UI.
const tv = [439, 88, 1040, 526]
function room(power = 1) {
  g.drawImage(lounge, 0, 0, W, H)
  layer(.34 * (1 - power), () => fill('#020709'))
  layer(.4 * (1 - power), () => radiance(960, 340, 870, '#000000bd'))
}
function screen(draw, power = 1) {
  const [x,y,w,h] = tv
  layer(power, () => {
    g.beginPath()
    g.rect(x, y, w, h)
    g.clip()
    draw(x, y, w, h)
    fill(gradient(x,y,x+w,y+h,'#8ebeff0c','#0a121600','#63eac509'), x,y,w,h)
  })
  layer(.15*power, () => radiance(960, 619, 165, '#32d7b465'))
}
// Use the header from the first cursor-free Home frame throughout the shot.
const homeFrame = createCanvas(W,H)
function cleanHome(im) {
  const ctx = homeFrame.getContext('2d')
  ctx.drawImage(im,0,0)
  ctx.drawImage(cleanHeader,0,0,550,145,0,0,550,145)
  return homeFrame
}
function tvHome(im, width, power = 1) {
  screen((x,y,w,h) => g.drawImage(cleanHome(im),0,0,width,width*h/w,x,y,w,h), power)
}

// The boot animation is the application's real preview. Hide the stationary
// pointer in the unlettered background by reflecting the other side of the halo.
function boot(im) {
  const [x,y,w,h] = tv
  const scale = w/808
  screen(() => {
    g.translate(x+w/2, y+h/2)
    g.scale(scale,scale)
    g.drawImage(im, -960, -540)
    g.beginPath()
    g.rect(65, -90, 110, 143)
    g.clip()
    g.scale(-1,1)
    g.drawImage(im, -960, -540)
  })
}
async function intro(t) {
  const power = ramp(t, .18, 1.1)
  room(power)
  if (t >= .62) {
    const im = await shot('opening', t - .08)
    layer(ramp(t,.62,.9), () => boot(im))
  }
  // Match cut to the same Home view in close-up, on the next downbeat.
  if (t > 3.65) {
    const im = await shot('launch', t - 3.65)
    tvHome(im,1696,ramp(t,3.65,3.94))
  }
}
async function home(t) {
  const im = cleanHome(await shot('launch', t + .35))
  const width = mix(1564,1524,ramp(t,0,4))
  g.drawImage(im,0,0,width,width*9/16,0,0,W,H)
  const a = ramp(t,.34,.83)
  layer(a, () => {
    g.translate(38*(1-a),0)
    fill(mint,1128,362,94,6)
    type('Leave the',1124,467,104,pearl,'Black','left')
    type('desk behind.',1124,582,104,mint,'Black','left')
  })
}
async function launchers(t) {
  const im = await sequence(t, [[0,'launch'],[1,'up'],[2.5,'right'],[4,'custom']])
  background(t)
  framed(cleanHome(im), [9,125,802,264], 960,429,1580 + 74 * ramp(t,0,6))
  caption(t, 'Pick your launcher.', 'Steam Big Picture    /    Playnite    /    Xbox    /    Custom apps')
}
async function displays(t) {
  const im = await sequence(t, [[0,'screens'],[1.5,'monitor'],[3,'big']])
  const p = ramp(t,.8,1.58)
  const w = mix(W,1290,p)
  g.drawImage(im,0,125*p,w,w*9/16,0,0,W,H)
  layer(p, () => lowerFade(535))
  // Fade the second row to keep the screen selection unobstructed.
  layer(p, () => fill(gradient(0,555,0,592,'#04080a00','#04080a'),0,555,W,525))
  caption(t-1.22, 'Take over the big screen.', 'Switch to your TV and turn off the other displays.')
}
async function television(t) {
  const im = await sequence(t, [[0,'tizen'],[2.5,'android']])
  if (t < 2.5) {
    room()
    screen((x,y,w,h) => {
      fill('#090a0d',x,y,w,h)
      g.drawImage(im, x+42,y+60,w-84,(w-84)*im.height/im.width)
    })
    lowerFade(614)
  } else {
    background(t)
    type('T V   C O N T R O L',960,106,28,mint,'Semi')
    framed(im,[0,0,774,312],960,448,1280 + 65*ramp(t,2.5,8),17)
  }
  caption(t,'Google TV  /  Android TV  /  Samsung Tizen','Wake and input switching require a compatible TV and network setup.',71)
}
async function displayModes(t) {
  const im = await sequence(t, [[0,'down'],[2.5,'audio'],[5,'rate']])
  const k = t < 2.5 ? 0 : t < 5 ? 1 : 2
  background(t)
  type('Q U I C K   S E T T I N G S',960,115,28,mint,'Semi')
  // The actual highlighted tiles move from resolution to HDR to VRR.
  framed(im,[520,547,721,276],960,449,1430+68*ramp(t,0,8),22)
  const labels = ['4K at 120 Hz','High dynamic range','Variable refresh rate']
  const notes = ['Resolution and refresh rate depend on your display.','Enable HDR for your gaming session.','VRR requires compatible hardware and driver settings.']
  caption(t - [0,2.5,5][k],labels[k],notes[k])
}
async function fpsLimit(t) {
  const im = await shot('fps',t)
  background(t)
  const a = ramp(t,0,.4)
  layer(a, () => {
    g.translate(0,28*(1-a))
    type('P E R F O R M A N C E',126,298,28,mint,'Semi','left')
    type('Set your',119,424,118,pearl,'Black','left')
    type('FPS limit.',119,550,118,mint,'Black','left')
    type('Requires RTSS',126,704,40,pearl,'Semi','left')
  })
  framed(im,[565,174,790,745],1340,540,893 + 28*ramp(t,0,4))
}
async function controllers(t) {
  const im = await sequence(t, [[0,'layout'],[1.5,'xbox'],[3.5,'ps']])
  const xbox = ramp(t,1.43,1.71) - ramp(t,3.43,3.71)
  g.drawImage(pair,0,0,W,H)
  lowerFade(881)
  // A subtle shift in rim lighting follows the recorded selection.
  layer(.18*xbox, () => radiance(1400,600,490,'#1cfac8ae'))
  layer(.14*(1-xbox), () => radiance(500,610,490,'#24fddcaa'))
  framed(im,[0,0,774,312],960,210,804,15)
  type('DualSense',518,998,41, xbox>.5 ? pearl : mint,'Semi')
  type('Xbox Wireless Controller',1395,998,41, xbox>.5 ? mint : pearl,'Semi')
}
async function play(t) {
  const im = await shot('launch',t)
  background(t)
  framed(im,[10,537,866,323],960,422,1430+92*ramp(t,0,4))
  caption(t,'Ready when you are.','Start your session from the couch.')
}
async function powerOff(t) {
  const power = 1 - ramp(t,.74,1.16)
  const im = await shot('opening',3.24)
  room(power)
  layer(power, () => boot(im))
  lowerFade(634)
  type('Session over.',960,870,82)
}
function computer(t) {
  const awake = ramp(t,0,.65)
  g.drawImage(desk,0,0,W,H)
  layer(.40*(1-awake), () => fill(ink))
  // Physical panel corners in source pixels. The two displays wake independently.
  const surfaces = [
    [[250,120],[741,160],[741,465],[250,499]],
    [[748,160],[1330,165],[1327,461],[748,465]]
  ]
  surfaces.forEach((corners,i) => layer(1-ramp(t,.07+.22*i,.55+.22*i), () => {
    g.scale(W/desk.width,H/desk.height)
    g.beginPath()
    corners.forEach(([x,y])=>g.lineTo(x,y))
    g.closePath()
    g.fillStyle = '#05090b'
    g.fill()
  }))
  lowerFade(610)
  caption(t-.4,'Back to your desktop.','Console Mode restores your displays and audio.')
}
function end(t) {
  background(t)
  radiance(960,328,545,'#35eab131')
  const a = ramp(t,0,.46)
  layer(a, () => {
    const width = 245 + 31*a
    g.drawImage(logo,960-width/2,292-width*.485,width,width*.97)
    type('CONSOLE MODE',960,552,144)
  })
  layer(ramp(t,.23,.7), () => {
    type('Your PC. Your Console.',960,710,72,mint,'Semi')
    type('Windows 10 & 11',960,880,34,pearl,'Inter')
  })
}
const timeline = [
  [0,intro],[4,home],[8,launchers],[14,displays],[20,television],[28,displayModes],
  [36,fpsLimit],[40,controllers],[46,play],[50,powerOff],[52,computer],[56,end]
]
async function frame(time) {
  const [start,draw] = timeline.findLast(([t])=>time>=t)
  const local = time-start
  fill(ink)
  await draw(local)
  const fade = 1-ramp(time,0,.72)*ramp(60-time,.03,.62)
  layer(fade, () => fill('#000000'))
}
async function cover() {
  room()
  const im = await shot('right',.46)
  tvHome(im,870)
  lowerFade(608)
  g.drawImage(logo,733,704,78,76)
  type('Console Mode',828,744,55,pearl,'Semi','left')
  const a = 'YOUR PC. ', b = 'YOUR CONSOLE.'
  g.font = '128px Black'
  const start = (W-g.measureText(a+b).width)/2
  const second = start+g.measureText(a).width
  type(a,start,889,128,pearl,'Black','left')
  type(b,second,889,128,mint,'Black','left')
  fs.writeFileSync('out/ConsoleMode-V3-Thumbnail.jpg',video.toBuffer('image/jpeg',96))
}
async function preview() {
  await cover()
  const times = [2.98,5.4,9.3,12.5,14.58,17.35,21,24,29,31.9,34.8,38,42,45,48,50.35,51.58,52.25,54.1,58]
  const sheet = createCanvas(1600,1125)
  for(const [i,t] of times.entries()) {
    await frame(t)
    sheet.getContext('2d').drawImage(video,400*(i%4),Math.floor(i/4)*225,400,225)
  }
  fs.writeFileSync('out/Review.jpg',sheet.toBuffer('image/jpeg',96))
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
    '-c:a','aac','-b:a','256k','-af','volume=-1.3dB',
    '-metadata','title=Console Mode | Your PC. Your Console.','-metadata:s:a:0','language=eng',
    '-movflags','+faststart','out/ConsoleMode-Cinematic-Trailer-V3.mp4'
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
  ;[lounge,desk,pair,logo] = await Promise.all(['plates/lounge.png','plates/desk.png','plates/pair.png','logo.png'].map(file=>loadImage(file)))
  cleanHeader = await shot('launch',.065)
  g.imageSmoothingQuality='high'
  if(process.argv[2]==='render') await encode()
  else await preview()
}
main().catch(e=>{ console.error(e); process.exitCode=1 })
