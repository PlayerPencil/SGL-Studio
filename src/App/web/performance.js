'use strict';
(()=>{
 const panel=$('#perf');
 let report=null,overlay=false,busy=false,port=localStorage.getItem('perfPort')||'';
 function perfOverlay(){
   $('#perfAreas')?.remove();
   if(!overlay||!report?.snapshot?.areas?.length||report.page!==S.page||S.mode!=='design'||!$('#console').matches('.profiling:not(.fold)'))return;
   const d=S.model.querySelector('Display'),layer=document.createElement('canvas');
   layer.id='perfAreas';layer.width=+d.getAttribute('width');layer.height=+d.getAttribute('height');
   const c=layer.getContext('2d');c.fillStyle='#ffab2922';c.strokeStyle='#fa8b17';c.lineWidth=1;
   for(const [x,y,w,h] of report.snapshot.areas){
     c.fillRect(x,y,w,h);c.strokeRect(x+.5,y+.5,w-1,h-1);
   }
   $('#art').append(layer);
 }
 const num=(v,unit='',p=0)=>v==null?'—':v.toLocaleString('zh-CN',{maximumFractionDigits:p})+unit;
 const ms=v=>num(v==null?null:v/1000,' ms',3);
 const bytes=v=>v==null||v<1024?num(v,' B'):num(v/1024,' KiB',2);
 const row=(name,val)=>'<div><span>'+name+'</span><b>'+val+'</b></div>';
 const group=(name,rows)=>'<section><strong>'+name+'</strong>'+rows.join('')+'</section>';
 function perfPanel(){
   perfOverlay();
   if(!$('#console').classList.contains('profiling'))return;
   const r=report,b=r?.source==='board',s=r?.snapshot||r,a=r?.animation;
   const rate=count=>num(s.timeMs&&count!=null?count*1000/s.timeMs:null,'',2);
   const title=!r?'当前页面 · '+E(S.page):(b?'实板采样':(r.imported?'原生快照 · ':'原生仿真 · ')+E(r.page))+'　'+new Date(r.capturedAt).toLocaleTimeString()+'　'+(s.timeMs==null?'时间范围未知':(b?(s.estimatedTime?'约 ':''):'0 – ')+num(s.timeMs,' ms'));
   panel.innerHTML='<div class="perfTools"><strong>'+title+'</strong><span class="sp"></span>'+
      (s?.areas?.length?'<label><input type="checkbox" id="perfToggle" '+(overlay?'checked':'')+'>末帧脏区</label>':'')+
      (r&&!b?'<button id="perfSave" class="secondary" title="保存原生快照 JSON">保存快照</button>':'')+
      '<input id="perfPort" aria-label="实板串口" style="width:78px" placeholder="COM 口" value="'+E(port)+'"><button id="perfBoard" class="secondary" title="115200 8N1 · 仅读取 8 秒统计日志">采集实板</button>'+
      '<input type="file" id="perfFile"  accept=".txt,.log,.json" hidden><button id="perfImport" class="secondary" title="导入实板日志或原生快照 JSON">导入</button><button id="perfRun" class="primary">'+(busy?'采集中…':'采集当前页')+'</button></div>';
   if(r){
     const hot=[...(s.hotspots||[])].sort((x,y)=>y.us-x.us);
     const timings=b&&s.general?[row('平均绘制',ms(s.general.drawUs)),row('平均等待',ms(s.general.waitUs)),row('最长绘制',ms(s.general.maxUs))]:b?[row('滚动轮数',num(a?.rolls)),row('有效步数',num(a?.steps)),row('缺少步数',num(a?.missing)),row('最大帧间隔',ms(a?.gapUs)),row('平均绘制',ms(a?.drawUs)),row('平均等待',ms(a?.waitUs)),row('平均同步',ms(a?.mirrorUs)),row('最长工作',ms(a?.maxWorkUs))]:
       [row('累计 GUI',ms(s.cpuUs)),row('最长 GUI',ms(s.maxUs)),row('刷新块数',num(s.blocks)),row('末帧脏区',num(s.areas?.length))];
     panel.innerHTML+='<div class="perfGrid">'+group('画面更新',[
       row('扫描 Hz',rate(s.scans)),row(b?'提交 FPS':'虚拟提交 FPS',rate(s.frames)),row('动画 FPS',num(a?.fps,'',2)),
       row('提交帧数',num(s.frames)),row('刷新像素',num(s.pixels)),row('中断轮数',num(a?.interrupted))])+
       group(b?(s.general?'实板耗时':'滚动动画'):'仿真耗时',timings)+group('内存与资源',[
       row('当前堆',bytes(s.heap)),row('堆峰值',bytes(r.peak)),row('堆预留',bytes(r.heapBytes)),row('显示缓冲',bytes(r.bufferBytes)),row('静态 RAM 估算',bytes(r.staticBytes)),row('资源估算',bytes(r.assetBytes)),
       ...(b?[row('剩余 PSRAM',bytes(s.psramFree)),row('加载失败窗口',num(s.failedWindows))]:[])])+
       (b?group('板端计数 · 自启动累计',[row('PCNT 扫描',num(s.vsyncHz,' Hz',3)),row('DMA 完成 / 提交',num(s.dma?.done)+' / '+num(s.dma?.sent)),row('DMA 拒绝',num(s.dma?.reject)),row('累计等待',ms(s.dma?.stallUs)),row('按下至换帧 · 样本均值',ms(s.touch?.meanUs)),row('切页样本',num(s.touch?.samples))]):group('绘制热点 · 次数 / 耗时',hot.length?hot.map((h,i)=>'<button data-hot="'+i+'"><span>'+E(h.id)+'</span><b>'+num(h.calls)+' / '+ms(h.us)+'</b></button>'):['<p>无控件追踪数据</p>']))+'</div>';
     panel.querySelectorAll('[data-hot]').forEach(el=>el.onclick=async()=>{
       const key=hot[+el.dataset.hot].id;
       const page=$$('Screens > Screen',S.model).find(e=>e.getAttribute('id')===r.page);
       if(!page||!$$('[id]',page).some(e=>e.getAttribute('id')===key))return toast('该记录未对应当前页面的独立控件');
       if(!await openMode('design'))return;
       if(S.page!==r.page)await goPage(r.page);
       if(S.page===r.page)selectWidget(key);
     });
   }
   panel.insertAdjacentHTML('beforeend','<p>'+(r?(b&&s.general?'STUDIO 采样按实板上报的时间窗口统计。':b?'扫描、提交按每段约 3 秒估算。动画仅统计已记录的 ROLL 首末帧区间。日志无法判定中途取消的轮数。':'32 位原生采样含选页、强制重绘和 25 次 40 ms 虚拟步进。提交率按虚拟时间计算，耗时为电脑实测。')+'　— 表示缺少数据。':'在独立的原生进程中采样，不改变设计值。填写 COM 端口可采集 8 秒实板统计（115200 8N1），也支持导入原生快照或 EBike 日志。')+'</p>');
   if($('#perfToggle'))$('#perfToggle').onchange=e=>{overlay=e.target.checked;perfOverlay();};
   if($('#perfSave')){
     $('#perfSave').disabled=busy;
     $('#perfSave').onclick=async()=>{
       try{if((await host('performanceSave')).saved)toast('已保存原生快照');}catch(e){toast(e.message);}
     };
   }
   $('#perfBoard').onclick=()=>{
     port=$('#perfPort').value.trim().toUpperCase();
     if(!/^COM[1-9][0-9]{0,3}$/.test(port))return toast('请填写开发板端口，如 COM12');
     localStorage.setItem('perfPort',port);sample(undefined,port);
   };
   $('#perfBoard').disabled=$('#perfPort').disabled=$('#perfRun').disabled=$('#perfImport').disabled=busy;
   $('#perfRun').onclick=()=>sample();
   $('#perfImport').onclick=()=>$('#perfFile').click();
   $('#perfFile').onchange=async e=>{
     const f=e.target.files[0];if(!f)return;
     if(f.size>4194304)return toast('请选择 4 MiB 以内的文件');
     try{await sample(await f.text());}catch(err){toast(err.message);}
   };
 }
 async function sample(content,serialPort){
   if(busy)return;
   busy=true;perfPanel();
   const epoch=S.reportEpoch;
   try{
     const data=await (serialPort?host('performanceBoard',{port:serialPort}):content===undefined?host('performance',{page:S.page}):host('performanceImport',{content}));
     if(S.reportEpoch===epoch){report=data;overlay=false;}
     return data;
   }catch(e){toast(e.message);log('error',e.message);}
   finally{busy=false;perfPanel();}
 }
 window.showPerformance=data=>{report=data;overlay=false;perfPanel();};
 window.perfClear=clear=>{report=null;overlay=false;perfPanel();if(clear)host('performanceClear').catch(e=>toast(e.message));};
 Object.assign(window,{perfPanel,perfOverlay});
})();
