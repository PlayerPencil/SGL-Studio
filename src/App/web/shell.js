'use strict';
(() => {
 const $ = (s, node=document) => node.querySelector(s);
 const $$ = (s, node=document) => [...node.querySelectorAll(s)];
 const E = s => String(s ?? '').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 const S = {doc:null, model:null, mode:'design', nav:'pages', tab:'props', page:'home', sel:null, tool:'select', snap:false,
   fit:true, zoom:1, reportEpoch:0, values:{}, history:{}, images:{}, codeInfo:null, path:'', dirty:false};
 const bridge=window.chrome?.webview, pending=new Map(), logs=[];
 let seq=0, original='', logTab='output', toastTimer, draftTimer, changed=false, syncing=false;
 const serialize=doc=>new XMLSerializer().serializeToString(doc);
 const parse=txt=>{
   const doc=new DOMParser().parseFromString(txt,'application/xml');
   const err=doc.querySelector('parsererror');
   if(err) throw Error(err.textContent.trim());
   return doc;
 };
 function host(action,data={}){
   return new Promise((resolve,reject)=>{
     if(!bridge)throw Error('请从 SGL Studio 客户端打开工作台');
     const id=++seq; pending.set(id,{resolve,reject,action});
     bridge.postMessage({...data,id,action});
   });
 }
 bridge?.addEventListener('message',e=>{
   const msg=typeof e.data==='string'?JSON.parse(e.data):e.data;
   const task=pending.get(msg.id);
   if(!task)return;
   pending.delete(msg.id);
   if(msg.ok===false)task.reject(Error(msg.error||'请求失败'));else task.resolve(msg.result||{});
 });
 function toast(text){
   const box=$('#toast');box.textContent=text;box.hidden=false;
   clearTimeout(toastTimer);toastTimer=setTimeout(()=>box.hidden=true,3300);
 }
 function log(kind,text){
   if(text===undefined){text=kind;kind='info';}
   logs.push([new Date().toTimeString().slice(0,8),kind,String(text)]);
   if(logs.length>300)logs.shift();
   updateLog();
 }
 function updateLog(){
   $('#errCount').textContent=logs.filter(r=>r[1]==='error').length;
   $$('#logtabs [data-a]').forEach(b=>b.classList.toggle('on',b.dataset.a===logTab));
   const rows=logs.filter(r=>logTab==='output'||r[1]===(logTab==='issues'?'error':'event'));
   $('#logs').innerHTML=rows.map(([time,k,t])=>'<div class="logrow"><time>'+time+'</time><b class="'+(k==='ok'||k==='error'?k:'link')+'">'+({info:'工程',ok:'通过',event:'事件',error:'错误'}[k]||E(k))+'</b><span>'+E(t)+'</span></div>').join('')||'<span class="muted">'+(logTab==='issues'?'未发现问题':'暂无记录')+'</span>';
   $('#logs').scrollTop=$('#logs').scrollHeight;
 }
 function fail(err){const msg=err?.message||String(err);log('error',msg);toast(msg);return false;}
 window.addEventListener('unhandledrejection',e=>fail(e.reason));
 function ingest(r,reset=false){
   if(!r.xml)return false;
   const doc=parse(r.xml),model=parse(r.expanded||r.xml);
   const pageNames=$$('Screens > Screen',model).map(p=>p.id);
   if(reset||original!==r.xml||S.path!==r.path||r.version!==S.version)window.perfClear?.();
   S.version=r.version;
   if(reset||original!==r.xml||S.path!==r.path){S.listScroll=null;S.reportEpoch++;S.heapReport=null;S.mapInfo=null;S.codeInfo=null;if(reset)S.statePreview=null;}
   S.doc=doc;S.model=model;original=r.xml;
   if(r.fontFiles)installFonts(r.fontFiles);
   for(const name of ['values','images','history','path','dirty','canUndo','canRedo'])if(name in r)S[name]=r[name];
   if(reset||!pageNames.includes(S.page)){S.page=r.screen||$('Screens',model)?.getAttribute('startup')||pageNames[0];S.sel=null;}
   S.folder=S.path.replace(/[^\\/]*$/,'');
   if(reset)Object.assign(S,{mode:'design',nav:'pages',tool:'select',tab:'props',fit:true});
   if(S.sel&&!$$('Screens > Screen',model).find(p=>p.id===S.page)?.querySelector('[id="'+CSS.escape(S.sel)+'"]'))S.sel=null;
   return true;
 }
 let saving=Promise.resolve(),saveCount=0;
 async function commit(){
   const doc=S.doc,xml=serialize(doc);
   const save=async()=>{
     try{
       const result=await host('apply',{xml});
       if(S.doc===doc&&serialize(doc)!==xml){original=result.xml||xml;return true;}
       ingest(result);refresh();return true;
     }catch(err){S.doc=parse(original);refresh();return fail(err);}
   };
   saveCount++;saving=saving.then(save,save).finally(()=>saveCount--);return saving;
 }
 function refresh(){
   if(!S.doc)return;
   const editor=['xml','code'].includes(S.mode);
   $('#tools').hidden=editor;$('#stage').hidden=editor;$('#editor').hidden=!editor;
   $('#stage').classList.toggle('sim',S.mode==='sim');
   $$('#modes button').forEach(b=>b.classList.toggle('on',b.dataset.a===(editor?'xml':S.mode)));
   $$('#rail button').forEach(b=>b.classList.toggle('active',b.dataset.a===S.nav));
   $$('#tools button').forEach(b=>b.classList.toggle('active',b.dataset.a===S.tool||b.dataset.a==='grid'&&S.snap));
   $('[data-a=undo]').disabled=!S.canUndo;$('[data-a=redo]').disabled=!S.canRedo;
   $('#model span').textContent='SGL  /  '+displayFormat();
   $('#projectName').textContent=S.doc.documentElement.getAttribute('name')||'未命名工程';
   $('#file').title=S.path||'本地工作区';status();
   $('#budgetBadge').textContent=$$('Screens > Screen',S.model).length+' 页  ·  '+$$('Variables > Variable',S.model).length+' 变量';
   if(!editor)window.renderStage?.();
   window.perfOverlay?.();
   if(S.nav==='theme')window.renderTheme?.();else if(S.nav==='library')window.renderLibrary?.();else if(['assets','vars'].includes(S.nav))window.renderCatalog?.();else window.renderLeft?.();
   window.renderRight?.();
 }
 function status(){ $('#saveState').textContent=changed||S.dirty?'未保存修改':S.path?'本地工作区':'新建工程'; }
 let applyingForm=null;
 function flushInspector(){
   if(applyingForm)return applyingForm;
   if(!window.inspectorPending?.())return Promise.resolve(true);
   applyingForm=Promise.resolve().then(()=>window.commitInspector()).finally(()=>{applyingForm=null;});
   return applyingForm;
 }
 async function prepareClose(){
   let allow=false;
   try{
     await saving;
     if(await flushInspector()){
       clearTimeout(draftTimer);
       if(S.mode==='xml'&&changed)await host('draft',{xml:cm.getValue()});
       allow=true;
     }
   }catch(err){fail(err);}
   try{await host('closeReady',{allow});}catch(err){fail(err);}
   return allow;
 }
 function setNav(nav){
   if(applyingForm||window.inspectorPending?.())return flushInspector().then(ok=>ok&&setNav(nav));
   if(nav===S.nav&&S.mode!=='design')return;
   if(['xml','code'].includes(S.mode))return openMode('design').then(ok=>{if(ok)setNav(nav);});
   if(['assets','vars','library','theme'].includes(nav)){if(S.mode!=='design')return openMode('design').then(ok=>{if(ok)setNav(nav);});S.sel=null;}
   S.statePreview=null;S.nav=nav;S.tab='props';refresh();
 }
 function selectWidget(id){
   if(applyingForm||window.inspectorPending?.())return flushInspector().then(ok=>ok&&selectWidget(id));
   if(['assets','vars','library','theme'].includes(S.nav))S.nav='pages';
   S.statePreview=null;S.sel=id||null;S.tab='props';refresh();}
 async function goPage(id){
   if(!await flushInspector())return false;
   if(S.mode==='sim')return sim('screen','',0,id);
   if(S.mode!=='design'&&!await openMode('design'))return;
   S.page=id;selectWidget(null);
 }
 let simQueue=Promise.resolve();
 let ticking=false,lastTick=0;
 setInterval(async()=>{
   const now=performance.now(),elapsed=Math.round(now-lastTick);
   if(S.mode!=='sim'||S.running===false||S.paused||S.startingNative||document.querySelector('dialog.native-preview[open]')||!S.doc?.querySelector('Timer,Animation')||document.hidden){lastTick=now;return;}
   if(ticking||elapsed<10)return;
   lastTick=now;ticking=true;
   try{if(!await sim('tick','',Math.min(500,elapsed)))S.paused=true;}finally{ticking=false;}
 },20);
 function sim(kind,name='',value=0,page=S.page,event=''){
   if(S.mode==='sim')S.mcpSimulation=false;
   const run=async()=>{
     try{
       if(kind==='tick')page=S.page;
       if(['click','input','event'].includes(kind)&&page!==S.page)return true;
       const r=await host('sim',{kind,name,value,page,event,partial:kind==='tick'});
       if(S.mode!=='sim')return true;
       const previous=S.page;S.running=r.running;S.pageStack=r.pageStack||[];
       if(r.expanded)S.model=parse(r.expanded);
       else if(r.patch){
          const current=$$('Screens > Screen',S.model).find(s=>s.id===r.screen);
          if(current)current.replaceWith(S.model.importNode(parse(r.patch).documentElement,true));
       }
       S.page=r.screen||page;S.values=r.values;S.history=r.history;S.sel=null;
       for(const fn of r.calls||[])log('event','调用 '+fn);
       if(kind==='reset'){S.textInputs={};S.moves={};S.listScroll=null;}
       if(kind==='tick'&&previous===S.page){
         paintSimTick(!!(r.patch||r.expanded));
         for(const el of $$('[data-live]'))if(el!==document.activeElement){
             const value=S.values[el.dataset.live];
             if(value!=null&&el.value!==String(value))el.value=value;
         }
         return true;
       }
       if(!['reset','tick'].includes(kind))log('event',({back:'返回',home:'启动页',event:WidgetEvents[event],click:'点击',screen:'切页',input:'写入',set:'设置'}[kind]||kind)+'  '+(name||page)+(['set','input'].includes(kind)?' = '+value:''));
       refresh();return true;
     }catch(err){return fail(err);}
   };
   simQueue=simQueue.then(run,run);return simQueue;
 }
 function xmlHints(cm){
   const cur=cm.getCursor(),line=cm.getLine(cur.line).slice(0,cur.ch),prefix=line.match(/[\w]*$/)[0];
   const list=/bind="\w*$/.test(line)?Object.keys(S.values):/<\w*$/.test(line)?
     ['Project','Display','Fonts','Font','Images','Screens','Screen','Variables','Variable',...Object.keys(Widgets),'Theme','Color','State','Styles','Style','Components','Component','Param','View','Timers','Timer','Animations','Animation','Start','Stop','Show','Hide','OnEnter','OnLeave','Push','Back','Home','Event','Set','Increment','Toggle','Navigate','Call']:
     ['id','x','y','width','height','min','max','value','text','format','bg','color','font','bpp','compression','charset','radius','src','basedOn','focusOrder','enabled','checked','warning','error','index','schedule','startup','cachePages','resident','layout','padding','gap','relativeTo','anchor','capacity','expr','visible','alpha','borderWidth','borderColor','align','clickable','movable','pixmap','series','seriesColors','imageIndex','images','interval','repeat','autoplay','duration','delay','path','screen','target','property','from','to','style','colorDepth','flashKiB','ramKiB','touchTolerance','touchTrigger','touchReleaseMs','swap','storage','buffers','heap','cache','bufferLines','filesystem',...new Set(Object.values(Widgets).flatMap(w=>w.fields))].map(k=>k+'=""').concat(Object.keys(S.values).map(k=>'bind="'+k+'"'),'mode="TwoWay"','mode="OneWay"');
   if(/variant="\w*$/.test(line))list.splice(0,list.length,'modern','classic');
   if(/resident="\w*$/.test(line))list.splice(0,list.length,'true','false');
   if(/<Event[^>]*type="\w*$/.test(line))list.splice(0,list.length,...Object.keys(WidgetEvents));
   return {list:[...new Set(list)].filter(v=>v.toLowerCase().startsWith(prefix.toLowerCase())),from:{line:cur.line,ch:cur.ch-prefix.length},to:cur};
 }
 const cm=CodeMirror.fromTextArea($('#code'),{mode:'xml',lineNumbers:true,styleActiveLine:true,tabSize:2,indentUnit:2,viewportMargin:8,
  extraKeys:{'Ctrl-Space':c=>{if(S.mode==='xml')c.showHint({hint:xmlHints,completeSingle:false});},'Ctrl-Enter':()=>applyXml(),'Ctrl-S':()=>project('save'),'Ctrl-F':'findPersistent'}});
 function sendDraft(){
   if(S.mode!=='xml')return;
   const xml=cm.getValue();
   changed=xml!==original.replace(/\r\n?/g,'\n');status();
   host('draft',changed?{xml}:{clear:true}).catch(fail);
 }
 cm.on('change',()=>{
   if(syncing||S.mode!=='xml')return;
   const first=!changed;if(first){S.reportEpoch++;S.heapReport=null;S.mapInfo=null;S.codeInfo=null;}changed=true;status();clearTimeout(draftTimer);if(first)sendDraft();else draftTimer=setTimeout(sendDraft,100);
 });
 cm.on('cursorActivity',()=>{if(['xml','code'].includes(S.mode)){const p=cm.getCursor();$('#xy').textContent='行 '+(p.line+1)+'    列 '+(p.ch+1);}});
 function setEditor(value,mode,readOnly){
   syncing=true;
   try{cm.setOption('readOnly',readOnly);cm.setOption('mode',mode);cm.setValue(value);cm.clearHistory();cm.scrollTo(0,0);}
   finally{syncing=false;}
   requestAnimationFrame(()=>cm.refresh());
 }
 function codeTabs(){
   $('#edTabs').innerHTML='<button data-a="xml" class="'+(S.mode==='xml'?'on':'')+'">工程 XML</button><button data-a="code" class="'+(S.mode==='code'?'on':'')+'">C 源码</button>'+
    (S.mode==='code'?'<span class="muted" id="fileLabel">'+E(S.file)+'</span>':'')+
    '<div class="sp"></div><button data-a="find">'+ic('search')+'查找</button><button data-a="wrap" class="'+(cm.getOption('lineWrapping')?'on':'')+'">自动换行</button><button data-a="smaller">A−</button><button data-a="larger">A+</button>'+
    (S.mode==='xml'?'<button data-a="apply">应用 XML</button>':'');
 }
 function showFile(path){
   const content=S.codeInfo?.files?.[path];if(content==null)return;
   S.file=path;codeTabs();setEditor(content,/\.[ch]$/i.test(path)?'text/x-csrc':null,true);
 }
 async function applyXml(){
   if(!changed)return true;
   clearTimeout(draftTimer);
   const xml=cm.getValue();
   try{
     const r=await host('apply',{xml});
     if(cm.getValue()!==xml){sendDraft();return false;}
     changed=false;ingest(r);refresh();log('ok','XML 已应用');return true;
   }catch(err){sendDraft();return fail(err);}
 }
 async function openMode(mode,exported=null){
   if(!await flushInspector())return false;
   await saving;
   if(mode===S.mode&&mode!=='code')return true;
   if(!await applyXml())return false;
   if(S.mode==='sim'){S.paused=true;await simQueue;const r=await host('sim',{kind:'reset'});S.model=parse(r.expanded);S.history=r.history;S.values=r.values;}
   if(mode==='code')S.codeInfo=exported||await host('code',{xml:original});
   S.mcpSimulation=false;S.statePreview=null;S.mode=mode;S.tab='props';S.sel=null;$('#xy').textContent='';
   if(['assets','vars','library','theme'].includes(S.nav))S.nav='pages';
   if(mode==='sim'){S.listScroll=null;S.tool='select';lastTick=performance.now();S.paused=false;return sim('reset');}
   refresh();
   if(mode==='xml'){codeTabs();setEditor(original,'xml',false);}
   if(mode==='code'){const files=S.codeInfo.files;showFile(Object.keys(files).find(n=>n==='ui.c')||Object.keys(files)[0]);}
   return true;
 }
 async function project(action,params={}){
   if(!await flushInspector())return false;
   await saving;
   if(!await applyXml())return false;
   if(action==='new')return showWelcome('new');
   if(action==='export'){
     const info=await host('export',{xml:original});if(info.cancelled)return false;
     if(info.project)ingest(info.project);S.codeInfo=info;const label=info.files['manifest.json']&&!info.files['ui.c']?'已生成内核与通用移植接口':info.files['manifest.json']?'已生成完整源码包':'已生成 UI 源码';log('ok',label+'    '+info.path);toast(label);
     if(S.mode==='code'){showFile(Object.keys(info.files).find(n=>n==='ui.c')||Object.keys(info.files)[0]);window.renderRight?.();}
     else await openMode('code',info);return true;
   }
   const r=await host(action,{xml:original,...params});if(r.cancelled)return false;
   if(ingest(r,['open','new','sample','createProject','openRecent'].includes(action))){
     if(S.mode==='xml')setEditor(original,'xml',false);
     if(S.mode==='code')S.mode='design';
     refresh();
   }
   if(['save','saveAs','open','createProject','openRecent'].includes(action))window.rememberProject?.();
   log('ok',({save:'已保存工程',saveAs:'工程已另存',open:'工程已打开',sample:'已载入示例',new:'新建工程',undo:'已撤销',redo:'已重做'}[action]||'工程已更新')+'    '+S.path);
   return true;
 }
 async function startNative(){
   if(!await flushInspector())return false;
   if(!await applyXml())return;
   await saving;
   $('#ready').textContent='正在启动原生仿真…';
   S.startingNative=true;
   try{await simQueue;const result=await host('native',{xml:original,page:S.page,live:S.mode==='sim'});if(!result.cancelled)await window.openNative(result);}
   finally{S.startingNative=false;lastTick=performance.now();$('#ready').textContent='就绪';}
 }
 function modal(title,body){
   $('#dialogtop h3').textContent=title;$('#content').innerHTML=body;$('#modal').showModal();
 }
 // A local draft, drag or simulation must never be replaced by an external edit.
 let draggingWidget=false;
 document.addEventListener('dragstart',()=>{draggingWidget=true;},true);
 for(const type of ['dragend','drop'])document.addEventListener(type,()=>{draggingWidget=false;},true);
 window.mcpContext=()=>({screen:S.page,widget:S.sel});
 window.mcpCanEdit=()=>{
   if(!S.doc||changed||syncing||saveCount||applyingForm||window.inspectorPending?.()||window.inspectorBusy?.())return false;
   if(draggingWidget||window.surfaceDragging?.()||ticking||S.mode==='sim'&&!S.mcpSimulation)return false;
   if($('dialog[open]:not(:has(#mcpPanel))')||document.activeElement?.matches('#right :is(input,textarea,select,[contenteditable=true]),#left [contenteditable=true]'))return false;
   return ![...pending.values()].some(task=>!['automation','ready'].includes(task.action));
 };
 window.mcpApply=(state,info={})=>{
   if(!state?.xml||!mcpCanEdit())return false;
   const playback=!!info.simulation,prev=S.page,followHost=playback||info.tool==='simulation_reset'||S.path!==state.path;
   if(!ingest(state,S.path!==state.path))return false;
   const pages=$$('Screens > Screen',S.model);
   const page=pages.find(p=>p.id===info.screen)||pages.find(p=>p.id===(followHost?state.screen:prev))||pages.find(p=>p.id===state.screen)||pages[0];
   const selected=info.widget===undefined&&prev===page.id?S.sel:info.widget;
   const sel=!playback&&selected&&$$('[id]',page).some(w=>w.id===selected)?selected:null;
   Object.assign(S,{page:page.id,sel,mode:playback?'sim':'design',mcpSimulation:playback,
     paused:playback,running:!!state.running,pageStack:state.pageStack||[],moves:{},textInputs:{},
     statePreview:null,nav:'pages',tab:'props',tool:'select'});
   lastTick=performance.now();
   $('#pop').hidden=true;$('#xy').textContent='';
   clearTimeout(draftTimer);
   if(cm.getOption('readOnly')||cm.getValue()!==original.replace(/\r\n?/g,'\n'))setEditor(original,'xml',false);
   refresh();log('event','MCP · '+(info.tool||'同步工程')+'   '+[S.page,S.sel].filter(Boolean).join(' / '));
   return true;
 };
 function help(){
   modal('SGL Studio 使用帮助','<h4>从 XML 到 C 源码</h4><p>选择页面，从控件库拖入控件。在右侧属性绑定数据。文本可用 %d、%u 和 %% 设置格式；滑块、开关、步进器等输入控件可用 TwoWay 回写变量。</p><p>「六控件对比」演示经典与现代两种外观。选中控件后可在属性中切换。通过「工程」设置页面缓存数量，在各页面属性中指定是否常驻。通过「工程」设置 MCU 容量和页面调度。打开「主题与页面调度」示例体验控件状态和返回历史。</p><p>从工程名称下拉菜单打开「储能测试台」查看表达式、数组、长按事件和多条曲线。「控件图鉴」演示全部控件。打开「复用」可管理动画、定时器、样式和组件。</p>'+
    '<p>切换到「仿真」验证事件和变量。点击「原生仿真」使用 SGL 运行导出的代码。点击「生成 C」，将 generated 中的源文件和资源按 INTEGRATION.md 集成到目标工程。</p>'+
    '<p>点击底栏的 MCP 状态可开启本机接口、复制客户端配置和查看活动记录。外部操作会同步到画布。修改 XML 和表单后请先应用，手动仿真结束后请退出仿真。</p>'+
    '<hr><div class="guide">'+[['新建 / 打开 / 保存','Ctrl + N / O / S'],['撤销 / 重做','Ctrl + Z / Y'],['复制 / 删除控件','Ctrl + D / Delete'],['选择 / 平移 / 适应画布','V / H / 0'],['代码补全 / 应用 XML','Ctrl + Space / Enter'],['搜索代码','Ctrl + F'],['交互仿真','F5']].map(([label,key])=>'<span>'+label+'</span><span class="hotkey">'+key+'</span>').join('')+'</div>');
 }
 function popup(x,y,items){
   const menu=$('#pop');menu.replaceChildren();
   for(const [text,icon,action,shortcut] of items){
     if(!text){menu.append(document.createElement('hr'));continue;}
     const b=document.createElement('button');b.innerHTML=ic(icon)+E(text)+(shortcut?'<span>'+E(shortcut)+'</span>':'');
     b.onclick=()=>{menu.hidden=true;Promise.resolve().then(action).catch(fail);};menu.append(b);
   }
   menu.hidden=false;menu.style.left=Math.max(0,Math.min(x,innerWidth-menu.offsetWidth-8))+'px';
   menu.style.top=Math.max(0,Math.min(y,innerHeight-menu.offsetHeight-8))+'px';
 }
 async function association(){
   const show=async enable=>{
     const info=await host('fileAssociation',enable===undefined?{}:{enable});
     const html='<div class="between"><div class="row"><img src="project.png" width="42" height="42" alt=""><b>SGL Studio 工程　.sglproj</b></div><button id="assocSwitch" class="'+(info.active?'secondary':'primary')+'">'+(info.active?'取消关联':'关联到此版本')+'</button></div>'+
       '<p>文件内容使用 XML。关联后，资源管理器可显示工程图标，并能双击打开。</p><p class="muted">仅设置当前用户的 .sglproj 文件。原有 .xml 文件默认程序不变。若 Windows 已指定其他应用，请在系统设置中调整默认应用。</p><p class="mono" style="overflow-wrap:anywhere">'+E(info.command)+'</p>';
     if(enable===undefined)modal('工程文件关联',html);else $('#content').innerHTML=html;
     $('#assocSwitch').onclick=()=>show(!info.active).catch(fail);
   };
   await show();
 }
 function fileMenu(){
   const pos=$('#file').getBoundingClientRect();
   popup(pos.left,pos.bottom+5,[['工程首页','pages',()=>showWelcome('home')],['新建工程','add',()=>project('new'),'Ctrl+N'],['打开工程','folder',()=>project('open'),'Ctrl+O'],['保存工程','save',()=>project('save'),'Ctrl+S'],['工程另存为…','copy',()=>project('saveAs')],['工程文件关联','pages',association],['检查更新','download',()=>host('checkUpdate')],['打开 AI 技能目录','books',()=>host('skillsFolder')],['打开生成目录','folder',()=>host('folder')],[],
      ...[['Helio','澜光微网 · 触摸','pulse'],['ModernKit','六控件对比','layout'],['StudioFlow','主题与页面调度','layout'],['PowerLab','储能测试台','pulse'],['WidgetGallery','控件图鉴','grid'],['Volt','储能仪表','gauge'],['BatteryMonitor','电池监控','progress'],['Counter','计数器','hash'],['Components','组件复用','box'],['BatteryCard','电池组件设计','box']].map(([sample,title,icon])=>['示例 · '+title,icon,()=>project('sample',{sample})])]);
 }
 function addPage(){
   if(S.mode!=='design')return openMode('design').then(ok=>ok&&addPage());
   const used=$$('Screens > Screen',S.model).map(p=>p.id);let i=1;while(used.includes('page'+i))i++;
   modal('添加页面','<form id="newPage"><label>页面名称<input name="title" value="新页面" required></label><label>程序标识<input name="id" value="page'+i+'" required pattern="[a-zA-Z][a-zA-Z0-9_]{0,62}"></label><div class="actions"><button type="button" data-a="close">取消</button><button class="primary">添加页面</button></div></form>');
   $('#newPage').onsubmit=async e=>{
     e.preventDefault();const data=new FormData(e.target),id=data.get('id');
     if(used.includes(id))return toast('页面标识已存在');
     const page=S.doc.createElement('Screen');page.setAttribute('id',id);page.setAttribute('title',data.get('title'));page.setAttribute('bg','#101a29');
     $('Screens',S.doc).append(page);if(await commit()){$('#modal').close();goPage(id);}
   };
 }
 document.addEventListener('contextmenu',e=>{
   const target=e.target.closest('[data-label],[data-sgllayer]');
   if(target&&S.mode==='design'){
     e.preventDefault();
     const key=target.dataset.label||target.dataset.sgllayer;
     popup(e.clientX,e.clientY,[['制作组件','box',()=>window.makePart([key])],['选择控件','layout',()=>selectWidget(key)]]);
     return;
   }
   const el=e.target.closest('[data-sglpage]');if(!el||S.mode!=='design')return;
   e.preventDefault();
   const i=Number(el.dataset.sglpage),page=$$('Screens > Screen',S.model)[i],id=page.id;
   popup(e.clientX,e.clientY,[
    ['页面事件','bolt',async()=>{await goPage(id);S.tab='events';renderRight();}],
    ['设为启动页','play',async()=>{$('Screens',S.doc).setAttribute('startup',id);await commit();}],
    ['复制页面','copy',async()=>{
       const pages=$$('Screens > Screen',S.model),raw=$$('Screens > Screen',S.doc)[i],copy=raw?.hasAttribute('src')?S.doc.importNode(page,true):raw.cloneNode(true);let n=1;
       while(pages.some(p=>p.id==='page'+n))n++;
       const next='page'+n;copy.setAttribute('id',next);copy.setAttribute('title',(page.getAttribute('title')||id)+' 副本');
       $('Screens',S.doc).append(copy);if(await commit())goPage(next);
    }],
    ['删除页面','clear',async()=>{
       const pages=$$('Screens > Screen',S.model);if(pages.length<=1)return toast('至少保留一个页面');
       if(!confirm('确认删除页面 '+id+'？'))return;
       const group=$('Screens',S.doc);$$('Screens > Screen',S.doc)[i].remove();
       if(group.getAttribute('startup')===id)group.setAttribute('startup',pages.find(p=>p.id!==id).id);await commit();
    }]]);
 });
 window.addEventListener('blur',()=>{if(changed){clearTimeout(draftTimer);sendDraft();}});
 const actions={
   file:fileMenu,open:()=>project('open'),mcp:()=>showMcp(modal),save:()=>project('save'),export:()=>project('export'),native:startNative,folder:()=>host('folder'),
   addPage,close:()=>$('#modal').close(),select:()=>{S.tool='select';refresh();},hand:()=>{S.tool='hand';refresh();},
   grid:()=>{S.snap=!S.snap;refresh();},out:()=>surfaceZoom(1/1.2),in:()=>surfaceZoom(1.2),fit:()=>surfaceFit(),
   scale:()=>{S.zoom=1;S.fit=false;renderStage();},
   undo:()=>project('undo'),redo:()=>project('redo'),help,apply:applyXml,
   find:()=>cm.execCommand('findPersistent'),wrap:()=>{cm.setOption('lineWrapping',!cm.getOption('lineWrapping'));codeTabs();},
   fold:()=>{const folded=$('#console').classList.toggle('fold');window.perfOverlay?.();$('[data-a=fold]').innerHTML=ic(folded?'up':'down');},
   clear:()=>{if(logTab==='performance'){window.perfClear(true);return;}logs.length=0;updateLog();}
 };
 for(const key of ['design','xml','sim','code'])actions[key]=()=>openMode(key);
 for(const key of ['pages','widgets','layers','assets','vars','library','theme'])actions[key]=()=>setNav(key);
 for(const key of ['model','settings','budget'])actions[key]=async()=>{if(await openMode('design')){S.tab='project';S.nav='pages';refresh();}};
 for(const key of ['output','issues','trace','performance'])actions[key]=()=>{logTab=key;$('#console').classList.toggle('profiling',key==='performance');window.perfPanel?.();if($('#console').classList.contains('fold'))actions.fold();updateLog();};
 for(const key of ['larger','smaller'])actions[key]=()=>{
   const el=cm.getWrapperElement();el.style.fontSize=Math.max(10,Math.min(28,parseFloat(getComputedStyle(el).fontSize)+(key==='larger'?1:-1)))+'px';cm.refresh();
 };
 document.addEventListener('click',e=>{
   const key=e.target.closest('[data-a]')?.dataset.a;
   if(!e.target.closest('#pop'))$('#pop').hidden=true;
   if(key&&Object.hasOwn(actions,key))Promise.resolve().then(async()=>{
     if((applyingForm||window.inspectorPending?.())&&!['close','clear','fold','output','issues','trace','help','mcp'].includes(key)&&!await flushInspector())return;
     return actions[key]();
   }).catch(fail);
 });
 document.addEventListener('keydown',e=>{
   if(e.key==='Escape')$('#pop').hidden=true;
   if(e.defaultPrevented||$('#welcome:not([hidden])')||$('dialog[open]'))return;
   const editing=e.target.closest('textarea,input,select,[contenteditable=true]'),k=e.key.toLowerCase();
   const fn=e.ctrlKey?({s:actions.save,o:()=>project('open'),n:()=>project('new'),...(!editing&&S.mode==='design'?{z:actions.undo,y:actions.redo,d:()=>surfaceDuplicate()}: {})})[k]:
     k==='f5'?actions.sim:!editing&&S.mode==='design'?({v:actions.select,h:actions.hand,'0':actions.fit,delete:()=>surfaceDelete()})[k]:null;
   if(typeof fn==='function'){e.preventDefault();Promise.resolve().then(fn).catch(fail);}
 });
 Object.assign(window,{$,$$,E,S,host,project,commit,refresh,selectWidget,goPage,setNav,prepareClose,log,toast,openMode,sim,showFile,startNative,applyXml,cm});
 window.addEventListener('DOMContentLoaded',async()=>{
   try{
     const data=await host('init');ingest(data,true);
     refresh();log('info','已打开  '+$('#projectName').textContent+'   ·   '+$$('Screens > Screen',S.model).length+' 个页面   ·   SGL '+displayFormat());
     log('ok','已载入 '+Object.keys(S.values).length+' 个变量、'+$$('[bind]',S.model).length+' 处数据绑定');
     await initWelcome();
     await host('ready');
     window.loadMcpStatus?.();
   }catch(err){fail(err);throw err;}
 });
})();

