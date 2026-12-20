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
await p.selectOption('[data-property-key]','alpha');
await p.selectOption('[data-property-source]','count');
await p.waitForFunction(()=>S.doc.querySelector('Button').getAttribute('alpha')==='{count}');
await p.getByText('点击播放',{exact:true}).click();
await p.waitForFunction(()=>S.doc.querySelector('Animation[target="plus"][autoplay="false"]'));
const select=p.locator('#right select').filter({has:p.locator('option[value="alpha"]')}).first();
await select.selectOption('alpha');
await p.waitForFunction(()=>S.doc.querySelector('Animation[property="alpha"]'));
const xml=await p.evaluate(()=>new XMLSerializer().serializeToString(S.doc));
assert.match(xml,/<Start target="animation1"/);
assert.match(xml,/<Increment variable="count"/);
assert.deepEqual(errors,[]);
if(process.argv[2])fs.writeFileSync(process.argv[2],xml);
console.log('PASS binding, selected widget, click action, alpha animation and existing event');
}finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1)});
