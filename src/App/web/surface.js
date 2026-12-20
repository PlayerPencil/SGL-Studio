// PanelStudio page rail, hit targets and stage adapted to expanded SGL XML.
(() => {
'use strict';
const kinds=Object.fromEntries(Object.entries(Widgets).map(([k,m])=>[k,[m.title,m.icon,m.w,m.h]]));
const enabled=(o,k,d=false)=>['1','true'].includes(attr(o,k,String(d)));
const visible=o=>{for(let p=o;p;p=p.parentElement)if(!enabled(p,'visible',true))return false;return true;};
const $id=id=>document.getElementById(id), attr=(o,k,d='')=>o?.getAttribute(k)??d;
const num=(o,k,d=0)=>Number(attr(o,k,d)), clamp=(x,l,h)=>Math.max(l,Math.min(x,h)), id=o=>attr(o,'id');
const pages=()=>[...S.model.querySelectorAll('Screens > Screen')], page=()=>pages().find(p=>id(p)===S.page)||pages()[0];
const source=()=>[...S.doc.querySelectorAll('Screens > Screen')].find(p=>id(p)===S.page);
const widgets=p=>[...(p?.querySelectorAll('*')||[])].filter(o=>Object.hasOwn(kinds,o.tagName));
const find=(p,key)=>[...(p?.querySelectorAll('[id]')||[])].find(o=>id(o)===key);
const selected=()=>find(source(),S.sel);
const bounds=o=>{
    let x=num(o,'x'),y=num(o,'y');
    for(let p=o.parentElement;ContainerKinds.includes(p?.tagName);p=p.parentElement){x+=num(p,'x');y+=num(p,'y')}
    if(S.mode==='sim'&&S.moves){
        for(let p=o;p&&p.tagName!=='Screen';p=p.parentElement){
            const delta=S.moves[id(o.closest('Screen'))+'/'+id(p)];if(delta){x+=delta[0];y+=delta[1];}
        }
    }
    return [x,y,num(o,'width'),num(o,'height')];
};
let W=0,H=0,z=1,pan=[0,0],drag=null,observer=null,lastPage='',lastDoc=null;
const images=new Map(),fonts=new Map(),lastFrames=new Map();
let fontSeq=0,assetFrame=0,refreshRail=false;
function repaintAssets(rail){
    refreshRail||=rail;
    if(assetFrame)return;
    assetFrame=requestAnimationFrame(()=>{
        assetFrame=0;
        if(S.model&&!drag){
            paint($id('frame'),page());
            if(refreshRail&&S.nav==='pages')renderLeft();
        }
        refreshRail=false;
    });
}
window.installFonts=files=>{
    for(const [src,entry] of fonts)if(files[src]!==entry.data){
        document.fonts.delete(entry.face);fonts.delete(src);
    }
    for(const [src,data] of Object.entries(files)){
        if(fonts.has(src))continue;
        const family='studioFont'+(++fontSeq);
        const face=new FontFace(family,Uint8Array.from(atob(data),ch=>ch.charCodeAt(0)));
        fonts.set(src,{face,data,family});
        document.fonts.add(face);
        face.load().then(()=>repaintAssets(true)).catch(()=>log('error','预览字体加载失败 '+src));
    }
};
window.canvasFont=(def,size,name='')=>{
    const src=attr(def,'src'),entry=fonts.get(src);
    const family=entry?.family||(src.startsWith('system:')?src.slice(7):name.startsWith('consolas')?'Consolas':'Microsoft YaHei');
    return (attr(def,'weight')==='bold'?'bold ':'')+size+'px '+JSON.stringify(family)+', "Microsoft YaHei UI", sans-serif';
};
function imageFor(key){
    const src=S.images?.[key];if(!src)return null;
    if(images.get(key)?.projectSource!==src){
        const im=new Image();images.set(key,im);
        im.projectSource=src;im.onload=()=>repaintAssets(S.mode!=='sim');
        im.src=src;
    }
    const image=images.get(key);
    return image.complete&&image.naturalWidth?image:null;
}
function value(o){
    const bound=attr(o,'bind');
    const v=S.values?.[bound]??attr(o,'value',0);
    return v==='true'?1:v==='false'?0:Number(v);
}
function box(c,x,y,w,h,color,r=0){
    if(w<=0||h<=0)return;
    c.beginPath();c.roundRect(x,y,w,h,Math.max(0,r));c.fillStyle=color;c.fill();
}
function stateInk(o,k,fallback){
    const channels=SglChannels[o.tagName];
    if(!channels?.includes(k))return attr(o,k,fallback);
    const field=state=>o.getAttribute(stateField(state,k));
    const current=id(o.closest('Screen'))===S.page;
    if(S.mode==='design'&&current&&S.statePreview?.page===S.page&&S.statePreview.id===id(o))return field(S.statePreview.state)??attr(o,k,fallback);
    if(S.mode==='sim'&&current){
        // Static conditions are resolved by the host. Press and focus are pointer-local.
        if(!enabled(o,'enabled',true)&&field('Disabled'))return field('Disabled');
        if(enabled(o,'error')&&field('Error'))return field('Error');
        if(enabled(o,'warning')&&field('Warning'))return field('Warning');
        if(drag?.sim&&drag.page===S.page&&id(drag.o)===id(o)){
            if(field('Pressed'))return field('Pressed');
            if(field('Editing'))return field('Editing');
        }
        if(focused===id(o)&&editing&&field('Editing'))return field('Editing');
        if(focused===id(o)&&field('Focused'))return field('Focused');
    }
    return attr(o,k,fallback);
}
function drawWidget(c,o){
    const kind=o.tagName,[x,y,w,h]=bounds(o),modern=attr(o,'variant')==='modern';
    const radius=num(o,'radius',modern&&kind==='Button'?Math.min(12,Math.floor(h/4)):0);
    const isFocused=modern&&id(o.closest('Screen'))===S.page&&(S.mode==='sim'?focused===id(o):S.statePreview?.id===id(o)&&S.statePreview.state==='Focused');
    const bg=stateInk(o,'bg',({Button:'#2563EB',Rect:'#1E293B',Label:'transparent'})[kind]||'#334155');
    const color=stateInk(o,'color',['Button','Label','Line'].includes(kind)?'#FFF':'#14B8A6');
    const low=num(o,'min'),high=num(o,'max',100),ratio=v=>clamp((v-low)/Math.max(1,high-low),0,1),v=value(o);
    if(!visible(o))return;
    c.save();
    for(let p=o.parentElement;ContainerKinds.includes(p?.tagName);p=p.parentElement){
        c.beginPath();c.rect(...bounds(p));c.clip();c.globalAlpha*=num(p,'alpha',255)/255;
    }
    c.globalAlpha*=num(o,'alpha',255)/255;
    c.translate(x,y);if(kind!=='Line'){c.beginPath();c.rect(0,0,w,h);c.clip();}
    const pixmap=imageFor(attr(o,'pixmap'));
    const depth=Math.min(h-1,num(o,'shadowSize',modern&&kind==='Button'&&!pixmap?2:0)),face=h-depth;
    function rim(height,r,t,ink){
        if(w<=t||height<=t)return;
        c.beginPath();c.roundRect(t/2,t/2,w-t,height-t,Math.max(0,r-t/2));
        c.lineWidth=t;c.strokeStyle=ink;c.stroke();
    }
    const base=()=>{
        c.save();c.globalAlpha*=num(o,'mainAlpha',255)/255;
        if(depth)box(c,0,depth,w,face,attr(o,'shadowColor','#000000'),radius);
        let fill=bg;
        if(attr(o,'gradientColor')||modern&&kind==='Button'){
            fill=c.createLinearGradient(0,0,0,face);
            const bottom=attr(o,'gradientColor')||bg.replace(/[a-fA-F0-9]{2}/g,byte=>Math.round(parseInt(byte,16)*.86).toString(16).padStart(2,'0'));
            fill.addColorStop(0,bg);fill.addColorStop(1,bottom);
        }
        box(c,0,0,w,face,fill,radius);if(pixmap)c.drawImage(pixmap,0,0,w,face);c.restore();
    };
    switch(kind){
    case 'Rect':base();break;
    case 'Label':case 'Button':{
        base();
        if(modern&&(isFocused||!num(o,'borderWidth')))rim(face,radius,isFocused?2:1,isFocused?'#FFFFFFD7':'#FFFFFF38');
        const font=attr(o,'font','consolas24'),def=[...S.model.querySelectorAll('Fonts > Font')].find(f=>id(f)===font);
        const fs=num(def,'size',Number(font.match(/\d+$/)?.[0])||24);
        c.font=canvasFont(def,fs,font);
        c.fillStyle=color;c.textAlign='center';c.textBaseline='middle';
        const raw=S.values?.[attr(o,'bind')],places=Math.min(8,Math.max(0,num(o,'decimals')));
        const text=o.hasAttribute('bind')?typeof raw==='string'?raw:attr(o,'format','%d').replace(/%[%du]/g,m=>m==='%%'?'%':(v/10**places).toFixed(places)):attr(o,'text');
        c.textAlign=attr(o,'align','center');
        const left=({left:0,center:w/2,right:w})[c.textAlign]+num(o,'offsetX');
        c.fillText(text,left,face/2);break;
    }
    case 'Switch':{
        const margin=modern?Math.min(Math.floor((h-1)/2),num(o,'knobMargin',4)+num(o,'borderWidth')):num(o,'knobMargin',Math.min(4,h/6));box(c,0,0,w,h,v?color:bg,num(o,'radius',h/2));
        if(pixmap)c.drawImage(pixmap,0,0,w,h);
        const kx=(v?w-h:0)+margin,diameter=h-2*margin;
        if(modern){
            if(isFocused||!num(o,'borderWidth'))rim(h,num(o,'radius',h/2),isFocused?2:1,isFocused?'#FFFFFFD7':'#FFFFFF2E');
            box(c,kx,margin+1,diameter,diameter,'#00000050',h/2);
        }
        box(c,kx,margin,diameter,diameter,stateInk(o,'knobColor','#fff'),modern?h/2:num(o,'radius',h/2));
        if(modern&&v&&diameter>=8)box(c,kx+diameter*.3,margin+diameter*.3,diameter*.4,diameter*.4,color,h/2);
        break;
    }
    case 'Slider':case 'Progress':{
        const vertical=attr(o,'direction')==='vertical',len=vertical?h:w,cross=vertical?w:h;
        c.save();if(vertical){c.translate(0,h);c.rotate(-Math.PI/2);}
        if(modern&&kind==='Slider'){
            const th=Math.min(cross,num(o,'thickness',Math.max(4,Math.floor(cross/5))));
            const r=Math.max(1,Math.floor(Math.min(cross,len)/2)-2),knob=clamp(Math.floor(len*ratio(v))-num(o,'borderWidth'),r+1,len-r-2);
            const ring=Math.min(isFocused?4:2,r-1);
            box(c,r+1,(cross-th)/2,len-2*r-2,th,bg,num(o,'radius',th/2));
            box(c,r+1,(cross-th)/2,knob-r-1,th,color,num(o,'radius',th/2));
            box(c,knob-r,cross/2-r,r*2,r*2,color,r);
            box(c,knob-r+ring,cross/2-r+ring,(r-ring)*2,(r-ring)*2,stateInk(o,'knobColor','#fff'),r);
            c.restore();break;
        }
        const slider=kind==='Slider',th=num(o,'thickness',slider?cross*.35:cross),left=slider?cross/2:0;
        const p=left+(len-2*left)*ratio(v),gap=num(o,'fillGap'),margin=num(o,'knobMargin',1);
        c.save();c.globalAlpha*=num(o,'trackAlpha',255)/255;
        box(c,left,(cross-th)/2,len-2*left,th,bg,radius);
        if(pixmap)c.drawImage(pixmap,0,0,w,h);
        c.restore();c.save();c.globalAlpha*=num(o,'fillAlpha',255)/255;
        const fill=num(o,'fillWidth',th-2*gap);
        box(c,left+gap,(cross-fill)/2,p-left-2*gap,fill,color,num(o,'fillRadius',radius));c.restore();
        if(slider)box(c,p-left+margin,margin,cross-2*margin,cross-2*margin,stateInk(o,'knobColor','#fff'),cross/2);
        c.restore();break;
    }
    case 'Arc':{
        const t=num(o,'thickness',Math.max(1,Math.min(w,h)/12)),a=num(o,'startAngle',270)*Math.PI/180;
        const sweep=num(o,'sweep',360)*Math.PI/180;
        function arc(amount,ink){
            if(amount<=0)return;
            c.beginPath();c.arc(w/2,h/2,Math.max(.1,(Math.min(w,h)-t-1)/2),a,a+amount);
            c.lineWidth=t;c.strokeStyle=ink;c.lineCap=['ring','normal'].includes(attr(o,'arcMode'))?'butt':'round';c.stroke();
        }
        arc(sweep,bg);arc(sweep*ratio(v),color);break;
    }
    case 'Line':
        if(enabled(o,'dashed'))c.setLineDash([num(o,'dash',4),num(o,'gap',4)]);
        c.strokeStyle=color;c.lineWidth=num(o,'thickness',1);c.beginPath();c.moveTo(.5,.5);c.lineTo(num(o,'x2',num(o,'x')+w-1)-num(o,'x')+.5,num(o,'y2',num(o,'y')+h-1)-num(o,'y')+.5);c.stroke();break;
    case 'Image':{
        const src=attr(o,'src');
        let image=imageFor(src);
        // Keep the last decoded sprite visible while its successor loads.
        if(S.mode==='sim'&&o.hasAttribute('images')&&c.canvas===$id('frame')){
            if(image)lastFrames.set(id(o),image);
            else if(images.get(src)?.complete===false)image=lastFrames.get(id(o));
        }
        if(image)c.drawImage(image,0,0,w,h);
        else {box(c,0,0,w,h,bg);c.fillStyle='#fff';c.textAlign='center';c.fillText(attr(o,'src'),w/2,h/2)}
        break;
    }
    default:drawExtra(c,o,{w,h,v,color,bg,ratio,imageFor,box});
    }
    const b=num(o,'borderWidth',kind==='Chart'&&attr(o,'borderColor')?1:0);
    if(b>0&&!(modern&&(kind==='Slider'||isFocused))){
        c.globalAlpha*=num(o,'borderAlpha',255)/255;
        c.strokeStyle=stateInk(o,'borderColor','#fff');c.lineWidth=b;
        c.beginPath();c.roundRect(b/2,b/2,w-b,face-b,Math.max(0,radius-b/2));c.stroke();
    }
    c.restore();
}
window.paintTemplate=paint;
function paint(canvas,p,thumbnail=false,width,height){
    const display=S.model.querySelector('Display'),w=width||num(display,'width'),h=height||num(display,'height');
    const scale=thumbnail?Math.min(1,440/w,290/h):Math.min(2,Math.max(1,z*devicePixelRatio),4096/Math.max(w,h));
    const cw=Math.max(1,Math.round(w*scale)),ch=Math.max(1,Math.round(h*scale));
    if(canvas.width!==cw)canvas.width=cw;if(canvas.height!==ch)canvas.height=ch;
    const c=canvas.getContext('2d');c.setTransform(cw/w,0,0,ch/h,0,0);
    c.clearRect(0,0,w,h);c.save();c.globalAlpha=num(p,'alpha',255)/255;
    c.fillStyle=attr(p,'bg','#101828');c.fillRect(0,0,w,h);
    const backdrop=imageFor(attr(p,'pixmap'));if(backdrop)c.drawImage(backdrop,0,0,w,h);
    c.restore();for(const o of widgets(p))drawWidget(c,o);
}
function layout(){
    if(!W||!H)return;
    const stage=$id('stage'),art=$id('art');
    if(S.fit){S.zoom=clamp(Math.min((stage.clientWidth-72)/W,(stage.clientHeight-92)/H),.06,1.65);pan=[0,0]}
    z=clamp(S.zoom||1,.06,8);
    Object.assign(art.style,{width:W*z+'px',height:H*z+'px',left:'calc(50% + '+pan[0]+'px)',top:'calc(51% + '+pan[1]+'px)'});
    $id('scale').textContent=Math.round(z*100)+'%';
    $id('sizeLabel').textContent=W+' × '+H;
    $id('targets').style.backgroundSize=8*z+'px '+8*z+'px';
}
function geometry(el,[x,y,w,h]){
    Object.assign(el.style,{left:x/W*100+'%',top:y/H*100+'%',width:w/W*100+'%',height:h/H*100+'%'});
}
function targets(){
    const known=S.mode==='design'&&source()&&!source().hasAttribute('src')?new Set([...source().querySelectorAll('[id]')].map(id)):null;
    const host=$id('targets');host.replaceChildren();host.classList.toggle('snap',S.snap&&S.mode==='design');
    if(S.mode!=='design'&&S.mode!=='sim')return;
    for(const o of widgets(page())){
        const interactive=visible(o)&&enabled(o,'enabled',true)&&enabled(o,'clickable',true)&&(o.querySelector(':scope > Event')||Widgets[o.tagName].twoWay||o.tagName==='Button'||o.tagName==='Keyboard'||enabled(o,'movable')||[...o.attributes].some(a=>/^(focused|pressed|editing)[A-Z]/.test(a.name)));
        if(S.mode==='sim'&&!interactive)continue;
        const el=document.createElement('div');
        let owner=o;
        if(known)while(owner.parentElement.tagName!=='Screen'&&!known.has(id(owner)))owner=owner.parentElement;
        el.dataset.label=id(owner);el.className=S.mode==='sim'?'sgl-sim-hit':'target';geometry(el,bounds(o));
        if(S.mode==='sim'&&focused===id(o)&&o.hasAttribute('focusOrder'))el.classList.add(editing?'key-edit':'key-focus');
        if(S.mode==='design'&&S.sel===id(o)){
            el.classList.add('focus');
            if(selected())for(const edge of ['nw','n','ne','e','se','s','sw','w']){
                const grip=document.createElement('div');grip.className='grip';grip.dataset.edge=edge;
                Object.assign(grip.style,{left:edge.includes('w')?'0':edge.includes('e')?'100%':'50%',top:edge.includes('n')?'0':edge.includes('s')?'100%':'50%',cursor:edge+'-resize'});
                el.append(grip);
            }
        }
        host.append(el);
    }
}
window.paintSimTick=changed=>{
    if(!S.model||S.mode!=='sim')return;
    if(focused&&!enabled(find(page(),focused),'enabled',true)){focused=null;editing=false;}
    paint($id('frame'),page());
    if(changed)targets();
};
function renderStage(){
    if(!S.model||!page())return;
    const d=S.model.querySelector('Display'),stage=$id('stage');
    if(!observer)install(stage);
    W=num(d,'width');H=num(d,'height');
    if(lastPage!==S.page||S.mode!=='sim'||focused&&!enabled(find(page(),focused),'enabled',true)){focused=null;editing=false;}
    if(lastPage!==S.page||lastDoc!==S.doc||S.mode!=='sim')lastFrames.clear();
    if(lastPage!==S.page||lastDoc!==S.doc){lastDoc=S.doc;lastPage=S.page;images.forEach((_,key)=>{if(!S.images?.[key])images.delete(key)})}
    stage.classList.toggle('hand',S.tool==='hand');stage.classList.toggle('sim',S.mode==='sim');
    $id('pgTitle').innerHTML=ic(S.mode==='sim'?'play':'screen')+E(attr(page(),'title',id(page())))+'  ·  '+E(id(page()));
    layout();paint($id('frame'),page());targets();
}
function surfaceFit(){S.fit=true;pan=[0,0];renderStage()}
function surfaceZoom(factor){S.fit=false;S.zoom=clamp(z*factor,.06,8);renderStage()}

const btn=(action,label,icon,css='wide')=>'<button class="'+css+'" data-a="'+action+'">'+ic(icon)+label+'</button>';
const paletteKey='sgl-studio/original-presets/v1';
// Legacy tags stay searchable, editable and available in the full palette.
const advanced=window.specialWidgetKinds=new Set('Ball CoverFlow Launcher WinSlate Avi GifDec UnzipImage SlimLabel ImageExt RectExt Explorer StatusBar LabelExt Charge TextLine TextList FileDialog AnalogClock ArcLabel Span Spectrum Sprite Bar Window PieChart'.split(' '));
function widgetBadge(k){
    if(VariantKinds.includes(k))return '现代绘制';
    if(advanced.has(k))return '官方兼容';
    if(k==='Rect')return '硬件加速可选';
    return '';
}
let showAll=false;
let widgetFilter='',originalPresets=new Set();
try{
    const stored=JSON.parse(localStorage.getItem(paletteKey)||'[]');
    if(Array.isArray(stored))originalPresets=new Set(stored.filter(k=>Object.hasOwn(SglPresets,k)));
}catch{/* The default palette is usable even if storage is disabled. */}
function chooseWidgets(groups){
    const modal=$id('modal'),content=$id('content');
    $id('dialogtop').querySelector('h3').textContent='自定义控件库';
    const sections=Array.from(groups,([group,keys])=>[group,keys.filter(k=>SglPresets[k])]).filter(([,keys])=>keys.length).map(([group,keys])=>
        '<section><div class="between"><b>'+E(group)+'</b><button class="link" type="button" data-group-toggle></button></div>'+
        '<div class="palette-grid">'+keys.map(k=>'<label title="'+E(k)+'"><input type="checkbox" data-kind="'+E(k)+'" '+(originalPresets.has(k)?'':'checked')+'>'+ic(Widgets[k].icon)+E(Widgets[k].title)+'</label>').join('')+'</div></section>').join('');
    content.innerHTML='<div class="between"><span class="muted">勾选使用优化样式，取消勾选使用原始样式。</span><button class="link" data-restore>全部优化</button></div>'+
        '<p class="muted">每种控件只显示一次。设置保存在本机，仅影响新建控件，其他官方控件全部保留。</p><div class="palette-picker">'+sections+'</div><div class="actions"><span class="muted" id="paletteCount"></span><button data-a="close">取消</button><button class="primary" data-save-palette>应用</button></div>';
    const boxes=[...content.querySelectorAll('[data-kind]')];
    const update=()=>{
        $id('paletteCount').textContent='已优化 '+boxes.filter(b=>b.checked).length+' / '+boxes.length;
        for(const group of content.querySelectorAll('section'))group.querySelector('[data-group-toggle]').textContent=group.querySelector('input:not(:checked)')?'全部优化':'全部原始';
    };
    for(const group of content.querySelectorAll('section'))group.querySelector('[data-group-toggle]').onclick=()=>{
        const on=!!group.querySelector('input:not(:checked)');
        for(const b of group.querySelectorAll('input'))b.checked=on;
        update();
    };
    content.querySelector('.palette-picker').onchange=update;
    content.querySelector('[data-restore]').onclick=()=>{for(const b of boxes)b.checked=true;update();};
    content.querySelector('[data-save-palette]').onclick=()=>{
        originalPresets=new Set(boxes.filter(b=>!b.checked).map(b=>b.dataset.kind));
        try{localStorage.setItem(paletteKey,JSON.stringify([...originalPresets]));}
        catch{toast('本机存储不可用，本次选择仅在当前窗口生效');}
        widgetFilter='';modal.close();renderLeft();
    };
    update();modal.showModal();
}

function renderLeft(){
    if(!['pages','widgets','layers'].includes(S.nav))return window.renderCatalog?.();
    if(!S.model||!page())return;
    const left=$id('left'),prev=left.dataset.surface===S.nav?left.querySelector('.scroll')?.scrollTop||0:0;
    left.dataset.surface=S.nav;
    const title={pages:'项目页面',widgets:'控件库',layers:'页面图层'}[S.nav];
    let content='',extra='',bottom='';const groups=new Map();
    if(S.nav==='pages'){
        extra='<span>'+pages().length+'</span><button data-a="addPage" title="新建页面">'+ic('plus')+'</button>';
        content=pages().map((p,i)=>'<div data-sglpage="'+i+'" tabindex="0" class="pageitem '+(id(p)===S.page?'sel':'')+'"><canvas></canvas><div class="row">'+ic(i?'pages':'layout')+'<b>'+E(attr(p,'title',id(p)))+'</b><small>'+E(id(p))+'</small></div></div>').join('');
        content+=btn('addPage','添加页面','plus','addpage');bottom=btn('widgets','打开控件库','grid');
    }else if(S.nav==='widgets'){
        extra='<span><i id="visibleKinds"></i></span><button id="chooseWidgets" title="自定义控件库">'+ic('eye')+'自定义</button>';
        for(const [k,m] of Object.entries(Widgets)){
            if(!groups.has(m.group))groups.set(m.group,[]);
            groups.get(m.group).push(k);
        }
        for(const [group,keys] of groups){
            content+='<h4>'+group+'</h4><div class="widgetgrid">'+keys.map(k=>'<button draggable="true" data-sglkind="'+k+'" title="'+k+(SglPresets[k]?originalPresets.has(k)?' · 原始样式':' · 优化样式':'')+'">'+ic(kinds[k][1])+kinds[k][0]+(widgetBadge(k)?'<small title="'+(k==='Rect'?'RGB565 需移植方实现加速接口':widgetBadge(k))+'">'+widgetBadge(k)+'</small>':'')+'</button>').join('')+'</div>';
        }
        content+='<p class="muted" id="widgetsHint"></p>';bottom='<button id="addReadout">'+ic('plus')+'添加数字显示</button>';
    }else{
        const xml=source();
        const ids=xml&&!xml.hasAttribute('src')?new Set([...xml.querySelectorAll('[id]')].map(id)):null;
        const list=widgets(page()).filter(node=>!ids||ids.has(id(node))).reverse();extra='<span>'+list.length+'</span>';
        content=list.map(o=>'<button data-sgllayer="'+E(id(o))+'" class="layer '+(id(o)===S.sel?'active':'')+'">'+ic(kinds[o.tagName][1])+'<b>'+E(id(o))+'</b><small>'+E(kinds[o.tagName][0])+'</small></button>').join('');
        bottom=btn('widgets','添加控件','plus');
    }
    left.innerHTML='<div class="heading"><b>'+title+'</b>'+extra+'</div><div class="scroll '+(S.nav==='pages'?'pages':'')+'">'+content+'</div><div class="bottom">'+bottom+'</div>';
    if(S.nav==='widgets'){
        $id('addReadout').onclick=()=>window.addReadout();
        $id('chooseWidgets').onclick=()=>chooseWidgets(groups);
        const search=document.createElement('div');search.className='ins-search';search.innerHTML='<input type="search" placeholder="搜索名称、XML 标签或能力">';
        left.querySelector('.heading').after(search);const box=search.firstChild;box.value=widgetFilter;
        search.insertAdjacentHTML('afterend','<div class="kit-tabs"><button>常用</button><button>全部</button><button>我的组件</button></div>');
        const [common,full,mine]=search.nextElementSibling.children;
        common.onclick=full.onclick=e=>{showAll=e.currentTarget===full;box.value='';box.oninput();};
        mine.onclick=()=>{
            for(const b of [full,common,mine])b.classList.toggle('active',b===mine);
            common.onclick=full.onclick=e=>{showAll=e.currentTarget===full;widgetFilter='';renderLeft()};
            ComponentKit.shelf(window.placeComponent);
        };
        box.oninput=()=>{
            widgetFilter=box.value;
            common.classList.toggle('active',!showAll&&!widgetFilter.trim());
            full.classList.toggle('active',showAll||!!widgetFilter.trim());
            for(const grid of left.querySelectorAll('.widgetgrid')){
                for(const b of grid.children)b.hidden=(!widgetFilter.trim()&&!showAll&&advanced.has(b.dataset.sglkind))||!(b.title+b.textContent).toLowerCase().includes(widgetFilter.trim().toLowerCase());
                grid.hidden=grid.previousElementSibling.hidden=![...grid.children].some(b=>!b.hidden);
            }
            $id('visibleKinds').textContent=left.querySelectorAll('[data-sglkind]:not([hidden])').length;
            $id('widgetsHint').textContent=left.querySelector('[data-sglkind]:not([hidden])')?'单击添加，或拖入画布定位。':'未找到匹配的控件。';
        };box.oninput();
    }
    for(const el of left.querySelectorAll('[data-sglpage]')){
        const p=pages()[+el.dataset.sglpage];
        paint(el.querySelector('canvas'),p,true);el.onclick=()=>goPage(id(p));
        el.onkeydown=e=>{if(e.key==='Enter')el.click()};
    }
    for(const el of left.querySelectorAll('[data-sglkind]')){
        el.onclick=()=>surfaceAdd(el.dataset.sglkind);
        el.ondragstart=e=>{e.dataTransfer.setData('application/x-sgl-widget',el.dataset.sglkind);e.dataTransfer.effectAllowed='copy'};
    }
    for(const el of left.querySelectorAll('[data-sgllayer]'))el.onclick=()=>selectWidget(el.dataset.sgllayer);
    left.querySelector('.scroll').scrollTop=prev;
}
function identifier(kind,used){
    const base=kind.toLowerCase();
    let n=1;while(used.has(base+n))n++;used.add(base+n);return base+n;
}
const usedIds=()=>new Set([...S.model.querySelectorAll('[id]'),...S.doc.querySelectorAll('[id]')].map(id));
const setAttrs=(o,attrs)=>Object.entries(attrs).forEach(([k,v])=>o.setAttribute(k,String(v)));
async function surfaceAdd(kind,x=24,y=24){
    if(!Object.hasOwn(kinds,kind)||S.mode!=='design')return;
    if(!source()||source().hasAttribute('src'))return toast('外部页面请在源 XML 文件中编辑');
    const used=usedIds(),key=identifier(kind,used);
    const w=Math.min(W,kinds[kind][2]),h=Math.min(H,kinds[kind][3]),o=S.doc.createElement(kind);
    setAttrs(o,{id:key,x:clamp(Math.round(x),0,W-w),y:clamp(Math.round(y),0,H-h),width:w,height:h});
    if(kind==='Label'||kind==='Button'||Widgets[kind].fields.includes('text'))o.setAttribute('text',kind);
    if(['QRCode','Barcode'].includes(kind))setAttrs(o,{text:'12345678',color:'#000000',bg:'#FFFFFF'});
    if(Widgets[kind].fields.includes('items'))o.setAttribute('items','Alpha|Beta|Gamma');
    if(['Gauge','Bar','Battery','Charge','Scope'].includes(kind))o.setAttribute('value','65');
    if(kind==='Button'&&!S.doc.querySelector('Theme > Style[target="Button"]'))o.setAttribute('radius','8');
    if(SglPresets[kind]&&!originalPresets.has(kind)){
        const theme=[...S.doc.querySelectorAll('Theme > Style')].find(t=>attr(t,'target')===kind);
        if(!theme)setAttrs(o,SglPresets[kind]);
        else if(VariantKinds.includes(kind)&&!theme.hasAttribute('variant'))o.setAttribute('variant','modern');
    }
    if(['Arc','Slider','Progress'].includes(kind))o.setAttribute('value','50');
    if(kind==='Chart'){
        const v=S.model.querySelector('Variables > Variable:is([type="int32"],[type="uint8"],[type="uint16"])');
        if(v)o.setAttribute('bind',attr(v,'name'));
    }
    if(kind==='Image'||Widgets[kind].fields.includes('src')){
        let res=S.doc.querySelector('Images > Image');
        if(!res){
            const file=await host('import',{kind:'Image'});if(!file?.src)return;
            let images=S.doc.querySelector('Images');
            if(!images){images=S.doc.createElement('Images');S.doc.documentElement.append(images)}
            res=S.doc.createElement('Image');setAttrs(res,{id:identifier('img',used),src:file.src});images.append(res);
        }
        o.setAttribute('src',id(res));
    }
    const parent=selected();
    if(parent&&ContainerKinds.includes(parent.tagName)){
        const [px,py,pw,ph]=bounds(find(page(),id(parent)));
        setAttrs(o,{x:clamp(x-px,0,Math.max(0,pw-w))|0,y:clamp(y-py,0,Math.max(0,ph-h))|0});
        parent.append(o);
    }else source().append(o);
    S.sel=key;S.tab='props';await commit();
}
async function surfaceDelete(){
    if(S.mode!=='design'||!S.sel)return;
    const o=selected();if(!o)return toast('请在组件定义或外部 XML 中修改');
    o.remove();S.sel=null;await commit();
}
async function surfaceDuplicate(){
    if(S.mode!=='design'||!S.sel)return;
    const o=selected();if(!o)return toast('请在组件定义或外部 XML 中修改');
    const used=usedIds(),copy=o.cloneNode(true);
    for(const child of [copy,...copy.querySelectorAll('[focusOrder]')])child.removeAttribute('focusOrder');
    for(const child of [copy,...copy.querySelectorAll('[id]')])child.setAttribute('id',identifier(child.tagName,used));
    for(const key of ['x','y'])if(!attr(o,key).startsWith('{'))copy.setAttribute(key,num(o,key)+12);o.after(copy);S.sel=id(copy);await commit();
}
async function surfaceNudge(dx,dy){
    const o=selected(),w=find(page(),S.sel);if(S.mode!=='design'||!o||!w)return;
    if(['x','y'].some(k=>attr(o,k).startsWith('{')))return toast('位置由表达式控制，请修改绑定');
    const [x,y,b,h]=bounds(w),px=x-num(w,'x'),py=y-num(w,'y');
    const beforeX=num(o,'x',num(w,'x')),beforeY=num(o,'y',num(w,'y'));
    setAttrs(o,{x:clamp(px+beforeX+dx,0,W-b)-px,y:clamp(py+beforeY+dy,0,H-h)-py});await commit();
}
function coords(e){
    const r=$id('art').getBoundingClientRect();
    return [(e.clientX-r.left)/z,(e.clientY-r.top)/z];
}
const stops=(a,b)=>[a,a+b/2,a+b];
function guide(pos,vertical){
    const el=document.createElement('div');el.className='sgl-guide '+(vertical?'vertical':'horizontal');
    el.style[vertical?'left':'top']=pos/(vertical?W:H)*100+'%';$id('targets').append(el);
}
function clearGuides(){$id('targets').querySelectorAll('.sgl-guide').forEach(el=>el.remove())}
function axis(p,size,delta,extent,near,far,minimum,vertical,alt){
    const moving=!drag.edge;
    if(!moving&&!near&&!far)return[p,size];
    const from=moving||near?-p:minimum-size,to=near?size-minimum:extent-p-size;
    if(from>to)return[p,size];
    const anchors=moving?stops(p,size):[near?p:p+size],lines=drag.lines[vertical?0:1];
    let shift=Math.round(delta);
    if(S.snap&&!alt){
        shift=Math.round(delta/8)*8;
        let best=Math.min(6,4/z);
        for(const a of anchors)for(const line of lines){
            const candidate=line-a,distance=Math.abs(candidate-delta);
            if(Number.isInteger(candidate)&&candidate>=from&&candidate<=to&&distance<best){shift=candidate;best=distance}
        }
    }
    shift=clamp(shift,from,to);
    if(!alt)for(const a of anchors)if(lines.has(a+shift))guide(a+shift,vertical);
    return moving?[p+shift,size]:near?[p+shift,size-shift]:[p,size+shift];
}
function adjust(e){
    const {o,edge,old,client}=drag;
    const min=o.tagName==='Arc'?Math.max(6,2*num(o,'thickness')+1):o.tagName==='Line'?1:2;
    clearGuides();
    const [x,w]=axis(old[0],old[2],(e.clientX-client[0])/z,W,edge.includes('w'),edge.includes('e'),min,true,e.altKey);
    let [y,h]=axis(old[1],old[3],(e.clientY-client[1])/z,H,edge.includes('n'),edge.includes('s'),o.tagName==='Slider'?6:min,false,e.altKey);
    if(o.tagName==='Switch'&&w<h){if(edge.includes('n'))y+=h-w;h=w}
    drag.next={x:drag.local[0]+x-old[0],y:drag.local[1]+y-old[1],width:w,height:h};
    setAttrs(o,drag.next);
    paint($id('frame'),page());
    for(const hit of $id('targets').querySelectorAll('[data-label]')){
        const widget=drag.members.get(hit.dataset.label);
        if(widget)geometry(hit,bounds(widget));
    }
    const hit=$id('targets').querySelector('.target.focus');
    if(hit)hit.dataset.measure=id(o)+'  '+x+', '+y+'   '+w+' × '+h;
}
function slide(e){
    const [x,y]=coords(e),[left,top,w,h]=drag.old,lo=num(drag.o,'min'),hi=num(drag.o,'max',100);
    const v=lo+Math.round(clamp(attr(drag.o,'direction')==='vertical'?1-(y-top)/Math.max(1,h-1):(x-left)/Math.max(1,w-1),0,1)*(hi-lo));
    if(v!==drag.last){drag.last=v;sim('input',id(drag.o),v)}
}
let focused=null,editing=false;
function fire(o,type){
    if(o?.querySelector(':scope > Event[type="'+type+'"]'))sim('event',id(o),0,S.page,type);
}
function activate(d){
    const {o,old:[left,top,w,h],point:[x,y]}=d,k=o.tagName,count=k==='ViewList'?0:attr(o,'items','Alpha|Beta|Gamma').split('|').length;
    if(k==='ViewList'){
        const view=listViewport(o,value(o),h),index=Math.floor((y-top-3+view.scroll)/view.pitch);
        if(index<0||index>=view.count)return;
        sim('input',id(o),index);
    }
    if(k==='Stepper')sim('input',id(o),clamp(value(o)+(x-left<w/2?-1:1)*num(o,'step',1),num(o,'min'),num(o,'max',100)));
    if(k==='TabView')sim('input',id(o),clamp(Math.floor((x-left)/w*count),0,count-1));
    if(k==='Dropdown')sim('input',id(o),(value(o)+1)%count);
    if(k==='Roller')sim('input',id(o),clamp(value(o)+Math.round(((y-top)/h-.5)*num(o,'rows',3)),0,count-1));
    if(k==='NumberKeyboard'||k==='Keyboard'){
        const rows=k==='Keyboard'?['QWERTYUIOP','ASDFGHJKL','ZXCVBNM⌫']:['123','456','789','←0−'];
        const row=rows[clamp(Math.floor((y-top)*rows.length/h),0,rows.length-1)];
        const key=row[clamp(Math.floor((x-left)*row.length/w),0,row.length-1)],erase=['←','⌫'].includes(key);
        if(attr(o,'target')){
            const target=find(page(),attr(o,'target')),name=S.page+'/'+id(target);
            S.textInputs??={};
            const old=S.textInputs[name]??attr(target,'text');
            S.textInputs[name]=erase?old.slice(0,-1):old+key;renderStage();
        }
        if(k==='NumberKeyboard'&&attr(o,'bind')){
            const old=value(o),next=erase?Math.trunc(old/10):key==='−'?-old:old*10+(old<0?-1:1)*Number(key);
            sim('input',id(o),next);
        }
    }
    if(['Switch','Checkbox','Button'].includes(k)||o.querySelector(':scope > Event[type="clicked"]'))sim('click',id(o));
}
function marquee(d,e){
    const [x,y]=coords(e),[a,b]=d.start;
    d.area=[Math.min(a,x),Math.min(b,y),Math.abs(a-x),Math.abs(b-y)];
    geometry(d.box,d.area);
}
let partTap=null;
function down(e){
    if(drag||!e.isPrimary||![0,1].includes(e.button))return;
    const stage=$id('stage'),client=[e.clientX,e.clientY],hit=e.target.closest('[data-label]');
    if(e.button===1||S.tool==='hand'){
        drag={pan:[...pan],client};S.fit=false;
    }else if(S.mode==='sim'){
        editing=false;
        if(!hit){fire(find(page(),focused),'unfocused');focused=null;renderStage();return;}
        const o=find(page(),hit.dataset.label);
        if(focused!==id(o)){fire(find(page(),focused),'unfocused');fire(o,'focused');focused=id(o);}
        fire(o,'pressed');
        drag={o,base:S.moves?.[S.page+'/'+id(o)]||[0,0],old:bounds(o),slider:o.tagName==='Slider',sim:true,client,point:coords(e),page:S.page};
        paint($id('frame'),page());if(drag.slider)slide(e);
        else drag.long=setTimeout(()=>{if(drag?.o===o){drag.held=true;fire(o,'longPressed');}},500);
    }else if(S.mode==='design'){
        const key=hit?.dataset.label||null,edge=e.target.dataset.edge||'';
        if((!key&&e.target.closest('#art'))||(e.shiftKey&&hit)){
            const box=document.createElement('div');box.className='kit-marquee';$id('targets').append(box);
            drag={box,start:coords(e),client,pointer:e.pointerId};stage.setPointerCapture(e.pointerId);
            e.preventDefault();return;
        }
        if(key&&!edge){
            const sourceNode=find(source(),key);
            const part=sourceNode&&[...S.doc.querySelectorAll('Components > Component[name]')].find(c=>attr(c,'name')===sourceNode.tagName);
            if(part&&partTap?.key===key&&performance.now()-partTap.time<460&&Math.abs(e.clientX-partTap.x)+Math.abs(e.clientY-partTap.y)<7){
                e.preventDefault();partTap=null;ComponentKit.edit(part);return;
            }
            partTap=part?{key,time:performance.now(),x:e.clientX,y:e.clientY}:null;
        }
        if(S.sel!==key)selectWidget(key);
        if(!key||!selected())return;
        const o=find(page(),key),members=new Map([o,...widgets(o)].map(n=>[id(n),n]));
        const lines=[new Set(stops(0,W)),new Set(stops(0,H))];
        for(const node of widgets(page())){
            if(members.has(id(node)))continue;
            const [x,y,w,h]=bounds(node);
            stops(x,w).forEach(a=>lines[0].add(a));stops(y,h).forEach(a=>lines[1].add(a));
        }
        drag={o,old:bounds(o),edge,client,lines,members,local:[num(o,'x'),num(o,'y')]};
    }else return;
    drag.pointer=e.pointerId;stage.setPointerCapture(e.pointerId);e.preventDefault();
}
function move(e){
    if($id('xy')&&e.target.closest('#art')){const [x,y]=coords(e);$id('xy').textContent='X '+Math.round(x)+'   Y '+Math.round(y)}
    if(!drag||e.pointerId!==drag.pointer)return;
    if(drag.box){marquee(drag,e);return;}
    if(drag.slider){slide(e);return}
    const dx=e.clientX-drag.client[0],dy=e.clientY-drag.client[1];
    if(drag.sim){
        if(drag.o.tagName==='ViewList'){
            const view=listViewport(drag.o,value(drag.o),drag.old[3]);
            drag.listStart??=view.scroll;
            S.listScroll[view.key].scroll=clamp(drag.listStart-dy/z,0,view.max);
            renderStage();
        }else if(enabled(drag.o,'movable')){
            S.moves??={};S.moves[S.page+'/'+id(drag.o)]=[drag.base[0]+Math.round(dx/z),drag.base[1]+Math.round(dy/z)];renderStage();
        }
        if(Math.hypot(dx,dy)>8&&!drag.gesture){
            drag.gesture=Math.abs(dx)>Math.abs(dy)?dx>0?'moveRight':'moveLeft':dy>0?'moveDown':'moveUp';fire(drag.o,'motion');
        }
        return;
    }
    if(drag.pan){pan=[drag.pan[0]+dx,drag.pan[1]+dy];layout();return}
    if(drag.next||Math.hypot(dx,dy)>2)adjust(e);
}
async function finish(cancel=false){
    if(!drag)return;
    const d=drag;drag=null;
    const stage=$id('stage');
    if(stage.hasPointerCapture(d.pointer))stage.releasePointerCapture(d.pointer);
    if(d.box){
        d.box.remove();
        if(cancel)return;
        if(!d.area||d.area[2]<3||d.area[3]<3)return selectWidget(null);
        const [x,y,w,h]=d.area;
        const keys=widgets(page()).filter(o=>{
            if(o.parentElement!==page()||!visible(o))return false;
            const [a,b,c,f]=bounds(o);
            return a>=x&&b>=y&&a+c<=x+w&&b+f<=y+h;
        }).map(id);
        if(keys.length)window.makePart(keys);
        else toast('请完整框选页面上的控件');
        return;
    }
    if(d.sim){
        clearTimeout(d.long);paint($id('frame'),page());
        if(!cancel&&S.mode==='sim'&&d.page===S.page){
            fire(d.o,'released');
            if(d.gesture)fire(d.o,d.gesture);else if(d.held)fire(d.o,'longClicked');else if(!d.slider)activate(d);
        }return;
    }
    if(d.pan)return;
    clearGuides();if(!d.next)return;
    setAttrs(d.o,{x:d.local[0],y:d.local[1],width:d.old[2],height:d.old[3]});
    if(cancel||!selected()){renderStage();return}
    const changed=Object.fromEntries(Object.entries(d.next).filter(([k,v])=>num(d.o,k)!==v));
    for(const key of ['x','y'])if(attr(selected(),key).startsWith('{'))delete changed[key];
    if(Object.keys(changed).length){
        const raw=selected();
        if(attr(raw,'relativeTo'))for(const k of ['x','y'])if(k in changed)changed[k]+=num(raw,k)-num(d.o,k);
        setAttrs(raw,changed);await commit()}else renderStage();
}
function inputKey(key){
    if(S.mode!=='sim'||drag)return false;
    const items=widgets(page()).filter(o=>o.hasAttribute('focusOrder')&&visible(o)&&enabled(o,'enabled',true)&&enabled(o,'clickable',true)).sort((a,b)=>num(a,'focusOrder')-num(b,'focusOrder'));
    const direction=({ArrowLeft:-1,ArrowUp:-1,ArrowRight:1,ArrowDown:1})[key],enter=key==='Enter'||key===' ',back=key==='Backspace'||key==='Escape';
    if(back&&!editing&&S.pageStack?.length){focused=null;sim('back');return true;}
    if(!items.length||!(direction||enter||back))return false;
    const index=items.findIndex(o=>id(o)===focused),current=items[index];
    if(back){
        if(current)fire(current,'keyEsc');
        if(editing)editing=false;
        else{fire(current,'unfocused');focused=null;}
    }else if(!current||direction&&!editing){
        const next=items[current?(index+direction+items.length)%items.length:0];
        if(current)fire(current,'unfocused');
        focused=id(next);editing=false;fire(next,'focused');
    }else if(enter){
        if(editing)editing=false;
        else if(['Slider','Stepper','Roller','Dropdown','ViewList'].includes(current.tagName))editing=true;
        else{fire(current,'pressed');fire(current,'released');sim('click',focused);}
    }else if(editing){
        const max=current.tagName==='ViewList'?listViewport(current,value(current),bounds(current)[3]).count-1:['Roller','Dropdown'].includes(current.tagName)?attr(current,'items','Alpha|Beta|Gamma').split('|').length-1:num(current,'max',100);
        const next=clamp(value(current)+direction*num(current,'step',1),num(current,'min'),max);
        fire(current,'key'+key.slice(5));sim('input',focused,next);
    }
    renderStage();return true;
}
function install(stage){
    const frame=$id('frame');
    if(frame.tagName!=='CANVAS'){const canvas=document.createElement('canvas');canvas.id='frame';frame.replaceWith(canvas)}
    observer=new ResizeObserver(()=>{if(S.model&&W&&!drag){layout();paint($id('frame'),page())}});observer.observe(stage);
    stage.onpointerdown=down;stage.onpointermove=move;
    stage.onpointerup=e=>{if(drag?.pointer===e.pointerId)finish()};
    stage.onpointercancel=stage.onlostpointercapture=e=>{if(drag?.pointer===e.pointerId)finish(true)};
    stage.onwheel=e=>{
        e.preventDefault();
        if(!e.ctrlKey&&inputKey(e.deltaY>0?'ArrowRight':'ArrowLeft'))return;
        const [x,y]=coords(e),old=z;
        S.fit=false;S.zoom=clamp(z*(e.deltaY<0?1.12:1/1.12),.06,8);
        pan[0]-=(x-W/2)*(S.zoom-old);pan[1]-=(y-H/2)*(S.zoom-old);renderStage();
    };
    stage.ondragover=e=>{if(e.dataTransfer.types.some(t=>['application/x-sgl-widget','application/x-sgl-component'].includes(t))){e.preventDefault();e.dataTransfer.dropEffect='copy'}};
    stage.ondrop=e=>{const part=e.dataTransfer.getData('application/x-sgl-component');if(part){e.preventDefault();window.placeComponent(part,...coords(e));return}const k=e.dataTransfer.getData('application/x-sgl-widget');if(Object.hasOwn(kinds,k)){e.preventDefault();surfaceAdd(k,...coords(e))}};
    document.addEventListener('keydown',e=>{
        if(e.defaultPrevented||e.target.closest('input,textarea,select,[contenteditable=true]')||document.querySelector('dialog[open]'))return;
        if(e.key==='Escape'&&drag){finish(true);e.preventDefault();return}
        if(!e.ctrlKey&&!e.altKey&&inputKey(e.key)){e.preventDefault();return;}
        if(S.mode==='sim'&&focused){
            const key={ArrowUp:'keyUp',ArrowDown:'keyDown',ArrowLeft:'keyLeft',ArrowRight:'keyRight',Escape:'keyEsc',Backspace:'keyCancel'}[e.key];
            if(key)fire(find(page(),focused),key);
        }
        if(S.mode!=='design'||!S.sel||drag||e.ctrlKey||e.altKey)return;
        const step=e.shiftKey?8:1,d={ArrowLeft:[-step,0],ArrowRight:[step,0],ArrowUp:[0,-step],ArrowDown:[0,step]}[e.key];
        if(d){e.preventDefault();surfaceNudge(...d)}
    });
}
Object.assign(window,{surfaceDragging:()=>!!drag,renderStage,renderLeft,surfaceAdd,surfaceDuplicate,surfaceDelete,surfaceNudge,surfaceZoom,surfaceFit});
})();
