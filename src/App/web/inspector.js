/* Panel Studio's block / row / obj / pos inspector, backed by SGL XML. */
(() => {
'use strict';
const q = (root,selector)=>root.querySelector(selector);
const all = (root,selector)=>Array.from(root.querySelectorAll(selector));
const attr = (o,k,f='')=>o?.getAttribute(k)??String(f);
const id = o=>attr(o,'id');
const label = o=>attr(o,'name',id(o));
const flag = o=>attr(o,'type')==='bool';
const set = (o,k,v)=>v===''?o.removeAttribute(k):o.setAttribute(k,String(v));
const names={Screen:'页面',Label:'文本',Button:'按钮',Image:'图片',Progress:'进度条',Switch:'开关',Slider:'滑块',Arc:'圆弧',Line:'线条',Chart:'曲线图',Rect:'矩形',Font:'字体',Variable:'变量'};
const icons={Screen:'pages',Label:'text',Button:'button',Image:'photo',Progress:'slider',Switch:'switch',Slider:'slider',Arc:'pulse',Line:'align',Chart:'pulse',Rect:'grid',Font:'text',Variable:'code'};
for(const [k,m] of Object.entries(Widgets)){names[k]=m.title;icons[k]=m.icon;}
const yesNo={true:'是',false:'否'};
const taskNames={Timer:'定时器',Animation:'动画',Style:'样式',Component:'组件'};
Object.assign(names,taskNames);Object.assign(icons,{Timer:'timer',Animation:'play',Style:'grid',Component:'box'});
const actionNames={Navigate:'切换页面',Set:'设置变量',Increment:'增减数值',Toggle:'切换开关',Call:'调用 C 函数',Start:'启动任务',Stop:'停止任务',Show:'显示控件',Hide:'隐藏控件',Push:'进入并记住当前页',Back:'返回上一页',Home:'返回启动页'};
const pageList=()=>all(S.model,'Screens > Screen');
const page=()=>pageList().find(e=>id(e)===S.page)??pageList()[0];
const original=()=>all(S.doc,'Screens > Screen')[pageList().indexOf(page())];
const variables=()=>all(S.doc,'Variables > Variable');
const entries=()=>S.nav==='vars'?variables():all(S.doc,'Fonts > Font, Images > Image');
const catalog=()=>['assets','vars'].includes(S.nav);
const lookup=(root,key)=>all(root,'[id]').find(e=>id(e)===key);
const vars=()=>Object.fromEntries(variables().map(v=>[label(v),v]));
const safe=s=>E(String(s??''));
const block=(title,body)=>'<div class="block">'+(title?'<h4>'+safe(title)+'</h4>':'')+body+'</div>';
const row=(...items)=>'<div class="row">'+items.join('')+'</div>';
const kv=(name,value)=>'<div class="kv"><span>'+safe(name)+'</span><b>'+safe(value)+'</b></div>';
const note=text=>'<p class="muted">'+safe(text)+'</p>';
const intro=(kind,title,detail)=>'<div class="obj"><i>'+ic(icons[kind]||'gear')+'</i><div><b>'+safe(title)+'</b><small>'+safe(detail)+'</small></div></div>';
const options=(list,current)=>{
    if(Object.hasOwn(list,'true')&&['0','1'].includes(String(current)))current=String(current)==='1'?'true':'false';
    return Object.entries(list).map(([k,v])=>'<option value="'+safe(k)+'" '+(k===String(current)?'selected':'')+'>'+safe(v)+'</option>').join('');
};
const byName=list=>Object.fromEntries(list.map(v=>[v,v]));
const memory=n=>(n/1024).toFixed(2)+' KiB';
const remembered={assets:'',vars:''},filters={assets:'',vars:''};
let remount=false,context='',busy=false,pending=null,applying=null;
window.inspectorPending=()=>!!pending||!!applying;
window.inspectorBusy=()=>busy;
function indicate(){
    const hint=q(document,'#right .ins-pending');
    if(hint)hint.hidden=!pending;
    const status=document.getElementById('saveState');
    if(status)status.textContent=pending?'属性待应用':S.dirty?'未保存修改':S.path?'本地工作区':'新建工程';
}
function resetDraft(){
    pending=null;renderRight();indicate();
}
window.commitInspector=function(){
    if(applying)return applying;
    if(!pending)return Promise.resolve(true);
    const {key,kind,keyAttr,nav,values}=pending;
    async function submit(){
        const next=values[keyAttr].trim();
        if(!next){toast('请填写名称');return false;}
        const item=all(S.doc,kind+'s > '+kind).find(e=>label(e)===key);
        if(!item){toast('找不到当前编辑项，请按 Esc 重置');return false;}
        for(const [k,value] of Object.entries(values)){
            const defaults={storage:'internal',capacity:'128',weight:'normal',bpp:'4',format:'auto',compression:kind==='Image'?'none':'auto'};
            if(!item.hasAttribute(k)&&defaults[k]===value)continue;
            if(attr(item,k)===value)continue;
            set(item,k,k==='charset'||k==='value'&&values.type==='string'?value:value.trim());
        }
        if(isTextType(values.type)||values.type==='bool'&&item.hasAttribute('max')&&attr(item,'max')!=='1'){item.removeAttribute('min');item.removeAttribute('max');}
        if(values.type!=='string')item.removeAttribute('capacity');
        if(next!==key)for(const [e,k] of refs(S.doc,kind,key)){
            const value=attr(e,k);
            if(value===key)set(e,k,next);
            else if(['images','series'].includes(k))set(e,k,value.split(',').map(t=>t===key?next:t).join(','));
            else set(e,k,value.replace(/\b[a-zA-Z_]\w*\b/g,t=>t===key?next:t));
        }
        remembered[nav]=next;
        if(!await commit()){
            remembered[nav]=key;renderCatalog();renderRight();indicate();return false;
        }
        pending=null;
        if(nav===S.nav){renderCatalog();renderRight();}
        indicate();return true;
    }
    applying=submit().finally(()=>{applying=null;});
    return applying;
};
function ui(root){
    const handlers=[];
    function bind(fn){const index=handlers.push(fn)-1;return ' data-ins="'+index+'"';}
    function button(text,fn,icon='',cl='secondary wide',title='',disabled=false){
        return '<button type="button" class="'+cl+'"'+bind(fn)+' title="'+safe(title||text)+'"'+(disabled?' disabled':'')+'>'+(icon?ic(icon):'')+safe(text)+'</button>';
    }
    function input(value,fn,type='text',extra=''){
        return '<input type="'+type+'" value="'+safe(value)+'"'+bind(fn)+' '+extra+'>';
    }
    const field=(name,value,fn,type='text',extra='')=>'<label>'+safe(name)+input(value,fn,type,extra)+'</label>';
    const choice=(name,current,list,fn,extra='')=>'<label>'+safe(name)+'<select'+bind(fn)+' '+extra+'>'+options(list,current)+'</select></label>';
    const color=(name,value,fn,extra='',fallback='')=>'<label>'+safe(name)+'<div class="colorval">'+input(resolveColor(value||fallback),fn,'color')+input(value,fn,'text','spellcheck="false" list="themeValues" '+extra)+'</div></label>';
    function mount(html){
        remount=true;try{root.innerHTML=html;}finally{remount=false;}
        for(const node of all(root,'[data-ins]')){
            const fn=handlers[node.dataset.ins];
            async function run(e){
                if(busy || !node.isConnected)return;
                try{
                    busy=true;
                    if(node.tagName==='BUTTON' && inspectorPending() && !node.matches('.ins-reset,.ins-apply,.ins-browse,.ins-delete') && !await commitInspector())return;
                    await fn(node.value,e);
                }
                catch(error){toast(error.message||String(error));}
                finally{busy=false;}
            }
            if(node.tagName==='BUTTON')node.onclick=run;
            else{
                node.onchange=run;
                node.onkeydown=e=>{
                    if(node.hasAttribute('data-draft') && (e.key==='Escape'||e.key==='Enter')){
                        e.preventDefault();e.stopPropagation();
                        if(e.key==='Escape')resetDraft();else commitInspector();
                        return;
                    }
                    if(e.key==='Enter'){e.preventDefault();node.blur();}
                    if(e.key==='Escape'){node.value=node.defaultValue??node.value;node.blur();}
                };
                if(node.type==='color')node.oninput=()=>node.nextElementSibling.value=node.value.toUpperCase();
            }
        }
    }
    return {button,input,field,choice,color,mount};
}
function mutate(el,key,value){
    if(key==='id' && el.tagName==='Screen'){
        for(const target of all(S.doc,'Navigate[target], Push[target], Screens[startup]')){
            const k=target.tagName==='Screens'?'startup':'target';
            if(attr(target,k)===id(el))set(target,k,value);
        }
        S.page=value;
        for(const t of all(S.doc,'Timer,Animation')){
            if(attr(t,'screen')===id(el))set(t,'screen',value);
            if(t.hasAttribute('screens'))set(t,'screens',attr(t,'screens').split(',').map(s=>s.trim()===id(el)?value:s.trim()).join(','));
        }
    }else if(key==='id'){
        for(const e of all(original(),'Show,Hide,Keyboard,NumberKeyboard,[relativeTo]')){
            for(const k of ['target','relativeTo'])if(attr(e,k)===id(el))set(e,k,value);
        }
        for(const e of all(S.doc,'Animation'))if(attr(e,'screen',attr(q(S.doc,'Screens'),'startup'))===S.page&&attr(e,'target')===id(el))set(e,'target',value);
        S.sel=value;
    }
    set(el,key,value);
    if(key==='bind'){
        if(!value)el.removeAttribute('mode');
        else el.removeAttribute('expr');
    }
    if(key==='expr'&&value){el.removeAttribute('bind');el.removeAttribute('mode');}
    if(key==='images'&&!value)el.removeAttribute('imageIndex');
    if(key==='relativeTo'&&!value)el.removeAttribute('anchor');
    return commit();
}
function create(tag,attrs={}){
    const node=S.doc.createElement(tag);
    for(const [k,v] of Object.entries(attrs))set(node,k,v);
    return node;
}
function pickEntry(key){
    remembered[S.nav]=key;S.tab='props';S.sel=null;renderCatalog();renderRight();
}
async function addEntry(kind){
    const groupName=kind+'s';
    let group=q(S.doc,groupName);
    let n=1,key;
    do {key=(kind==='Variable'?'var':kind.toLowerCase())+n++;}while(entries().some(e=>label(e)===key));
    let node;
    if(kind==='Variable')node=create(kind,{name:key,type:'int32',value:0});
    else{
        const result=await host('import',{kind});if(!result?.src)return;
        node=create(kind,{id:key,src:result.src,...(kind==='Font'?{size:24,bpp:4,compression:'auto'}:{})});
    }
    if(!group){group=create(groupName);S.doc.documentElement.append(group);}
    group.append(node);
    remembered[S.nav]=key;filters[S.nav]='';S.tab='props';S.sel=null;
    if(await commit())q(document,'#left .ins-selected')?.scrollIntoView({block:'nearest'});
}
function sample(item,big=false){
    const key=label(item);
    const image=S.images?.[key];
    let body=item.tagName==='Font'?(big?'Aa  0123':'Aa'):ic('photo');
    if(item.tagName==='Image' && typeof image==='string' && /^data:image\//.test(image))body='<img src="'+safe(image)+'" alt="">';
    return '<i class="ins-sample'+(big?' ins-large':'')+(attr(item,'weight')==='bold'?' ins-bold':'')+'">'+body+'</i>';
}
window.renderCatalog=function(){
    if(!catalog())return;
    const el=document.getElementById('left'),prev=q(el,'.scroll')?.scrollTop||0;
    const {button,mount}=ui(el),items=entries(),isVar=S.nav==='vars';
    if(!items.some(x=>label(x)===remembered[S.nav]))remembered[S.nav]=label(items[0]);
    const header='<div class="heading"><b>'+(isVar?'工程变量':'项目资源')+'</b><span>'+items.length+'</span></div>';
    const search='<div class="ins-search"><input type="search" placeholder="'+(isVar?'搜索变量或类型':'搜索资源名称')+'" value="'+safe(filters[S.nav])+'"></div>';
    let list='';
    for(const kind of isVar?['Variable']:['Font','Image']){
        const group=items.filter(item=>item.tagName===kind);
        if(!isVar)list+='<div class="between ins-group"><b>'+names[kind]+' · '+group.length+'</b>'+button('',()=>addEntry(kind),'plus','icon','导入'+names[kind])+'</div>';
        for(const item of group){
            const key=label(item),active=remembered[S.nav]===key;
            const desc=isVar?attr(item,'type'):kind==='Font'?attr(item,'size')+' px  ·  '+attr(item,'bpp',4)+' bpp':attr(item,'src').split(/[\\/]/).pop();
            const body=(isVar?'':sample(item))+'<span><b>'+safe(key)+'</b><small>'+safe(desc)+'</small></span>'+(isVar?'<code>'+safe(attr(item,'value',0))+'</code>':'');
            list+=button('',()=>pickEntry(key),'','ins-item'+(active?' ins-selected':''),key).replace('</button>',body+'</button>');
        }
    }
    const bottom=isVar?button('添加变量',()=>addEntry('Variable'),'plus','wide'):row(button('图片',()=>addEntry('Image'),'photo','wide'),button('字体',()=>addEntry('Font'),'text','wide'));
    mount(header+search+'<div class="scroll ins-list">'+list+'<p class="muted ins-empty"></p></div><div class="bottom">'+bottom+'</div>');
    const searchBox=q(el,'input');
    function filter(){
        const text=filters[S.nav]=searchBox.value;
        let count=0;
        for(const node of all(el,'.ins-item')){
            node.hidden=!node.textContent.toLowerCase().includes(text.trim().toLowerCase());
            if(!node.hidden)count++;
        }
        q(el,'.ins-empty').textContent=count?'':text?'没有匹配项':'尚未添加'+(isVar?'变量':'资源');
    }
    searchBox.oninput=filter;filter();q(el,'.scroll').scrollTop=prev;
};
function refs(doc,kind,key){
    const pairs=kind==='Variable'?[['[bind]','bind'],['[variable]','variable'],['Set[from]','from']]:kind==='Font'?[['[font]','font']]:[[':is(Screen,View) [src]','src'],['[pixmap]','pixmap']];
    const result=pairs.flatMap(([selector,k])=>all(doc,selector).filter(e=>attr(e,k)===key).map(e=>[e,k]));
    if(kind==='Variable')for(const o of all(doc,'Screen *, View *, Style, Timer *, Animation *')){
        for(const a of o.attributes)if(['x','y','alpha','visible','expr','imageIndex','color','bg','enabled','checked','warning','error','index','value'].includes(a.name)&&a.value.startsWith('{')&&a.value.match(/\b[a-zA-Z_]\w*\b/g)?.includes(key))result.push([o,a.name]);
    }
    if(kind!=='Font'){
        const field=kind==='Variable'?'series':'images';
        for(const o of all(doc,'['+field+']'))if(attr(o,field).split(',').includes(key))result.push([o,field]);
    }
    return result;
}
const isTextType=type=>['array','string'].includes(type);
function catalogPanel(u){
    const {button,field,choice}=u;
    const item=entries().find(e=>label(e)===remembered[S.nav]);
    if(!item)return block('',note('请从左侧列表选择或添加一项。'));
    const kind=item.tagName,isVar=kind==='Variable',key=label(item),keyAttr=isVar?'name':'id';
    const draft=item.cloneNode(true);
    const f=(title,k,type='text',v='')=>field(title,attr(item,k,v),x=>set(draft,k,x),type,'data-draft="'+k+'"');
    const pick=(title,k,list,v)=>choice(title,attr(item,k,v),list,x=>set(draft,k,x),'data-draft="'+k+'"');
    let html=block('',intro(kind,key,names[kind]+' · '+attr(item,'type',kind))+(isVar?'':sample(item,true))+f(isVar?'变量名称':'资源名称',keyAttr)+'<p class="ins-pending" hidden>待应用 · Enter 应用，Esc 重置</p>');
    if(isVar){
        html+=block('数据设置',pick('数据类型','type',byName(['int32','uint8','uint16','bool','string','array']),'int32')+f('初始值','value','text','0')+
            '<div class="number-range">'+row(f('最小值','min','number'),f('最大值','max','number'))+'</div><div class="string-size">'+f('容量（含结束符，字节）','capacity','number',128)+'</div><p class="muted" id="type-hint"></p>');
    }else{
        html+=block('资源文件',f('资源路径','src')+'<hr>'+button('替换文件',async()=>{
            const result=await host('import',{kind});if(!result?.src)return;
            const path=q(document,'#right [data-draft="src"]');path.value=result.src;path.dispatchEvent(new Event('input',{bubbles:true}));
        },'photo','wide secondary ins-browse'));
        if(kind==='Font'){
            let size=f('字号（像素）','size','number',24);
            if(attr(item,'src').startsWith('system:'))size=row(size,pick('字重','weight',{normal:'常规',bold:'粗体'},'normal'));
            html+=block('字库设置',size+pick('灰度','bpp',{'1':'1 bpp · 黑白','2':'2 bpp · 4 级灰度','4':'4 bpp · 16 级灰度'},'4')+
                pick('压缩方式','compression',{auto:'自动择小',none:'不压缩',rle:'RLE 压缩'},'auto')+f('补充字符','charset')+pick('存储位置','storage',{internal:'内置资源',external:'外部加载'},'internal')+note('自动提取 XML 用字。自动择小仅在点阵变小时启用 RLE。1 bpp 不压缩。'));
        }else{
            html+=block('图片编码',pick('像素格式','format',byName(['auto','RGB332','ARGB2222','RGB565','ARGB4444','RGB888','ARGB8888','ARGB8565','A4']),'auto')+
                pick('压缩方式','compression',{none:'不压缩',auto:'自动择小',rle:'RLE',qoi:'QOI',rowRle:'逐行 RLE',rowQoi:'逐行 QOI',delta:'相同行复用'},'none')+
                pick('存储位置','storage',{internal:'内置资源',external:'外部加载'},'internal')+
                note('A4 适合单色透明图，取最不透明像素的颜色。逐行压缩与相同行复用需指定 RGB565，复用时以同尺寸、同存储位置的首张复用图为基准。外部资源需实现加载函数。'));
        }
    }
    html+=block('',row(button('应用修改',commitInspector,'check','primary wide ins-apply'),button('重置',resetDraft,'','secondary ins-reset')));
    const used=[...new Set(refs(S.model,kind,key).map(([e])=>e.closest('[id]')).filter(w=>w?.closest('Screen')))];
    html+=block('引用控件   '+used.length,used.map(w=>{
        const screen=w.closest('Screen');
        return button(attr(screen,'title',id(screen))+' / '+id(w),()=>{S.page=id(screen);S.sel=id(w);S.tab='props';setNav('layers');selectWidget(id(w));},'stack','layer');
    }).join('')||note('尚未被控件引用。'));
    html+=block('',button(isVar?'删除变量':'移除资源',()=>{pending=null;item.remove();return commit();},'clear','wide secondary error ins-delete',used.length?'请先解除控件引用':'不删除原文件',!!used.length));
    return html;
}
let themeKey='',editingState='Pressed';
const channels={bg:'背景色',color:'前景色',knobColor:'滑块颜色',borderColor:'边框颜色'};
const palette=()=>all(S.doc,'Theme > Color');
function resolveColor(value){
    const seen=new Set();
    while(value?.startsWith('$')&&!seen.has(value)){
        seen.add(value);value=attr(palette().find(t=>'$'+label(t)===value),'value');
    }
    return /^#[0-9a-f]{6}$/i.test(value)?value:'#A0ABC0';
}
function statePanel(u,item,kind,instance=false){
    const props=SglChannels[kind]||Object.keys(channels),name=editingState;
    const expanded=instance?lookup(page(),id(item)):null;
    const itemState=all(item,':scope > State').find(o=>attr(o,'name')===name);
    const keys=Object.fromEntries(Object.entries(SglStates).map(([k,title])=>{
        const present=q(item,':scope > State[name="'+k+'"]')||props.some(prop=>item.hasAttribute(stateField(k,prop)));
        const inherited=props.some(prop=>expanded?.hasAttribute(stateField(k,prop)));
        return [k,title+' · '+k+(present?'  ✓':inherited?'  ·  继承':'')];
    }));
    let html='';
    if(instance){
        const conditions={enabled:'启用',checked:'选中',warning:'警告',error:'错误'};
        html+=block('状态条件',Object.entries(conditions).map(([k,title])=>u.field(title,attr(item,k),v=>mutate(item,k,v),'text','data-condition="'+k+'" placeholder="'+(k==='enabled'?'默认启用':'跟随控件状态')+'"')).join('')+note('填写 true、false 或表达式，如 {temp > limit}。'));
    }
    const preview=()=>{S.statePreview={page:S.page,id:id(item),state:editingState};renderStage();};
    const select=u.choice('外观状态',name,keys,v=>{editingState=v;if(instance&&S.statePreview)preview();renderRight();},'data-state');
    let fields='';
    for(const k of props){
        const key=stateField(name,k),curr=attr(item,key,attr(itemState,k)),fallback=attr(expanded,key,attr(expanded,k));
        fields+=u.color(channels[k],curr,async v=>{
            if(item.hasAttribute(key))set(item,key,v);
            else{
                const node=itemState||create('State',{name});
                set(node,k,v);
                if(node.attributes.length===1)node.remove();
                else if(!itemState)item.append(node);
            }
            if(instance)S.statePreview={page:S.page,id:id(item),state:name};
            await commit();
        },'data-state-color="'+k+'" placeholder="继承'+(fallback?' · '+safe(fallback):'')+'"',fallback);
    }
    html+=block('状态外观',select+fields+note('可选择颜色，或输入 $主题色名称。清空表示继承。')+(instance?'<hr>'+row(u.button('预览状态',preview,'eye'),u.button('恢复显示',()=>{S.statePreview=null;renderStage();},'reload')):''));
    return html;
}
// Apply ordinary XML values only. The target does not allocate a palette table.
function quickLook(u,item,kind){
    if(!Object.hasOwn(Widgets,kind)||window.specialWidgetKinds.has(kind))return '';
    if(kind==='Image'||kind==='Gif'){
        const image=kind==='Image',key=image?'alpha':'interval';
        return '<div class="kit-looks">'+(image?[255,191,128]:[40,80,120]).map(v=>
            u.button(image?'不透明度 '+Math.round(v*100/255)+'%':v+' ms',()=>{set(item,key,v);return commit();},'','secondary',image?'设置图片不透明度':'设置播放间隔')
        ).join('')+'</div>';
    }
    const schemes=[
        ['深蓝','#EEF4FF','#2156CF','#142F60','#B9CBE4','#FFFFFF'],
        ['薄荷','#142B36','#40DCBE','#EDFDFB','#36585F','#082C32'],
        ['夜间','#141F32','#77ABFF','#F0F5FF','#354760','#101F35']
    ];
    function apply([,bg,accent,ink,muted,contrast]){
        const styles={
            Button:{bg:accent,color:contrast,radius:8,pressedBg:muted,pressedColor:ink},
            Slider:{bg:muted,color:accent,knobColor:ink},
            Switch:{bg:muted,color:accent,knobColor:ink},
            Progress:{bg:muted,color:accent},
            Gauge:{bg,color:accent,pointerColor:ink,hubColor:accent,scaleColor:muted},
            Battery:{bg,highColor:accent,textColor:ink,borderColor:muted},
            Chart:{bg,color:accent,gridColor:muted,axisColor:ink},
            Table:{bg,color:ink,headerColor:muted,lineColor:muted,selectedColor:accent,selectedTextColor:contrast},
            Keys:{bg,color:ink,buttonColor:muted,buttonBorderColor:accent}
        };
        const base={bg,color:ink,borderColor:muted,selectedColor:accent,pathColor:ink,checkColor:accent,buttonColor:accent,signColor:contrast};
        if(['Line','Circle','Ring','Polygon','Curve','Icon','Arc','BarChart','Spinner','Led','Scope'].includes(kind))base.color=accent;
        if(['QRCode','Barcode'].includes(kind))Object.assign(base,{bg:'#FFFFFF',color:bg==='#EEF4FF'?ink:bg});
        const preset=styles[kind]||(['Keyboard','NumberKeyboard'].includes(kind)?styles.Keys:base);
        for(const [k,v] of Object.entries(preset))
            if(Widgets[kind].fields.includes(k)||k.startsWith('pressed'))set(item,k,v);
        if(VariantKinds.includes(kind))set(item,'variant','modern');
        return commit();
    }
    return '<div class="kit-looks">'+schemes.map(s=>u.button(s[0],()=>apply(s),'','secondary','应用'+s[0]+'配色').replace('</button>','<i style="background:'+s[2]+'"></i></button>')).join('')+'</div>';
}
function stylePanel(u,item,target){
    const used=all(S.doc,'Styles > Style[id]').filter(o=>o!==item).map(id);
    const keys=target==='Screen'?['bg','alpha','pixmap']:target?Widgets[target]?.fields||[]:['bg','color','font','radius','alpha','borderWidth','borderColor','align','pixmap','width','height'];
    const titles={...channels,variant:'绘制风格',gradientColor:'渐变底色',shadowColor:'阴影颜色',shadowSize:'阴影深度',alpha:'不透明度',font:'字库',radius:'圆角',borderWidth:'边框宽度',align:'文字对齐',pixmap:'背景图',width:'宽度',height:'高度'};
    const keysToShow=[...new Set([...keys.filter(k=>k in titles),...Array.from(item.attributes).map(a=>a.name).filter(k=>!['id','target','basedOn'].includes(k)&&!/^(pressed|focused|editing|checked|warning|error|disabled)(Bg|Color|KnobColor|BorderColor)$/.test(k))])];
    let body=u.choice('继承样式',attr(item,'basedOn'),{'':'无',...byName(used)},v=>mutate(item,'basedOn',v),'data-based-on');
    for(const k of keysToShow){
        const name=titles[k]||k,change=v=>mutate(item,k,v),value=attr(item,k);
        if(k in channels||k.endsWith('Color'))body+=u.color(name,value,change,'data-style="'+k+'" placeholder="继承"');
        else if(k==='variant')body+=u.choice('绘制风格',value,{'':'继承',modern:'现代',classic:'经典'},change);
        else if(k==='font')body+=u.choice(name,value,{'':'默认',...byName(['consolas14','consolas23','consolas24','consolas32','song23',...all(S.doc,'Fonts > Font').map(id)])},change);
        else if(k==='align')body+=u.choice(name,value,{'':'默认',left:'左对齐',center:'居中',right:'右对齐'},change);
        else if(k==='pixmap')body+=u.choice(name,value,{'':'无',...byName(all(S.doc,'Images > Image').map(id))},change);
        else body+=u.field(name,value,change,'text','data-style="'+safe(k)+'" placeholder="继承"');
    }
    body=quickLook(u,item,target)+body;
    return block('共享属性',body+note('控件显式属性优先。留空继承上一级样式。'))+(!target||Object.hasOwn(SglChannels,target)?statePanel(u,item,target):'');
}
const themeItems=()=>all(S.doc,'Theme > Color,Theme > Style');
const themeId=o=>o.tagName+'/'+attr(o,'name',attr(o,'target'));
function chooseTheme(item){
    themeKey=themeId(item);S.tab='props';renderTheme();renderRight();
}
function addTheme(kind,target){
    let theme=q(S.doc,'Theme');
    if(!theme){theme=create('Theme');S.doc.documentElement.append(theme);}
    const item=kind==='Color'?create(kind,{name:nextName('color'),value:'#2463FF'}):create(kind,{target});
    theme.append(item);themeKey=themeId(item);S.tab='props';return commit();
}
window.renderTheme=function(){
    const root=document.getElementById('left'),u=ui(root),items=themeItems(),offset=q(root,'.scroll')?.scrollTop||0;
    if(!items.some(o=>themeId(o)===themeKey))themeKey=items.length?themeId(items[0]):'';
    const used=all(S.doc,'Theme > Style').map(o=>attr(o,'target'));
    const targets=['Button','Screen','Label','Rect','Switch','Slider','Checkbox','Progress',...Object.keys(Widgets).filter(k=>!SglChannels[k])].filter(k=>!used.includes(k));
    let body=u.button('主题与全局规范',ComponentKit.theme,'grid','primary wide');
    for(const kind of ['Color','Style']){
        const list=items.filter(o=>o.tagName===kind);
        body+='<div class="between ins-group"><b>'+(kind==='Color'?'主题颜色':'控件默认样式')+' · '+list.length+'</b>'+
            (kind==='Color'?u.button('',()=>addTheme('Color'),'plus','icon','添加主题色'):'')+'</div>';
        if(kind==='Style'&&targets.length)body+='<div class="theme-add"><select id="themeTarget">'+options(Object.fromEntries(targets.map(t=>[t,names[t]+' · '+t])),targets[0])+'</select>'+u.button('',()=>addTheme('Style',q(root,'#themeTarget').value),'plus','icon','添加默认样式')+'</div>';
        for(const item of list){
            const isColor=kind==='Color',key=isColor?label(item):attr(item,'target');
            const lead=isColor?'<span class="theme-swatch" style="background:'+resolveColor(attr(item,'value'))+'"></span>':ic(icons[key]);
            const title=isColor?'$'+key:names[key],sub=isColor?attr(item,'value'):key;
            body+=u.button('',()=>chooseTheme(item),'','ins-item'+(themeId(item)===themeKey?' ins-selected':''),key).replace('</button>',lead+'<span><b>'+safe(title)+'</b><small>'+safe(sub)+'</small></span></button>');
        }
    }
    u.mount('<div class="heading"><b>工程主题</b></div><div class="scroll ins-list">'+body+'</div><div class="bottom">'+u.button('管理共享样式',()=>setNav('library'),'books','wide')+'</div>');
    q(root,'.scroll').scrollTop=offset;
};
function themePanel(u){
    const item=themeItems().find(o=>themeId(o)===themeKey);
    if(!item)return block('工程主题',note('在左侧添加主题色，或选择控件并点击加号，为同类控件设置默认外观。'));
    const theme=item.parentElement;
    let html='';
    if(item.tagName==='Color'){
        const key=label(item);
        const refs=()=>all(S.doc,'*').flatMap(o=>Array.from(o.attributes)).filter(a=>(a.name==='value'&&a.ownerElement.tagName==='Color'||['bg','color','seriesColors'].includes(a.name)||/(Bg|Color)$/.test(a.name))&&a.value.match(/\$[A-Za-z_]\w*/g)?.includes('$'+key));
        html+=block('主题颜色','<div class="theme-preview" style="background:'+resolveColor(attr(item,'value'))+'"></div>'+
            u.field('名称',key,next=>{
                if(!/^[A-Za-z_]\w*$/.test(next)){renderRight();return toast('请使用字母、数字和下划线，首字符不能是数字');}
                for(const a of refs())a.value=a.value.replace(/\$[A-Za-z_]\w*/g,m=>m==='$'+key?'$'+next:m);
                set(item,'name',next);themeKey=themeId(item);return commit();
            },'text','data-theme-name')+
            u.color('色值',attr(item,'value'),v=>mutate(item,'value',v),'data-theme-value')+kv('引用次数',refs().length)+note('在其他颜色字段中输入 $'+key+' 即可引用。重命名时将自动更新工程内的引用。'));
    }else{
        const target=attr(item,'target');
        html+=block('',intro(target,names[target],target+' · 默认样式'))+stylePanel(u,item,target);
    }
    return html+block('',u.button('移除'+(item.tagName==='Color'?'主题色':'默认样式'),()=>{
        item.remove();if(!theme.childElementCount)theme.remove();return commit();
    },'clear','wide secondary error'));
}
function properties(u,el){
    const {button,field,input,choice,color}=u;
    const kind=el.tagName,isPage=kind==='Screen';
    const style=attr(el,'style')&&all(S.doc,'Styles > Style').find(s=>id(s)===attr(el,'style'));
    const theme=all(S.doc,'Theme > Style').find(t=>attr(t,'target')===kind);
    const levels=[el],named=all(S.doc,'Styles > Style[id]');
    for(const base of [style,theme]){
        let node=base;
        while(node&&!levels.includes(node)){
            levels.push(node);const parent=attr(node,'basedOn');node=parent&&named.find(entry=>id(entry)===parent);
        }
    }
    const v=(k,d)=>attr(levels.find(o=>o.hasAttribute(k)),k,d);
    const put=k=>value=>mutate(el,k,value);
    const f=(title,k,d='',t='text')=>field(title,v(k,d),put(k),t,'data-k="'+k+'"');
    const number=(title,k,d=0)=>f(title,k,d,'number');
    const pick=(title,k,list,d='')=>choice(title,v(k,d),list,put(k),'data-k="'+k+'"');
    const display=q(S.doc,'Display');
    const info=intro(kind,names[kind]||kind,kind+' · ID '+(isPage?pageList().indexOf(page()):all(page(),'[id]').findIndex(e=>id(e)===S.sel)+1));
    const variant=VariantKinds.includes(kind)?choice('绘制风格',attr(el,'variant'),{'':'继承 · '+(attr(levels.slice(1).find(o=>o.hasAttribute('variant')),'variant','classic')==='modern'?'现代':'经典'),modern:'现代',classic:'经典'},put('variant'),'data-k="variant"'):'';
    let html=block('',info+f(isPage?'页面标识':'控件名称','id')+(isPage?f('页面标题','title',id(el)):variant));
    html+=quickLook(u,el,kind);
    if(kind==='Canvas')html+=block('自定义绘制',f('C 绘制函数后缀','painter')+note('定义 SGL_STUDIO_CUSTOM_DRAW=1 并实现 studio_paint_后缀。预览使用默认画布。'));
    if(isPage){
        const widgets=all(page(),'[id]');
        html+=block('画布',resolution(u)+row(color('背景颜色',v('bg','#101828'),put('bg')))+pick('背景图','pixmap',{'':'无',...byName(all(S.doc,'Images > Image').map(id))})+number('不透明度','alpha',255));
        html+=pageRetention(u,el);
        html+=block('页面内容',kv('原生控件',widgets.length)+kv('数据绑定',all(page(),'[bind]').length)+kv('双向绑定',all(page(),'[mode="TwoWay"]').length)+kv('事件代码',all(page(),'Event').length+' 处')+'<hr>'+button('查看全部图层',()=>setNav('layers'),'stack'));
        html+=block('页面调度',row(button('进入页面',()=>showLifecycle('OnEnter'),'play'),button('离开页面',()=>showLifecycle('OnLeave'),'step'))+kv('页面动作',all(el,':scope > OnEnter > *, :scope > OnLeave > *').length)+button('调度与返回历史',()=>tab('project'),'gear'));
        html+=block('目标屏幕',button('SGL  ·  '+displayFormat(),()=>tab('project'),'screen')+'<hr>'+kv('尺寸',attr(display,'width')+' × '+attr(display,'height'))+kv('颜色深度',attr(display,'colorDepth',16)+' 位'));
    }else{
        const unit=(k,letter,d)=>'<div class="unit"><i>'+letter+'</i>'+input(v(k,d),put(k),['x','y'].includes(k)?'text':'number','data-k="'+k+'"')+'</div>';
        const icon=(title,glyph,fn)=>button('',fn,glyph,'icon',title);
        const span=+attr(el.parentNode,'width',attr(display,'width'))-Number(v('width',100));
        html+=block('位置与尺寸','<div class="pos">'+unit('x','X',0)+unit('y','Y',0)+unit('width','W',100)+unit('height','H',40)+'</div><div class="between ins-tools">'+
            icon('左对齐','left',()=>put('x')(0))+icon('水平居中','center',()=>put('x')(Math.floor(span/2)))+icon('右对齐','right',()=>put('x')(span))+
            icon('复制','copy',()=>surfaceDuplicate())+icon('移除','clear',()=>surfaceDelete())+'</div>');
        if(!Object.hasOwn(Widgets,kind)){
            return html+block('组件参数',Array.from(el.attributes).filter(a=>!['id','x','y','width','height'].includes(a.name)).map(a=>f(a.name,a.name)).join('')||note('在 XML 中编辑组件定义。'));
        }
        const stack=step=>{
            const siblings=Array.from(el.parentElement.children).filter(o=>id(o)),i=siblings.indexOf(el),next=siblings[i+step];
            if(!next)return toast(step<0?'已在最底层':'已在最顶层');
            if(step<0)next.before(el);else next.after(el);return commit();
        };
        html+=block('',row(button('上移一层',()=>stack(1),'up'),button('下移一层',()=>stack(-1),'down')));
        const meta=Widgets[kind],has=k=>meta.fields.includes(k);
        const choices=variables().filter(x=>attr(x,'type')!=='array'&&(meta.bind==='any'||attr(x,'type')!=='string'&&flag(x)===(meta.bind==='bool'))).map(label);
        if(meta.bind){
            let bind=pick('绑定变量','bind',{'':'不绑定',...byName(choices)});
            if(kind==='Label'){
                bind+=f('表达式 · 取代变量绑定','expr');
                if((v('bind')&&attr(vars()[v('bind')],'type')!=='string')||v('expr'))
                    bind+=row(f('显示格式','format','%d'),number('小数位数','decimals'))+note('按小数位缩放数值。用 %d 表示数值，%% 表示百分号。');
                bind+=note('例如 {speed * 10}、{cells[index]}。');
            }
            if(v('bind')&&meta.twoWay)bind+=pick('读写模式','mode',{OneWay:'单向绑定 · 只读',TwoWay:'双向绑定 · 允许回写'},'OneWay');
            if(!v('bind')&&has('value'))bind+=meta.bind==='bool'?choice('初始值',['1','true'].includes(v('value'))?'1':'0',{'0':'关闭','1':'开启'},put('value')):number('初始值','value',v('min',0));
            if(has('min'))bind+=row(number('最小值','min'),number('最大值','max',100));
            if(!choices.length)bind+='<hr>'+button('管理工程变量',()=>setNav('vars'),'code');
            html+=block('动态数据',bind);
        }
        const art=all(S.doc,'Images > Image').map(id);
        const fields={columnWidths:'列宽 · 逗号分隔',columnAlign:'列对齐 · left,center,right',text:'显示文本',title:'标题',items:'项目 · 用 | 分隔',values:'数值 · 用逗号分隔',vertices:'顶点 · x,y;x,y;x,y',series:'附加曲线变量 · 逗号分隔',seriesColors:'附加曲线色值 · 逗号分隔',history:'预置历史 · 逗号分隔',imageIndex:'图片索引或表达式',images:'图片序列 · 资源名用逗号分隔',path:'媒体路径',device:'设备名称'};
        const dims={
            shadowSize:['阴影深度 (0–8)',''],gridAlpha:['网格不透明度',64],xStep:['X 轴步长',''],yStep:['Y 轴步长',''],pointSize:['点大小',3],
            arcWidth:['圆弧宽度',''],pointerWidth:['指针宽度',''],scaleWidth:['刻度宽度',''],scaleLength:['刻度长度',''],hubRadius:['轴心半径',''],scaleAngle:['刻度角度',''],scaleStep:['刻度步长',''],textInterval:['标签间隔',''],warningValue:['报警阈值',''],
            cells:['电芯格数',''],cellPadding:['单元格留白',''],selectedRow:['选中行',''],buttonRadius:['按键圆角',''],buttonBorderWidth:['按键边框',''],buttonMargin:['按键间距',''],iconWidth:['图标宽度',''],repeatCount:['重复次数',''],finishDelay:['结束延时 (ms)',''],fps:['帧率',''],
            radius:['圆角',0],radiusTL:['左上圆角',0],radiusTR:['右上圆角',0],radiusBL:['左下圆角',0],radiusBR:['右下圆角',0],offsetX:['文本偏移',0],scrollSpeed:['滚动速度',0],
            alpha:['不透明度',255],borderWidth:['边框宽度',0],mainAlpha:['填充不透明度',255],borderAlpha:['边框不透明度',255],fillAlpha:['进度不透明度',255],trackAlpha:['轨道不透明度',255],
            knobMargin:['滑块留白',4],fillGap:['填充间隙',0],fillRadius:['填充圆角',0],fillWidth:['填充宽度',''],thickness:['线宽',''],dash:['虚线段长',4],gap:['虚线间隔',2],
            x2:['终点 X',''],y2:['终点 Y',''],startAngle:['起始角度',270],sweep:['扫过角度',360],points:['采样点数',60],lineWidth:['曲线宽度',2],step:['步长',1],decimals:['小数位数',0],
            itemCount:['编号行数',''],rows:['可见行数',3],columns:['列数',2],rowHeight:['行高',kind==='ViewList'?40:32],contentHeight:['内容高度',512],year:['年',2026],month:['月',1],day:['日',1],hour:['时',12],minute:['分',0],second:['秒',0],
            duration:['持续时间 (ms)',2000],period:['周期 (ms)',1000],interval:['间隔 (ms)',100],scale:['缩放 (%)',100],angle:['角度',0],rotation:['旋转角度',0]
        };
        let a='';
        if(kind==='Gauge'){dims.startAngle[1]=135;dims.sweep[1]=270;}
        const modern=v('variant')==='modern',dataLook=modern&&['Chart','Gauge','Battery'].includes(kind);
        if(kind==='Chart')dims.fillAlpha[1]=modern?100:40;
        if(modern&&kind==='Chart')dims.gridAlpha[1]=180;
        if(modern&&kind==='Button'){dims.shadowSize[1]=v('pixmap')?0:2;dims.radius[1]=Math.min(12,Math.floor(v('height',40)/4));}
        if(modern&&kind==='Battery')dims.cells[1]=5;
        if(modern&&kind==='Gauge'){dims.textInterval[1]=2;dims.pointerWidth[1]=3;dims.scaleWidth[1]=1;}
        const checks={gridDashed:'虚线网格',axisTicks:'轴刻度',openAnim:'开启动画',vertical:'纵向电池',header:'表头',zebra:'交替行底色',charging:'充电中',loop:'循环播放',directory:'选择目录',grid:'网格线',axisLabels:'坐标标签',fill:'曲线填充',dashed:'虚线'};
        const colors={buttonColor:['按钮底色','#25445D'],signColor:['加减符号','#48E4C1'],checkColor:['勾号颜色','#FFFFFF'],selectedColor:['选中颜色','#26556B'],color:['前景色',['Label','Button','Line'].includes(kind)?'#FFFFFF':'#14B8A6'],bg:['背景色',kind==='Button'?'#2563EB':kind==='Rect'?'#1E293B':'#334155'],borderColor:['边框颜色','#FFFFFF'],knobColor:['滑块颜色','#FFFFFF']};
        for(const [key,title] of Object.entries({gridColor:'网格颜色',axisColor:'坐标轴颜色',pointerColor:'指针颜色',scaleColor:'刻度颜色',hubColor:'轴心颜色',textColor:'文字颜色',lowColor:'低电量颜色',mediumColor:'中电量颜色',highColor:'高电量颜色',chargingColor:'充电颜色',headerColor:'表头颜色',lineColor:'网格线颜色',selectedTextColor:'选中文字',buttonBorderColor:'按键边框颜色',pathColor:'路径颜色'}))colors[key]=[title,'#94A3B8'];
        if(dataLook){
            const defaults={bg:'#0F1D30',color:'#2DD4BF',textColor:'#E2E8F0',gridColor:'#30445D',lowColor:'#FB7185',mediumColor:'#FBBF24',pointerColor:'#EDF6FF',scaleColor:'#7893AD',chargingColor:'#FFFFFF',axisColor:'#A7BFD8',borderColor:kind==='Battery'?'#7893AD':'#30445D'};
            for(const [key,value] of Object.entries(defaults))colors[key][1]=value;
            for(const key of ['highColor','hubColor'])colors[key][1]=v('color','#2DD4BF');
        }
        const callbacks={onStart:'开始播放',onReady:'准备完成',onComplete:'播放完成',onLoad:'加载媒体',onConfirm:'确认选择',onSelect:'选中文件',onKey:'按键输入'};
        let callbackFields='';
        for(const k of meta.fields){
            if(k in callbacks)callbackFields+=f(callbacks[k]+' · '+k,k);
            if(k==='glyph')a+=pick('图标形状',k,{'':'默认 · 菱形',diamond:'菱形',check:'对勾',play:'播放',pause:'暂停',back:'返回',home:'主页'});
            if(k==='gradientColor'||k==='shadowColor')a+=color(k==='gradientColor'?'渐变底色':'阴影颜色',v(k,''),put(k),'data-k="'+k+'" placeholder="'+(k==='gradientColor'?(modern?'自动渐变':'无渐变'):'默认黑色')+'"');
            if(k==='pointShape')a+=pick('数据点形状',k,{circle:'圆形',square:'方形'},'circle');
            if(k in fields)a+=f(fields[k],k);
            if(k in colors){
                const [caption,initial]=colors[k];a+=v(k).startsWith('{')?f(caption,k):color(caption,v(k,initial),put(k),'data-k="'+k+'"');
            }
            if(k==='font')a+=pick('字库','font',byName(['consolas14','consolas23','consolas24','consolas32','song23',...all(S.doc,'Fonts > Font').map(id)]),dataLook?'consolas14':'consolas24');
            if(k==='src')a+=pick('图片资源','src',byName(art));
            if(k==='pixmap')a+=pick('背景图','pixmap',{'':'无',...byName(art)});
            if(k==='target')a+=pick('输入目标','target',{'':'未指定',...byName(all(page(),'TextEdit').map(id))});
            if(k==='align')a+=pick('文字对齐',k,{left:'左对齐',center:'居中',right:'右对齐'},'center');
            if(k==='direction')a+=pick('方向',k,{horizontal:'横向',vertical:'纵向'},'horizontal');
            if(k==='arcMode')a+=pick('圆弧模式',k,{normal:'普通',smooth:'平滑',ring:'圆环',ringSmooth:'平滑圆环'},'smooth');
            if(k==='plotMode')a+=pick('绘制模式',k,{line:'曲线',points:'散点',both:'点线'},'line');
            if(k==='openAnim'&&modern)continue;
            if(k in checks)a+=pick(checks[k],k,yesNo,k==='fill'||k==='grid'&&modern?'true':'false');
        }
        if(AlphaWidgets.has(kind))a+=f('不透明度 · 0–255 或表达式','alpha',255);
        const sizes=meta.fields.filter(k=>k in dims&&!(k==='alpha'&&AlphaWidgets.has(kind))&&!(kind==='Label'&&k==='decimals')).map(k=>number(dims[k][0],k,dims[k][1]));
        for(let i=0;i<sizes.length;i+=2)a+=row(...sizes.slice(i,i+2));
        if(has('gradientColor'))a+=note('渐变与阴影不能同时使用背景图。清空渐变底色可恢复'+(modern?'自动渐变。':'纯色。'));
        if(kind==='ViewList')a+=note('自定义项目和编号行数二选一。行号从 0 开始，支持双向绑定。编号模式按需生成 Item 0 等文本，最多 65,535 行。');
        if(a)html+=block('外观与数据',a);
        if(callbackFields)html+=block('设备回调',note('填写由目标工程实现的 C 函数名。')+callbackFields);
        const siblings=Array.from(el.parentElement.children).filter(o=>o!==el&&id(o)).map(id);
        const parents=all(original(),'[id]').filter(o=>ContainerKinds.includes(o.tagName)&&!el.contains(o)).map(id);
        const moveTo=choice('父容器',el.parentElement===original()?'':id(el.parentElement),{'':'当前页面',...byName(parents)},key=>{
            const next=key?lookup(original(),key):original();next.append(el);return commit();
        });
        const common=pick('共享样式','style',{'':'无',...byName(all(S.doc,'Styles > Style[id]').map(id))})+moveTo+
            pick('相对定位','relativeTo',{'':'不使用',...byName(siblings)})+(v('relativeTo')?pick('定位基准','anchor',{left:'左侧',right:'右侧',top:'上方',bottom:'下方',center:'居中'},'right'):'')+
            f('可见 · true / false 或表达式','visible','true')+row(pick('可点击','clickable',{'':'默认',...yesNo}),pick('可移动','movable',{'':'默认',...yesNo}))+
            note('X、Y 和可见性支持表达式，例如 {temp > 60}。');
        html+=block('布局与状态',common);
        const linked=all(S.doc,'Animations > Animation').filter(t=>attr(t,'target')===id(el)&&attr(t,'screen',attr(q(S.doc,'Screens'),'startup'))===S.page);
        const numeric=variables().filter(o=>!['string','array'].includes(attr(o,'type'))).map(label);
        let property='visible';
        const targetKey=choice('绑定属性',property,{visible:'可见性',x:'水平位置',y:'垂直位置',...(AlphaWidgets.has(kind)?{alpha:'不透明度'}:{})},k=>{property=k;},'data-property-key');
        const source=choice('工程变量','',{'':'选择变量',...byName(numeric)},k=>{
            if(k)return put(property)('{'+k+'}');
        },'data-property-source');
        html+=block('属性联动',(numeric.length?row(targetKey,source)+note('选择变量会替换该属性。编辑属性可设置表达式或恢复固定值。'):'')+
            row(button('添加动画',()=>addDefinition('Animation',el),'plus'),button('点击播放',()=>addDefinition('Animation',el,true),'bolt'))+
            linked.map(t=>button(id(t)+' · '+attr(t,'property'),()=>{libraryKey=libraryId(t);setNav('library');},'','secondary wide')).join(''));
        if(['Button','Checkbox','Switch','Slider','Stepper','Roller','Dropdown','ViewList'].includes(kind))
            html+=block('旋钮与按键',f('焦点顺序 · 留空不参与','focusOrder','','number')+note('同页使用不同正整数。原生仿真用滚轮或方向键选择，回车调值或确认，退格返回。'));
        html+=block('行为',button('制作自定义组件',()=>window.makePart([id(el)]),'box')+button('编辑事件',()=>tab('events'),'bolt')+'<hr>'+row(button('提取样式',()=>addDefinition('Style',el),'grid'),button('提取组件',()=>addDefinition('Component',el),'box')));
    }
    if(isPage || ContainerKinds.includes(kind)){
        let layout=pick('排列','layout',{'':'自由定位',row:'横向排列',column:'纵向排列',grid:'网格排列'});
        if(v('layout'))layout+=row(number('控件间距','gap'),number('内边距','padding'))+(v('layout')==='grid'?number('列数','columns',2):'')+note('自动布局会接管子控件的位置。');
        html+=block('自动布局',layout);
    }
    return html;
}
let eventKey='',eventType='clicked',lifecycle='OnEnter';
const pageActions=['Navigate','Push','Home','Back'];
function showLifecycle(type){lifecycle=type;S.sel=null;tab('events');}
function eventPanel(u,el){
    const direct=['Timer','Animation'].includes(el.tagName),isPage=el.tagName==='Screen',stamp=S.page+'/'+el.tagName+'/'+id(el);
    const allowsChange=attr(el,'mode')==='TwoWay'&&!!attr(el,'bind');
    if(stamp!==eventKey){eventKey=stamp;eventType=attr(q(el,':scope > Event'),'type','clicked');}
    if(!allowsChange&&eventType==='valueChanged')eventType='clicked';
    const eventNode=()=>direct?el:isPage?q(el,':scope > '+lifecycle):all(el,':scope > Event').find(e=>attr(e,'type')===eventType);
    const screen=direct?pageList().find(p=>id(p)===attr(el,'screen',attr(q(S.model,'Screens'),'startup'))):page();
    const candidate=kind=>['Show','Hide'].includes(kind)?all(screen,'[id]').map(id):['Start','Stop'].includes(kind)?all(S.doc,'Timers>Timer,Animations>Animation').map(id):null;
    const {button,choice,field}=u;
    const table=vars(),keys=Object.keys(table),pages=byName(pageList().map(id));
    const valid=kind=>candidate(kind)??keys.filter(k=>kind==='Set'||attr(table[k],'type')!=='array'&&(kind==='Toggle'?flag(table[k]):kind==='Increment'?!flag(table[k])&&attr(table[k],'type')!=='string':true));
    const actions=Array.from(eventNode()?.children??[]);
    let pageHeader='',pageLinks='';
    if(isPage){
        const links=all(el,'[id]').filter(w=>q(w,':scope > Event > *')).map(w=>button(id(w)+' · '+all(w,':scope > Event > *').length+' 个动作',()=>{
            selectWidget(id(w));tab('events');
        },'bolt','layer')).join('');
        pageLinks=links?block('控件事件',links):'';
        pageHeader=block('页面事件',choice('触发时机',lifecycle,{OnEnter:'进入页面 · OnEnter',OnLeave:'离开页面 · OnLeave'},showLifecycle,'data-lifecycle')+
            note('页面切换时按顺序执行。页面事件中不能再次跳转。'));
    }
    function add(kind){
        let ev=eventNode();
        if(!ev){ev=isPage?create(lifecycle):create('Event',{type:eventType});el.append(ev);}
        const data=['Back','Home'].includes(kind)?{}:candidate(kind)?{target:valid(kind)[0]}:pageActions.includes(kind)?{target:Object.keys(pages).find(k=>k!==S.page)??S.page}:kind==='Call'?{function:'on_'+id(el)}:{variable:valid(kind)[0],...(kind==='Toggle'?{}:{value:1})};
        if(kind==='Set'&&attr(table[data.variable],'type')==='array')data.index='{0}';
        ev.append(create(kind,data));return commit();
    }
    const cards=actions.map((a,i)=>{
        const type=a.tagName,key=attr(a,'variable');
        const update=k=>value=>mutate(a,k,value);
        function drop(){
            const ev=a.parentNode;a.remove();if(!direct&&!ev.childElementCount)ev.remove();
        }
        function move(step){drop();if(step<0)actions[i-1].before(a);else actions[i+1].after(a);return commit();}
        let body='';
        if(candidate(type))body=choice(['Start','Stop'].includes(type)?'目标任务':'目标控件',attr(a,'target'),byName(valid(type)),update('target'));
        else if(['Home','Back'].includes(type))body=note(type==='Home'?'回到启动页并清空返回历史。':'返回上一次保留的页面。');
        else if(pageActions.includes(type))body=choice('目标页面',attr(a,'target'),pages,update('target'));
        else if(type==='Call')body=field('函数名',attr(a,'function'),update('function'));
        else{
            body=choice('工程变量',key,byName(valid(type)),next=>{
                if(type==='Set' && attr(table[key],'type')!==attr(table[next],'type')){
                    a.removeAttribute('from');
                    set(a,'value',1);set(a,'index',attr(table[next],'type')==='array'?'{0}':'');
                }
                return update('variable')(next);
            });
            if(type!=='Toggle'){
                const value=attr(a,'value');
                const variableType=attr(table[key],'type');
                if(type==='Set'&&variableType==='string'){
                    const sources=Object.keys(table).filter(k=>attr(table[k],'type')==='string');
                    body+=choice('文本来源',attr(a,'from'),{'':'固定文本',...byName(sources)},next=>{
                        if(next){a.removeAttribute('value');set(a,'from',next);}
                        else{a.removeAttribute('from');a.setAttribute('value','');}return commit();
                    });
                }
                if(variableType==='array')body+=field('数组下标',attr(a,'index','{0}'),update('index'));
                const caption=type==='Increment'?'增量（可为负数）':variableType==='string'?'设置文本':flag(table[key])?'布尔值或表达式':'设置值或表达式';
                if(!a.hasAttribute('from'))body+=field(caption,value,v=>{a.setAttribute('value',v);return commit();},'text');
                if(type==='Set'&&variableType!=='string')body+=note(!isPage&&!direct&&eventType==='valueChanged'?'可使用 {eventValue - eventPrevious} 计算变化量。':'支持常量和表达式，如 {count + 1}。');
            }
        }
        const controls=button('',()=>move(-1),'down','icon ins-up','上移',!i)+button('',()=>move(1),'down','icon','下移',i===actions.length-1)+button('',()=>{drop();return commit();},'clear','icon','删除动作');
        return '<div class="ins-card"><div class="between"><b>'+(i+1)+' · '+safe(actionNames[type])+'</b><div>'+controls+'</div></div>'+body+'</div>';
    }).join('');
    let plus='';
    for(const [kind,title] of Object.entries(actionNames)){
        if(isPage&&pageActions.includes(kind))continue;
        const disabled=!pageActions.includes(kind)&&kind!=='Call'&&!valid(kind).length;
        plus+=button(title,()=>add(kind),'plus','secondary wide',disabled?'请先添加匹配的变量、控件或任务':title,disabled);
    }
    const types=Object.fromEntries(Object.entries(WidgetEvents).filter(([key])=>key!=='valueChanged'||allowsChange).map(([key,title])=>[key,title+' · '+key+(q(el,':scope > Event[type="'+key+'"]')?'  ✓':'')]));
    return pageHeader+(direct||isPage?'':block('',intro(el.tagName,names[el.tagName],id(el))+choice('事件类型',eventType,types,k=>{eventType=k;renderRight();})+(eventType==='valueChanged'?note('双向绑定回写时触发。eventValue 和 eventPrevious 表示新旧值。'):'')))+
        block(direct?el.tagName==='Timer'?'到时动作':'完成动作':'执行动作',cards||note('尚未添加动作。触发后将按列表顺序执行。'))+block('快速添加','<div class="ins-add">'+plus+'</div>')+pageLinks;
}
let libraryKey='';
// Component interfaces use the existing XML expander. Only the editor reads default_*.
const partStore='sgl-studio/components/v1';
const readParts=()=>{try{const a=JSON.parse(localStorage.getItem(partStore));return Array.isArray(a)?a.filter(x=>typeof x.name==='string'&&typeof x.xml==='string'):[];}catch{return [];}};
const partXml=o=>new XMLSerializer().serializeToString(o);
const partParams=item=>[...new Set(Array.from(partXml(q(item,'View')).matchAll(/\$\{(\w+)\}/g),m=>m[1]))];
const parts=()=>all(S.doc,'Components > Component[name]');
const partNameValid=name=>/^[a-zA-Z_]\w*$/.test(name)&&!Object.hasOwn(Widgets,name)&&!['View','Event','OnEnter','OnLeave','Screen','Component','Project','NumericDisplay'].includes(name);
function appendPart(item){
    let group=q(S.doc,'Components');
    if(!group){group=create('Components');S.doc.documentElement.append(group);}
    group.append(item);libraryKey=libraryId(item);S.nav='library';S.tab='props';S.sel=null;
    return commit();
}
async function importPart(text){
    if(/<ComponentBundle\b/.test(text))return ComponentKit.unpack(text).catch(e=>toast(e.message));
    if(text.length>1024*1024||/<!DOCTYPE/i.test(text))return toast('请使用 1 MiB 以内、不含 DTD 的组件 XML');
    const doc=new DOMParser().parseFromString(text,'application/xml'),item=doc.documentElement;
    const view=q(item,':scope > View');
    if(item.tagName!=='Component'||[...item.children].some(n=>!['View','Param'].includes(n.tagName))||item.querySelectorAll(':scope > View').length!==1||item.hasAttribute('src')||!partNameValid(attr(item,'name'))||
       view?.children.length!==1||!Object.hasOwn(Widgets,view.firstElementChild.tagName))return toast('请导入带一个 View 根控件的组件 XML');
    if(parts().some(p=>label(p)===label(item)))set(item,'name',nextName(label(item)));
    if(await appendPart(S.doc.importNode(item,true)))toast('已导入 '+label(item)+'，插入前请核对绑定、资源与事件');
}
function choosePart(){
    const file=document.createElement('input');file.type='file';file.accept='.xml,.sglpart';
    file.onchange=async()=>{if(file.files[0])await importPart(await file.files[0].text());};file.click();
}
function exportPart(item){
    const link=document.createElement('a');
    link.href=URL.createObjectURL(new Blob([partXml(item)],{type:'application/xml'}));
    link.download=label(item)+'.xml';link.click();setTimeout(()=>URL.revokeObjectURL(link.href),30000);
}
function partActions(u,item){
    return block('我的组件',u.button('可视化编辑组件',()=>ComponentKit.edit(item),'grid','primary wide')+
        u.button('导出组件包',()=>ComponentKit.pack(item),'folder')+row(u.button('收藏到本机',()=>{
        const list=readParts(),name=label(item);
        if(list.some(x=>x.name===name))return toast('本机已有同名组件，请先移除旧收藏或重命名');
        list.push({name,xml:partXml(item)});localStorage.setItem(partStore,JSON.stringify(list));toast('已收藏，可跨工程使用');
    },'box'),u.button('导出 XML',()=>exportPart(item),'code'))+note('组件包包含依赖资源。单独导出 XML 时，资源和变量由目标工程提供。'));
}
function partShelf(u){
    const list=readParts();
    return block('制作与复用',note('从画布空白处拖动框选，或按住 Shift 框选。单个控件可右键制作组件。')+u.button('导入组件 XML',choosePart,'folder'))+
        block('当前工程',parts().map(item=>u.button(label(item),()=>{libraryKey=libraryId(item);renderLibrary();renderRight();},'box')).join('')||note('工程中还没有内联组件。'))+
        block('本机收藏',list.map((p,i)=>row(u.button('导入 '+p.name,()=>importPart(p.xml),'plus'),u.button('',()=>{
            if(!confirm('仅从本机收藏移除 '+p.name+'？'))return;
            list.splice(i,1);localStorage.setItem(partStore,JSON.stringify(list));renderRight();
        },'trash','icon','移除收藏'))).join('')||note('在组件定义中收藏后，可从其他工程导入。'));
}
window.openParts=()=>{libraryKey='@shelf';setNav('library');};
let basket=null;
window.makePart=async keys=>{
    if(S.mode!=='design'||(inspectorPending()&&!await commitInspector()))return;
    const nodes=keys.map(k=>lookup(original(),k));
    if(nodes.some(n=>!n||!Object.hasOwn(Widgets,n.tagName)))return toast('请在源页面选择普通控件');
    if(nodes.length>1&&nodes.some(n=>n.parentElement!==original()||['x','y'].some(k=>!Number.isFinite(Number(attr(n,k,0))))||n.hasAttribute('relativeTo')))
        return toast('框选仅支持页面上固定坐标的控件');
    let body;
    if(nodes.length===1)body=nodes[0].cloneNode(true);
    else{
        const sizes=keys.map(k=>lookup(page(),k));
        const low=k=>Math.min(...sizes.map(n=>Number(attr(n,k,0))));
        const extent=(k,d)=>Math.max(...sizes.map(n=>Number(attr(n,k,0))+Number(attr(n,d))))-low(k);
        body=create('Rect',{width:extent('x','width'),height:extent('y','height'),mainAlpha:0,borderWidth:0});
        for(const [i,n] of nodes.entries()){
            const child=n.cloneNode(true);
            for(const k of ['x','y'])set(child,k,Number(attr(sizes[i],k,0))-low(k));
            body.append(child);
        }
    }
    for(const key of ['id','x','y','relativeTo','anchor'])body.removeAttribute(key);
    basket={body,keys,doc:S.doc,page:S.page};
    libraryKey='@make';setNav('library');
};
function partWizard(u){
    if(!basket||basket.doc!==S.doc||basket.page!==S.page)return partShelf(u);
    const {body,keys}=basket,fields=[],members=[body,...all(body,'*')];
    let html=block('制作组件',u.field('组件标识',nextName('Part'),()=>{},'text','id="partName"')+
        note(keys.length+' 个控件，保留原对象。勾选要开放的参数，未勾选属性沿用原值。'));
    for(const [index,node] of members.entries()){
        let group='';
        for(const a of Array.from(node.attributes)){
            if(['id','type','x','y','mode','layout','relativeTo'].includes(a.name))continue;
            const i=fields.length,key='p'+(i+1)+'_'+a.name;
            fields.push({node,a});
            const checked=!!a.value&&['text','bind','variable','screen','function','target','from','src','font','style'].includes(a.name);
            group+='<div class="kit-field"><label><input type="checkbox" data-expose="'+i+'" '+(checked?'checked':'')+'>'+safe(a.name)+' · '+safe(a.value)+'</label><input aria-label="参数标识" data-param-name="'+i+'" value="'+safe(key)+'"></div>';
        }
        if(node.tagName==='Button'&&!q(node,':scope > Event[type="clicked"]'))
            group+='<label>点击回调 · 作为实例参数<input data-callback="'+index+'" placeholder="可选，如 on_start"></label>';
        if(Widgets[node.tagName]?.bind&&!node.hasAttribute('bind')&&!node.hasAttribute('expr'))
            group+='<label>新增绑定 · 作为实例参数<select data-newbind="'+index+'">'+options({'':'不绑定',...byName(variables().map(label))},'')+'</select></label>';
        if(group)html+=block((names[node.tagName]||actionNames[node.tagName]||node.tagName)+' '+id(node),group);
    }
    return html+block('',row(u.button('取消',window.openParts),u.button('创建组件',async()=>{
        const name=q(document,'#partName').value.trim();
        if(!partNameValid(name)||parts().some(p=>label(p)===name))return toast('请输入未占用的英文组件标识');
        const item=create('Component',{name}),view=create('View'),clone=body.cloneNode(true),nodes=[clone,...all(clone,'*')],source=[body,...all(body,'*')];
        for(const box of all(document,'#right [data-expose]:checked')){
            const i=box.dataset.expose,k=q(document,'[data-param-name="'+i+'"]').value.trim();
            if(!/^[a-zA-Z_]\w*$/.test(k)||['id','x','y','width','height','xmlns'].includes(k)||item.hasAttribute('default_'+k))
                return toast('参数名需为唯一英文标识，避开 id、x、y、width、height');
            const {node,a}=fields[i];
            item.setAttribute('default_'+k,a.value);set(nodes[source.indexOf(node)],a.name,'${'+k+'}');
        }
        for(const input of all(document,'#right [data-callback],#right [data-newbind]')){
            const value=input.value.trim();
            if(!value)continue;
            const callback=input.hasAttribute('data-callback'),i=input.dataset.callback??input.dataset.newbind;
            const key=(callback?'onClick_':'bind_')+i;
            if(!/^[a-zA-Z_]\w*$/.test(value)||item.hasAttribute('default_'+key))return toast('请检查绑定、回调或同名参数 '+key);
            const token='${'+key+'}';
            if(callback){
                const ev=create('Event',{type:'clicked'});ev.append(create('Call',{function:token}));nodes[i].append(ev);
            }else set(nodes[i],'bind',token);
            set(item,'default_'+key,value);
        }
        view.append(clone);item.append(view);
        if(await appendPart(item)){basket=null;toast('已创建 '+name+'，可编辑参数后插入页面');}
    },'plus','primary wide')));
}
const digitVars=()=>variables().filter(v=>!['bool','array','string'].includes(attr(v,'type'))).map(label);
window.addReadout=async()=>{
    if(!original()||original().hasAttribute('src'))return toast('请在工程内联页面中添加');
    const bind=digitVars()[0];
    if(!bind){setNav('vars');return toast('请先添加整数变量，再到控件库选择数字显示');}
    const key=nextName('readout'),screen=q(S.doc,'Display');
    original().append(create('NumericDisplay',{id:key,x:0,y:0,width:Math.min(144,+attr(screen,'width',144)),height:Math.min(40,+attr(screen,'height',40)),bind,font:'consolas24',color:'#2563EB'}));
    if(await commit())selectWidget(key);
};
function readoutPanel(u,el){
    const v=(k,d)=>attr(el,k,d),list=k=>v(k)?v(k).split(',').map(s=>s.trim()):[];
    const wheels=list('roll'),digits=+v('digits',wheels.length||2);
    const mode=wheels.length?'rolling':el.hasAttribute('digits')?'fixed':'number';
    const vars=[...new Set([...digitVars(),...wheels,v('bind')].filter(Boolean))];
    const put=k=>n=>mutate(el,k,n),field=(title,k,d)=>u.field(title,v(k,d),put(k),'number');
    const choices=byName(vars);
    function change(next,count){
        const bind=wheels[0]||v('bind')||vars[0];
        if(!bind)return toast('请先添加整数变量');
        set(el,'bind',next==='rolling'?'':bind);
        set(el,'roll',next==='rolling'?Array.from({length:count},(_,i)=>wheels[i]||vars[i]||bind).join(','):'');
        set(el,'digits',next==='number'?'':count);
        for(const k of next==='number'?['images','gap']:['unit','decimals','align'])el.removeAttribute(k);
        return commit();
    }
    let form=u.choice('显示模式',mode,{number:'数值与单位',fixed:'固定位数 · 补零',rolling:'逐位滚动'},next=>change(next,digits),'id="digitMode"');
    if(mode!=='rolling')form+=u.choice('绑定数值',v('bind'),choices,put('bind'),'id="digitBind"');
    if(mode==='number')form+=row(u.choice('小数位',v('decimals',0),byName([0,1,2,3,4,5,6]),put('decimals')),u.field('单位',v('unit'),put('unit')))+u.choice('对齐',v('align','center'),{left:'左',center:'居中',right:'右'},put('align'));
    else form+=row(u.choice('位数',digits,byName([1,2,3,4,5,6,7,8,9]),n=>change(mode,+n),'id="digitCount"'),field('间距','gap',0));
    if(mode==='rolling')form+=note('从左至右每位绑定一个滚动位置。1000 表示数字 1，1500 表示 1 到 2 的中间位置。由任务或业务代码更新变量。')+wheels.map((key,i)=>u.choice('第 '+(i+1)+' 位',key,choices,next=>{wheels[i]=next;return put('roll')(wheels.join(','));},'data-wheel="'+i+'"')).join('');
    if(mode==='fixed')form+=note('负数按零显示，超出位数时显示低位。');
    const images=list('images'),assets=all(S.doc,'Images > Image').map(id);
    let style=mode==='number'?'':u.choice('字形来源',images.length?'images':'font',{font:'字体',images:'图片序列'},source=>{
        if(source==='images'){
            if(assets.length<10){renderRight();return toast('请先导入 0 到 9 的十张数字图片');}
            el.removeAttribute('font');el.removeAttribute('color');set(el,'images',assets.slice(0,10).join(','));
        }else el.removeAttribute('images');
        return commit();
    });
    if(images.length)style+=images.map((k,i)=>u.choice('数字 '+i,k,byName(assets),next=>{images[i]=next;return put('images')(images.join(','));})).join('');
    else style+=u.choice('字体',v('font'),{'':'默认',...byName(['consolas14','consolas23','consolas24','consolas32','song23',...all(S.doc,'Fonts > Font').map(id)])},put('font'))+u.color('颜色',v('color','#FFFFFF'),put('color'));
    return block('数字显示',u.field('标识',id(el),put('id'))+row(field('X','x',0),field('Y','y',0))+row(field('宽度','width',100),field('高度','height',40)))+block('数据绑定',form)+block('外观',style);
}
window.placeComponent=async(name,x,y)=>{
    const d=parts().find(n=>label(n)===name);
    if(!d||S.mode!=='design'||!original()||original().hasAttribute('src'))return toast('请在可编辑页面插入工程组件');
    try{
        const item=ComponentKit.instance(d,nextName(name.toLowerCase()),Math.round(x),Math.round(y));
        original().append(item);
        if(await commit())selectWidget(id(item));
    }catch(err){libraryKey=libraryId(d);setNav('library');toast(err.message)}
};
function partInstance(u,el,item){
    return block('组件实例',kv('组件',label(item))+kv('标识',id(el))+
        row(...['x','y'].map(k=>u.field(k.toUpperCase(),attr(el,k,0),v=>mutate(el,k,v),'number')))+
        partParams(item).map(k=>{
            const rule=ComponentKit.spec(item,k),type=attr(rule,'type'),value=attr(el,k,ComponentKit.fallback(item,k)),change=v=>mutate(el,k,v);
            if(type==='binding')return u.choice(k,value,byName(variables().map(label)),change);
            if(type==='enum')return u.choice(k,value,byName(attr(rule,'options').split('|')),change);
            if(type==='bool')return u.choice(k,value,yesNo,change);
            if(type==='color')return u.color(k,value,change);
            return u.field(k,value,change,type==='int'?'number':'text');
        }).join('')+u.button('可视化编辑组件',()=>ComponentKit.edit(item),'grid','primary wide')+
        u.button('编辑组件及事件',()=>{libraryKey=libraryId(item);setNav('library');},'box'));
}
const libraryItems=()=>all(S.doc,'Timers > Timer, Animations > Animation, Styles > Style, Components > Component');
const libraryName=o=>label(o)||attr(o,'src');
const libraryId=o=>o.tagName+'/'+libraryName(o);
function nextName(prefix){
    const used=new Set([...all(S.doc,'[id],[name]').map(label),...all(S.model,'[id]').map(id),...Object.keys(Widgets)]);
    for(let i=1;;i++)if(!used.has(prefix+i))return prefix+i;
}
async function addDefinition(kind,selected=null,onClick=false){
    const key=nextName(kind==='Component'?'Part':kind.toLowerCase());
    const target=kind==='Animation'&&selected?selected:q(page(),'[id]');
    const property=['x','y','width'].find(k=>!attr(target,k).startsWith('{'));
    const start=Number(attr(target,property,property==='width'?100:0));
    const end=start+32>(property==='width'?4096:32767)?start-32:start+32;
    if(kind==='Animation'&&!target)return toast('请先在当前页添加控件');
    const attrs={
        Timer:{id:key,interval:1000,screen:S.page,repeat:true,autoplay:true},
        Animation:{id:key,screen:S.page,target:id(target),property,from:start,to:end,duration:500,path:'easeInOut',autoplay:!onClick,scope:'page'},
        Component:{name:key},Style:{id:key}
    };
    const item=create(kind,attrs[kind]);
    if(onClick){
        if(['false','0'].includes(attr(selected,'clickable')))return toast('请先开启控件的可点击属性');
        let event=q(selected,':scope > Event[type="clicked"]');
        if(!event){event=create('Event',{type:'clicked'});selected.append(event);}
        event.append(create('Start',{target:key}));
    }
    if(kind==='Style'){
        if(selected){
            if(selected.hasAttribute('style'))return toast('请先解除已有样式，或直接编辑该样式');
            for(const a of Array.from(selected.attributes))if(['bg','color','font','radius','borderWidth','borderColor','alpha','align','pixmap'].includes(a.name)){
                set(item,a.name,a.value);selected.removeAttribute(a.name);
            }
            if(item.attributes.length===1)return toast('当前控件尚无可提取的显式外观属性');
            set(selected,'style',key);
        }else set(item,'bg','#2563EB');
    }
    if(kind==='Component'){
        const view=create('View'),child=selected?selected.cloneNode(true):create('Button',{width:136,height:42,radius:8,text:'Button'});
        for(const k of ['id','x','y'])child.removeAttribute(k);
        view.append(child);item.append(view);
        if(selected){
            const instance=create(key,{id:id(selected),x:attr(selected,'x','0'),y:attr(selected,'y','0')});
            selected.replaceWith(instance);
        }
    }
    let group=q(S.doc,kind+'s');
    if(!group){group=create(kind+'s');S.doc.documentElement.append(group);}
    group.append(item);libraryKey=libraryId(item);S.nav='library';S.tab='props';S.sel=null;
    await commit();
}
window.renderLibrary=function(){
    const root=document.getElementById('left'),old=q(root,'.scroll')?.scrollTop||0,u=ui(root),items=libraryItems();
    if(!['@shelf','@make'].includes(libraryKey)&&!items.some(o=>libraryId(o)===libraryKey))libraryKey=items.length?libraryId(items[0]):'';
    let groups=u.button('我的组件',window.openParts,'box','secondary wide');
    for(const [kind,name] of Object.entries(taskNames)){
        const list=items.filter(o=>o.tagName===kind);
        groups+='<div class="between ins-group"><b>'+name+' · '+list.length+'</b>'+u.button('',()=>addDefinition(kind),'plus','icon','添加'+name)+'</div>';
        for(const item of list){
            const key=libraryId(item);
            const desc=kind==='Timer'?attr(item,'interval',1000)+' ms':kind==='Animation'?attr(item,'target')+' · '+attr(item,'property'):kind==='Style'?'共享属性':'可复用视图';
            const body=ic(icons[kind])+'<span><b>'+safe(libraryName(item))+'</b><small>'+safe(desc)+'</small></span>';
            groups+=u.button('',()=>{libraryKey=key;S.tab='props';renderLibrary();renderRight();},'','ins-item'+(key===libraryKey?' ins-selected':''),libraryName(item)).replace('</button>',body+'</button>');
        }
    }
    u.mount('<div class="heading"><b>任务与复用</b><span>'+items.length+'</span></div><div class="scroll ins-list">'+groups+'</div><div class="bottom">'+u.button('打开 XML',()=>openMode('xml'),'code','wide')+'</div>');
    q(root,'.scroll').scrollTop=old;
};
function libraryPanel(u){
    if(libraryKey==='@shelf')return partShelf(u);
    if(libraryKey==='@make')return partWizard(u);
    const item=libraryItems().find(e=>libraryId(e)===libraryKey);
    if(!item)return block('任务与复用',note('在左侧添加定时器、动画、样式或组件。'));
    const kind=item.tagName,key=libraryName(item),isTask=['Timer','Animation'].includes(kind);
    const v=(k,d)=>attr(item,k,d),put=k=>x=>{set(item,k,x);return commit();};
    const number=(name,k,d)=>u.field(name,v(k,d),put(k),'number');
    const choice=(name,k,list,d)=>u.choice(name,v(k,d),list,put(k));
    function rename(next){
        if(!/^[A-Za-z_]\w*$/.test(next)||kind==='Component'&&Object.hasOwn(Widgets,next))return toast('请输入有效且未占用的标识符');
        if(kind==='Component'){
            for(const old of all(S.doc,'Screen *, View *').filter(o=>o.tagName===key)){
                const replacement=create(next,Object.fromEntries(Array.from(old.attributes).map(a=>[a.name,a.value])));
                replacement.append(...old.childNodes);old.replaceWith(replacement);
            }
            set(item,'name',next);
        }else{
            const field=isTask?'target':'style';
            for(const ref of all(S.doc,isTask?'Start,Stop':'[style]'))if(attr(ref,field)===key)set(ref,field,next);
            if(kind==='Style')for(const style of all(S.doc,'Style[basedOn]'))if(attr(style,'basedOn')===key)set(style,'basedOn',next);
            set(item,'id',next);
        }
        libraryKey=libraryId(item);return commit();
    }
    let html=block('',intro(kind,names[kind],key)+(item.hasAttribute('src')?note('外部定义 · '+v('src')):u.field('名称',key,rename)));
    if(isTask){
        const screen=v('screen',attr(q(S.model,'Screens'),'startup'));
        const canFade=target=>AlphaWidgets.has(target?.tagName)||target?.tagName==='Arc';
        const targets=k=>all(pageList().find(p=>id(p)===k),'[id]').filter(o=>v('property')!=='alpha'||canFade(o)).map(id);
        const timer=kind==='Timer',scope=v('scope',''),single=scope==='once',multi=['global','shared'].includes(scope);
        const scopes={'':'兼容模式',page:'当前页',once:'执行一次'};
        if(timer)Object.assign(scopes,{shared:'多页共享',global:'全局'});
        let config=u.choice('调度范围',scope,scopes,next=>{
            if(['shared','global'].includes(next)&&item.querySelector('Show,Hide')){
                renderRight();return toast('共享或全局任务请先将显示、隐藏动作改为变量绑定');
            }
            if(next==='once'){set(item,'repeat','false');item.removeAttribute('catchUp');}
            if(next==='shared')set(item,'screens',v('screens',screen));else item.removeAttribute('screens');
            return put('scope')(next);
        });
        if(scope==='shared')config+=u.field('共享页面 · 逗号分隔',v('screens'),put('screens'));
        if(!multi)config+=u.choice('所属页面',screen,byName(pageList().map(id)),k=>{
            if(kind==='Animation'){
                const list=targets(k);if(!list.length){renderRight();return toast('目标页面没有可用控件');}
                set(item,'target',list[0]);
            }
            return put('screen')(k);
        });
        if(kind==='Animation'){
            const target=lookup(pageList().find(p=>id(p)===screen),v('target'));
            config+=choice('目标控件','target',byName(targets(screen)))+
                u.choice('动画属性',v('property'),{x:'水平位置',y:'垂直位置',width:'宽度',height:'高度',...(canFade(target)?{alpha:'不透明度'}:{})},prop=>{
                    const current=lookup(pageList().find(p=>id(p)===screen),v('target'));
                    const fallback=prop==='alpha'?255:prop==='width'?100:prop==='height'?40:0;
                    const raw=Number(attr(current,prop,fallback)),start=Number.isFinite(raw)?raw:fallback;
                    const limit=['width','height'].includes(prop)?4096:32767;
                    set(item,'from',start);set(item,'to',prop==='alpha'?(start===0?255:0):start+32>limit?start-32:start+32);return put('property')(prop);
                })+row(number('起始','from'),number('结束','to'))+
                row(number('时长 (ms)','duration',500),number('延迟 (ms)','delay',0))+
                choice('缓动曲线','path',{linear:'线性',easeIn:'缓入',easeOut:'缓出',easeInOut:'缓入缓出'},'linear');
        }else config+=number('间隔 (ms)','interval',1000);
        const auto=choice('自动启动','autoplay',yesNo,'true');
        config+=single?auto:row(auto,u.choice('重复执行',v('repeat',timer?'true':'false'),yesNo,next=>{
            if(next==='false')item.removeAttribute('catchUp');
            return put('repeat')(next);
        }));
        if(timer&&!single&&!['0','false'].includes(v('repeat','true'))){
            const max=item.querySelector('Navigate,Push,Home,Back,Start,Stop')?1:8;
            config+=choice('单次补算上限','catchUp',byName(Array.from({length:max},(_,i)=>String(i+1))),'1')+
                note(max===1?'切页或启停任务仅允许执行 1 次。':'错过多个周期时，限制每次调度补执行的次数。');
        }
        html+=block('运行设置',config)+eventPanel(u,item);
    }else if(!item.hasAttribute('src')&&kind==='Style'){
        html+=stylePanel(u,item,'');
    }else if(!item.hasAttribute('src')){
        const body=q(item,'View')?.firstElementChild;
        const params=[...new Set(Array.from(new XMLSerializer().serializeToString(item).matchAll(/\$\{(\w+)\}/g),m=>m[1]))];
        html+=partActions(u,item)+block('组件定义',u.button('编辑视图 XML',()=>{
            const dialog=document.getElementById('modal'),content=document.getElementById('content');
            document.querySelector('#dialogtop h3').textContent='编辑组件 · '+key;
            content.innerHTML='<textarea class="code" spellcheck="false"></textarea><p class="muted">填写一个根控件，用 &#36;{参数名} 声明实例参数。</p><p class="error"></p><div class="actions"><button data-a="close">取消</button><button class="primary">应用</button></div>';
            const field=q(content,'textarea');field.value=body?new XMLSerializer().serializeToString(body):'';
            q(content,'.primary').onclick=async()=>{
                const doc=new DOMParser().parseFromString(field.value,'application/xml');
                if(doc.querySelector('parsererror')||!Object.hasOwn(Widgets,doc.documentElement.tagName)){
                    q(content,'.error').textContent='请填写单个有效的 SGL 控件。';return;
                }
                const def=libraryItems().find(e=>libraryId(e)===libraryKey);
                q(def,'View').replaceChildren(S.doc.importNode(doc.documentElement,true));
                if(await commit())dialog.close();else q(content,'.error').textContent=document.getElementById('toast').textContent;
            };
            dialog.showModal();
        },'code'));
        html+=block('组件实例',kv('根控件',body?.tagName||'')+params.map(k=>'<label>'+safe(k)+'<input data-param="'+safe(k)+'" value="'+safe(ComponentKit.fallback(item,k))+'"></label>').join('')+'<hr>'+
            u.button('添加到当前页面',async()=>{
                if(!original()||original().hasAttribute('src'))return toast('外部页面需要在源文件中添加');
                const element=create(key,{id:nextName(key.toLowerCase()),x:24,y:24});
                for(const field of all(document,'#right [data-param]')){
                    if(!field.value)return toast('请填写组件参数');
                    set(element,field.dataset.param,field.value);
                }
                original().append(element);if(await commit()){setNav('layers');selectWidget(id(element));}
            },'plus','primary wide'));
    }
    return html+block('',u.button('在 XML 中查看',async()=>{
        if(await openMode('xml')){
            const text=cm.getValue(),pos=text.indexOf('<'+kind+' '),at=text.indexOf('"'+key+'"',pos);
            if(at>=0){cm.setCursor(cm.posFromIndex(at));cm.scrollIntoView({from:cm.posFromIndex(at),to:cm.posFromIndex(at+key.length)},100);}
        }
    },'code')+'<hr>'+u.button('移除'+names[kind],()=>{item.remove();return commit();},'clear','wide secondary error'));
}
function resolution(u){
    const display=q(S.doc,'Display');
    return row(...['width','height'].map(k=>u.field(k==='width'?'宽度':'高度',attr(display,k),v=>mutate(display,k,v),'number')));
}
function cachePolicy(){
    const screens=q(S.doc,'Screens'),limit=attr(screens,'cachePages'),count=Math.max(0,Number(limit));
    let pinned=0,fixed=0;
    const dynamic=[];
    const originals=all(screens,':scope > Screen');
    for(const [i,p] of pageList().entries()){
        const raw=originals[i],override=attr(raw,'resident',attr(p,'resident'));
        const widgets=all(p,'[id]').length;
        if(override===''?limit==='':['true','1'].includes(override)){pinned++;fixed+=widgets;}
        else dynamic.push(widgets);
    }
    dynamic.sort((a,b)=>b-a);
    const slots=Math.min(dynamic.length,count+1);
    return {screens,limit,count,pinned,total:pinned+dynamic.length,peak:pinned+slots,objects:fixed+dynamic.slice(0,slots).reduce((a,b)=>a+b,0)};
}
function pageRetention(u,el){
    const {limit,count}=cachePolicy();
    const policy=count>0?'参与缓存 · 最多 '+count+' 页':'离页释放';
    const current=attr(el,'resident');
    return block('页面驻留',u.choice('离开页面后',current,{'':'跟随工程 · '+(limit===''?'常驻':policy),true:'始终常驻',false:policy},v=>mutate(el,'resident',v),'data-k="resident"')+
        u.field('建页所需可用堆 · B',attr(el,'peakBytes'),v=>mutate(el,'peakBytes',v),'number','min="0" step="1" placeholder="0 · 关闭" data-k="peakBytes"')+
        note('常驻页不占用缓存名额。按需建页时可设最低可用堆，请按实测峰值加余量填写。'));
}
function pageCache(u,editable){
    const {screens,limit,pinned,total,peak,objects}=cachePolicy();
    const settings=editable?u.field('非活动页缓存数量 · 0–32',limit,v=>mutate(screens,'cachePages',v),'number','min="0" max="32" step="1" placeholder="留空默认全部常驻" data-k="cachePages"')+
        note('留空默认常驻，填 0 时非常驻页离开即释放。单页可在页面属性中改为常驻。')+'<hr>':kv('缓存数量',limit===''?'默认常驻':limit);
    return block('页面缓存',settings+kv('常驻页',pinned+' / '+total)+kv('最多保留',peak+' 页 · '+objects+' 个控件')+
        note('按活动页、常驻页和缓存页估算稳定占用。控件大小各异，切换时的堆峰值需在设备上确认。'));
}
function footprint(u,editable){
    const d=q(S.doc,'Display'),sets=['64/20','128/32','256/64','512/128','1024/192'];
    const flash=+attr(d,'flashKiB'),ram=+attr(d,'ramKiB'),profile=flash+'/'+ram;
    const measured=S.heapReport,b=measured?.budget||S.codeInfo?.budget,map=S.mapInfo;
    async function measure(){
        const epoch=S.reportEpoch;
        if(S.probeEpoch===epoch)return;
        S.probeEpoch=epoch;renderRight();
        try{
            const data=await host('memoryProfile');
            if(epoch===S.reportEpoch)S.heapReport=data;
        }finally{
            if(S.probeEpoch===epoch)S.probeEpoch=null;
            renderRight();
        }
    }
    async function configured(){
        if(await commit() && +attr(q(S.doc,'Display'),'flashKiB') && +attr(q(S.doc,'Display'),'ramKiB'))await measure();
    }
    function capacity(title,key){
        return u.field(title,attr(d,key),v=>{set(d,key,v);return configured()},'number','min="1" max="1048576" placeholder="未设置" data-k="'+key+'"');
    }
    const choices=Object.fromEntries(sets.map(key=>[key,key.replace('/',' / ')+' KiB']));
    const config=editable?u.choice('容量预设 · Flash / RAM',sets.includes(profile)?profile:'',{'':'自定义',...choices},key=>{
        if(!key){q(document,'[data-k="flashKiB"]')?.select();return;}
        const [a,b]=key.split('/');set(d,'flashKiB',a);set(d,'ramKiB',b);return configured();
    },'data-profile')+row(capacity('Flash (KiB)','flashKiB'),capacity('RAM (KiB)','ramKiB'))+'<hr>':'';
    function bar(name,value,limit){
        if(value==null)return kv(name,limit?memory(limit):'容量未设置');
        const pct=limit?value*100/limit:0;
        return '<div class="budget-meter'+(pct>100?' over':'')+'">'+kv(name,memory(value)+(limit?' / '+memory(limit):''))+
            (limit?'<progress max="100" value="'+Math.min(pct,100)+'"></progress><small>'+pct.toFixed(1)+'% · '+(value>limit?'超出 ':'剩余 ')+memory(Math.abs(limit-value))+'</small>':'')+'</div>';
    }
    const report=(b?'<h5>已知占用下限</h5>':'')+bar('Flash',b?.flashUsed,flash*1024-(b?.reserveFlashBytes||0))+bar('RAM 已知预留',b?.ramUsed,ram*1024-(b?.reserveRamBytes||0));
    const details=b?kv('静态数据',memory(b.staticBytes))+
        (b.chartBytes!=null?kv('其中 · 图表采样',b.chartBytes+' B')+kv('其中 · 标签文本',b.textBytes+' B'):'')+kv('资源数据',memory(b.assetBytes))+kv('堆预留',memory(b.heapBytes))+kv('显示缓冲预留',memory(b.bufferBytes))+(b.backFrameBytes?kv('后台帧下限 · 另计',memory(b.backFrameBytes)):'')+kv('外部资源',memory(b.externalBytes))+
        note('估算不含引擎、业务代码、栈与对齐开销。外部资源未映射时，加载可能额外占用 RAM。'):note('可估算已知占用下限，或导入 GNU ld MAP、Keil 编译摘要查看链接结果。');
    let actual='';
    if(map){
        const match=sets.find(key=>{
            const [f,r]=key.split('/').map(Number);
            return map.flashBytes*5<=4*f*1024&&map.ramBytes*5<=4*r*1024;
        });
        const guide=match?'最小可选预设 · '+choices[match]:'全部预设均不足，请按实际用量选型';
        actual='<hr><h5>目标工程链接结果</h5>'+kv(map.format||'链接结果',map.name)+bar('Flash',map.flashBytes,flash*1024)+bar('RAM',map.ramBytes,ram*1024)+
            '<div class="budget-guide" data-fit="'+safe(match||'')+'"><b>'+safe(guide)+'</b><small>按本次链接结果，Flash 和 RAM 各预留至少 20% 容量。运行时堆栈峰值仍需验证。</small></div>';
    }
    const actions=row(u.button('估算用量',async()=>{
        const epoch=S.reportEpoch,info=await host('code');
        if(epoch!==S.reportEpoch)return;
        S.codeInfo=info;renderRight();
    },'gauge'),u.button('导入 MAP',async()=>{
        const epoch=S.reportEpoch,info=await host('map');
        if(info.cancelled||epoch!==S.reportEpoch)return;
        S.mapInfo=info;renderRight();
    },'folder'));
    const running=S.probeEpoch===S.reportEpoch;
    let advice='';
    if(editable){
        advice='<hr><h5>32 位原生堆分析</h5>'+u.button(running?'正在遍历页面…':'分析堆峰值并推荐',measure,'gauge','secondary wide','',running);
        if(!measured)advice+=note('填写两项容量后自动分析。仅对可信工程运行。不会修改页面调度或双缓冲设置。');
        else{
            const options={speed:'刷新优先',balanced:'均衡',compact:'低内存'};
            const mode=S.memoryMode||'speed',p=measured.plans.find(x=>x.mode===mode);
            const reasons=[...p.reasons];
            if(map&&flash&&map.flashBytes>flash*1024)reasons.push('已导入的链接结果超出 Flash 容量');
            if(map&&ram&&map.ramBytes>ram*1024)reasons.push('已导入的链接结果超出 RAM 容量');
            const transitions=measured.rows.map(x=>kv(x.page,memory(x.used)+' / '+memory(x.high))).join('');
            advice+=kv('仿真堆峰值',memory(measured.peak))+
                kv(measured.peak>b.heapBytes?'峰值超出预留':'峰值后剩余',memory(Math.abs(b.heapBytes-measured.peak)))+
                '<details><summary>各阶段 · 当前 / 历史峰值</summary>'+transitions+'</details>'+
                note('32 位模拟，非实板。正反切页、定时推进、开关变量回写 '+measured.inputs+' 项。未覆盖所有业务路径。')+
                u.choice('优化策略',mode,options,v=>{S.memoryMode=v;renderRight();},'data-memory-mode')+
                '<div class="budget-guide" data-memory-plan="'+mode+'"><b>建议预留 '+memory(p.total)+'</b>'+
                kv('堆 · 含余量 '+memory(p.margin),memory(p.heap))+
                kv('显示缓冲 · '+p.lines+' 行 × '+attr(d,'buffers',1),memory(p.buffer))+
                kv('整屏分块',measured.blocks+' → '+p.blocks+' 次')+
                kv(p.saved>=0?'可减少预留':'需增加预留',memory(Math.abs(p.saved)))+
                '<small>预算目标为 Flash 和 RAM 各留 20%。实际容量请用目标 MAP 和板上峰值复核。</small></div>'+
                (p.lines<measured.lines?note('减少缓冲行数可能降低刷新速度，需在目标屏验证。'):note('保留当前分块与缓冲数量。'))+
                reasons.map(note).join('')+
                u.button('应用推荐配置',async()=>{
                    if(S.heapReport!==measured||reasons.length)return;
                    set(d,'heap',p.heap);set(d,'bufferLines',p.lines);
                    if(await commit())await measure();
                },'layers','wide','',running||!!reasons.length||(p.heap===b.heapBytes&&p.lines===measured.lines));
        }
    }
    return block('MCU 容量与用量',config+actions+'<hr>'+report+details+advice+actual);
}
function budget(){
    const d=q(S.doc,'Display'),w=+attr(d,'width'),h=+attr(d,'height');
    const bpp=+attr(d,'colorDepth',16)/8,count=+attr(d,'buffers',1),lines=+attr(d,'bufferLines',Math.min(h,10));
    return block('显示缓冲',kv('全屏单缓冲',memory(w*h*bpp))+kv(lines+' 行 × '+count+' 块',memory(w*lines*bpp*count))+kv('堆空间',memory(+attr(d,'heap',16384)))+note('按 '+displayFormat()+' 估算，不含业务数据、栈和驱动开销。'));
}
// SGL packs whole rows of each dirty rectangle into the available pixels.
function linePlan(u,d){
    const w=+attr(d,'width'),h=+attr(d,'height'),lines=+attr(d,'bufferLines',Math.min(h,10));
    const rowBytes=w*(+attr(d,'colorDepth',16)/8)*Number(attr(d,'buffers',1));
    const slices=(width,height,n)=>Math.ceil(height/Math.max(1,Math.floor(w*n/width)));
    const charts=all(S.model,'Screens Chart').map(c=>[Math.min(w,+attr(c,'width')),Math.min(h,+attr(c,'height'))])
        .filter(([x,y])=>x>0&&y>0);
    const full=Math.ceil(h/lines);
    let result=kv('显示缓冲合计',memory(rowBytes*lines))+kv('整屏分块',full+' 次');
    // A chart requiring k transfers needs at least ceil(height/k) rows per transfer.
    const keep=charts.length?Math.max(...charts.map(([x,y])=>Math.ceil(x*Math.ceil(y/slices(x,y,lines))/w))):1;
    const same=Math.max(keep,Math.ceil(h/full));
    const compact=Math.max(keep,Math.ceil(lines*0.8));
    const target=same<lines?same:compact;
    if(target<lines){
        result+=note('改为 '+target+' 行可省 '+memory(rowBytes*(lines-target))+'，整屏分块 '+full+' → '+Math.ceil(h/target)+' 次。'+
            (charts.length?'单个图表独立重绘的预计分块数不增加。':'')+'实际速度受脏区合并和屏幕总线影响。')+
            u.button('采用 '+target+' 行缓冲',()=>mutate(d,'bufferLines',String(target)),'layers');
    }
    return result;
}
function displaySettings(u){
    const d=q(S.doc,'Display'),get=(k,f)=>attr(d,k,f),update=k=>value=>mutate(d,k,value);
    const field=(name,k,def)=>u.field(name,get(k,def),update(k),'number');
    return block('图形引擎',u.choice('内核',get('engine','official'),{studio:'Studio 增强内核',official:'官方 SGL'},update('engine'))+
            u.choice('生成模式',get('exportMode','ui'),{ui:'仅生成 UI',full:'完整源码包',engine:'仅内核与移植接口'},update('exportMode'))+
            u.button('配置硬件与资源策略',()=>showWelcome('edit'),'gear','wide'))+
        block('目标屏幕',resolution(u)+row(
        u.choice('颜色深度',get('colorDepth',16),{8:'RGB332',16:'RGB565',24:'RGB888',32:'ARGB8888'},val=>{if(val!=='16'){d.removeAttribute('swap');d.removeAttribute('transfer');}return update('colorDepth')(val);}),
        u.choice('旋转',get('rotation',0),{0:'0°',90:'90°',180:'180°',270:'270°'},update('rotation')))+
        (get('colorDepth',16)==='16'?u.choice('交换高低字节',get('swap','false'),yesNo,update('swap')):''))+
        block('存储与缓冲',row(field('堆空间（字节）','heap',16384),field('缓存','cache',1024))+
            row(field('缓冲行数','bufferLines',Math.min(10,+get('height'))),u.choice('缓冲区',get('buffers',1),{1:'单缓冲',2:'双缓冲'},update('buffers')))+
            linePlan(u,d)+
            (String(get('colorDepth',16))==='16'?u.choice('显示传输',get('transfer','driver'),
                {driver:'沿用板级驱动',async565:'后台帧异步复制'},update('transfer'),'data-k="transfer"'):'')+
            (get('transfer','driver')==='async565'?
                row(field('启动阈值（像素）','dmaMinPixels',256),field('超时（ms）','dmaTimeoutMs',20))+
                note((Number(get('buffers',1))===2?'双缓冲可重叠绘制与复制。':'单缓冲会等待传输完成。')+
                    '需接入板级 DMA 回调，未接入时用软件复制。后台帧内存需另计。'):'')+
            u.choice('文件系统',get('filesystem','none'),{none:'不使用',ramfs:'RAMFS',fatfs:'FatFS',littlefs:'LittleFS',kvfs:'KVFS'},update('filesystem')));
}
function touchSettings(u){
    const d=q(S.doc,'Display');
    const number=(label,key,def,min,max)=>u.field(label,attr(d,key,def),value=>mutate(d,key,value),
        'number','min="'+min+'" max="'+max+'" step="1" data-k="'+key+'"');
    function preset(tolerance,trigger,release){
        set(d,'touchTolerance',tolerance);set(d,'touchTrigger',trigger);set(d,'touchReleaseMs',release);
        return commit();
    }
    return block('触摸输入',
        u.choice('页面导航触发方式',attr(d,'touchTrigger','event'),
            {event:'跟随控件事件',press:'按下即切页',click:'松手确认点击'},v=>mutate(d,'touchTrigger',v),'data-k="touchTrigger"')+
        row(number('触摸容差 (px)','touchTolerance',2,2,64),number('松手去抖 (ms)','touchReleaseMs',0,0,200))+
        note('容差 2–64 px，超过后开始拖动。去抖 0–200 ms，填 0 立即松手。导航设置仅作用于只执行一次页面跳转的按钮。')+
        row(u.button('电容屏推荐',()=>preset(10,'press',40),'','wide secondary'),
            u.button('恢复默认',()=>preset('','',''),'','wide secondary')));
}
function projectPanel(u){
    const {field,choice,button}=u;
    const root=S.doc.documentElement,pages=q(S.doc,'Screens');
    return block('基本信息',field('工程名称',attr(root,'name'),v=>mutate(root,'name',v))+choice('启动页面',attr(pages,'startup',id(pageList()[0])),byName(pageList().map(id)),v=>mutate(pages,'startup',v)))+
        block('页面调度',choice('任务更新范围',attr(pages,'schedule','all'),{all:'全部页面',active:'仅当前页面'},v=>mutate(pages,'schedule',v),'data-schedule')+
            field('返回历史上限',attr(pages,'history',4),v=>mutate(pages,'history',v),'number','min="1" max="32" data-history')+
            note('选择「仅当前页面」时，其他页面的定时器与动画暂停。')+row(button('进入页面',()=>{S.nav='pages';showLifecycle('OnEnter');refresh();},'play'),button('离开页面',()=>{S.nav='pages';showLifecycle('OnLeave');refresh();},'step')))+
        displaySettings(u)+touchSettings(u)+pageCache(u,true)+footprint(u,true)+
        block('工程内容',kv('页面',pageList().length)+kv('工程变量',variables().length)+kv('字体',all(S.doc,'Fonts > Font').length)+kv('图片',all(S.doc,'Images > Image').length)+'<hr>'+row(...[['assets','项目资源'],['vars','工程变量']].map(([nav,title])=>button(title,()=>{S.tab='props';S.sel=null;setNav(nav);},'','wide secondary'))))+
        budget()+(S.folder?block('工作目录',note(S.folder)):'');
}
function tab(next){if(S.statePreview&&next!=='states'){S.statePreview=null;renderStage();}S.tab=next;renderRight();}
function simPanel(u){
    const {button,field,choice}=u,table=vars();
    const current=Object.entries(S.values||{}).map(([key,value])=>{
        const type=attr(table[key],'type'),live='data-live="'+safe(key)+'"';
        const update=v=>{
            const next=type==='string'?v:type==='array'?v.split(',').map(Number):Number(v);
            if(Array.isArray(next)&&next.some(x=>!Number.isInteger(x)))return toast('请输入逗号分隔的整数');
            return sim('set',key,next);
        };
        const title=key+'  ·  '+type;
        return flag(table[key])?choice(title,Number(value),{'0':'关闭 · 0','1':'开启 · 1'},update,live):field(title,value,update,isTextType(type)?'text':'number',live);
    }).join('');
    const signals=all(page(),'Event:not([type="valueChanged"])').map(e=>({name:id(e.parentElement),type:attr(e,'type')}));
    const manual=signals.length?block('手动触发事件',choice('控件 · 事件',S.testSignal||0,Object.fromEntries(signals.map(({name,type},i)=>[i,name+' · '+WidgetEvents[type]])),v=>{S.testSignal=+v;})+'<hr>'+button('触发一次',()=>{
        const signal=signals[S.testSignal]||signals[0];
        return sim('event',signal.name,0,S.page,signal.type);
    },'bolt')):'';
    const keys=q(page(),'[focusOrder]')?note('滚轮或方向键选择，回车确认或调值，退格退出编辑。按住 Ctrl 滚动缩放。'):'';
    const controls=q(S.doc,'Timer,Animation')?'<hr>'+row(button(S.paused?'继续':'暂停',()=>{S.mcpSimulation=false;S.paused=!S.paused;renderRight();},S.paused?'play':'pause'),button('前进 100 ms',()=>{S.paused=true;renderRight();return sim('tick','',100);},'step')):'';
    const external=S.mcpSimulation?note('当前由 MCP 控制仿真。手动操作后请先退出仿真，再继续使用 MCP。')+'<hr>':'';
    return block('仿真控制',external+button('启动 SGL 原生仿真',()=>startNative(),'play','primary wide')+'<hr>'+button('重置变量和页面',()=>{S.paused=false;return sim('reset');},'reload')+controls+keys)+
        (pageList().length>1?block('页面调度',kv('当前页面',S.page)+kv('返回历史',(S.pageStack||[]).join(' → ')||'空')+row(button('返回',()=>sim('back'),'undo','wide secondary','返回上一页',!S.pageStack?.length),button('启动页',()=>sim('home'),'pages'))):'')+
        block('实时变量',current||note('暂无变量，请在设计模式下添加。'))+manual+
        block('渲染方式',note('当前为交互预览。原生仿真会编译工程并使用 SGL 绘制界面，处理触控和变量更新。'));
}
function codePanel(u){
    const {button}=u,info=S.codeInfo||{};
    let html=footprint(u,false)+block('生成文件',Object.keys(info.files||{}).map(k=>button(k,()=>showFile(k),'code','layer')).join(''));
    const fonts=info.fonts||[];
    if(Array.isArray(fonts)&&fonts.length){
        html+=block('字库点阵 · '+fonts.length+' 款',fonts.map(f=>kv(f.id,memory(f.bytes))+note(f.bpp+' bpp · '+(f.compression==='rle'?'RLE':'原始')+' · '+f.glyphs+' 字')).join('<hr>')+'<hr>'+kv('压缩前',memory(fonts.reduce((n,f)=>n+f.rawBytes,0)))+kv('点阵总量',memory(fonts.reduce((n,f)=>n+f.bytes,0))));
    }
    const images=info.images||[];
    if(Array.isArray(images)&&images.length){
        const groups=new Map();
        for(const pic of images){
            const key=[pic.id,pic.width,pic.height,pic.format].join('/');
            if(!groups.has(key))groups.set(key,{...pic,bytes:0,frames:0});
            const row=groups.get(key);row.frames++;row.bytes+=pic.bytes;
        }
        html+=block('图片资源 · '+groups.size,[...groups.values()].map(pic=>kv(pic.id,memory(pic.bytes))+note(pic.width+' × '+pic.height+' · '+pic.format+(pic.frames>1?' · '+pic.frames+' 帧':'')+(pic.external?' · 外置':''))).join('<hr>')+'<hr>'+kv('图片总量',memory(images.reduce((sum,p)=>sum+p.bytes,0))));
    }
    return html+pageCache(u,false)+budget()+(info.path?block('生成目录',note(info.path)):'');
}
function xmlPanel(u){
    const {button}=u;
    function insert(key){
        const cm=q(document,'.CodeMirror')?.CodeMirror;
        if(!cm)return;
        cm.replaceSelection(' bind="'+key+'"');cm.focus();
    }
    return block('XML 编辑',kv('智能补全','Ctrl + 空格')+kv('查找','Ctrl + F')+kv('应用修改','Ctrl + Enter')+'<hr>'+button('查看生成的 C 代码',()=>openMode('code'),'code'))+
        block('插入变量绑定',Object.keys(vars()).map(k=>button(k,()=>insert(k),'pulse','layer')).join('')||note('请先创建变量。'))+
        block('双向绑定',note('开关、滑块、复选框、步进器、选项卡、下拉框、滚轮及数字键盘可双向回写。')+'<pre class="ins-example">&lt;Slider id="level"\n  bind="soc"\n  mode="TwoWay"/&gt;</pre>');
}
window.renderRight=function(){
    if(!S.doc||!S.model)return;
    const root=document.getElementById('right'),u=ui(root);
    const stamp=[S.mode,S.tab,S.page,S.sel,S.nav,remembered[S.nav],S.nav==='library'?libraryKey:S.nav==='theme'?themeKey:''].join('|');
    const offset=context===stamp?q(root,'.scroll')?.scrollTop||0:0;
    context=stamp;
    const raw=original(),el=S.sel&&raw?lookup(raw,S.sel):raw;
    let tabs='',content='';
    if(S.mode==='sim'){
        tabs=u.button('交互仿真',()=>{},'pulse','on')+'<div class="sp"></div>'+u.button('退出',()=>openMode('design'),'x','link');
        content=simPanel(u);
    }else if(['xml','code'].includes(S.mode)){
        tabs=u.button('XML',()=>openMode('xml'),'code',S.mode==='xml'?'on':'')+u.button('生成文件',()=>openMode('code'),'box',S.mode==='code'?'on':'');
        content=S.mode==='xml'?xmlPanel(u):codePanel(u);
    }else{
        tabs=Object.entries({props:'属性',events:'事件'+(el&&q(el,':scope > Event, :scope > OnEnter, :scope > OnLeave')?' ·':''),project:'工程'}).map(([k,v])=>u.button(v,()=>tab(k),'',S.tab===k?'on':'')).join('');
        if(S.nav==='theme')tabs=u.button('主题',()=>tab('props'),'',S.tab==='props'?'on':'')+u.button('工程',()=>tab('project'),'',S.tab==='project'?'on':'');
        if(S.nav==='library')tabs=u.button('定义',()=>tab('props'),'',S.tab==='props'?'on':'')+u.button('工程',()=>tab('project'),'',S.tab==='project'?'on':'');
        const part=el&&parts().find(p=>label(p)===el.tagName);
        if((part||el?.tagName==='NumericDisplay')&&S.nav!=='library')tabs=u.button('实例属性',()=>tab('props'),'',S.tab==='props'?'on':'')+u.button('工程',()=>tab('project'),'',S.tab==='project'?'on':'');
        const stateEligible=S.sel&&el&&Object.hasOwn(SglChannels,el.tagName);
        if(stateEligible)tabs+=u.button('状态',()=>tab('states'),'',S.tab==='states'?'on':'');
        if(S.tab==='project')content=projectPanel(u);
        else if(S.nav==='theme')content=themePanel(u);
        else if(S.tab==='states'&&stateEligible)content=block('',intro(el.tagName,names[el.tagName],id(el)))+statePanel(u,el,el.tagName,true);
        else if(S.nav==='library')content=libraryPanel(u);
        else if(el?.tagName==='NumericDisplay')content=readoutPanel(u,el);
        else if(part)content=partInstance(u,el,part);
        else if(S.tab==='props' && catalog() && !S.sel)content=catalogPanel(u);
        else if(!el||raw?.hasAttribute('src')){
            content=block('组件或外部页面',note('可编辑 XML 源定义，或把本页展开为普通控件。展开后本页不再跟随外部定义。')+'<hr>'+u.button('内联当前页',()=>{raw.replaceWith(S.doc.importNode(page(),true));return commit();},'pages'));
        }else content=S.tab==='events'?eventPanel(u,el):properties(u,el);
    }
    u.mount('<div class="tabs">'+tabs+'</div><div class="scroll prop">'+content+'</div>');
    const palette=document.createElement('datalist');palette.id='themeValues';
    palette.innerHTML=all(S.doc,'Theme > Color').map(c=>'<option value="$'+safe(label(c))+'">'+safe(attr(c,'value'))+'</option>').join('');root.append(palette);
    q(root,'.scroll').scrollTop=offset;
    const draftBoxes=all(root,'[data-draft]');
    const key=remembered[S.nav],item=catalog()?entries().find(e=>label(e)===key):null;
    if(draftBoxes.length && item){
        const saveDraft=()=>{if(remount)return;
            const values=Object.fromEntries(draftBoxes.map(e=>[e.dataset.draft,e.value]));
            pending={key,kind:item.tagName,keyAttr:item.tagName==='Variable'?'name':'id',nav:S.nav,values};
            indicate();
        };
        for(const box of draftBoxes){
            if(pending?.nav===S.nav && pending.key===key && box.dataset.draft in pending.values)box.value=pending.values[box.dataset.draft];
            box.addEventListener('input',saveDraft);
            box.addEventListener('change',saveDraft);
        }
        indicate();
    }
    const typeBox=q(root,'[data-draft="type"]');
    if(typeBox){
        const updateType=()=>{
            const type=typeBox.value;
            q(root,'.number-range').hidden=isTextType(type)||type==='bool';
            q(root,'.string-size').hidden=type!=='string';
            q(root,'#type-hint').textContent=({array:'用逗号分隔整数。可在表达式中使用 {arr[i]} 取值。',string:'文本可直接绑定到标签，容量按 UTF-8 字节计算。',bool:'可填 true、false、1 或 0。'})[type]||'最小值和最大值留空时使用类型边界。';
        };typeBox.addEventListener('change',updateType);updateType();
    }
    const formatBox=q(root,'[data-draft="format"]');
    if(formatBox){
        const adjustCompression=()=>{
            const select=q(root,'[data-draft="compression"]');
            for(const opt of select.options)opt.disabled=['ARGB8565','A4'].includes(formatBox.value)?opt.value!=='none':
                ['rowRle','rowQoi','delta'].includes(opt.value)?formatBox.value!=='RGB565':
                opt.value==='qoi'&&!['auto','RGB565'].includes(formatBox.value);
            if(select.selectedOptions[0]?.disabled){select.value='none';select.dispatchEvent(new Event('input'));}
        };formatBox.addEventListener('change',adjustCompression);adjustCompression();
    }
    const bits=q(root,'[data-draft="bpp"]'),compression=q(root,'[data-draft="compression"]');
    if(bits && compression){
        const match=()=>{
            if(bits.value==='1'){compression.value='none';compression.disabled=true;}
            else{if(compression.disabled)compression.value='auto';compression.disabled=false;}
        };
        match();bits.addEventListener('change',()=>{match();compression.dispatchEvent(new Event('input'));});
    }
};
})();


