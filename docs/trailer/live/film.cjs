const {createCanvas,Path2D,loadImage,GlobalFonts}=require('@napi-rs/canvas')
const fs=require('fs'),{spawn}=require('child_process'),path=require('path')
for(let [name,file] of Object.entries({heavy:'seguibl',medium:'seguisb',plain:'segoeui'}))GlobalFonts.registerFromPath('C:/Windows/Fonts/'+file+'.ttf',name)
const canvas=createCanvas(1920,1080),c=canvas.getContext('2d'),mint='#51ffd0',white='#f6fbff',dark='#060a11'
const {sin,cos,PI,exp}=Math,tau=2*PI,sat=x=>Math.max(0,Math.min(x,1)),ease=x=>sat(x)**2*(3-2*sat(x)),rnd=i=>(sin(941*i+43)*15826%1+1)%1
let logo,t,u,p,s
function grad(g,colors){colors.forEach((v,i)=>g.addColorStop(i/(colors.length-1),v));return g}
function lin(x,y,X,Y,...a){return grad(c.createLinearGradient(x,y,X,Y),a)}
function rect(x,y,w,h,f,r=0){c.fillStyle=f;if(!r)c.fillRect(x,y,w,h);else{c.beginPath();c.roundRect(x,y,w,h,r);c.fill()}}
function glow(x,y,r,f){rect(x-r,y-r,2*r,2*r,grad(c.createRadialGradient(x,y,0,x,y,r),[f,f.slice(0,7)+'00']))}
function dot(x,y,r,f){c.fillStyle=f;c.beginPath();c.arc(x,y,r,0,tau);c.fill()}
function poly(a,f,w=0){c.beginPath();for(let [x,y] of a)c.lineTo(x,y);if(w){c.strokeStyle=f;c.lineWidth=w;c.stroke()}else{c.fillStyle=f;c.fill()}}
function txt(str,x,y,size,color=white,font='heavy',align='center'){c.fillStyle=color;c.font=size+'px '+font;c.textAlign=align;c.textBaseline='middle';c.fillText(str,x,y)}
function local(x,y,z,a,fn){c.save();c.translate(x,y);c.rotate(a);c.scale(z,z);fn();c.restore()}
let room,pad,cache=new Map()
function read(n){return loadImage(path.join(__dirname,n))}
async function clip(n,sec){
 let times=require('./shots/'+n+'.json'),i=0
 while(i+1<times.length&&times[i+1]-times[0]<=sec*1000)i++
 let key=n+i
 if(!cache.has(key)){
 if(cache.size>=6)cache.delete(cache.keys().next().value)
 cache.set(key,await read('shots/'+key+'.jpg'))
 }
 return cache.get(key)
}
async function seq(list){
 let [at,n]=list.filter(a=>u>=a[0]).pop()
 return clip(n,u-at)
}
function light(){
 rect(0,0,1920,1080,'#05080b')
 glow(1150+350*sin(t*.4),520,1050,'#0c544c60')
 glow(223,940,690,'#14396e3f')
}
function panel(im,x,y,w,h,X,Y,W,H,r=23){
 c.save();c.beginPath();c.roundRect(X,Y,W,H,r);c.clip()
 c.drawImage(im,x,y,w,h,X,Y,W,H);c.restore()
 c.lineWidth=2;c.strokeStyle='#e6ffff30';c.stroke()
}
function title(top,a,b,x=128,y=430,size=100){
 c.save();c.globalAlpha=ease(u*2.6);c.translate(0,42*(1-ease(u*2.5)))
 txt(top,x,y-115,26,mint,'medium','left')
 txt(a,x,y,size,white,'heavy','left')
 txt(b,x,y+size*1.1,size,mint,'heavy','left')
 c.restore()
}
function cap(a,b){
 c.save();c.globalAlpha=ease(u*3);c.translate(0,32*(1-ease(u*3)))
 txt(a,960,852,76,white,'heavy');txt(b,960,952,37,mint,'medium');c.restore()
}
function living(im){
 c.drawImage(room,0,0,1920,1080)
 if(im)c.drawImage(im,0,0,1920,1080,458,105,999,527)
}
function brand(){
 c.drawImage(logo,108,87,68,66);txt('Console Mode',200,119,38,white,'medium','left')
}
function photo(){c.drawImage(pad,0,0,1920,1080);rect(0,0,1400,1080,lin(0,0,1400,0,'#010609bc','#01060900'))}
const cuts=[0,4,8,14,20,28,36,40,46,50,52,56,60]
async function frame(time){
 t=time;s=cuts.findIndex(x=>x>t)-1;u=t-cuts[s];let rem=cuts[s+1]-t;p=u/(u+rem)
 light()
 if(s===0){
 photo();brand();title('P C   G A M I N G','Leave the','desk behind.',106,459,110)
 }
 if(s===1){
 let im=await clip('opening',Math.min(3.21,u*.96))
 living(im)
 }
 if(s===2){
 let im=await seq([[0,'launch'],[1,'up'],[2.5,'right'],[4,'custom']])
 let z=1.71+.1*p
 panel(im,10,14,824,391,960-z*412,402-z*195.5,z*824,z*391)
 cap('Pick your launcher.','Steam Big Picture    /    Playnite    /    Xbox    /    Custom apps')
 }
 if(s===3){
 let im=await seq([[0,'screens'],[1.5,'monitor'],[3,'big']])
 if(u<1.38){c.globalAlpha=ease(u*4);c.drawImage(im,0,0,1920,1080);c.globalAlpha=1;return}
 let z=1.29+.06*p
 panel(im,10,128,1198,387,960-z*599,432-z*193.5,z*1198,z*387)
 cap('Take over the big screen.','Switch to the TV and turn off your other displays.')
 }
 if(s===4){
 let im=await seq([[0,'tizen'],[2.5,'android']])
 let z=1.56+.1*p
 txt('T V   C O N T R O L',960,112,29,mint,'medium')
 panel(im,0,0,774,312,960-z*387,450-z*156,z*774,z*312)
 cap('Google TV  /  Android TV  /  Samsung Tizen','Wake and input switching require a compatible TV and network setup.')
 }
 if(s===5){
 let im=await seq([[0,'down'],[2.5,'audio'],[5,'rate']])
 let left=276+225*ease((u-1.6)/1.8)+104*ease((u-4.1)/2)
 txt('Q U I C K   S E T T I N G S',960,127,28,mint,'medium')
 panel(im,left,534,926,305,122,192,1676,552)
 cap('4K at 120 Hz. HDR. VRR.','Available on compatible hardware and displays.')
 }
 if(s===6){
 let im=await clip('fps',u)
 title('P E R F O R M A N C E','Set your','FPS limit.',130,449,113)
 txt('Requires RTSS',134,703,35,white,'medium','left')
 let z=1.12+.05*p
 panel(im,565,174,790,745,1340-z*395,540-z*372,z*790,z*745)
 }
 if(s===7){
 photo();rect(0,0,1920,1080,'#0309153c')
 title('C O N T R O L L E R S','Your pad.','Your layout.',98,254,96)
 let im=await seq([[0,'layout'],[1.5,'xbox'],[3.5,'ps']])
 panel(im,0,0,774,312,99,500,982,396)
 }
 if(s===8){
 let im=await clip('launch',u)
 let z=1.58+.14*p
 panel(im,12,537,866,323,960-z*433,432-z*161.5,z*866,z*323)
 cap('Ready when you are.','Start your session from the couch.')
 }
 if(s===9){
 photo();title('S E S S I O N   M E N U','Done','playing?',118,418,126)
 }
 if(s===10){
 living(null);rect(0,696,1920,384,lin(0,696,0,1020,'#00000000','#010306d9','#010306f5'))
 cap('Back to your desktop.','Console Mode restores your displays and audio.')
 }
 if(s===11){
 glow(960,363,540,'#21deab3a')
 local(960,292,1+.04*ease(p),0,()=>c.drawImage(logo,-131,-128,262,256))
 txt('CONSOLE MODE',960,550,140)
 txt('Your PC. Your Console.',960,709,72,mint,'medium')
 txt('Windows 10 & 11',960,890,35,'#c6d6d8','medium')
 }
 c.globalAlpha=1-ease(u/(s===0?.8:.22))*ease(rem/(s===11?.65:.18));rect(0,0,1920,1080,'#010305');c.globalAlpha=1
}
async function main(){
 ;[pad,room,logo]=await Promise.all(['pad.png','room.png','logo.png'].map(read))
 if(!process.argv[2]){
 photo();brand();txt('YOUR PC.',93,430,163,white,'heavy','left');txt('YOUR',94,610,163,mint,'heavy','left');txt('CONSOLE.',93,789,163,mint,'heavy','left')
 fs.writeFileSync('Cover.jpg',canvas.toBuffer('image/jpeg',96))
 let sheet=createCanvas(1440,1080),ctx=sheet.getContext('2d')
 for(let [i,a] of [2,7.3,9,12.6,17.4,21,24,29,31.8,34.8,38,42,45,48,53,58].entries()){
 await frame(a);ctx.drawImage(canvas,i%4*360,Math.floor(i/4)*270+30,360,203)}
 fs.writeFileSync('Review.jpg',sheet.toBuffer('image/jpeg',96));return}

 let enc=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgba','-s','1920x1080','-r','60','-i','-','-vf','scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-preset','veryfast','-crf','16','silent.mp4'],{stdio:['pipe','inherit','inherit'],windowsHide:true})
 for(let i=0;i<3600;i++){
 await frame(i/60)
 if(!enc.stdin.write(Buffer.from(canvas.data())))await require('events').once(enc.stdin,'drain')
 if(!(i%300))console.log(i,new Date(),Math.round(process.memoryUsage().rss/1e6))
 }
 enc.stdin.end()
}
main()

