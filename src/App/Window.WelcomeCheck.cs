using System.Text.Json;
namespace SglStudio.Desktop;

internal sealed partial class Window
{
    async Task WelcomeCheck(string output)
    {
        var view=browser.CoreWebView2;
        var path=Path.GetFullPath(output)+".projects-"+Guid.NewGuid().ToString("N");
        await view.ExecuteScriptAsync($$"""
          (async()=>{
           try{
            function check(v,m){if(!v)throw Error(m)}
            async function idle(){
                for(let i=0;i<200&&$('#welcome').inert;i++)await new Promise(ok=>setTimeout(ok,20));
                check(!$('#welcome').inert,'busy');
            }
            localStorage.removeItem('SglStudio.recent.v1');
            showWelcome('home');check($$('.w-samples button').length===9,'gallery');
            check(getComputedStyle($('[data-w=new]')).backgroundColor!==getComputedStyle($('[data-w=new]')).color,'contrast');
            $('[data-w=new]').click();await idle();
            let f=$('#wForm').elements;
            f.folder.value={{JsonSerializer.Serialize(path)}};
            f.title.value='控制器';
            f.mcu.value='small';f.mcu.dispatchEvent(new Event('input',{bubbles:true}));
            f.preset.value='320×240';f.preset.dispatchEvent(new Event('input',{bubbles:true}));
            check(f.ramKiB.value==='32'&&f.width.value==='320','presets');
            f.reserveRamKiB.value=32;f.reserveRamKiB.dispatchEvent(new Event('input',{bubbles:true}));
            check($('#wCreate').disabled,'invalid budget');
            f.reserveRamKiB.value=8;f.reserveRamKiB.dispatchEvent(new Event('input',{bubbles:true}));
            $('#wCreate').click();await idle();
            check($('#welcome').hidden,$('.w-error')?.textContent||'new');
            const value=k=>S.doc.querySelector('Display').getAttribute(k);
            check(value('engine')==='studio'&&value('exportMode')==='full'&&value('bufferLines')==='4','config');
            showWelcome('edit');f=$('#wForm').elements;
            f.exportMode.value='engine';f.externalRamKiB.value=8192;
            $('#wCreate').click();await idle();
            check(value('exportMode')==='engine'&&value('externalRamKiB')==='8192','edit');
            await project('save');
            showWelcome('home');$('[data-w=recent0]').click();await idle();
            check($('#welcome').hidden&&value('exportMode')==='engine','recent');
            showWelcome('new');f=$('#wForm').elements;f.folder.value={{JsonSerializer.Serialize(path)}};
            f.title.value='控制器';$('#wCreate').click();await idle();
            check($('.w-error').textContent.includes('同名'),'collision');
            f.title.value='交互模板';f.template.value='counter';
            $('#wCreate').click();await idle();
            check($('#welcome').hidden&&S.doc.querySelector('Button'),'counter');
            showWelcome('new');
            window.welcomeResult='PASS';
           }catch(e){window.welcomeResult=e.message+' '+e.stack}
          })()
        """);
        for(int i=0;i<200;i++){
            await Task.Delay(100);
            string value=await view.ExecuteScriptAsync("window.welcomeResult||''");
            if(value=="\"\"")continue;
            if(value!="\"PASS\"")throw new Exception(value);
            return;
        }
        throw new TimeoutException("新建工程测试未响应");
    }
}
