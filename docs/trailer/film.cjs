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
function stars(n=130){for(let i=0;i<n;i++)dot((rnd(i)*1920+t*(i%9+1))%1920,rnd(i+21)*1080,(i%4+1)*.52,'#affff950')}
function bg(){rect(0,0,1920,1080,dark);glow(800+420*sin(t),370,970,'#09798259');glow(1640,590,700,'#4936ba55');stars()}
function arc(x,y,r,a,b,color,w){c.beginPath();c.arc(x,y,r,a,b);c.strokeStyle=color;c.lineWidth=w;c.stroke()}
function room(active,zoom,orbit){
 // Perspective camera tracking across the desk. Positive Z goes into the room.
 const ang=orbit,dist=1520/zoom
 function pt(x,y,z){let k=1450/(dist+z*cos(ang)-x*sin(ang));return [960+k*(x*cos(ang)+z*sin(ang)),469+k*(y-.085*z)]}
 function face(a,f,w){poly(a.map(q=>pt(...q)),f,w)}
 function box(x,y,z,w,h,d,f,side='#111a2b',top='#293242'){
 let a=[x,y,z],b=[x+w,y,z],l=[x,y+h,z],r=[x+w,y+h,z],A=[x,y,z+d],B=[x+w,y,z+d]
 face([A,B,b,a],top);face([a,l,[x,y+h,z+d],A],side);face([b,r,[x+w,y+h,z+d],B],side);face([a,b,r,l],f)}
 function light(x,y,z,r,f){glow(...pt(x,y,z),r*zoom,f)}
 for(let i=-22;i<22;i++)box(i*69,-900,520,62,1850,15,'#0e1220','#232640','#16192e')
 light(-570,-110,400,760,'#6535ed82');light(430,0,400,880,active?'#09ffd28f':'#0a647286')
 for(let x of [-980,960])box(x,-680,460,8,1280,2,mint)
 box(-1100,260,-310,2200,42,590,'#050813','#090d17',lin(0,620,0,880,'#213044','#060916'))
 for(let x of [-950,900])box(x,302,-240,46,600,430,'#080914')
 box(-1050,302,-303,2100,4,4,'#31ebd2')
 function screen(x,y,z,w,on,tv){
 let h=w*.5625
 box(x-12,y-12,z,w+24,h+24,30,'#05060a','#353d4c','#647185')
 const tile=(X,Y,W,H,f)=>face([[x+w*X,y+h*Y,z],[x+w*(X+W),y+h*Y,z],[x+w*(X+W),y+h*(Y+H),z],[x+w*X,y+h*(Y+H),z]],f)
 tile(0,0,1,1,lin(0,100,0,690,'#18232f','#040609'))
 if(on){
 tile(0,0,1,1,lin(430,150,980,590,'#352376','#1876a2','#041628'))
 light(x+w*.6,y+h*.45,z,w*.5,'#00ffe568')
 if(tv){let [X,Y]=pt(x+w/2,y+h*.5,z),k=zoom*.88
 local(X,Y,k,0,()=>{c.drawImage(logo,-79,-124,158,154);txt('CONSOLE MODE',0,83,52)})}
 else{
 for(let i=0;i<36;i++){let b=i/36;face(Array.from({length:25},(_,j)=>[x+w*j/24,y+h*(.5+.17*sin(j*.19+b*2+t*.25)+b*.34),z]),'#84fff869',1.8)}
 tile(0,.925,1,.075,'#050a19c0');for(let i=0;i<7;i++)tile(.33+i*.05,.94,.024,.044,i%2?mint:white)
 for(let i=0;i<4;i++)tile(.034,.06+.155*i,.047,.08,'#bbebffbc')
 }}
 let [X,Y]=pt(x+w*.5,y+h+6,z);if(tv)txt('S A M S U N G',X,Y,9,'#98a1ac','medium')
 }
 screen(-110,-358,150,970,active,true)
 for(let x of [-892,-502]){box(x+142,86,40,52,174,42,'#0a1020');box(x+44,248,-17,270,12,120,'#0b0d12');screen(x,0,0,357,!active,false)}
 box(682,-116,-124,180,375,318,'#080c14','#171737','#212e45')
 for(let i=0;i<3;i++){let [x,y]=pt(772,-47+116*i,-125)
 glow(x,y,90,'#0dcfd951');arc(x,y,49*zoom,0,tau,mint,4);for(let j=0;j<9;j++)arc(x,y,36*zoom,t*4+j*.698,t*4+j*.698+.49,'#268094',18);dot(x,y,17*zoom,'#080b12')}
 for(let j=0;j<5;j++)for(let i=0;i<16;i++)box(-760+i*24,243,-230+j*21,21,11,18,'#3debd4','#121630','#222e41')
 light(-531,221,-180,240,'#0fffc61a')
}

function pad(x,y,z,a,ps,press=0){
 local(x,y,z,a,()=>{
 glow(0,0,500,'#14ffc636')
 c.transform(1,.04*sin(t),-.04,.91+.08*cos(t),0,0)
 let shell=new Path2D('M-282 224 Q-356 225 -314 45 C-284 -150 -232 -189 -151 -181 Q0 -159 151 -181 C232 -189 284 -150 314 45 Q356 225 282 224 C228 225 204 90 140 86 Q0 54 -140 86 C-204 90 -228 225 -282 224Z')
 for(let i=22;i>=0;i-=2){c.save();c.translate(0,i);c.fillStyle=i?lin(-330,0,330,0,'#2bfbd6','#080e18','#405775','#0c1323','#845aff'):ps?lin(-140,-190,40,230,'#feffff','#aabfd6','#58658c'):lin(-180,-200,80,150,'#506676','#212736','#0c101c');c.fill(shell);c.restore()}
 c.lineWidth=2;c.strokeStyle='#b8fff6';c.stroke(shell)
 if(ps){rect(-135,-164,270,120,mint,36);rect(-132,-167,264,116,lin(0,-180,0,-36,'#efffff','#8d9dbc'),35);rect(-163,-14,326,110,'#101623',53)}
 function key(X,Y,R,l,col=white){
 dot(X,Y+6,R+3,'#070a12');dot(X,Y-2,R+1,'#627895');dot(X,Y,R,lin(X,Y-R,X,Y+R,'#293447','#050710'));txt(l,X,Y-1,R,col,'medium')}
 for(let i=0;i<4;i++){let b=i*PI/2;key(207+48*cos(b),-64+48*sin(b),21,ps?['○','×','□','△'][i]:'BAXY'[i],ps?white:['#ff5b69',mint,'#50bcff','#ffdb51'][i])}
 let X=ps?-205:-96,Y=ps?-64:38
 dot(X,Y,61,'#0000004a');for(let i=0;i<2;i++)local(X,Y,1,i*PI/2,()=>rect(-17,-50,34,100,'#101525',6))
 for(let [X,Y] of [[ps?-96:-205,ps?38:-64],[96,38]]){key(X,Y,57,'');key(X,Y-10,46,'');arc(X,Y-10,38,0,tau,'#414857',2)}
 let h=ps?-16:-114
 key(0,h+press*6,27-press*4,'',mint);arc(0,h+press*6,14,-1,4.14,mint,3);rect(-2,h-18+press*6,4,17,mint)
 if(press)glow(0,h,150,'#20ffd481')
 })
}
function race(time){
 let horizon=460,mid=960+140*sin(time*1.6)
 rect(0,0,1920,1080,lin(0,0,0,550,'#0b0925','#643699','#ff8675'))
 stars();glow(mid,359,440,'#ff8368df');dot(mid,360,144,lin(0,200,0,490,'#fff7b4','#ff487a'))
 for(let i=0;i<9;i++)rect(mid-148,350+i*14,296,2+i*.68,'#cf506e')
 for(let i=0;i<110;i++){
 let x=i*20-80-60*sin(time),h=35+rnd(i)*310*Math.min(1,Math.abs(x-mid)/640)
 rect(x,horizon-h,22+rnd(i+5)*50,h,'#251944')
 for(let j=0;j<h-10;j+=19)rect(x+5,horizon-h+j,4,8,i%4?'#4f3d87':'#ff829c')}
 rect(0,horizon,1920,640,lin(0,460,0,1060,'#824785','#202243','#070d1d'))
 function road(d,w){return [mid+(960-mid)*d+1050*d*w,460+620*d]}
 for(let side of [-1,1]){
 for(let i=0;i<55;i++){let k=rnd(i)*1.3;poly([road(0,0),road(1,k*side)],i%4?'#ff7eee12':'#94cdff22',1+i%6)}
 for(let i=25;i>=0;i--){
 let d=1.6/(1+i-(time*6%1)),b=1.6/(1.36+i-(time*6%1))
 for(let w of [.42,1.05])poly([road(d,w*side),road(b,w*side),road(b,(w+.024)*side),road(d,(w+.024)*side)],w>1?mint:white)
 if((i+Math.floor(time*6))%4===0){
 let [x,y]=road(d,1.14*side),[X,Y]=road(b,1.14*side)
 poly([[x,y],[x,y-930*d],[x-side*d*270,y-930*d]],'#17162c',22*d)
 poly([[x,y-887*d],[x,y-320*d]],mint,10*d);glow(x,y-570*d,200*d,'#20ffec66')
 poly([[x,y],[X,Y]],'#ff3c87',22*d)}
 }}
 local((s===7?1390:960)-165*sin(time*1.6),s===7?620:735+2*sin(72*time),.95+.12*sin(time*2),-.03*cos(time),()=>{
 c.scale(1,.23);glow(0,100,480,'#000000ee');c.scale(1,1/.23)
 for(let x of [-225,225])rect(x-50,-100,100,154,'#03050a',14)
 poly([[-282,8],[-300,-98],[-214,-138],[-155,-211],[155,-211],[214,-138],[300,-98],[282,8]],lin(0,-212,0,15,'#96ffff','#12768d','#35eee4','#101432','#040710'))
 poly([[-196,-140],[-146,-202],[146,-202],[196,-140]],lin(0,-210,0,-130,'#431f56','#0a0a23'))
 rect(-305,-144,610,13,'#0b1023')
 for(let k of [-1,1]){c.save();c.scale(k,1)
 poly([[120,-102],[288,-89],[267,-38],[60,-52]],'#0a0c1a')
 poly([[25,-72],[246,-73],[281,-86]],'#ff2863',14)
 poly([[25,-72],[246,-73],[281,-86]],'#fff0d4',4)
 glow(188,-77,134,'#ff135884');dot(150,0,20,'#607498');dot(150,0,14,'#110e23')
 poly([[139,10],[161,10],[184,75],[150,35]],mint);c.restore()}
 txt('A P E X',0,-24,18,white,'medium')
 })
}
function launch(){
 let names=['Steam','Playnite','Xbox','Custom app'],j=Math.min(3,Math.floor(u/1.35))
 for(let i=0;i<4;i++){
 let sel=i===j,col=['#228edf','#843be3','#178851','#2c536f'][i]
 local(408+i*368,439+90*(1-ease((u-i*.08)*3)),sel?1.06:1,0,()=>{
 if(sel){glow(0,0,362,'#31ffc742');rect(-172,-195,344,390,mint,35)}
 rect(-165,-188,330,376,lin(-150,-190,80,152,col,'#131822'),29)
 local(0,-40,.97,0,()=>{
 if(!i){dot(28,-26,40,white);dot(28,-26,30,'#134578');dot(28,-26,23,white);poly([[-81,14],[-27,37],[16,-15]],white,23);arc(-29,36,23,0,tau,white,6)}
 if(i===1){arc(0,-7,54,0,tau,white,11);poly([[-16,-35],[26,-7],[-16,22]],white);rect(-6,45,12,29,white)}
 if(i===2){dot(0,0,64,white);for(let k of [-1,1])poly([[-49*k,43],[-29*k,6],[9*k,-35],[39*k,-52]],'#155f41',15)}
 if(i===3){rect(-55,-6,110,12,white,6);rect(-6,-55,12,110,white,6)}
 })
 txt(names[i],0,97,42);if(sel)rect(-36,150,72,5,mint,2)
 })}
}
function menu(){
 rect(0,0,1920,1080,'#05051383')
 let win=u>3.4,v=35+Math.round(ease((u-1)/2)*8)*5
 local(617,410+160*(1-ease(u*3)),1,0,()=>{
 rect(-490,-316,980,632,'#0d1018f7',38)
 txt('Session menu',-424,-242,48,white,'heavy','left')
 txt('Playing for 00:42',427,-238,27,mint,'medium','right')
 for(let i=0;i<4;i++){
 let y=-125+110*i,focus=win?i===2:i===0
 rect(-438,y-46,876,92,focus?mint:'#222731',18)
 let ink=focus?dark:white
 txt(['Volume','Resolution','Windows','Back to the PC'][i],-399,y,34,ink,'medium','left')
 txt([v+'%','3840 × 2160',win?(u<5?'Steam':'Apex Drive'):'2 open','›'][i],398,y,32,ink,'medium','right')
 if(!i){rect(-94,y-4,350,8,'#0b122561',4);rect(-94,y-4,3.5*v,8,ink,4)}
 }
 })}

const cuts=[0,5,10,16,22,28,34,40,47,52,56,60]
const lines=['What if your PC…','…could become a console?','One button. Game on.','Sit back. Get comfortable.','Your games. One place.','4K  •  120 Hz  •  HDR  •  VRR','Play your way.','Complete control from your couch.','Performance at your fingertips.','Back to your desktop. Instantly.']
const notes={1:'Assign a controller shortcut in Settings',2:'TV wake requires a compatible Samsung TV and network setup',5:'Requires compatible hardware and display settings',6:'Battery reporting varies by controller and connection',7:'Session menu shown in borderless mode',8:'Illustrative data   /   FPS requires RTSS   /   GPU temperature depends on driver support',9:'Restoration time varies by setup'}
function frame(time){
 t=time;s=cuts.findIndex(x=>x>t)-1;u=t-cuts[s];let rem=cuts[s+1]-t;p=u/(u+rem)
 bg()
 if([0,2,9].includes(s))room(s===2?u>1.3:s===9&&u<.91,s===9?.95-p*.16:.78+p*.15,(s===2?.29:-.24)*(1-1.42*p))
 if(s===1){let press=u>3.5&&u<3.86;pad(960,580+120*p,2.09+p*1.16,-.18+.23*p,false,+press)
 if(u>3.5&&u<4.96)arc(990,352,(u-3.5)*790,0,tau,mint,4)}
 if(s===3||s===10){
 let end=s===10,y=end?243:351
 if(!end)for(let i=0;i<6;i++)arc(960,y,202+i*31+20*sin(t),t+i,t+i+3,mint,1.4)
 local(960,y,.2+.8*ease(u*2.7)+.035*sin(u*3),0,()=>{glow(0,0,410,'#30ffd576');c.drawImage(logo,-132,-128,264,256)})
 txt('CONSOLE MODE',960,end?473:645,end?136:96)
 if(end){txt('YOUR PC. YOUR CONSOLE.',960,610,64,mint);txt('Free & Open Source     /     Windows 10 & 11',960,773,40,white,'medium');txt('github.com/SENTII1337/consolemode',960,872,41,mint,'medium')}
 }
 if(s===4){txt('CONSOLE MODE',960,117,43,mint);launch();txt('Open selected launcher',960,724,32,white,'medium')}
 if(s===5||s===7||s===8){race(t);if(s===7)menu()
 if(s===8){rect(100,92,740,335,'#080d19ef',24)
 txt('Per-game profiles',146,156,43,white,'heavy','left');txt('Apex Drive',790,156,32,mint,'medium','right')
 for(let i=0;i<3;i++){let x=235+i*233;txt(['FPS','GPU temperature','FPS limit'][i],x,254,25,'#b9cbda','medium');txt([118+Math.floor(2.8*rnd(Math.floor(t*4))),64+Math.floor(u/3)+'°C',u<2?'Off':'120'][i],x,335,59,mint)}
 }}
 if(s===6)for(let i=0;i<2;i++){
 let x=526+i*868
 pad(x,360+18*sin(t*2+i),1.16,(i?1:-1)*.12*cos(u),!i)
 txt(i?'Xbox':'DualSense',x,676,48);rect(x-93,730,80,30,'#364059',5);rect(x-89,734,i?56:68,22,mint,3);txt(i?'80%':'95%',x+54,744,34,mint,'medium')}
 if(s!==10){
 rect(0,738,1920,342,lin(0,738,0,1060,'#03060a00','#03060af2','#03060a'))
 c.save();c.globalAlpha=ease(u*2.5)*ease(rem*3)
 let y=887+48*(1-ease(u*2.5))
 rect(897,y-87,126,6,mint,3);txt(lines[s],960,y,s===7?85:94)
 if(notes[s])txt(notes[s],960,y+95,31,'#c7e1eb','medium')
 c.restore()}
 let flash=exp(-u*9)
 if(s===2||s===9)flash+=exp(-Math.abs(u-(s===2?1.3:.91))*10)
 c.globalAlpha=sat(flash*.48);rect(0,0,1920,1080,mint);c.globalAlpha=1
 c.globalAlpha=1-ease(t*1.5)*ease((60-t)*1.8);rect(0,0,1920,1080,'black');c.globalAlpha=1
}
function thumb(){
 bg();room(true,.9,.13);rect(0,0,1920,1080,lin(0,0,1430,0,'#01040aff','#020514fa','#04081700'))
 pad(1445,730,1.19,-.23,false)
 c.drawImage(logo,110,142,155,150);txt('CONSOLE MODE',305,220,69,white,'heavy','left')
 txt('YOUR PC.',100,476,184,white,'heavy','left');txt('YOUR',100,681,184,mint,'heavy','left');txt('CONSOLE.',100,886,184,mint,'heavy','left')
 fs.writeFileSync('ConsoleMode-Thumbnail.png',canvas.toBuffer('image/png'))
}
async function main(){
 logo=await loadImage(path.join(__dirname,'logo.png'))
 if(!process.argv[2]){
 thumb()
 let sheet=createCanvas(1280,720),ctx=sheet.getContext('2d')
 ;[3,7,11,14,19,25,31,37,42,50,54,58].forEach((a,i)=>{frame(a);ctx.drawImage(canvas,i%4*320,Math.floor(i/4)*240+30,320,180)})
 fs.writeFileSync('preview.png',sheet.toBuffer('image/png'));return}
 let enc=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgba','-s','1920x1080','-r','60','-i','-','-vf','scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-preset','veryfast','-crf','16','silent.mp4'],{stdio:['pipe','inherit','inherit'],windowsHide:true})
 for(let i=0;i<3600;i++){
 frame(i/60)
 if(!enc.stdin.write(Buffer.from(canvas.data())))await require('events').once(enc.stdin,'drain')
 if(!(i%300))console.log(i,new Date(),Math.round(process.memoryUsage().rss/1e6))
 }
 enc.stdin.end()
}
main()

