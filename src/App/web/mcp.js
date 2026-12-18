// Local automation status. The host owns the transport and activity history.
(() => {
 'use strict';
 let status={enabled:false,connected:false,config:'',log:[]},busy=false;
 function render(){
   const {enabled,connected,config,command,error,log}=status;
   const key=error?'error':!enabled?'off':connected?'connected':'listening';
   const names={off:'已关闭',listening:'等待连接',connected:'已连接',error:'异常'};
   const badge=$('#mcpState');
   badge.dataset.state=key;
   $('span',badge).textContent='MCP '+names[key];
   badge.title=error||'管理 MCP 自动化接口';
   if(!$('#mcpPanel'))return;
   $('#mcpSummary').textContent=key==='connected'?'MCP 已连接 · 近 60 秒有活动':key==='listening'?'本机接口已开启，等待连接':key==='error'?'本机接口异常':'本机接口已关闭';
   $('#mcpError').textContent=error||'';
   $('#mcpError').hidden=!error;
   const toggle=$('#toggleSDK');
   toggle.disabled=busy;
   toggle.className=enabled?'secondary':'primary';
   toggle.innerHTML=ic('plug')+(enabled?'关闭自动化':'开启本机自动化');
   const box=$('#mcpConfig');
   if(box.value!==(config||''))box.value=config||'';
   box.title=command||'';
   $('#copyConfig').disabled=!config;
   const pre=$('#mcpLog'),text=log?.length?log.join('\n'):'暂无活动记录';
   if(text!==pre.textContent){
     const bottom=pre.scrollHeight-pre.scrollTop<=pre.clientHeight+6;
     pre.textContent=text;
     if(bottom)pre.scrollTop=pre.scrollHeight;
   }
 }
 window.mcpStatus=next=>{status={...status,error:null,...next};render();};
 window.loadMcpStatus=async(enabled)=>{
   if(busy)return;
   busy=true;render();
   try{mcpStatus(await host('automation',enabled==null?{}:{enabled}));}
   catch(err){mcpStatus({error:err.message});}
   finally{busy=false;render();}
 };
 window.showMcp=modal=>{
   modal('MCP 自动化接口',
     '<div id="mcpPanel"><div class="note"><div class="between"><strong id="mcpSummary"></strong><button id="toggleSDK"></button></div>'+
     '<p>首次启动默认开启，手动关闭后会记住选择。开启后，同一用户下的本机程序可读写当前工程、生成代码和控制仿真。请仅连接可信客户端，使用时保持 SGL Studio 运行。</p></div>'+
     '<p id="mcpError" class="error" role="alert" hidden></p>'+
     '<div class="row"><h4>MCP 客户端配置</h4><span class="sp"></span><span id="mcpFeedback" role="status"></span><button class="secondary" id="copyConfig">'+ic('copy')+'复制配置</button></div>'+
     '<textarea id="mcpConfig" class="mono" readonly aria-label="MCP 客户端配置 JSON" spellcheck="false"></textarea>'+
     '<div class="between"><h4>活动记录</h4><button id="refreshMcp" class="link">'+ic('reload')+'刷新</button></div>'+
     '<pre class="simlog" id="mcpLog" role="log"></pre></div>');
   $('#toggleSDK').onclick=()=>loadMcpStatus(!status.enabled);
   $('#refreshMcp').onclick=()=>loadMcpStatus();
   $('#copyConfig').onclick=async()=>{
     const node=$('#mcpConfig'),feedback=$('#mcpFeedback');
     let ok=false;
     try{await navigator.clipboard.writeText(node.value);ok=true;}
     catch{node.select();try{ok=document.execCommand('copy');}catch{}}
     feedback.className=ok?'ok':'link';
     feedback.textContent=ok?'已复制':'按 Ctrl+C 复制';
     setTimeout(()=>feedback.textContent='',2600);
   };
   render();loadMcpStatus();
 };
})();
