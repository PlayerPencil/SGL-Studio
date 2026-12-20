using System.Text.Json;
using System.Xml.Linq;

namespace SglStudio;

/// <summary>Run an isolated 32-bit SGL process. The embedded target and the desktop preview remain unchanged.</summary>
public static class MemoryAdvisor
{
    public static async Task<object> MeasureAsync(XDocument model,string generated)
    {
        var display=model.Root!.Element("Display")!;
        var pages=model.Descendants("Screen").Select(x=>(string)x.Attribute("id")!).ToArray();
        var b=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(generated,"budget.json")));
        long Read(string key)=>b.GetProperty(key).GetInt64();
        using var probe=await NativePreview.StartAsync(generated,true).ConfigureAwait(false);
        return await Task.Run<object>(()=>
        {
            var rows=new List<object>();
            long peak=0;
            bool lazy=File.ReadAllText(Path.Combine(generated,"ui.h")).Contains("#define UI_HAS_PAGE_CACHE");
            void Sample(string page)
            {
                if(lazy && probe.Command("pages").Split(' ')[2]!="0")
                    throw new IOException("页面加载失败，无法给出可靠建议。");
                var parts=probe.Command("heap").Split(' ');
                if(parts.Length!=4||parts[3]!="4")throw new IOException("需要 32 位仿真引擎。");
                long used=long.Parse(parts[1]), high=long.Parse(parts[2]);
                peak=Math.Max(peak,Math.Max(used,high));
                rows.Add(new{page,used,high});
            }
            Sample("启动");
            // Cover both navigation directions, pending releases, timers and write-back paths.
            var toggles=model.Descendants().Where(x=>x.Name.LocalName is "Switch" or "Checkbox")
                .Where(x=>(string?)x.Attribute("mode")=="TwoWay"&&x.Attribute("bind")!=null)
                .Select(x=>(string)x.Attribute("bind")!).Distinct().Take(16).ToArray();
            foreach(var page in pages.Concat(pages.Reverse()).Append(pages[0]))
            {
                probe.Command("screen "+page);
                probe.Command("tick 100");
                Sample(page);
            }
            foreach(var name in toggles){
                var old=probe.Command("get "+name).Split(' ')[1];
                probe.Command("set "+name+" "+(old=="0"?"1":"0"));
                probe.Command("set "+name+" "+old);
            }
            probe.Command("tick 500");
            Sample("变量与定时任务");
            if(peak<=0)throw new IOException("无法读取有效的堆峰值。");
            long flash=Read("flashBytes"),ram=Read("ramBytes"),assets=Read("assetBytes"),fixedData=Read("staticBytes");
            int height=(int)display.Attribute("height")!,lines=(int?)display.Attribute("bufferLines")??Math.Min(10,height);
            long stride=Read("bufferBytes")/lines;
            long available=Math.Min(ram*4/5,ram-Read("reserveRamBytes"));
            long availableFlash=Math.Min(flash*4/5,flash-Read("reserveFlashBytes"));
            var plans=new List<object>();
            foreach(var (mode,percent) in new[]{("speed",25),("balanced",20),("compact",15)}){
                long margin=Math.Max(1024,(peak*percent+99)/100);
                long heap=((peak+margin+1023)/1024)*1024;
                long fit=ram==0?lines:Math.Max(0,(available-fixedData-heap)/stride);
                int target=mode=="speed"?lines:(int)Math.Max(1,Math.Min(lines,fit));
                if(mode=="balanced")target=Math.Max(target,Math.Min(lines,(lines*8+9)/10));
                if(mode=="compact")target=Math.Min(target,Math.Max(1,(lines+1)/2));
                long buffer=target*stride, total=heap+fixedData+buffer;
                var reasons=new List<string>();
                if(flash==0||ram==0)reasons.Add("请填写 Flash 和 RAM 容量");
                if(flash>0&&assets>availableFlash)reasons.Add("资源已超出 Flash 的可用预算（至少预留 20%），请压缩或外置资源");
                if(ram>0&&total>available)reasons.Add("已知预留超过 RAM 的可用预算（至少预留 20%）");
                plans.Add(new{mode,heap,lines=target,buffer,total,margin=heap-peak,
                    saved=Read("ramUsed")-total,blocks=(height+target-1)/target,reasons});
            }
            return new{budget=b,peak,rows,plans,lines,blocks=(height+lines-1)/lines,inputs=toggles.Length};
        }).ConfigureAwait(false);
    }
}
