const {chromium}=require('playwright-core'),fs=require('fs'),url=require('url'),path=require('path'),assert=require('node:assert/strict');
(async()=>{
const browser=await chromium.launch({executablePath:process.env.CHROME_PATH||process.env.PROGRAMFILES+'/Google/Chrome/Application/chrome.exe',headless:true});
try{
const p=await browser.newPage({viewport:{width:1500,height:900}});
const errors=[];p.setDefaultTimeout(5000);p.on('pageerror',e=>errors.push(e.message));
await p.addInitScript(xml=>{
  let receive;
  window.chrome.webview={addEventListener:(name,fn)=>{if(name==='message')receive=fn},
    postMessage:m=>{if(m.xml)xml=m.xml;
       queueMicrotask(()=>receive({data:{id:m.id,result:{xml,values:{count:0},path:'test/project.xml'}}}));}};
},fs.readFileSync('samples/Counter/project.xml','utf8'));
await p.goto(url.pathToFileURL(path.resolve('src/App/web/index.html')).href);
await p.waitForFunction(()=>window.S?.doc);
await p.evaluate(()=>selectWidget('plus'));
await p.getByText('薄荷',{exact:true}).click();
await p.waitForFunction(()=>S.doc.querySelector('Screen > Button').getAttribute('bg')==='#40DCBE');
await p.evaluate(()=>setNav('widgets'));
assert.equal(await p.locator('[data-sglkind]:not([hidden])').count(),44);
assert.deepEqual(await p.locator('.kit-tabs button').allTextContents(),['常用','全部','我的组件']);
await p.locator('.kit-tabs button').nth(1).click();
assert.equal(await p.locator('[data-sglkind]:not([hidden])').count(),69);
for(const [name,count] of [['现代绘制',6],['官方兼容',25],['硬件加速',1]]){
    await p.fill('.ins-search input',name);
    assert.equal(await p.locator('[data-sglkind]:not([hidden])').count(),count);
}
await p.locator('.kit-tabs button').first().click();
await p.locator('#addReadout').click();
await p.selectOption('#digitMode','fixed');
await p.selectOption('#digitCount','3');
await p.waitForFunction(()=>S.doc.querySelector('NumericDisplay').getAttribute('digits')==='3');
await p.evaluate(()=>setNav('widgets'));
await p.locator('#addReadout').click();
await p.selectOption('#digitMode','rolling');
await p.waitForFunction(()=>S.doc.querySelector('NumericDisplay[roll]')?.getAttribute('roll')==='count,count');
assert.equal(await p.locator('[data-wheel]').count(),2);
await p.evaluate(()=>setNav('widgets'));
await p.fill('.ins-search input','GifDec');
assert.equal(await p.locator('[data-sglkind]:not([hidden])').count(),1);
await p.evaluate(()=>setNav('pages'));
const box=await p.locator('#targets').boundingBox();
await p.mouse.move(box.x+2,box.y+2);await p.mouse.down();
await p.mouse.move(box.x+box.width-2,box.y+box.height-2,{steps:6});await p.mouse.up();

await p.fill('#partName','MyCard');await p.getByText('创建组件',{exact:true}).click();
await p.getByText('收藏到本机',{exact:true}).click();
await p.getByText('添加到当前页面',{exact:true}).click();
await p.evaluate(()=>window.openParts());
await p.getByText('导入 MyCard',{exact:true}).click();
await p.getByText('导出 XML',{exact:true}).waitFor();
const saved=p.waitForEvent('download');
await p.getByText('导出 XML',{exact:true}).click();
const downloaded=await saved;
assert.match(downloaded.suggestedFilename(),/^MyCard\d+\.xml$/);
const chooser=p.waitForEvent('filechooser');
await p.evaluate(()=>window.openParts());
await p.getByText('导入组件 XML',{exact:true}).click();
await (await chooser).setFiles(await downloaded.path());
await p.waitForFunction(()=>S.doc.querySelectorAll('Components>Component').length===3);
await p.evaluate(()=>{setNav('pages');S.doc.querySelector('Screen > Button > Event').remove()});
await p.locator('[data-label="plus"]').first().click({button:'right'});
await p.getByText('制作组件',{exact:true}).click();
await p.fill('#partName','CallbackPart');
await p.fill('[data-callback]','on_start');
await p.getByText('创建组件',{exact:true}).click();
await p.getByText('添加到当前页面',{exact:true}).click();
const result=await p.evaluate(()=>new XMLSerializer().serializeToString(S.doc));
assert.match(result,/onClick_0="on_start"/);console.log("PASS 44 common widgets, fixed and rolling NumericDisplay, advanced search, marquee, instance, shelf, export/import, context menu, callback");assert.match(result,/<MyCard /);
assert.deepEqual(errors,[]);if(process.argv[2])fs.writeFileSync(process.argv[2],result);
if(process.env.WIDGET_PROFILE){
    const root=process.env.WIDGET_PROFILE;
    const common=await p.evaluate(()=>Object.keys(Widgets).filter(k=>!specialWidgetKinds.has(k)));
    for(const k of common){
        const xml=fs.readFileSync(path.join(root,k,'project.xml'),'utf8');
        await p.evaluate(xml=>{
            S.doc=new DOMParser().parseFromString(xml,'application/xml');
            S.page='home';setNav('pages');selectWidget(S.doc.querySelector('Screen > *').id);
        },xml);
        const looks=p.locator('#right .kit-looks button');
        assert.equal(await looks.count(),3,k);
        await looks.nth(1).click();
        await p.waitForFunction(()=>!window.inspectorPending?.());
        const styled=await p.evaluate(()=>new XMLSerializer().serializeToString(S.doc));
        assert.match(styled,/#40DCBE|#142B36|#EDFDFB|alpha="191"|interval="80"/,k);
        fs.writeFileSync(path.join(root,k,'styled.xml'),styled);
    }
    assert.deepEqual(errors,[]);
    console.log('PASS 44 widget inspector presets');
}
}finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1)});
