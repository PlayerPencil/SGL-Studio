using System.Text.Json;
using System.Text.RegularExpressions;

namespace SglStudio.Desktop;

internal sealed partial class Workspace
{
    string? performanceRevision;
    object? performanceData;
    internal object? Performance => performanceRevision==version ? performanceData : null;

    object KeepPerformance(object value)
    {
        performanceRevision=version;
        return performanceData=value;
    }

    // Retain only numeric counters. Never forward paths or arbitrary serial text to MCP clients.
    static readonly Regex SerialRecord = new(
        @"\b(?:ROLL -?\d+->-?\d+ n=(?<n>\d+) span=(?<span>\d+) gap=(?<gap>\d+) draw=(?<draw>\d+) wait=(?<wait>\d+) mirror=(?<mirror>\d+) maxwork=(?<maxwork>\d+)|EBike speed_x10=-?\d+ scans=(?<scans>\d+) swaps=(?<swaps>\d+) pixels=(?<pixels>\d+) heap=(?<heap>\d+) fail=(?<fail>\d+) psram=(?<psram>\d+))\b",
        RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);

    internal static object BoardReport(string text)
    {
        if(text.Length>4*1024*1024)throw new InvalidDataException("日志不能超过 4 MiB。");
        long windows=0,scans=0,swaps=0,pixels=0,heap=0,psram=0,failures=0;
        long rolls=0,steps=0,missing=0,span=0,gap=0,draw=0,wait=0,mirror=0,maxwork=0;
        foreach(Match record in SerialRecord.Matches(text)){
            long Value(string name)=>uint.Parse(record.Groups[name].Value);
            if(record.Groups["scans"].Success){
                windows++;scans+=Value("scans");swaps+=Value("swaps");pixels+=Value("pixels");
                heap=Value("heap");psram=Value("psram");
                if(Value("fail")!=0)failures++;
            }else{
                long n=Value("n"),duration=Value("span");
                if(n is <1 or >25 || n>1&&duration==0)throw new InvalidDataException("ROLL 数据不符合 25 步仪表协议。");
                rolls++;steps+=n;missing+=25-n;span+=duration;
                gap=Math.Max(gap,Value("gap"));maxwork=Math.Max(maxwork,Value("maxwork"));
                draw+=Value("draw")*n;wait+=Value("wait")*n;mirror+=Value("mirror")*n;
            }
        }

        // Portable telemetry has explicit window durations, unlike legacy EBike logs.
        var telemetry=Regex.Matches(text,@"(?m)^\s*STUDIO ms=(\d{1,10}) scans=(\d{1,10}) frames=(\d{1,10}) pixels=(\d{1,10}) heap=(\d{1,10}) draw_us=(\d{1,10}) wait_us=(\d{1,10}) max_us=(\d{1,10})\r?$",RegexOptions.NonBacktracking);
        long durationMs=0,totalDraw=0,totalWait=0,worst=0;
        if(telemetry.Count>0){
            if(windows+rolls!=0)throw new InvalidDataException("请分别导入 STUDIO 与 EBike 日志。");
            foreach(Match m in telemetry){
                if(N(m,1)==0)throw new InvalidDataException("采样时长不能为零。");
                windows++;durationMs+=N(m,1);scans+=N(m,2);swaps+=N(m,3);pixels+=N(m,4);heap=N(m,5);
                totalDraw+=N(m,6);totalWait+=N(m,7);worst=Math.Max(worst,N(m,8));
            }
        }
        var sync=Regex.Matches(text,@"\bSYNC us=(\d{1,10}) pcnt=(\d{1,10}) irq=(\d{1,10})\b",RegexOptions.NonBacktracking);
        var dma=Regex.Matches(text,@"\bDMA sent=(\d{1,10}) done=(\d{1,10}) hidden=(\d{1,10}) stall_us=(\d{1,10}) reject=(\d{1,10})\b",RegexOptions.NonBacktracking);
        var touch=Regex.Matches(text,@"\bLAT id=\d+ detect=\d+ irq_age=\d+ swap=(\d{1,10})\b",RegexOptions.NonBacktracking);
        if(windows+rolls+sync.Count+dma.Count+touch.Count==0)throw new InvalidDataException("未收到支持的实板采样记录，请检查固件串口协议。");
        static long N(Match m,int i)=>long.Parse(m.Groups[i].Value);
        double? hz=null;
        if(sync.Count>1 && sync.Cast<Match>().Zip(sync.Cast<Match>().Skip(1)).All(x=>N(x.Second,1)>N(x.First,1)&&N(x.Second,2)>=N(x.First,2))){
            hz=1e6*(N(sync[^1],2)-N(sync[0],2))/(N(sync[^1],1)-N(sync[0],1));
        }
        return new{source="board",capturedAt=DateTimeOffset.UtcNow,vsyncHz=hz,
            dma=dma.Count==0?null:new{sent=N(dma[^1],1),done=N(dma[^1],2),hidden=N(dma[^1],3),stallUs=N(dma[^1],4),reject=N(dma[^1],5)},
            touch=touch.Count==0?null:new{samples=touch.Count,meanUs=touch.Cast<Match>().Average(x=>N(x,1))},
            windows,scans=windows>0?(long?)scans:null,frames=windows>0?(long?)swaps:null,
            timeMs=windows>0?(long?)(durationMs>0?durationMs:windows*3000):null,estimatedTime=durationMs==0,
            general=durationMs==0?null:new{drawUs=swaps==0?(double?)null:(double)totalDraw/swaps,waitUs=swaps==0?(double?)null:(double)totalWait/swaps,maxUs=worst},
            pixels=windows>0?(long?)pixels:null,heap=windows>0?(long?)heap:null,
            psramFree=windows>0&&durationMs==0?(long?)psram:null,failedWindows=windows>0&&durationMs==0?(long?)failures:null,
            animation=rolls==0?null:new{rolls,steps,missing,spanUs=span,gapUs=gap,maxWorkUs=maxwork,
                fps=span>0?(double?)(steps-rolls)*1e6/span:null,
                drawUs=(double)draw/steps,waitUs=(double)wait/steps,mirrorUs=(double)mirror/steps}};
    }

    // Project the file onto a bounded numeric schema. Unrecognized fields never reach MCP.
    sealed record ImportedHotspot(string id, ulong us, ulong calls);
    sealed record ImportedStats(ulong? frames,ulong? blocks,ulong? pixels,ulong? cpuUs,ulong? maxUs,
        ulong? heap,ulong? timeMs,int[][]? areas,ImportedHotspot[]? hotspots);
    sealed record ImportedReport(string source,string page,DateTimeOffset capturedAt,bool deep,
        ImportedStats snapshot,ulong? peak,ulong? staticBytes,ulong? heapBytes,ulong? bufferBytes,ulong? assetBytes);

    object ImportPerformance(string text)
    {
        if(text.Length>4*1024*1024)throw new InvalidDataException("文件不能超过 4 MiB。");
        if(!text.AsSpan().TrimStart().StartsWith("{"))return BoardReport(text);
        ImportedReport? input;
        try{input=JsonSerializer.Deserialize<ImportedReport>(text);}
        catch(JsonException){throw new InvalidDataException("请选择由性能面板保存的原生快照 JSON。");}
        if(input is not {source:"native",snapshot:{heap:not null,blocks:not null,pixels:not null} stats}
            ||input.capturedAt==default||string.IsNullOrEmpty(input.page))
            throw new InvalidDataException("原生快照缺少来源、页面、时间或采样数据。");
        if(!model.Descendants("Screen").Any(p=>(string?)p.Attribute("id")==input.page))
            throw new InvalidDataException("工程中不存在快照对应的页面，请先打开正确的工程。");
        var display=model.Root!.Element("Display")!;
        int w=(int)display.Attribute("width")!,h=(int)display.Attribute("height")!;
        if(stats.areas is {Length:>256}||stats.areas?.Any(a=>a is not [>=0,>=0,>0,>0]
                ||(long)a[0]+a[2]>w||(long)a[1]+a[3]>h)==true)
            throw new InvalidDataException("快照脏区超出当前画布范围。");
        if(stats.hotspots is {Length:>512}||stats.hotspots?.Any(x=>x?.id is not {Length:>0 and <=256}
            ||!Regex.IsMatch(x.id,@"\A[a-zA-Z_][a-zA-Z_0-9]*\z"))==true)
            throw new InvalidDataException("快照中的控件统计无效。");
        return new{input.source,input.page,input.capturedAt,input.deep,input.snapshot,input.peak,
            input.staticBytes,input.heapBytes,input.bufferBytes,input.assetBytes,imported=true};
    }

    internal string SnapshotJson()
    {
        if(Performance==null)throw new InvalidOperationException("请先采集当前页面。");
        var report=JsonSerializer.SerializeToElement(Performance);
        if(report.GetProperty("source").GetString()!="native")throw new InvalidOperationException("仅支持保存原生快照。");
        return JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true});
    }

    async Task<object> CapturePerformance(string page)
    {
        if(!model.Descendants("Screen").Any(s=>(string?)s.Attribute("id")==page))
            throw new InvalidDataException("请选择要测量的页面。");
        var dir=await Generate(false);
        var budget=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(dir,"budget.json")));
        using var runner=await NativePreview.StartAsync(dir,profile32:true);
        return await Task.Run<object>(()=>{
            bool deep=true;
            try{runner.Command("profile-deep");}catch(IOException){deep=false;}
            runner.Command("screen "+page);
            if(deep)runner.Command("profile-repaint");
            for(int i=0;i<25;i++)runner.Command("tick 40");
            var memory=runner.Command("heap").Split(' ');
            long peak=long.Parse(memory[2]);
            JsonElement snapshot;
            try{snapshot=JsonSerializer.Deserialize<JsonElement>(runner.Command("profile")[3..]);}
            catch(IOException){
                var counters=runner.Command("stats").Split(' ');
                snapshot=JsonSerializer.SerializeToElement(new{heap=long.Parse(counters[1]),
                    blocks=long.Parse(counters[2]),pixels=long.Parse(counters[3])});
            }
            return new{source="native",capturedAt=DateTimeOffset.UtcNow,page,deep,snapshot,peak,
                staticBytes=budget.GetProperty("staticBytes"),heapBytes=budget.GetProperty("heapBytes"),
                bufferBytes=budget.GetProperty("bufferBytes"),assetBytes=budget.GetProperty("assetBytes")};
        });
    }
}
