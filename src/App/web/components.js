// Component drafts stay outside the host document until Apply.
(() => {
'use strict';
const val=(o,k,d='')=>o?.getAttribute(k)??d;
const xml=o=>new XMLSerializer().serializeToString(o);
const all=(o,s)=>[...o.querySelectorAll(s)];
const defs=()=>all(S.doc,'Components > Component[name]');
const vars=()=>all(S.doc,'Variables > Variable').map(v=>val(v,'name'));
const body=d=>d.querySelector('View')?.firstElementChild;
const params=d=>[...new Set([...xml(body(d)).matchAll(/\$\{(\w+)\}/g)].map(m=>m[1]))];
const spec=(d,k)=>all(d,'Param').find(n=>val(n,'name')===k);
const fallback=(d,k)=>val(spec(d,k),'default',val(d,'default_'+k));
const put=(o,k,v)=>v===''?o.removeAttribute(k):o.setAttribute(k,v);
const choices=(list,current)=>list.map(v=>'<option '+(v===current?'selected':'')+' value="'+E(v)+'">'+E(v)+'</option>').join('');
const ident=/^[A-Za-z]\w{0,62}$/;
const make=(doc,tag,attrs={})=>{const n=doc.createElement(tag);for(const [k,v] of Object.entries(attrs))put(n,k,v);return n};
function token(k){return '$'+'{'+k+'}'}
function concrete(d){
    const root=body(d).cloneNode(true);
    for(const el of [root,...all(root,'*')]){
        for(const a of el.attributes)a.value=a.value.replace(/\$\{(\w+)\}/g,(_,k)=>fallback(d,k));
        const style=all(S.doc,'Styles > Style').find(t=>t.id===val(el,'style'));
        for(const source of [style,all(S.doc,'Theme > Style').find(t=>val(t,'target')===el.tagName)]){
            if(source)for(const a of source.attributes)if(!['id','target','basedOn'].includes(a.name)&&!el.hasAttribute(a.name))el.setAttribute(a.name,a.value);
        }
        for(const a of el.attributes)if(a.value.startsWith('$'))a.value=val(all(S.doc,'Theme > Color').find(c=>val(c,'name')===a.value.slice(1)),'value',a.value);
        for(const a of el.attributes){
            const m=a.value.match(/^\{\s*(\w+)\s*(?:(<=|>=|==|!=|<|>)\s*(-?\d+))?\s*\?\s*'(#[a-f\d]{6})'\s*:\s*'(#[a-f\d]{6})'\s*\}$/i);
            if(!m)continue;
            const v=S.values?.[m[1]]??val(all(S.doc,'Variables > Variable').find(t=>val(t,'name')===m[1]),'value');
            const x=v==='true'?1:v==='false'?0:+v,y=+m[3];
            a.value=({'<':x<y,'>':x>y,'<=':x<=y,'>=':x>=y,'==':x===y,'!=':x!==y}[m[2]]??!!x)?m[4]:m[5];
        }
    }
    root.setAttribute('x','0');root.setAttribute('y','0');
    return root;
}
function size(o){return ['width','height'].map((k,i)=>Math.max(1,Math.min(4096,+val(o,k)||[100,40][i])))}
function render(canvas,d,thumb=false){
    const root=concrete(d),[w,h]=size(root),screen=make(S.doc,'Screen',{bg:'#edf2fa',id:'partPreview'});
    screen.append(root);window.paintTemplate(canvas,screen,thumb,w,h);
    return root;
}
function panel(title,actions){
    const dlg=document.createElement('dialog');
    dlg.className='kit-design';
    dlg.innerHTML='<header><b>'+ic('box')+E(title)+'</b>'+actions+'<button data-close>取消</button><button class="primary" data-save>应用</button></header><section></section><footer role="status"></footer>';
    document.body.append(dlg);dlg.addEventListener('close',()=>dlg.remove());
    dlg.querySelector('[data-close]').onclick=()=>dlg.close();
    dlg.addEventListener('keydown',e=>e.stopPropagation());
    dlg.showModal();return dlg;
}
function field(title,key,v,type='text',list=null){
    const input='data-field="'+E(key)+'"';
    return '<label>'+E(title)+(list?'<select '+input+'>'+choices([...new Set([v,...list])],v)+'</select>':'<input '+input+' type="'+type+'" value="'+E(v)+'">')+'</label>';
}
function instance(d,key,x,y){
    const item=make(S.doc,val(d,'name'),{id:key,x,y});
    for(const k of params(d)){const v=fallback(d,k);if(!v)throw Error('请先填写参数默认值 '+k);put(item,k,v)}
    return item;
}
function testProject(d,ms,values){
    const doc=S.doc.cloneNode(true),p=doc.documentElement;
    for(const k of ['Screens','Timers','Animations'])p.querySelector(k)?.remove();
    const group=p.querySelector('Components')||make(doc,'Components');
    if(!group.parentElement)p.append(group);
    for(const old of all(group,'Component'))if(val(old,'name')===val(d,'name'))old.remove();
    group.append(doc.importNode(d,true));
    const [width,height]=size(concrete(d)),display=p.querySelector('Display');
    for(const [k,v] of Object.entries({width,height,bufferLines:Math.min(height,+val(display,'bufferLines',10)),rotation:0,exportMode:'ui'}))put(display,k,v);
    const screen=make(doc,'Screen',{id:'preview',bg:'#101828'}),screens=make(doc,'Screens',{startup:'preview'});
    screen.append(doc.importNode(instance(d,'sample',0,0),true));screens.append(screen);p.append(screens);
    for(const v of all(doc,'Variables > Variable'))if(values.has(val(v,'name')))put(v,'value',values.get(val(v,'name')));
    return host('componentProbe',{xml:xml(doc),ms});
}
function edit(src,fresh=false){
    if(!src||!body(src))return toast('请先将外部组件导入当前工程');
    const initial=S.doc,d=src.cloneNode(true),root=body(d),name=val(d,'name');
    const dlg=panel('组件设计  /  '+name,'<button data-undo>撤销</button><button data-preview>'+ic('play')+'独立仿真</button>');
    const q=s=>dlg.querySelector(s),info=t=>q('footer').textContent=t;
    q('section').innerHTML='<aside><h3>添加控件</h3><div class="kit-add"></div><h3>图层</h3><div class="kit-tree"></div></aside><main><div class="kit-board"><canvas></canvas><div class="kit-handles"></div></div></main><aside class="kit-properties"></aside>';
    const history=[],active=()=>all(d,'View *').filter(n=>Object.hasOwn(Widgets,n.tagName));
    let sel=root,drag,simulation=false,epoch=0;
    const values=new Map();
    const checkpoint=()=>{history.push(d.cloneNode(true));if(history.length>60)history.shift()};
    q('[data-undo]').onclick=()=>{
        const back=history.pop();if(!back)return;
        for(const a of [...d.attributes])d.removeAttribute(a.name);
        for(const a of back.attributes)put(d,a.name,a.value);
        root.replaceChildren(...body(back).childNodes);
        for(const a of [...root.attributes])root.removeAttribute(a.name);
        for(const a of body(back).attributes)put(root,a.name,a.value);
        for(const p of all(d,'Param'))p.remove();
        for(const p of all(back,'Param'))d.append(p);
        sel=root;simulation=false;refreshPart();
    };
    function add(kind){
        if(!ContainerKinds.includes(root.tagName))return info('请用矩形等容器作为根控件。单控件模板可直接编辑其属性。');
        checkpoint();
        let i=1;while(active().some(n=>n.id==='item'+i))i++;
        const m=Widgets[kind],[w,h]=size(concrete(d));
        const node=make(S.doc,kind,{id:'item'+i,x:8,y:8,width:Math.min(m.w,w),height:Math.min(m.h,h)});
        if(m.fields.includes('text'))put(node,'text',m.title);
        for(const [k,v] of Object.entries(SglPresets[kind]||{}))put(node,k,v);
        root.append(node);sel=node;refreshPart();
    }
    const kinds=Object.keys(Widgets).filter(k=>!specialWidgetKinds.has(k));
    q('.kit-add').innerHTML='<select>'+kinds.map(k=>'<option value="'+k+'">'+E(Widgets[k].title)+' · '+k+'</option>').join('')+'</select><button>＋ 添加</button>';
    q('.kit-add button').onclick=()=>add(q('.kit-add select').value);
    function redraw(){
        const live=render(q('canvas'),d),[w,h]=size(live),stage=q('main'),zoom=Math.max(.03,Math.min(2,(stage.clientWidth-60)/w,(stage.clientHeight-60)/h));
        const board=q('.kit-board');board.style.width=w*zoom+'px';board.style.height=h*zoom+'px';
        const nodes=active(),targets=q('.kit-handles');targets.replaceChildren();
        [live,...all(live,'*').filter(n=>Object.hasOwn(Widgets,n.tagName))].forEach((node,i)=>{
            let x=0,y=0;for(let n=node;n&&n.tagName!=='Screen';n=n.parentElement){x+=+val(n,'x')||0;y+=+val(n,'y')||0}
            const [width,height]=size(node),el=document.createElement('div');
            el.dataset.layer=i;el.className=nodes[i]===sel?'picked':'';
            el.style.cssText='left:'+x*zoom+'px;top:'+y*zoom+'px;width:'+width*zoom+'px;height:'+height*zoom+'px';
            if(nodes[i]===sel)el.innerHTML='<i></i>';
            el.onpointerdown=e=>{
                if(e.button!==0)return;
                sel=nodes[i];const resize=e.target.tagName==='I';
                drag={resize,zoom,x:e.clientX,y:e.clientY,left:+val(node,'x')||0,top:+val(node,'y')||0,width,height};
                targets.setPointerCapture(e.pointerId);redraw();properties();layers();
            };targets.append(el);
        });
        q('[data-undo]').disabled=!history.length;
    }
    q('.kit-handles').onpointermove=e=>{
        if(!drag||simulation)return;
        const dx=Math.round((e.clientX-drag.x)/drag.zoom),dy=Math.round((e.clientY-drag.y)/drag.zoom);
        if(!drag.changed&&(dx||dy)){checkpoint();drag.changed=true}
        if(!drag.changed)return;
        const attrs=drag.resize?{width:Math.max(1,Math.min(4096,drag.width+dx)),height:Math.max(1,Math.min(4096,drag.height+dy))}:sel===root?{}:{x:drag.left+dx,y:drag.top+dy};
        for(const [k,v] of Object.entries(attrs))if(!/[{]/.test(val(sel,k)))put(sel,k,v);
        redraw();
    };
    q('.kit-handles').onlostpointercapture=()=>{drag=null;properties()};
    function layers(){
        q('.kit-tree').innerHTML=active().map((o,i)=>'<button data-index="'+i+'" class="'+(sel===o?'chosen':'')+'">'+ic(Widgets[o.tagName].icon)+E(o===root?'根 · '+Widgets[o.tagName].title:o.id||o.tagName)+'</button>').join('');
        for(const b of all(q('.kit-tree'),'button'))b.onclick=()=>{sel=active()[+b.dataset.index];refreshPart()};
    }
    function properties(){
        const pane=q('.kit-properties'),scroll=pane.scrollTop;
        const meta=Widgets[sel.tagName];
        let html='<h3>'+E(meta.title)+' · '+E(sel.id||'根控件')+'</h3>';
        const keys=[...(sel===root?[]:['x','y']),'width','height',...meta.fields,...(meta.bind?['bind']:[]),...(sel.tagName==='Canvas'?['painter']:[])];
        const titles={x:'X',y:'Y',width:'宽度',height:'高度',color:'颜色',bg:'背景色',font:'字体',text:'文字',radius:'圆角',alpha:'不透明度',bind:'数据绑定',value:'数值',min:'最小值',max:'最大值',format:'显示格式',painter:'C 绘制函数后缀',align:'对齐',borderWidth:'边框宽度',borderColor:'边框颜色',variant:'绘制方式',src:'图片资源',decimals:'小数位'};
        for(const k of new Set(keys)){
            const v=val(sel,k),list=k==='bind'?['',...vars()]:k==='font'?['','consolas14','consolas24','consolas32','song23',...all(S.doc,'Fonts > Font').map(n=>n.id)]:k==='src'?['',...all(S.doc,'Images > Image').map(n=>n.id)]:k==='variant'?['','classic','modern']:null;
            html+='<div class="kit-property">'+field(titles[k]||k,k,v,'text',list)+'<button data-expose-key="'+E(k)+'" title="开放为组件参数">↗</button></div>';
        }
        html+='<button data-call>＋ 开放点击回调</button>'+(sel===root?'':'<button data-delete>删除图层</button>');
        html+='<h3>对外参数</h3>';
        for(const k of params(d)){
            const rule=spec(d,k),type=val(rule,'type','string');
            html+='<fieldset data-parameter="'+E(k)+'"><legend>'+E(k)+'</legend><select data-type>'+
                Object.entries({string:'字符串',int:'整数',bool:'布尔',binding:'数据绑定',color:'颜色',enum:'枚举',event:'事件回调'}).map(([v,t])=>'<option value="'+v+'" '+(v===type?'selected':'')+'>'+t+'</option>').join('')+'</select>'+
                field('默认值','default',fallback(d,k),'text',type==='binding'?vars():type==='bool'?['true','false']:null)+
                (type==='int'?field('下限','min',val(rule,'min'),'number')+field('上限','max',val(rule,'max'),'number'):type==='enum'?field('选项，用 | 分隔','options',val(rule,'options')):'')+'</fieldset>';
        }
        html+='<h3>组件信息</h3>'+field('分类','category',val(d,'category','未分类'))+field('版本','revision',val(d,'revision','1.0.0'));
        pane.innerHTML=html;pane.scrollTop=scroll;
        const ensure=(key,type)=>{
            let p=spec(d,key);
            if(!p){p=make(S.doc,'Param',{name:key,type,default:fallback(d,key)});d.append(p)}
            return p;
        };
        function expose(k){
            const key=prompt('对外参数名（英文字母开头）',k==='call'?'onClick':k==='width'||k==='height'?'part'+k:k);
            if(key===null)return;
            if(!ident.test(key)||['id','x','y','width','height'].includes(key)||params(d).includes(key))return info('参数名无效或已存在。');
            const value=k==='call'?'on_'+name:val(sel,k);
            if(!value||value.includes('$'+'{'))return info('请先填写具体属性值，再开放为参数。');
            checkpoint();
            if(k==='call'){
                put(sel,'clickable','true');
                let event=sel.querySelector(':scope > Event[type="clicked"]');
                if(!event){event=make(S.doc,'Event',{type:'clicked'});sel.append(event)}
                event.append(make(S.doc,'Call',{function:token(key)}));
            }else put(sel,k,token(key));
            put(d,'default_'+key,value);
            ensure(key,k==='call'?'event':k==='bind'?'binding':/^(#|\$)/.test(value)?'color':/^-?\d+$/.test(value)?'int':'string');
            refreshPart();q('[data-parameter="'+key+'"]').scrollIntoView({block:'nearest'});
        }
        pane.querySelector('[data-call]').onclick=()=>expose('call');
        for(const b of all(pane,'[data-expose-key]'))b.onclick=()=>expose(b.dataset.exposeKey);
        if(sel!==root)q('[data-delete]').onclick=()=>{checkpoint();sel.remove();sel=root;refreshPart()};
        for(const control of all(pane,'[data-field],[data-type]'))control.onchange=()=>{
            checkpoint();
            const k=control.dataset.field,box=control.closest('fieldset');
            if(box){
                const key=box.dataset.parameter,p=ensure(key,'string');
                if(!k){put(p,'type',control.value);properties()}
                else{put(p,k,control.value);if(k==='default')put(d,'default_'+key,control.value)}
            }else put(k==='category'||k==='revision'?d:sel,k,control.value);
            redraw();
        };
    }
    function clean(){
        const used=params(d);
        for(const p of all(d,'Param'))if(!used.includes(val(p,'name')))p.remove();
    }
    function refreshPart(){
        simulation=false;epoch++;dlg.classList.remove('show-sim');q('[data-preview]').textContent='独立仿真';
        layers();properties();redraw();info('拖动图层调整位置，拖动右下角调整尺寸。↗ 将属性开放给实例。');
    }
    const preview=document.createElement('img');q('main').append(preview);
    async function simulate(){
        if(simulation){refreshPart();return}
        clean();simulation=true;dlg.classList.add('show-sim');q('[data-preview]').textContent='返回设计';
        const pane=q('.kit-properties');
        pane.innerHTML='<h3>独立仿真</h3>'+field('推进时间（ms）','ms',500,'number')+all(S.doc,'Variables > Variable').filter(v=>!['string','array'].includes(val(v,'type'))).map(v=>field(val(v,'name'),val(v,'name'),values.get(val(v,'name'))??val(v,'value'))).join('')+'<button data-run>重新运行</button><div class="kit-budget"></div>';
        q('[data-run]').onclick=async()=>{
            const run=++epoch;info('正在生成并渲染独立工程…');q('[data-run]').disabled=true;
            const inputs=all(pane,'input');for(const input of inputs.slice(1))values.set(input.dataset.field,input.value);
            try{
                const result=await testProject(d,+inputs[0].value,values);
                if(run!==epoch||!dlg.open)return;
                preview.src=result.src;
                q('.kit-budget').innerHTML='<h3>单实例工程预算</h3>'+Object.entries({assetBytes:'资源数据',staticBytes:'静态数据',heapBytes:'堆预留',bufferBytes:'显示缓冲'}).map(([k,t])=>'<p>'+t+'　'+E(result.budget[k])+' B</p>').join('');
                info('原生仿真完成。按组件尺寸和当前工程变量估算，未计固件代码、栈与对齐。');
            }catch(e){info(e.message)}finally{if(run===epoch)q('[data-run]').disabled=false}
        };
        q('[data-run]').click();
    }
    q('[data-preview]').onclick=simulate;
    q('[data-save]').onclick=async()=>{
        if(initial!==S.doc||(!fresh&&!src.parentNode))return info('工程已变化，请关闭后重新打开。');
        clean();
        const draft=S.doc.cloneNode(true);
        if(fresh)group(draft,'Components').append(draft.importNode(d,true));
        else all(draft,'Components > Component').find(c=>val(c,'name')===name).replaceWith(draft.importNode(d,true));
        q('[data-save]').disabled=true;
        try{
            await host('componentValidate',{xml:xml(draft),name});
            if(initial!==S.doc)throw Error('工程已变化，请重新打开。');
            if(fresh)group(S.doc,'Components').append(d);else src.replaceWith(d);
            if(await commit()){dlg.close();toast('已更新 '+name+' 的模板和实例')}
            else info('工程校验失败，未应用本次修改。');
        }catch(e){info(e.message)}finally{q('[data-save]').disabled=false}
    };
    const ro=new ResizeObserver(()=>{if(dlg.open&&!simulation)redraw()});ro.observe(q('main'));
    dlg.addEventListener('close',()=>{epoch++;ro.disconnect()});
    refreshPart();
}
function shelf(handle){
    const list=defs();
    const scroll=document.querySelector('#left .scroll');
    const count=document.querySelector('#visibleKinds');
    const search=document.querySelector('#left .ins-search input');
    const category=document.createElement('select');category.className='part-category';
    category.innerHTML=choices(['全部分类',...new Set(list.map(d=>val(d,'category','未分类')))],'全部分类');
    const create=document.createElement('button');create.textContent='＋ 新建组件';create.className='wide';
    create.onclick=()=>{
        const name=prompt('组件名称（英文字母开头）','MyCard');
        if(name===null)return;
        if(!ident.test(name)||Object.hasOwn(Widgets,name)||defs().some(d=>val(d,'name')===name))return toast('名称无效或已被使用');
        const d=make(S.doc,'Component',{name,category:'未分类',revision:'1.0.0'}),v=make(S.doc,'View');
        v.append(make(S.doc,'Rect',{width:320,height:180,bg:'#18283E',radius:14}));d.append(v);edit(d,true);
    };
    function show(){
        scroll.replaceChildren(category,create);let n=0;
        for(const d of list){
            const name=val(d,'name'),cat=val(d,'category','未分类');
            if(category.selectedIndex&&cat!==category.value||!(name+' '+cat).toLowerCase().includes(search.value.trim().toLowerCase()))continue;
            const el=document.createElement('div');el.className='part-card';el.draggable=true;
            el.innerHTML='<canvas></canvas><div><b>'+E(name)+'</b><small>'+E(cat)+' · '+E(val(d,'revision','1.0.0'))+'</small></div><button title="编辑模板">'+ic('code')+'</button>';
            el.ondragstart=e=>{e.dataTransfer.setData('application/x-sgl-component',name);e.dataTransfer.effectAllowed='copy'};
            el.onclick=e=>e.target.closest('button')?edit(d):handle(name,24,24);
            scroll.append(el);n++;try{render(el.querySelector('canvas'),d,true)}catch{el.querySelector('canvas').hidden=true}
        }
        count.textContent=n;
        if(!n)scroll.insertAdjacentHTML('beforeend','<p class="muted">没有匹配的内联组件。可从复用库导入，或在画布上框选控件制作。</p>');
    }
    search.value='';search.placeholder='搜索名称或分类';search.oninput=category.onchange=show;
    const bottom=document.querySelector('#left .bottom');
    bottom.innerHTML='<button>管理收藏与导入</button>';bottom.firstChild.onclick=window.openParts;
    show();
}
function download(filename,text){
    const a=document.createElement('a');a.download=filename;
    a.href=URL.createObjectURL(new Blob([text],{type:'application/xml'}));a.click();setTimeout(()=>URL.revokeObjectURL(a.href),30000);
}
function parse(text){
    if(text.length>24*1024*1024||/<!DOCTYPE/i.test(text))throw Error('文件过大或含 DTD');
    const doc=new DOMParser().parseFromString(text,'application/xml');
    if(doc.querySelector('parsererror'))throw Error('XML 不完整');
    return doc.documentElement;
}
function group(doc,name){
    let el=doc.documentElement.querySelector(':scope > '+name);
    if(!el){el=doc.createElement(name);doc.documentElement.append(el)}
    return el;
}
async function pack(item){
    const doc=document.implementation.createDocument(null,'ComponentBundle');
    const bundle=doc.documentElement;put(bundle,'format','1');
    bundle.append(doc.importNode(item,true));
    // Follow transitive references without embedding unrelated application screens.
    const pending=all(S.doc,'Components > Component[name], Styles > Style[id], Images > Image, Fonts > Font, Variables > Variable, Theme > Color, Theme > Style');
    const done=new Set([item]),files=[];
    let changed=true;
    while(changed){
        changed=false;
        const refs=new Set();
        for(const el of all(bundle,'*')){
            refs.add(el.tagName);
            for(const a of el.attributes){
                if(['name','id','category','revision','type','text','format','options','function'].includes(a.name))continue;
                if(a.name==='src'&&['Image','Font'].includes(el.tagName)&&el.parentElement.tagName===el.tagName+'s')continue;
                for(const m of a.value.replace(/\$\{\w+\}/g,'').matchAll(/[A-Za-z_]\w*/g))refs.add(m[0]);
            }
        }
        for(const r of pending){
            if(done.has(r))continue;
            const key=val(r,'id',val(r,'name',val(r,'target')));
            if(!refs.has(key))continue;
            done.add(r);changed=true;
            group(doc,r.parentElement.tagName).append(doc.importNode(r,true));
            if(['Image','Font'].includes(r.tagName)&&!val(r,'src').startsWith('system:'))files.push(r.tagName+'/'+key);
        }
    }
    if(files.length){
        if(!confirm('导出包将包含 '+files.length+' 个图片或字体文件。请确认你有权分发这些文件。'))return;
        const res=await host('componentAssets',{keys:files});
        for(const [key,content] of Object.entries(res.files)){
            const n=make(doc,'File',{key});n.textContent=content;bundle.append(n);
        }
    }
    download(val(item,'name')+'.sglpart',xml(doc));
}
async function unpack(text){
    const bundle=parse(text);
    if(bundle.tagName!=='ComponentBundle'||val(bundle,'format')!=='1')throw Error('不支持的组件包');
    const doc=S.doc.cloneNode(true),main=bundle.querySelector(':scope > Component'),name=val(main,'name');
    if(!main||!ident.test(name)||Object.hasOwn(Widgets,name)||!body(main))throw Error('组件定义无效');
    const old=all(doc,'Components > Component').find(x=>val(x,'name')===name);
    if(old&&!confirm('将 '+name+' 从 '+val(old,'revision','1.0.0')+' 更新到 '+val(main,'revision','1.0.0')+'？工程中的实例将同步更新。'))return;
    const files={},extensions={},entries=new Map();
    for(const section of ['Variables','Theme','Styles','Components','Fonts','Images']){
        for(const n of all(bundle,':scope > '+section+' > *')){
            const key=val(n,'id',val(n,'name',val(n,'target')));
            if(!({Variables:['Variable'],Theme:['Style','Color'],Styles:['Style'],Components:['Component'],Fonts:['Font'],Images:['Image']}[section].includes(n.tagName)))throw Error('不支持的依赖类型');
            if(!ident.test(key)||n.tagName==='Component'&&n.hasAttribute('src')||n.tagName==='Style'&&n.hasAttribute('src'))throw Error('组件依赖无效');
            const found=all(doc,section+' > *').find(x=>x.tagName===n.tagName&&val(x,'id',val(x,'name',val(x,'target')))===key);
            if(found){
                if(section==='Variables'&&val(found,'type')===val(n,'type'))continue;
                if(xml(found)===xml(n))continue;
                if(['Fonts','Images'].includes(section)&&!val(n,'src').startsWith('system:')){
                    const current=await host('componentAssets',{keys:[n.tagName+'/'+key]});
                    const file=all(bundle,'File').find(f=>val(f,'key')===n.tagName+'/'+key);
                    if(file&&current.files[n.tagName+'/'+key]===file.textContent)continue;
                }
                throw Error('存在不同的同名依赖，请先处理 '+key);
            }
            const copy=doc.importNode(n,true);
            if(['Fonts','Images'].includes(section)&&!(section==='Fonts'&&val(n,'src').startsWith('system:'))){
                const id=n.tagName+'/'+key,f=all(bundle,'File').find(o=>val(o,'key')===id);
                if(!f)throw Error('缺少文件 '+key);
                entries.set(id,copy);files[id]=f.textContent;extensions[id]=val(n,'src').match(/\.\w+$/)?.[0]||'';
            }
            group(doc,section).append(copy);
        }
    }
    if(main.hasAttribute('src'))throw Error('主组件不能引用外部模板');
    const copy=doc.importNode(main,true);
    if(old)old.replaceWith(copy);else group(doc,'Components').append(copy);
    if(entries.size){
        const res=await host('componentFiles',{files,extensions});
        for(const [key,n] of entries)put(n,'src',res.paths[key]);
    }
    S.doc=doc;if(await commit()){window.openParts();toast('已导入 '+name)}
}
const palettes={
    '工业暗色':['#101A29','#1B2B40','#46E5C9','#E7F2FF','#415978','#0A1B2A'],
    '日间浅色':['#F3F6FC','#FFFFFF','#2563EB','#183052','#C4D4EA','#FFFFFF'],
    '薄荷':['#E8F8F4','#F9FFFD','#117F72','#123936','#AAD8CE','#FFFFFF']
};
function theme(){
    const dlg=panel('工程主题与规范','<button data-load>导入主题</button><button data-out>导出主题</button>');
    dlg.classList.add('kit-theme');
    const q=s=>dlg.querySelector(s),section=q('section'),initial=S.doc;
    const refs=all(S.doc,'[style],[basedOn]').map(n=>[val(n,'style',val(n,'basedOn')),n.closest('Screen,Component'),n]);
    section.innerHTML='<aside><h3>主题</h3>'+Object.entries(palettes).map(([name,c])=>'<button data-scheme="'+name+'">'+name+'<span>'+c.map(v=>'<i style="background:'+v+'"></i>').join('')+'</span></button>').join('')+'</aside><main><div class="kit-sample"><small>ENERGY　/　01</small><h2>电池电压</h2><strong>52.68 V</strong><p>当前电量　86%</p><div></div><button>查看详情</button></div></main><aside><h3>全局规范</h3>'+
        field('默认字体','font','','text',['','consolas14','consolas24','song23',...all(S.doc,'Fonts > Font').map(o=>o.id)])+
        field('圆角 px','radius',8,'number')+field('布局间距 px','gap',8,'number')+
        '<label><input type="checkbox" data-over>同步覆盖控件显式配色和规范</label><label><input type="checkbox" data-runtime>日夜切换 · nightMode</label><p>默认保留局部覆盖。日夜模式使用布尔变量，作用于支持动态颜色的基础控件。</p><h3>共享样式引用 · '+refs.length+'</h3>'+
        refs.map(([s,p,o])=>'<p>'+E(s)+' → '+E(val(p,'name',p?.id))+' / '+E(o.id||o.tagName)+'</p>').join('')+'</aside>';
    let selected='工业暗色',loaded=null;
    function choose(name){
        selected=name;loaded=null;
        const [bg,card,accent,ink,muted,contrast]=palettes[name];
        for(const b of all(dlg,'[data-scheme]'))b.classList.toggle('chosen',b.dataset.scheme===name);
        q('main').style.cssText='background:'+bg+';--card:'+card+';--accent:'+accent+';--ink:'+ink+';--muted:'+muted+';--contrast:'+contrast;
        q('footer').textContent='应用到整个工程，引用相同样式的组件和页面会同步更新。';
    }
    for(const b of all(dlg,'[data-scheme]'))b.onclick=()=>choose(b.dataset.scheme);
    choose(selected);
    q('[data-out]').onclick=()=>{const theme=S.doc.querySelector('Theme');if(theme)download('theme.xml',xml(theme));else q('footer').textContent='请先应用主题'};
    q('[data-load]').onclick=()=>{
        const input=document.createElement('input');input.type='file';input.accept='.xml';
        input.onchange=async()=>{try{const n=parse(await input.files[0].text());if(n.tagName!=='Theme')throw Error('文件根节点应为 Theme');loaded=n;q('footer').textContent='已读取 '+input.files[0].name+'，应用后替换工程主题。'}catch(e){q('footer').textContent=e.message}};
        input.click();
    };
    q('[data-save]').onclick=async()=>{
        try{
            if(initial!==S.doc)throw Error('工程已变化，请重新打开主题设置。');
            const doc=S.doc.cloneNode(true),t=group(doc,'Theme');
            if(loaded){
                if(xml(loaded).includes('{nightMode ?')){
                    const list=group(doc,'Variables'),v=all(list,'Variable').find(n=>val(n,'name')==='nightMode');
                    if(v&&val(v,'type')!=='bool')throw Error('nightMode 已被其他变量占用');
                    if(!v)list.append(make(doc,'Variable',{name:'nightMode',type:'bool',value:'false'}));
                }
                t.replaceWith(doc.importNode(loaded,true));
            }
            else{
                const over=q('[data-over]').checked,runtime=q('[data-runtime]').checked;
                if(over&&!confirm('将同步改写页面和组件内显式的静态配色、字体、布局间距和圆角。继续应用？'))return;
                const value=k=>q('[data-field="'+k+'"]').value;
                if(runtime){
                    const list=group(doc,'Variables'),existing=all(list,'Variable').find(v=>val(v,'name')==='nightMode');
                    if(existing&&val(existing,'type')!=='bool')throw Error('nightMode 已被其他变量占用');
                    if(!existing)list.append(make(doc,'Variable',{name:'nightMode',type:'bool',value:selected==='工业暗色'?'true':'false'}));
                }
                for(const k of ['Screen',...Object.keys(Widgets).filter(k=>!specialWidgetKinds.has(k))]){
                    const fields=k==='Screen'?['bg']:Widgets[k].fields;
                    const channel=['Button','Slider','Switch','Progress','Arc','Chart','Gauge','Battery','Led','BarChart','Scope','Spinner','Line','Circle','Ring','Curve','Polygon','Icon'].includes(k);
                    const map={bg:k==='Screen'?0:k==='Button'?2:['Slider','Progress','Switch'].includes(k)?4:1,color:k==='Button'?5:channel?2:3,
                        knobColor:3,gridColor:4,axisColor:3,pointerColor:3,scaleColor:4,highColor:2,textColor:3,selectedColor:2};
                    const data={};
                    for(const [key,index] of Object.entries(map))if(fields.includes(key)){
                        if(key==='bg'&&['Label','Image','Icon','Line','Curve','Polygon'].includes(k))continue;
                        const dynamic=runtime&&['Label','Button','Rect','Progress','Slider','Switch','Arc'].includes(k)&&['bg','color'].includes(key);
                        data[key]=dynamic?"{nightMode ? '"+palettes['工业暗色'][index]+"' : '"+palettes['日间浅色'][index]+"'}":palettes[selected][index];
                    }
                    if(fields.includes('font')&&value('font'))data.font=value('font');
                    if(fields.includes('radius'))data.radius=value('radius');
                    if(k==='Button'&&!runtime){data.pressedBg=palettes[selected][3];data.pressedColor=palettes[selected][1]}
                    if(!Object.keys(data).length)continue;
                    let style=all(t,'Style').find(n=>val(n,'target')===k);
                    if(!style){style=make(doc,'Style',{target:k});t.append(style)}
                    for(const [key,v] of Object.entries(data))put(style,key,v);
                    if(over)for(const n of all(doc,'Screens '+k+',Components View '+k)){
                        if(n.hasAttribute('src')&&k==='Screen')continue;
                        for(const [key,v] of Object.entries(data))if(!val(n,key).includes('{')||val(n,key).startsWith('{nightMode ?'))put(n,key,v);
                    }
                }
                for(const n of all(doc,'[layout]'))if(over||!n.hasAttribute('gap'))put(n,'gap',value('gap'));
            }
            await host('componentValidate',{xml:xml(doc)});
            if(initial!==S.doc)throw Error('工程已变化');
            S.doc=doc;if(await commit())dlg.close();
        }catch(e){q('footer').textContent=e.message}
    };
}
window.ComponentKit={edit,theme,pack,unpack,shelf,instance,params,spec,fallback};
})();
