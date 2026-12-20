using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SglStudio.Desktop;

internal sealed partial class Window : Form
{
    const string Home="https://studio.local/index.html";
    readonly WebView2 browser=new(){Dock=DockStyle.Fill};
    readonly Workspace project;
    readonly SemaphoreSlim gate=new(1);
    readonly string[] args=Environment.GetCommandLineArgs();
    readonly string web=Path.Combine(AppContext.BaseDirectory,"web");
    bool finished,busy,waitingForClose,ready;
    bool Testing=>args.Any(a=>a is "--capture" or "--smoke" or "--catalog-test" or "--mcp-test");

    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Window());
    }
    Window()
    {
        project=new Workspace(this);
        Text="SGL Studio";StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(1030,650);
        ClientSize=args.Contains("--wide")?new Size(1920,1170):new Size(1440,900);
        if(!Testing)WindowState=FormWindowState.Maximized;
        else{ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-8000,-8000);}
        Controls.Add(browser);
        Shown+=Start;
        FormClosing+=RequestClose;
        FormClosed+=(_,_)=>{StopMcp();browser.Dispose();project.Dispose();ApplyUpdate();};
    }
    async void RequestClose(object? sender,FormClosingEventArgs e)
    {
        if(finished)return;
        if(!ready){e.Cancel=busy || !project.Confirm();return;}
        e.Cancel=true;
        if(waitingForClose)return;
        waitingForClose=true;
        try{
            await browser.CoreWebView2.ExecuteScriptAsync("window.prepareClose()");
        }catch(InvalidOperationException){
            waitingForClose=false;
            if(!busy&&project.Confirm()){finished=true;BeginInvoke(Close);}
        }
    }

    async void Start(object? sender,EventArgs e)
    {
        try{
            Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
            if(!Testing)ProjectFiles.OnStartup();
            string profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SglStudio","WebView2");
            if(Testing && args.Contains("--welcome-test")) profile=Path.Combine(Path.GetTempPath(),"SglStudio","WelcomeTestProfile");
            var env=await CoreWebView2Environment.CreateAsync(null,profile);
            await browser.EnsureCoreWebView2Async(env);
            var view=browser.CoreWebView2;
            view.AddWebResourceRequestedFilter("https://frames.invalid/*",CoreWebView2WebResourceContext.Image);
            view.WebResourceRequested+=(_,request)=>{
                var data=project.CurrentFrame;
                request.Response=env.CreateWebResourceResponse(data==null?null:new MemoryStream(data,false),
                    data==null?404:200,data==null?"Closed":"OK","Content-Type: image/bmp\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: https://studio.local");
            };
            view.Settings.AreDevToolsEnabled=false;
            view.Settings.AreDefaultContextMenusEnabled=false;
            view.Settings.AreBrowserAcceleratorKeysEnabled=false;
            view.Settings.IsZoomControlEnabled=false;
            view.Settings.IsStatusBarEnabled=false;
            view.Settings.AreHostObjectsAllowed=false;
            view.Settings.IsSwipeNavigationEnabled=false;
            view.SetVirtualHostNameToFolderMapping("studio.local",web,CoreWebView2HostResourceAccessKind.Deny);
            view.NavigationStarting+=(_,a)=>a.Cancel=a.Uri!=Home;
            view.NewWindowRequested+=(_,a)=>a.Handled=true;
            view.PermissionRequested+=(_,a)=>a.State=CoreWebView2PermissionState.Deny;
            view.WebMessageReceived+=Message;
            view.NavigationCompleted+=(_,a)=>{if(!a.IsSuccess)Fail(new IOException("无法打开本地工作台 "+a.WebErrorStatus));};
            if(Testing){
                await view.AddScriptToExecuteOnDocumentCreatedAsync("""
                    addEventListener('error',e=>chrome.webview.postMessage({action:'testError',error:e.message+' '+e.filename+':'+e.lineno}));
                    addEventListener('unhandledrejection',e=>chrome.webview.postMessage({action:'testError',error:String(e.reason?.stack||e.reason)}));
                    """);
            }
            view.Navigate(Home);
            if(Testing){await Task.Delay(args.Contains("--mcp-test")?420000:90000);if(!finished)Fail(new TimeoutException("WebView2 测试超时"));}
        }catch(Exception ex){Fail(ex);}
    }


    async void Message(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(e.Source!=Home||finished)return;
        var q=JsonSerializer.Deserialize<JsonElement>(e.WebMessageAsJson);
        if(q.ValueKind!=JsonValueKind.Object||!q.TryGetProperty("action",out var a))return;
        string? action=a.GetString();if(action=="ready")ready=true;
        if(Testing && action=="testError"){Fail(new Exception(q.GetProperty("error").GetString()));return;}
        if(!q.TryGetProperty("id",out var id))return;
        await gate.WaitAsync();
        try{
            if(finished||IsDisposed)return;
            busy=true;
            if(action=="checkUpdate"&&!Testing) _ = CheckUpdate(true);
            var result=action is "checkUpdate" or "ready" or "closeReady"?new {}:action=="automation"?Automation(q):await project.Handle(q);
            if(action=="closeReady" && waitingForClose){
                waitingForClose=false;
                if(q.GetProperty("allow").GetBoolean() && project.Confirm()){
                    if(Testing)File.WriteAllText(args.Last(),"PASS");
                    finished=true;BeginInvoke(Close);
                }
            }
            browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {id,ok=true,result}));
        }catch(Exception ex){
            if(!IsDisposed)browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {id,ok=false,error=ex.Message}));
        }finally{busy=false;gate.Release();}
        if(Testing&&action=="ready")await Check();
        if(!Testing&&action=="ready")_ = CheckUpdate(false);
    }
    void Fail(Exception ex)
    {
        if(finished)return;
        finished=true;
        Environment.ExitCode=1;
        if(Testing)File.WriteAllText(args.Last()+".error",ex.ToString());
        else MessageBox.Show(this,ex is WebView2RuntimeNotFoundException?"请安装 Microsoft Edge WebView2 运行时后再启动。":ex.Message,"启动失败");
        Close();
    }
    async Task Check()
    {
        try{
            string path=args.Last();
            var view=browser.CoreWebView2;
            await Task.Delay(300);
            if(args.Contains("--performance-test"))await PerformanceCheck(path);
            if(args.Contains("--mcp-test")){await McpCheck(path);return;}
            if(args.Contains("--capture")){
                string mode=args.Contains("--xml")?"xml":args.Contains("--code")?"code":args.Contains("--sim")?"sim":"design";
                string nav=args.Contains("--resources")?"assets":args.Contains("--variables")?"vars":args.Contains("--widgets")?"widgets":args.Contains("--layers")?"layers":args.Contains("--library")?"library":"pages";
                await view.ExecuteScriptAsync($"window.setNav('{nav}');window.openMode('{mode}')");
                if(args.Contains("--project"))
                    await view.ExecuteScriptAsync("S.tab='project';window.renderRight();document.querySelector('[data-k=touchTrigger]')?.closest('.block')?.scrollIntoView({block:'center'});");
                await Task.Delay(mode=="code"?2200:600);
                if(args.Contains("--native")){
                    await view.ExecuteScriptAsync("window.startNative()");
                    for(int i=0;i<600;i++){
                        if(finished)return;
                        if(await view.ExecuteScriptAsync("document.querySelector('.native-frame')?.naturalWidth>0")=="true")break;
                        await Task.Delay(100);
                    }
                    if(await view.ExecuteScriptAsync("document.querySelector('.native-frame')?.naturalWidth>0")!="true")
                        throw new TimeoutException("No native frame");
                    await Task.Delay(200);
                }
                if(args.Contains("--welcome-test"))await WelcomeCheck(path);
                if(args.Contains("--welcome-home")){await view.ExecuteScriptAsync("showWelcome('home')");await Task.Delay(150);}
                using var stream=File.Create(path);
                await view.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
            }else{
                bool passed=false;
                await view.ExecuteScriptAsync(args.Contains("--components")?ComponentScript:args.Contains("--advisor")?AdvisorScript:CheckScript);
                for(int i=0;i<750;i++){
                    await Task.Delay(100);
                    if(finished)return;
                    string value=await view.ExecuteScriptAsync("window.testResult||''");
                    if(value=="\"\"")continue;
                    if(value!="\"PASS\"")throw new Exception(value);
                    passed=true;break;
                }
                if(!passed)throw new TimeoutException();
                Close();
                return;
            }
            finished=true;Close();
        }catch(Exception ex){Fail(ex);}
    }
    const string ComponentScript="""
        (async()=>{
          await project('sample',{sample:'BatteryCard'});
          const part=S.doc.querySelector('Components > Component[name="BatteryCard"]');
          if(!part)throw Error('Missing battery component');
          ComponentKit.edit(part);
          const dlg=document.querySelector('dialog.kit-design');
          dlg.querySelector('[data-preview]').click();
          for(let i=0;i<600;i++){
            await new Promise(resolve=>setTimeout(resolve,100));
            const frame=dlg.querySelector('main img');
            if(frame?.naturalWidth===350 && frame.naturalHeight===196 && dlg.querySelector('.kit-budget').innerText.includes('堆预留')){
              dlg.querySelector('[data-preview]').click();
              dlg.querySelector('[data-save]').click();
              for(let j=0;j<100&&dlg.open;j++)await new Promise(resolve=>setTimeout(resolve,50));
              if(dlg.open)throw Error(dlg.querySelector('footer').innerText);
              window.testResult='PASS';return;
            }
            if(!dlg.querySelector('[data-run]')?.disabled && !frame?.src)break;
          }
          throw Error(dlg.querySelector('footer').innerText);
        })().catch(e=>window.testResult=String(e.stack||e));
        """;
    const string AdvisorScript="""
        (async()=>{
          const wait=async check=>{
            for(let i=0;i<600;i++){if(check())return;await new Promise(r=>setTimeout(r,100))}
            throw Error('profile timeout '+document.querySelector('#right').innerText.slice(-400));
          };
          S.tab='project';renderRight();
          const change=(selector,value)=>{
            const field=document.querySelector('#right '+selector);
            field.value=value;field.dispatchEvent(new Event('change',{bubbles:true}));
          };
          change('[data-profile]','256/64');
          await wait(()=>S.heapReport?.peak>0 && !S.probeEpoch);
          const start=S.heapReport, plan=start.plans[0];
          if(plan.lines!==10||plan.saved<=0||plan.reasons.length||start.plans.length!==3)throw Error('recommendation');
          change('[data-memory-mode]','compact');
          await wait(()=>document.querySelector('[data-memory-plan="compact"]'));
          change('[data-memory-mode]','speed');
          await wait(()=>document.querySelector('[data-memory-plan="speed"]'));
          const button=[...document.querySelectorAll('#right button')].find(b=>b.textContent.trim()==='应用推荐配置');
          if(!button||button.disabled)throw Error('apply disabled');
          button.click();
          await wait(()=>S.heapReport && S.heapReport!==start && !S.probeEpoch);
          const d=S.doc.querySelector('Display');
          if(+d.getAttribute('heap')!==plan.heap||+d.getAttribute('bufferLines')!==10||S.heapReport.plans[0].saved!==0)throw Error('apply');
          const previous=await host('undo');
          if(previous.xml.includes('heap="'+plan.heap+'"'))throw Error('undo');
          await host('undo');
          window.testResult='PASS';
        })().catch(e=>window.testResult=String(e.stack||e));
        """;
    const string CheckScript="""
        (async()=>{
          const assert=(x,msg)=>{if(!x)throw Error(msg)};
          assert(S.page==='home','startup');const start=await host('init');
          S.tab='project';renderRight();
          const touch=k=>document.querySelector('#right [data-k="'+k+'"]');
          const preset=async (name,expected)=>{
            const btn=[...document.querySelectorAll('#right button')].find(b=>b.textContent.trim()===name);
            assert(btn,'touch preset '+name);
            btn.click();
            for(let i=0;i<80&&btn.isConnected;i++)await new Promise(r=>setTimeout(r,25));
            const cfg=(await host('init')).xml;
            const display=new DOMParser().parseFromString(cfg,'application/xml').querySelector('Display');
            for(const [k,v] of Object.entries(expected))assert(display.getAttribute(k)===v,'touch save '+k);
          };
          assert(touch('touchTolerance').value==='2'&&touch('touchTrigger').value==='event'&&touch('touchReleaseMs').value==='0','touch defaults');
          await preset('电容屏推荐',{touchTolerance:'10',touchTrigger:'press',touchReleaseMs:'40'});
          await preset('恢复默认',{touchTolerance:null,touchTrigger:null,touchReleaseMs:null});
          for(const section of ['widgets','layers','assets','vars','pages']){await setNav(section);assert(S.nav===section,section)}
          await setNav('assets');
          const bits=document.querySelector('[data-draft="bpp"]');
          assert(bits?.value==='4','font controls');
          bits.value='1';bits.dispatchEvent(new Event('change',{bubbles:true}));
          assert(document.querySelector('[data-draft="compression"]').disabled,'mono');
          bits.value='4';bits.dispatchEvent(new Event('change',{bubbles:true}));
          await setNav('pages');
          const a=await host('init'), b=await host('apply',{xml:a.xml.replace('value="76"','value="42"')});
          assert(b.values.soc===42 && b.canUndo,'apply');
          assert((await host('undo')).values.soc===76,'undo');
          assert((await host('redo')).values.soc===42,'redo');
          await host('undo');
          await openMode('xml');
          assert(S.mode==='xml'&&cm.getValue().includes('<Project'),'xml');
          cm.replaceRange('!',{line:0,ch:0});
          assert(!await applyXml(),'invalid XML accepted');
          cm.undo();
          assert(await applyXml(),'recovery');
          await openMode('sim');
          await sim('click','navsettings');
          assert(S.page==='settings','navigation');
          await sim('input','socSlider',42);
          assert(S.values.soc===42,'TwoWay');
          await sim('click','back');
          assert(S.page==='home','back');
          const c=await host('sim',{kind:'set',name:'soc',value:42});
          assert(c.values.soc===42,'binding');
          await openMode('code');
          assert(cm.getValue().includes('ui_init'),'C preview');
          const d=await host('code');
          assert(d.files['ui.c'].includes('ui_init')&&d.fonts.length===8,'code');
          const n=await host('native',{page:'home'}),f=await host('frame');
          assert(n.width===800&&f.src.length>10000,'native');
          openNative(n);
          const dialog=document.querySelector('.native-preview'),img=dialog.querySelector('.native-frame');
          const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));
          for(let i=0;i<60&&!img.naturalWidth;i++)await wait(50);
          assert(img.naturalWidth===800,'native bitmap');
          const checkFit=()=>{
            const r=img.getBoundingClientRect();
            assert(dialog.scrollWidth<=dialog.clientWidth && dialog.scrollHeight<=dialog.clientHeight,'native overflow');
            assert(r.width>0 && Math.abs(r.width*480/800-r.height)<1,'native aspect');
            return r;
          };
          checkFit();
          dialog.style.setProperty('--device-width','400px');
          const r=checkFit();
          const ctx=document.createElement('canvas').getContext('2d');
          const pixel=()=>{ctx.drawImage(img,733,443,1,1,0,0,1,1);return ctx.getImageData(0,0,1,1).data[1]};
          const before=pixel();
          for(const type of ['pointerdown','pointerup'])img.dispatchEvent(new PointerEvent(type,{
            clientX:r.left+r.width*733/800,clientY:r.top+r.height*443/480}));
          for(let i=0;i<50&&Math.abs(before-pixel())<60;i++)await wait(60);
          assert(Math.abs(before-pixel())>=60,'scaled native switch');
          dialog.close();
          await wait(100);
          await openMode('design');
          assert(S.values.soc===76,'simulation leaked into design');
          const end=await host('init');
          assert(!end.dirty&&end.xml===start.xml,'edit recovery changed project');
          const sample=await host('sample',{sample:'PowerLab'});
          assert(sample.values.cells[0]===3268,'array value');
          await host('sim',{kind:'click',name:'start'});
          const lab=await host('sim',{kind:'tick',value:1000});
          assert(lab.values.temp===334&&lab.values.status==='采样中','timer and string');
          const keypad=await host('native',{page:'home'});
          assert(keypad.keys,'missing key group');
          openNative(keypad);
          const popup=document.querySelector('dialog.native-preview[open]'),screenImage=popup.querySelector('img.native-frame');
          for(let j=0;j<60&&!screenImage.naturalWidth;j++)await wait(50);
          const border=()=>{ctx.drawImage(screenImage,550,239,1,1,0,0,1,1);return ctx.getImageData(0,0,1,1).data[1]};
          assert(border()<160,'focus before wheel');
          screenImage.dispatchEvent(new WheelEvent('wheel',{deltaY:120,cancelable:true}));
          for(let j=0;j<40&&border()<160;j++)await wait(50);
          assert(border()>180,'wheel focus border');
          popup.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight',cancelable:true}));
          for(let j=0;j<40&&border()>160;j++)await wait(50);
          assert(border()<160,'arrow focus move');
          popup.close();
          await wait(150);
          const gallery=await host('sample',{sample:'WidgetGallery'});
          assert(Object.keys(Widgets).length===69&&gallery.expanded.includes('<Gauge '),'widget registry');
          await host('sample',{sample:'Volt'});
          window.testResult='PASS';
        })().catch(e=>window.testResult=String(e.stack||e));
        """;
}
