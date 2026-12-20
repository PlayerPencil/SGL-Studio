'use strict';
(()=>{
 const root=document.getElementById('welcome');
 const mirror=()=>{const label=$('#wMcp');if(label)label.textContent=$('#mcpState span').textContent};
 new MutationObserver(mirror).observe(document.querySelector('#mcpState span'),{childList:true,subtree:true,characterData:true});
 const recentKey='SglStudio.recent.v1';
 const samples={Volt:'储能仪表',Helio:'澜光微网 · 触摸',ModernKit:'六控件对比',StudioFlow:'主题与页面调度',PowerLab:'储能测试台',WidgetGallery:'控件图鉴',BatteryMonitor:'电池监控',Counter:'计数器',Components:'组件复用',BatteryCard:'电池组件设计'};
 const chips={generic:['通用 MCU',1024,192,0],small:['128 / 32 KiB',128,32,0],medium:['512 / 128 KiB',512,128,0],'EA4313-S3-8048':['EA4313-S3-8048',16384,512,8192],custom:['自定义容量']};
 const presets=['128×64','128×128','160×80','240×240','240×320','320×240','480×272','480×480','800×480','1024×600','1280×720'];
 const options=(list,chosen)=>Object.entries(list).map(([k,t])=>'<option value="'+E(k)+'" '+(String(chosen)===k?'selected':'')+'>'+E(t)+'</option>').join('');
 const button=(action,icon,title,cls='')=>'<button type="button" class="'+cls+'" data-w="'+action+'">'+ic(icon)+title+'</button>';
 let config,mode,busy=false;
 function recent(){try{return JSON.parse(localStorage.getItem(recentKey)||'[]').filter(x=>typeof x.path==='string').slice(0,8)}catch{return []}}
 window.rememberProject=()=>{
   if(!S.path||config?.testing&&!config?.welcomeTest)return;
   try{
     const screen=S.model.querySelector('Display'),shot=document.querySelector('#left canvas')?.toDataURL('image/jpeg',.72);
     const item={name:S.doc.documentElement.getAttribute('name'),path:S.path,date:new Date().toLocaleDateString(),size:screen.getAttribute('width')+' × '+screen.getAttribute('height'),shot};
     localStorage.setItem(recentKey,JSON.stringify([item,...recent().filter(x=>x.path.toLowerCase()!==item.path.toLowerCase())].slice(0,8)));
   }catch{}
 };
 const close=()=>{root.hidden=true;root.replaceChildren();document.body.classList.remove('welcoming');refresh()};
 function home(){
   return '<div class="w-home"><h1>欢迎使用 SGL Studio</h1><div class="w-actions">'+
     button('new','add','新建工程','primary')+button('open','folder','打开工程')+button('samples','layout','示例工程')+'</div><h2>最近打开</h2>'+
     (recent().map((r,i)=>'<button type="button" class="w-item" data-w="recent'+i+'">'+
     (r.shot?.startsWith('data:image/jpeg;')?'<img alt="" src="'+E(r.shot)+'">':ic('pages'))+
     '<span><b>'+E(r.name)+'</b><small>'+E(r.path)+'</small></span><small>'+E(r.size)+'</small><small>'+E(r.date)+'</small></button>').join('')||
     '<div class="w-empty">'+ic('folder')+'<p>在这里快速返回打开过的工程</p></div>')+
     '<h2 id="wSamples">示例工程</h2><div class="w-samples">'+Object.entries(samples).map(([k,v],i)=>button('sample'+k,['gauge','pulse','layout','timer','bolt','grid','progress','hash','box'][i],v)).join('')+'</div></div>';
 }
 function editor(){
   const edit=mode==='edit',d=edit?S.doc.querySelector('Display'):null;
   const val=(key,f)=>d?.getAttribute(key)??f;
   const field=(title,name,value,min=0,max=1048576)=>'<label>'+title+'<input name="'+name+'" type="number" required min="'+min+'" max="'+max+'" value="'+E(val(name,value))+'"></label>';
   const pick=(title,name,list,v)=>'<label>'+title+'<select name="'+name+'">'+options(list,val(name,v))+'</select></label>';
   const size=val('width',800)+'×'+val('height',480);
   const variants=Object.fromEntries(presets.map(k=>[k,k.replace('×',' × ')]));
   return '<form id="wForm"><div class="w-fields">'+(!edit?'<h3>基本信息</h3><div class="w-grid"><label>工程名称<input name="title" value="MyProject" maxlength="100" required></label>'+
     pick('工程模板','template',{dark:'空白 · 深色',light:'空白 · 浅色',counter:'交互计数器'},'dark')+'</div>'+
     '<label>保存到<div class="row"><input required name="folder" value="'+E(config.folder)+'">'+button('folder','folder','浏览','secondary')+'</div></label>':'')+
     '<h3>屏幕配置</h3><div class="w-grid">'+pick('预设分辨率','preset',{...variants,custom:'自定义'},variants[size]?size:'custom')+
     pick('旋转角度','rotation',{0:'0°',90:'90°',180:'180°',270:'270°'},0)+field('逻辑宽度 · px','width',800,1,4096)+field('逻辑高度 · px','height',480,1,4096)+
     pick('颜色深度','colorDepth',{8:'RGB332',16:'RGB565',24:'RGB888',32:'ARGB8888'},16)+
     pick('显示接口','displayBus',{generic:'通用接口',spi:'SPI',i8080:'8080',rgb:'RGB'},'generic')+
     '</div><h3>单片机与预算 <small>单位 KiB</small></h3><div class="w-grid">'+
     pick('硬件预设','mcu',Object.fromEntries(Object.entries({...chips,...(d?.hasAttribute('mcu')&&!chips[val('mcu')]?{[val('mcu')]:[val('mcu')]}:{})}).map(([k,[v]])=>[k,v])),edit?'custom':'generic')+
     pick('性能策略','strategy',{auto:'自动推荐',compact:'极限省内存',balanced:'均衡模式',fast:'高性能'},'auto')+
     field('Flash','flashKiB',1024,1)+field('SRAM','ramKiB',192,1)+field('外部 Flash','externalFlashKiB',0)+field('外部 RAM','externalRamKiB',0)+
     field('业务预留 Flash','reserveFlashKiB',0)+field('业务预留 SRAM','reserveRamKiB',0)+'</div><h3>图形引擎</h3><div class="w-grid">'+
     pick('内核','engine',{studio:'Studio 增强内核',official:'官方 SGL'},edit?'official':'studio')+
     pick('生成模式','exportMode',{full:'完整源码包',engine:'仅内核与移植接口',ui:'仅生成 UI'},edit?'ui':'full')+'</div><p>提供通用移植接口，屏幕、触摸和时基由客户工程接入。</p></div>'+
     '<div class="w-preview"><div id="wArt"></div><div id="wBudget"></div>'+(edit?'<label class="row"><input type="checkbox" name="adopt">用推荐值替换当前堆和显示缓冲</label>':'')+
     '<button class="primary wide" id="wCreate">'+ic('check')+(edit?'应用设置':'创建工程')+'</button></div></form>';
 }
 function plan(f){
   const a=Object.fromEntries(new FormData(f)),w=+a.width,h=+a.height,depth=+a.colorDepth;
   const ram=+a.ramKiB,flash=+a.flashKiB;
   const free=Math.floor(Math.min(.8*ram,ram-a.reserveRamKiB)*1024);
   const strategy=a.strategy==='auto'?(ram<=64?'compact':'balanced'):a.strategy;
   const stride=w*depth/8;
   const [rows,target]=({compact:[4,8],balanced:[10,24],fast:[16,48]})[strategy];
   const buffers=strategy==='fast'&&free>=2*stride*rows+target*1024?2:1;
   const heap=Math.min(target*1024,Math.max(1024,Math.floor(free*.5/1024)*1024));
   const bufferLines=Math.max(1,Math.min(rows,h,Math.floor((free-heap)/(stride*buffers))));
   const bytes=bufferLines*stride*buffers;
   const useCurrent=mode==='edit'&&!a.adopt;
   const d=S.doc.querySelector('Display');
   const liveLines=+(d.getAttribute('bufferLines')||Math.min(10,h));
   const liveHeap=+(d.getAttribute('heap')||16384);
   const liveBuffer=liveLines*stride*+(d.getAttribute('buffers')||1);
   const usable=useCurrent?liveLines<=h&&free>=liveHeap+liveBuffer:free>=bytes+heap;
   const valid=f.checkValidity()&&flash>a.reserveFlashKiB&&usable;
   const fmt=n=>Number((n/1024).toFixed(2))+' KiB';
   const row=(t,v)=>'<div class="between"><span>'+t+'</span><b>'+E(v)+'</b></div>';
   const ratio=Math.min(260/(w||1),(innerHeight<=710?122:165)/(h||1));
   $('#wArt').innerHTML='<div style="width:'+w*ratio+'px;height:'+h*ratio+'px;background:'+(a.template==='light'?'#edf1fa':'#18273b')+'"></div><b>'+E(w+' × '+h+'  ·  '+a.rotation+'°')+'</b>';
   $('#wBudget').innerHTML='<h3>资源预算</h3>'+row('可用 Flash',fmt(Math.max(0,Math.min(.8*flash,flash-a.reserveFlashKiB))*1024))+row('可用 SRAM',fmt(Math.max(0,free)))+
     '<hr>'+row('建议堆大小',fmt(heap))+row('建议显示缓冲',bufferLines+' 行 × '+buffers+' 块')+row('缓冲预留',fmt(bytes))+row('全屏单帧',fmt(stride*h))+
     (useCurrent?row('现用堆与行缓冲合计',fmt(liveHeap+liveBuffer)):'')+
     '<p>至少保留 20% 容量。外部存储单列，不自动占用。推荐值不含控件、引擎和驱动，请在设计后复测。</p>'+
     (valid?'<b class="ok">堆与行缓冲在预算内</b>':'<b class="error">请检查输入、预留与缓冲设置</b>');
   $('#wCreate').disabled=!valid||busy;
   const display={};
   for(const k of ['width','height','colorDepth','rotation','displayBus','mcu','strategy','flashKiB','ramKiB','externalFlashKiB','externalRamKiB','reserveFlashKiB','reserveRamKiB','engine','exportMode'])display[k]=a[k];
   if(mode!=='edit'||a.adopt)Object.assign(display,{heap,bufferLines,buffers});
   return valid?{name:a.title,folder:a.folder,template:a.template,display}:null;
 }
 function change(e){
   const f=$('#wForm'),v=f.elements,k=e.target.name;
   if(k==='mcu'&&Object.hasOwn(chips,v.mcu.value)&&v.mcu.value!=='custom'){
     const [,flash,ram,ext]=chips[v.mcu.value];
     v.flashKiB.value=flash;v.ramKiB.value=ram;v.externalRamKiB.value=ext;
     if(v.mcu.value==='EA4313-S3-8048'){v.width.value=800;v.height.value=480;v.colorDepth.value=16;v.displayBus.value='rgb'}
   }
   if(['ramKiB','flashKiB','externalRamKiB'].includes(k))v.mcu.value='custom';
   if(k==='preset'&&v.preset.value!=='custom')[v.width.value,v.height.value]=v.preset.value.split('×');
   if(k!=='preset'){const s=v.width.value+'×'+v.height.value;v.preset.value=presets.includes(s)?s:'custom'}
   plan(f);
 }
 window.showWelcome=tab=>{
   mode=tab;
   document.body.classList.add('welcoming');root.hidden=false;
   root.innerHTML='<div class="w-top"><img src="mark.png" alt="">SGL Studio<span>'+({home:'工程首页',new:'新建工程',edit:'硬件与资源策略'}[tab])+'</span><div class="sp"></div>'+
    (tab==='home'?button('mcp','plug','<span id="wMcp">MCP</span>')+button('update','download','检查更新')+button('settings','gear','工程设置'):tab==='new'?button('home','pages','工程首页'):'')+button('close','x','返回编辑器')+'</div><div class="w-error" role="alert"></div><div class="w-scroll">'+(tab==='home'?home():editor())+'</div>';
   mirror();const f=$('#wForm');if(f)plan(f);
 };
 async function run(task){
   if(busy)return;busy=true;root.inert=true;
   try{await task()}catch(err){$('.w-error',root).textContent=err.message}
   finally{busy=false;root.inert=false;if($('#wForm'))plan($('#wForm'))}
 }
 root.addEventListener('input',change);
 root.addEventListener('submit',e=>{
   e.preventDefault();const data=plan(e.target);if(!data)return;
   run(async()=>{
     if(mode==='edit'){
       const d=S.doc.querySelector('Display');
       for(const [k,v] of Object.entries(data.display))d.setAttribute(k,v);
       if(data.display.colorDepth!=='16'){d.removeAttribute('swap');d.removeAttribute('transfer')}
       if(!await commit())throw Error('无法应用设置，请检查当前控件与色深是否兼容，缩小屏幕时请勾选替换缓冲。');
     }else if(!await project('createProject',data))return;
     close();
   })
 });
 root.addEventListener('click',e=>{
   const a=e.target.closest('[data-w]')?.dataset.w;if(!a)return;
   run(async()=>{
     if(a==='close')return close();
     if(a==='update')return host('checkUpdate');
     if(a==='mcp')return $('#mcpState').click();
     if(a==='settings'){close();return $('[data-a=settings]').click()}
     if(a==='home'||a==='new')return showWelcome(a);
     if(a==='samples')return $('#wSamples').scrollIntoView({behavior:'smooth'});
     if(a==='folder'){const r=await host('newFolder');if(r.folder)$('#wForm').elements.folder.value=r.folder;return}
     const ok=a==='open'?await project('open'):a.startsWith('sample')?await project('sample',{sample:a.slice(6)}):await project('openRecent',{path:recent()[+a.slice(6)].path});
     if(ok)close();
   })
 });
 document.addEventListener('keydown',e=>{
   if(root.hidden||$('dialog[open]'))return;
   e.stopImmediatePropagation();
   if(e.key==='Escape'&&!busy)close();
   if(e.ctrlKey&&e.key.toLowerCase()==='n'&&!busy){e.preventDefault();showWelcome('new')}
 },true);
 window.initWelcome=async()=>{
   config=await host('welcomeInfo');
   if(config.startup)showWelcome('home');else if(!config.testing&&!S.path.includes('\\samples\\'))rememberProject();
 };
})();
