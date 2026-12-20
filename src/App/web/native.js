// The native renderer receives pointer and key events and returns bitmap frames.
window.openNative = ({width, height, keys}) => {
  const modal = document.createElement('dialog');
  modal.className = 'native-preview';
  modal.innerHTML = '<div class="row"><img src="mark.png" width="24"><b>原生仿真</b><small></small><div class="sp"></div><button title="关闭仿真 (Esc)" autofocus>关闭</button></div><img class="native-frame" crossorigin="anonymous" draggable="false" alt="正在载入首帧"><div class="row"><small>●　SGL 实时输入</small><span class="sp"></span><small>Esc 退出</small></div>';
  const img = modal.querySelector('.native-frame'), status = modal.querySelectorAll('small')[1];
  modal.querySelector('small').textContent = width+' × '+height+'　'+displayFormat();
  modal.style.setProperty('--device-width',width+'px');
  modal.style.setProperty('--device-ratio',width/height);
  document.body.append(modal);
  modal.showModal();
  modal.querySelector('button').onclick = () => modal.close();
  modal.onclose = () => {modal.remove();host('stop')};
  const queue = [];
  if(keys){
    status.textContent='滚轮 / 方向键选择　回车确认　退格返回';
    const key=code=>{if(queue.length<24||code>=5)queue.push({kind:'key',code})};
    const codes={ArrowUp:1,ArrowDown:2,ArrowLeft:3,ArrowRight:4,Enter:5,' ':5,Backspace:7};
    let held=false;
    modal.onkeydown=e=>{
      const code=codes[e.key];if(!code||e.ctrlKey||e.altKey)return;
      e.preventDefault();e.stopPropagation();
      if(code===5){if(held||e.repeat)return;held=true}
      key(code);
    };
    const release=()=>{if(held){key(6);held=false}};
    modal.onkeyup=e=>{if(codes[e.key]===5){e.preventDefault();release()}};
    window.addEventListener('blur',release);
    modal.addEventListener('close',()=>window.removeEventListener('blur',release),{once:true});
    img.onwheel=e=>{e.preventDefault();if(e.deltaY)key(e.deltaY>0?4:3)};
    img.onauxclick=e=>{if(e.button===1){e.preventDefault();key(5);key(6)}};
  }
  function send(kind,e) {
    const r = img.getBoundingClientRect();
    const at = (coord,length,size) => Math.max(0,Math.min(size-1,Math.floor(coord*size/length)));
    if(kind==='move' && queue.at(-1)?.kind==='move') queue.pop();
    queue.push({kind,x:at(e.clientX-r.left,r.width,width),y:at(e.clientY-r.top,r.height,height)});
  }
  img.onpointerdown = e => {if(e.isTrusted)img.setPointerCapture(e.pointerId);send('down',e)};
  img.onpointermove = e => {if(img.hasPointerCapture(e.pointerId))send('move',e)};
  img.onpointerup = img.onpointercancel = e => send('up',e);
  async function tick(){
    if(!modal.open)return;
    try {
      const start=performance.now(), f=await host('frame',{stream:true,...queue.shift()});
      if(!modal.open)return;
      if(f.src){
        img.src=f.src;
        await img.decode();
      }
      setTimeout(tick,queue.length?0:Math.max(1,32-(performance.now()-start)));
    } catch(e){status.textContent=e.message;status.style.color='#c33232'}
  }
  tick();
};
