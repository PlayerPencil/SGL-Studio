// Design-time rendering. Device-only sources remain identified by their path.
(() => {
'use strict';
const codes=new Map(), tau=2*Math.PI;
function code(kind,text,color,bg){
    const key=JSON.stringify([kind,text,color,bg]);
    if(codes.has(key))return codes.get(key);
    const canvas=document.createElement('canvas');
    try{
        if(kind==='QRCode'){
            const qr=qrcode(0,'M');
            qr.addData(text);qr.make();
            const n=qr.getModuleCount();
            canvas.width=canvas.height=n+8;
            const c=canvas.getContext('2d');c.fillStyle=bg;c.fillRect(0,0,n+8,n+8);c.fillStyle=color;
            for(let y=0;y<n;y++)for(let x=0;x<n;x++)if(qr.isDark(y,x))c.fillRect(x+4,y+4,1,1);
        }else JsBarcode(canvas,text,{format:'CODE128',displayValue:false,lineColor:color,background:bg});
        if(codes.size>32)codes.clear();codes.set(key,canvas);return canvas;
    }catch{return null;}
}
// Uniformly spaced samples. Slope-limited tangents preserve local extrema in smooth plots.
function seriesPath(points,smooth){
    const p=new Path2D();p.moveTo(...points[0]);
    if(!smooth){for(const [x,y] of points.slice(1))p.lineTo(x,y);return p;}
    const ds=points.slice(1).map((pt,i)=>pt[1]-points[i][1]);
    const slope=i=>{
        if(i===0)return ds[0];
        if(i===ds.length)return ds.at(-1);
        const a=ds[i-1],b=ds[i];return a*b<=0?0:Math.sign(a)*Math.min(Math.abs(a),Math.abs(b));
    };
    for(let i=1;i<points.length;i++){
        const [x0,y0]=points[i-1],[x1,y1]=points[i],d=(x1-x0)/3;
        p.bezierCurveTo(x0+d,y0+slope(i-1)/3,x1-d,y1-slope(i)/3,x1,y1);
    }
    return p;
}
// Parse static XML records once for each live element, then paint only the visible rows.
const listData=new WeakMap();
function listRows(o){
    const text=o.getAttribute('items')??'Alpha|Beta|Gamma',prior=listData.get(o);
    if(prior?.text===text)return prior.rows;
    const rows=text.split('|');listData.set(o,{text,rows});return rows;
}
window.listViewport=function(o,v,h){
    const count=Number(o.getAttribute('itemCount'))||listRows(o).length;
    const pitch=Number(o.getAttribute('rowHeight')||40)+2;
    const key=S.page+'/'+o.id;
    const max=Math.max(0,count*pitch-(h-2));
    let scroll=0;
    if(S.mode==='sim'){
        S.listScroll??=Object.create(null);
        const last=S.listScroll[key];
        scroll=last?.scroll??0;
        if(last?.v!==v)scroll=Math.max((v+1)*pitch-h+2,Math.min(scroll,v*pitch));
        scroll=Math.max(0,Math.min(max,scroll));
        S.listScroll[key]={scroll,v};
    }else scroll=Math.min(max,Math.max(0,(v+1)*pitch-h+2));
    return {count,pitch,key,max,scroll};
};
window.drawExtra=function(c,o,{w,h,v,color,bg,ratio,imageFor,box}){
    const k=o.tagName,a=(key,d='')=>o.getAttribute(key)??d,n=(key,d=0)=>Number(a(key,d)),yes=(key,d=false)=>['1','true'].includes(a(key,String(d)));
    const modern=a('variant')==='modern';
    if(modern){bg=a('bg','#0F1D30');color=a('color','#2DD4BF');}
    const cx=w/2,cy=h/2,R=Math.min(cx,cy),r=n('radius'),t=n('thickness',3),f=ratio(v),items=k==='ViewList'?listRows(o):a('items','Alpha|Beta|Gamma').split('|');
    const font=S.model.querySelectorAll('Fonts>Font'),fs=Number([...font].find(m=>m.id===a('font'))?.getAttribute('size')||a('font').match(/\d+$/)?.[0]||(modern?14:18));
    const text=(s,x=cx,y=cy,ink='#fff',size=fs,max=w-5)=>{
        c.fillStyle=ink;c.font=canvasFont([...font].find(m=>m.id===a('font')),Math.max(1,size),a('font'));c.textAlign='center';c.textBaseline='middle';c.fillText(s,x,y,Math.max(1,max));
    };
    const rect=(x,y,b,d,ink=color,rad=0)=>box(c,x,y,b,d,ink,rad);
    const circle=(x,y,r,ink=color,thick=0,from=0,to=tau)=>{
        c.beginPath();c.arc(x,y,Math.max(.1,r),from,to);
        if(thick){c.strokeStyle=ink;c.lineWidth=thick;c.stroke();}else{c.fillStyle=ink;c.fill();}
    };
    const path=(xy,ink=color,size=t,fill=false)=>{
        c.beginPath();for(const p of xy)c.lineTo(...p);c.strokeStyle=c.fillStyle=ink;c.lineWidth=size;fill?c.fill():c.stroke();
    };
    const polar=(a,d=R-2)=>[cx+d*Math.cos(a),cy+d*Math.sin(a)];
    const data=a('values','15,36,29,65,80,52,48,78').split(',').map(Number);
    const inks=[color,'#3b82f6','#f59e0b','#a78bfa','#ef6170','#95ba45'];
    if(Widgets[k].fields.includes('bg')&&!['Checkbox','Ball','Led','RectExt','Battery','Charge','AnalogClock'].includes(k))rect(0,0,w,h,bg,r);
    switch(k){
    case 'Box':case 'Canvas':break;
    case 'ScrollView':rect(w-5,2,3,Math.min(h,h*h/n('contentHeight',512)),color,2);break;
    case 'Checkbox':{
        const side=Math.min(w,h,26);rect(4,cy-side/2,side,side,bg,side/4);
        if(v)path([[8,cy],[4+side*.4,cy+side*.24],[side,cy-side*.3]],a('checkColor','#fff'),2);
        text(a('text','Check'),cx+side/2,cy,color,fs,w-side-10);break;
    }
    case 'Dropdown':text(items[v]??items[0],cx-10,cy,color,fs,w-30);text('▾',w-14);break;
    case 'Stepper':{
        const side=Math.min(w/3,h),ink=a('signColor',color);
        for(const x of [0,w-side])rect(x,0,side,h,a('buttonColor',bg),r);
        text('−',side/2,cy,ink);text('+',w-side/2,cy,ink);text((v/10**n('decimals')).toFixed(n('decimals')),cx,cy,color,fs,w-2*side);break;
    }
    case 'TextEdit':text((S.mode==='sim'?S.textInputs?.[S.page+'/'+o.id]??a('text'):a('text'))+'│',cx,cy,color);break;
    case 'NumberKeyboard':case 'Keyboard':{
        const rows=k==='Keyboard'?['QWERTYUIOP','ASDFGHJKL','ZXCVBNM⌫']:['123','456','789','←0−'],dy=h/rows.length;
        const pad=n('buttonMargin',2),line=n('buttonBorderWidth');
        rows.forEach((row,y)=>[...row].forEach((s,x)=>{
            const dx=w/row.length,xx=x*dx+pad,yy=y*dy+pad,rx=n('buttonRadius',r||3);
            if(line)rect(xx,yy,dx-2*pad,dy-2*pad,a('buttonBorderColor','#64748B'),rx);
            rect(xx+line,yy+line,dx-2*(pad+line),dy-2*(pad+line),a('buttonColor','#ffffff24'),Math.max(0,rx-line));
            text(s,(x+.5)*dx,(y+.5)*dy,color,Math.min(fs,dy*.6),dx-5);
        }));break;
    }
    case 'Calendar':{
        const year=n('year',2026),month=n('month',1),day=n('day',1),first=new Date(year,month-1,1).getDay();
        const cell=w/7,row=h/8; text(year+' / '+month,cx,row*.5,color,row*.7);
        [...'日一二三四五六'].forEach((s,i)=>text(s,(i+.5)*cell,1.5*row,color,row*.57));
        for(let i=1;i<=new Date(year,month,0).getDate();i++){
            const j=first+i-1,x=(j%7+.5)*cell,y=(2.5+Math.floor(j/7))*row;
            if(i===day)circle(x,y,Math.min(cell,row)*.48);text(i,x,y,'white',row*.58);
        }break;
    }
    case 'Table':{
        const cols=n('columns',2),widths=a('columnWidths').split(',').map(Number),aligns=a('columnAlign').split(',');
        const rowHeight=n('rowHeight',32),pad=n('cellPadding',4),line=n('lineWidth',1);
        const header=yes('header'),zebra=yes('zebra');
        let x=0;
        items.forEach((label,i)=>{
            const row=Math.floor(i/cols),col=i%cols,cell=widths[col]||w/cols,y=row*rowHeight;
            if(col===0)x=0;
            const selected=row===n('selectedRow',-1);
            if(header&&row===0)rect(x,y,cell,rowHeight,a('headerColor','#28486A'));
            else if(zebra&&row%2)rect(x,y,cell,rowHeight,'#FFFFFF0D');
            if(selected)rect(x,y,cell,rowHeight,a('selectedColor','#26556B'));
            if(line){c.strokeStyle=a('lineColor','#FFFFFF40');c.lineWidth=line;c.strokeRect(x,y,cell,rowHeight);}
            const align=aligns[col]||'center';
            c.textBaseline='middle';c.textAlign=align;c.fillStyle=selected?a('selectedTextColor','#FFFFFF'):color;
            c.font=canvasFont([...font].find(m=>m.id===a('font')),Math.min(fs,rowHeight*.65),a('font'));
            c.fillText(label,x+(align==='left'?pad:align==='right'?cell-pad:cell/2),y+rowHeight/2,Math.max(1,cell-2*pad));
            x+=cell;
        });break;
    }
    case 'ViewList':{
        const selected=o.hasAttribute('bind')||o.hasAttribute('value')||o.hasAttribute('focusOrder')?v:-1;
        const {count,pitch,scroll,max}=listViewport(o,v,h);
        c.save();c.beginPath();c.rect(1,1,w-2,h-2);c.clip();
        c.fillStyle=color;c.font=canvasFont([...font].find(m=>m.id===a('font')),fs,a('font'));c.textAlign='left';c.textBaseline='middle';
        for(let i=Math.floor(scroll/pitch);i<count&&i*pitch-scroll<h;i++){
            const top=3+i*pitch-scroll;
            if(i===selected)rect(3,top,w-6,pitch-2,a('selectedColor','#26556B'),r);
            c.fillStyle=color;c.fillText(o.hasAttribute('itemCount')?'Item '+i:items[i],7,top+(pitch-2)/2,w-14);
        }
        if(max){const bar=Math.max(8,h*h/(count*pitch));rect(w-4,scroll/max*(h-bar),3,bar,color,1);}
        c.restore();break;
    }
    case 'Roller':case 'TextList':case 'Menu':case 'TabView':case 'Launcher':case 'CoverFlow':{
        const cols=k==='Launcher'?3:['TabView','CoverFlow'].includes(k)?items.length:1;
        const rows=k==='Roller'?n('rows',3):Math.ceil(items.length/cols),top=k==='Menu'?32:0;
        if(top)text(a('title','Menu'),cx,16,color);
        const dx=w/cols,dy=(h-top)/rows;
        if(k==='Roller')rect(0,cy-dy/2,w,dy,a('selectedColor',color));
        items.forEach((s,i)=>{
            const x=(i%cols)*dx,y=k==='Roller'?cy+(i-v-.5)*dy:top+Math.floor(i/cols)*dy;
            if(k==='TabView'&&i===v)rect(x,y+dy-3,dx,3);
            if(k==='Launcher'||k==='CoverFlow')rect(x+3,y+4,dx-6,dy-8,inks[i%6],8);
            text(s,x+dx/2,y+dy/2,'white',Math.min(fs,dy*.65),dx-8);
        });break;
    }
    case 'Window':case 'WinSlate':case 'MessageBox':rect(0,0,w,Math.min(32,h),color,r);text(a('title',k),cx,16);if(k==='MessageBox')text(a('text','OK'),cx,cy+12);break;
    case 'Toast':case 'StatusBar':case 'TextLine':case 'Span':case 'SlimLabel':case 'TextBox':case 'LabelExt':{
        c.translate(cx,cy);c.rotate(n('rotation')*tau/360);
        const lines=a('text',k).split('\n');lines.forEach((s,i)=>text(s,0,(i-(lines.length-1)/2)*fs,color));break;
    }
    case 'ArcLabel':{
        const s=[...a('text','SGL Studio')],radius=R-fs*.6;
        s.forEach((ch,i)=>{const angle=(i-(s.length-1)/2)*fs/Math.max(1,radius)*.7+n('angle')*tau/360;
            c.save();c.translate(cx,cy);c.rotate(angle);text(ch,0,-radius,color);c.restore();});break;
    }
    case 'Icon':{
        const glyph=a('glyph','diamond'),size=Math.max(1,R*.23);
        const shapes={diamond:[[0,-1],[1,0],[0,1],[-1,0]],check:[[-.86,0],[-.24,.62],[.88,-.68]],play:[[-.65,-.93],[.95,0],[-.65,.93]],back:[[.44,-.86],[-.48,0],[.44,.86]],home:[[-1,-.05],[0,-.94],[1,-.05],[.76,-.05],[.76,.85],[.22,.85],[.22,.19],[-.22,.19],[-.22,.85],[-.76,.85],[-.76,-.05]]};
        if(glyph==='pause'){for(const dx of [-.63,.18])rect(cx+R*dx,cy-R*.86,R*.45,R*1.72,color,1);}
        else{c.lineJoin=c.lineCap='round';path((shapes[glyph]||shapes.diamond).map(([x,y])=>[cx+x*R,cy+y*R]),color,size,!['check','back'].includes(glyph));}
        break;
    }
    case 'Circle':circle(cx,cy,R);break;
    case 'Led':circle(cx,cy,R,v?color:bg);circle(cx-R*.3,cy-R*.3,R*.25,'#ffffff40');break;
    case 'Ball':{const gradient=c.createRadialGradient(cx-R*.35,cy-R*.35,0,cx,cy,R);gradient.addColorStop(0,'white');gradient.addColorStop(.45,color);gradient.addColorStop(1,bg);circle(cx,cy,R,gradient);break;}
    case 'Ring':case 'Spinner':circle(cx,cy,R-t/2,color,t,0,k==='Spinner'?tau*.75:tau);break;
    case 'Polygon':path(a('vertices','0,'+h+';'+cx+',0;'+w+','+h).split(';').map(s=>s.split(',').map(Number)),color,1,true);break;
    case 'Curve':c.beginPath();c.moveTo(0,h-2);c.bezierCurveTo(cx,h,cx,0,w,2);c.strokeStyle=color;c.lineWidth=t;c.stroke();break;
    case 'RectExt':c.beginPath();c.roundRect(0,0,w,h,['TL','TR','BR','BL'].map(p=>n('radius'+p)));c.fillStyle=bg;c.fill();break;
    case 'Gauge':{
        const start=n('startAngle',135)*tau/360,sweep=n('sweep',270)*tau/360;
        const max=n('max',100),min=n('min'),span=max-min,warning=n('warningValue',max+1);
        if(modern){
            const radius=Math.floor((Math.min(w,h)-1)/2)-3;
            if(radius<8)break;
            const arc=Math.min(n('arcWidth',Math.max(3,Math.floor(radius/12))),Math.floor(radius/3));
            const outer=radius-arc-4,len=Math.min(n('scaleLength',Math.max(3,Math.floor(radius/11))),Math.floor(radius/4));
            const hub=Math.min(n('hubRadius',Math.max(3,Math.floor(radius/15))),Math.floor(radius/3));
            const threshold=Math.max(0,Math.min(1,(warning-min)/span)),alert='#FB7185';
            const band=(from,to,ink)=>{if(to>from)circle(cx,cy,radius-arc/2,ink,arc,start+from*sweep,start+to*sweep);};
            c.lineCap='round';band(0,1,'#30445D');band(threshold,1,'#6B3447');band(0,Math.min(f,threshold),color);band(threshold,f,alert);
            if(radius<22)break;
            const divisions=Math.max(1,Math.min(90,n('scaleAngle')?Math.floor(n('sweep',270)/n('scaleAngle')):n('scaleStep')?Math.ceil(span/n('scaleStep')):10));
            const minors=divisions<=16&&radius>=65?5:divisions<=24?2:1,count=divisions*minors,labelR=outer-len-fs;
            const label=a('textColor','#E2E8F0');
            for(let j=0;j<=count;j++){
                if(j===count&&sweep===tau)break;
                const amount=j/count,angle=start+sweep*amount,major=j%minors===0;
                const ink=amount>=threshold&&warning<=max?alert:amount<=f?color:a('scaleColor','#7893AD');
                c.save();if(!major)c.globalAlpha*=.67;
                path([polar(angle,outer),polar(angle,outer-(major?len:Math.max(2,len/2)))],ink,Math.min(6,n('scaleWidth',1)+(major?1:0)));c.restore();
                if(major&&labelR>fs*2&&(j/minors)%n('textInterval',2)===0){
                    const [x,y]=polar(angle,labelR);text(min+Math.round(amount*span),x,y,label,fs);
                }
            }
            path([[cx,cy],polar(start+sweep*f,outer-len-3)],v>=warning?alert:a('pointerColor','#EDF6FF'),Math.min(hub,n('pointerWidth',3)));
            circle(cx,cy,hub+2,'#192A3E');circle(cx,cy,hub,a('hubColor',color));circle(cx,cy,Math.max(1,hub/3),'#fff');
            if(radius>=3*fs&&n('sweep',270)<=320)text(Math.max(min,Math.min(max,v)),cx,cy+radius*.7,v>=warning?alert:label,fs);
            break;
        }
        const arc=n('arcWidth',R*.11),outer=R-arc/2-2,inner=R-arc-6;
        const ink=v>=warning?'#FF8A66':color;
        circle(cx,cy,outer,'#ffffff30',arc,start,start+sweep);
        if(f)circle(cx,cy,outer,ink,arc,start,start+sweep*f);
        const step=n('scaleStep',0),ticks=Math.min(360,Math.max(1,Math.floor(step?span/step:n('sweep',270)/n('scaleAngle',27))));
        for(let j=0;j<=ticks;j++){
            const angle=start+sweep*j/ticks,mark=inner-n('scaleLength',R*.08);
            path([polar(angle,mark),polar(angle,inner)],a('scaleColor','#ABC4DA'),n('scaleWidth',1));
            if(o.hasAttribute('textInterval')&&j%n('textInterval')===0){
                const [x,y]=polar(angle,mark-10);text(Math.round(min+span*j/ticks),x,y,a('textColor','#fff'),Math.min(fs,12),30);
            }
        }
        path([[cx,cy],polar(start+sweep*f,R*.65)],a('pointerColor',ink),n('pointerWidth',3));
        circle(cx,cy,n('hubRadius',4),a('hubColor',ink));text(v,cx,cy+R*.5,a('textColor','#fff'));break;
    }
    case 'Bar':rect(0,0,w*f,h,color,r);break;
    case 'Battery':case 'Charge':{
        if(modern){
            const vertical=yes('vertical'),level=Math.round(f*100),edge=a('borderColor','#7893AD');
            const ink=level<=20?a('lowColor','#FB7185'):level<=50?a('mediumColor','#FBBF24'):a('highColor',color);
            rect(0,0,w,h,bg);
            let x=2,y=2,bw=w-4,bh=h-4;
            const fw=Math.ceil(fs*.55)*4,label=a('textColor','#E2E8F0');
            if(vertical&&bh>fs+44&&bw>=fw){
                text(level+'%',cx,y+bh-fs/2,label,fs,bw);bh-=fs+6;
            }else if(!vertical&&bw>fw+58&&bh>=fs){
                text(level+'%',x+bw-fw/2-2,cy,label,fs,fw);bw-=fw+12;
            }
            if(bw<12||bh<12)break;
            const tip=Math.max(2,Math.floor(Math.min(bw,bh)/10));
            if(vertical&&bw>bh*2/3){bw=Math.floor(bh*2/3);x=cx-bw/2;}
            if(!vertical&&bh>bw*2/3){bh=Math.floor(bw*2/3);y=cy-bh/2;}
            const cross=vertical?bw:bh,corner=Math.max(2,Math.floor(cross/5)),border=cross>=22?2:1;
            if(vertical){rect(x+bw/3,y,bw/3,tip+1,edge,tip/2);y+=tip+2;bh-=tip+2;}
            else{rect(x+bw-tip-1,y+bh/3,tip+1,bh/3,edge,tip/2);bw-=tip+2;}
            if(bw<8||bh<8)break;
            rect(x,y,bw,bh,edge,corner);
            rect(x+border,y+border,bw-2*border,bh-2*border,bg,corner-border);
            const pad=Math.max(2,Math.min(6,Math.floor(cross/8)));
            x+=pad;y+=pad;bw-=2*pad;bh-=2*pad;
            if(bw<=0||bh<=0)break;
            const run=vertical?bh:bw,gap=cross>=24?2:1;
            const cells=Math.max(1,Math.min(n('cells',5),Math.floor(run/(gap+2)))),step=(run-(cells-1)*gap)/cells;
            for(let i=0;i<cells;i++){
                const pos=Math.floor(i*step)+i*gap,size=Math.floor((i+1)*step)-Math.floor(i*step);
                const radius=Math.min(3,Math.floor(Math.min(bw,bh,size)/3)),lit=Math.round(size*Math.min(1,Math.max(0,level*cells/100-i)));
                const cell=(len,shade)=>vertical?rect(x,y+bh-pos-len,bw,len,shade,Math.min(radius,len/2)):rect(x+pos,y,len,bh,shade,Math.min(radius,len/2));
                cell(size,'#30445D');if(lit)cell(lit,ink);
            }
            if(yes('charging')&&bw>=14&&bh>=14){
                const mx=x+bw/2,my=y+bh/2,dy=Math.min(bw,bh)/2-1,dx=dy/2;
                path([[mx+dx/2,my-dy],[mx-dx,my],[mx+dx,my],[mx-dx/2,my+dy]],a('chargingColor','#FFFFFF'),Math.max(2,dy/4));
            }
            break;
        }
        const vertical=yes('vertical'),cells=n('cells',1),len=vertical?h:w,cross=vertical?w:h,tip=Math.min(9,len*.07);
        const edge=a('borderColor',bg),ink=a(yes('charging')?'chargingColor':f<=.2?'lowColor':f<=.5?'mediumColor':'highColor',color);
        c.save();if(vertical){c.translate(0,h);c.rotate(-tau/4);}
        rect(0,0,len-tip,cross,edge,5);rect(len-tip,cross*.3,tip,cross*.4,edge,2);
        rect(2,2,len-tip-4,cross-4,bg,4);
        const size=(len-tip-8)/cells;
        for(let i=0;i<cells;i++){
            const filled=Math.min(1,Math.max(0,f*cells-i));
            rect(4+size*i,4,Math.max(.2,size-(cells>1?2:0))*filled,cross-8,ink,2);
        }
        c.restore();text((yes('charging')?'ϟ ':'')+Math.round(f*100)+'%',cx,cy,a('textColor','#fff'));break;
    }
    case 'Chart':case 'Scope':{
        const count=Math.max(2,Math.min(1024,n('points',60))),labels=yes('axisLabels');
        const pad=modern?(labels?38:8):labels?34:1,edge=modern?(labels?11:8):0;
        const xmax=modern?w-(labels?14:9):w,ymax=modern?h-9-(labels?fs+5:0):h,dx=xmax-pad,dy=ymax-edge;
        const span=n('max',100)-n('min'),axis=a('axisColor',modern?'#A7BFD8':'#9AAEC5'),grid=a('gridColor',modern?'#30445D':'#FFFFFF');
        if(modern&&a('borderColor')){c.strokeStyle=a('borderColor');c.lineWidth=1;c.strokeRect(.5,.5,w-1,h-1);}
        if(dx<=0||dy<=0||span<=0)break;
        for(const vertical of [false,true]){
            const range=vertical?span:count-1,step=n(vertical?'yStep':'xStep'),length=vertical?dy:dx;
            const fixed=step>0&&Math.floor(range/step)<=64;
            const divisions=fixed?Math.floor(range/step):Math.min(range,modern?(vertical?4:6):5);
            for(let i=0;i<=divisions;i++){
                const tick=fixed?step*i:Math.floor(i*range/divisions),offset=length*(fixed?tick/range:i/divisions);
                const x=vertical?pad:pad+offset,y=vertical?ymax-offset:ymax;
                if(yes('grid',modern)){
                    c.save();c.globalAlpha*=n('gridAlpha',modern?180:38)/255;if(yes('gridDashed'))c.setLineDash([4,3]);
                    path([[x,y],vertical?[xmax,y]:[x,edge]],grid,1);c.restore();
                }
                if(yes('axisTicks'))path([[x,y],vertical?[x-3,y]:[x,y+3]],axis,1);
                if(labels&&(i===0||i===divisions||length>=divisions*(vertical?fs:24))){
                    if(vertical)text(n('min')+tick,pad-19,modern?y:8+(h-16)*(1-offset/length),axis,modern?fs:11,30);
                    else if(modern)text(tick,x,y+5+fs/2,axis,fs,25);
                }
            }
        }
        if(modern)inks.splice(1,inks.length-1,'#60A5FA','#FFB460','#EF476F','#C084FC','#ACC654','#EF7498','#FDE047');
        const palette=[color,...a('seriesColors').split(',')],keys=[a('bind'),...a('series').split(',').filter(Boolean)];
        keys.forEach((key,j)=>{
            let data=j?[]:a('history').split(',').filter(Boolean).map(Number),live=S.history?.[key];
            data=(live?.length?live:data.concat(S.values[key]??v)).slice(-count);
            const coords=Array(count-data.length).fill(data[0]).concat(data).map((num,i)=>[pad+i*(modern?dx:dx-1)/(count-1),modern?ymax-dy*ratio(num):ymax-1-(dy-2)*ratio(num)]);
            const ink=palette[j]||inks[j%inks.length],plot=a('plotMode','line'),lw=n('lineWidth',2);
            const line=seriesPath(coords,modern);c.lineJoin='round';c.lineCap='round';
            if(yes('fill',true)&&(!modern||plot!=='points')){
                const area=new Path2D(line);area.lineTo(xmax,ymax);area.lineTo(pad,ymax);area.closePath();
                c.save();c.globalAlpha*=n('fillAlpha',modern?100:40)/255;
                if(modern){
                    const gradient=c.createLinearGradient(0,edge,0,ymax);
                    gradient.addColorStop(0,ink);gradient.addColorStop(1,ink+'00');c.fillStyle=gradient;
                }else c.fillStyle=ink;
                c.fill(area);c.restore();
            }
            if(plot!=='points'){c.strokeStyle=ink;c.lineWidth=lw;c.stroke(line);}
            if(plot!=='line')coords.forEach(([x,y])=>{
                const size=n('pointSize',modern?3:lw+1);
                if(a('pointShape')==='square')rect(x-size,y-size,2*size,2*size,ink);else circle(x,y,size,ink);
            });
            if(modern&&(plot==='line'||a('pointShape')!=='square')){
                const [x,y]=coords.at(-1),size=plot==='line'?3:n('pointSize',3);
                c.save();c.globalAlpha*=.25;circle(x,y,size+3,ink);c.restore();
                circle(x,y,size,ink);circle(x,y,1,'#FFFFFF');
            }
        });break;
    }
    case 'BarChart':case 'Spectrum':{
        const max=Math.max(...data,1),dx=w/data.length;
        data.forEach((val,i)=>rect(i*dx+1,h*(1-val/max),Math.max(1,dx-2),h*val/max,color,2));break;
    }
    case 'PieChart':{
        const sum=data.reduce((a,b)=>a+b,0)||1;let angle=-tau/4;
        data.forEach((val,i)=>{c.beginPath();c.moveTo(cx,cy);c.arc(cx,cy,R,angle,angle+=tau*val/sum);c.fillStyle=inks[i%6];c.fill();});break;
    }
    case 'AnalogClock':case 'DigitalClock':{
        const time=[n('hour',12),n('minute'),n('second')];
        if(k==='DigitalClock')text(time.map(x=>String(x).padStart(2,'0')).join(':'),cx,cy,color);
        else{
            circle(cx,cy,R,bg);for(let i=0;i<12;i++)circle(...polar(tau*i/12,R*.9),1.5,'#fff');
            time[0]+=time[1]/60;time.forEach((v,i)=>path([[cx,cy],polar(tau*(v/(i?60:12)-.25),R*[.5,.75,.84][i])],i===2?color:'white',3-i));
        }break;
    }
    case 'QRCode':case 'Barcode':{
        const im=code(k,a('text','12345678'),color,bg);c.imageSmoothingEnabled=false;
        if(im)c.drawImage(im,0,0,w,h);else text('编码失败');break;
    }
    case 'Sprite':case 'ImageExt':case 'Gif':case 'UnzipImage':{
        const img=imageFor(a('src')),scale=n('scale',100)/100;
        if(img){c.translate(cx,cy);c.rotate(n('rotation')*tau/360);c.scale(scale,scale);c.drawImage(img,-cx,-cy,w,h);break;}
    }
    case 'FileBrowser':case 'FileDialog':case 'Explorer':{
        const size=n('iconWidth',20),path=a('device','/');text(path,cx,15,a('pathColor',color),Math.min(fs,14));
        rect(3,31,w-6,size+10,a('selectedColor','#315576'),Math.min(4,r));
        rect(9,35,size*.5,5,'#E9BA57',1);rect(9,38,size,size*.72,'#F4CC73',2);
        text('..',size+22,34+size*.5,color,fs);text('设备文件系统',cx,h-16,'#9CB2CC',12);break;
    }
    default:rect(0,0,w,h,bg,r);text(Widgets[k].title,cx,cy-10,color);text(a('path')||a('device')||a('src')||'设备资源',cx,cy+13,'white',12);
    }
};
})();
