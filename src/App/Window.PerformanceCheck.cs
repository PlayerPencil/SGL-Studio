using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace SglStudio.Desktop;

internal sealed partial class Window
{
    async Task PerformanceCheck(string path)
    {
        var view=browser.CoreWebView2;
        async Task Wait(string condition){
            for(int i=0;i<250;i++){
                if(await view.ExecuteScriptAsync(condition)=="true")return;
                await Task.Delay(100);
            }
            throw new TimeoutException(condition+" "+await view.ExecuteScriptAsync("document.querySelector('#logs').innerText.slice(-1000)"));
        }
        async Task Save(string suffix){
            File.WriteAllText(path+suffix+".json",JsonSerializer.Serialize(project.Performance));
            await Task.Delay(250);
            using var stream=File.Create(path+suffix+".png");
            await view.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
        }
        await view.ExecuteScriptAsync("document.querySelector('[data-a=performance]').click()");
        await Wait("!!document.querySelector('#perfRun')");
        await view.ExecuteScriptAsync("document.querySelector('#perfRun').click()");
        await Wait("!!document.querySelector('#perf .perfGrid')");
        await Save(".native");
        string profile=project.SnapshotJson();
        await view.ExecuteScriptAsync("document.querySelector('[data-a=clear]').click()");
        await Wait("!document.querySelector('#perf .perfGrid')");
        await view.ExecuteScriptAsync("(()=>{const dt=new DataTransfer();dt.items.add(new File(["+
            JsonSerializer.Serialize(profile)+"],'profile.json'));const picker=document.querySelector('#perfFile');picker.files=dt.files;picker.dispatchEvent(new Event('change'));})()");
        await Wait("document.querySelector('#perf').textContent.includes('原生快照 · ')");
        await Save(".imported");
        await view.ExecuteScriptAsync("document.querySelector('#perfToggle')?.click();document.querySelector('[data-hot]')?.click()");
        await Wait("!!S.sel && !!document.querySelector('#perfAreas')");
        await Save(".selected");
        var serial=File.ReadAllText(args[Array.IndexOf(args,"--performance-test")+1]);
        await view.ExecuteScriptAsync("(()=>{const dt=new DataTransfer();dt.items.add(new File(["+
            JsonSerializer.Serialize(serial)+"],'serial.log'));const picker=document.querySelector('#perfFile');picker.files=dt.files;picker.dispatchEvent(new Event('change'));})()");
        await Wait("document.querySelector('#perf').textContent.includes('实板采样') && !document.querySelector('#perfAreas')");
        await Save(".board");
        await view.ExecuteScriptAsync("document.querySelector('[data-a=output]').click()");
    }
}
