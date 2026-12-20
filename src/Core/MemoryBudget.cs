using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SglStudio;

/// <summary>Counts explicitly allocated data. Only a target link can measure code, padding and library sections.</summary>
public static class MemoryBudget
{
    public static void Write(XDocument doc,string dir)
    {
        var display=doc.Root!.Element("Display")!;
        long flashBytes=((long?)display.Attribute("flashKiB")??0)*1024,ramBytes=((long?)display.Attribute("ramKiB")??0)*1024;
        using var hw=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"hardware.json")));
        long Read(string key)=>hw.RootElement.GetProperty(key).GetInt64();
        long heapBytes=Read("heap");
        long bufferBytes=(long)display.Attribute("width")!*Read("bufferLines")*Read("buffers")*Read("colorDepth")/8;
        long backFrameBytes=(string?)display.Attribute("transfer")=="async565"?
            2L*(int)display.Attribute("width")!*(int)display.Attribute("height")!:0;
        long assetBytes=0,externalBytes=0;
        using var assets=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"assets.json")));
        foreach(var item in assets.RootElement.EnumerateArray()){
            if(item.TryGetProperty("alias",out _))continue;
            long n=item.GetProperty("bytes").GetInt64();
            if(item.GetProperty("external").GetBoolean())externalBytes+=n;else assetBytes+=n;
        }
        long staticBytes=0,chartBytes=0,textBytes=0;
        var code=File.ReadAllText(Path.Combine(dir,"ui.c"));
        // Fixed-size storage on 32-bit targets, excluding pointers, stack and SGL internals.
        foreach(Match m in Regex.Matches(code,@"(?m)^[ \t]*static (bool|char|u?int(?:8|16|32)_t) (\w+)(?:\[(\d*)\])?(?=[ =;\r\n])")){
            var count=m.Groups[3];
            if(count.Success&&count.Length==0)continue;
            int bytes=m.Groups[1].Value switch{"uint32_t" or "int32_t"=>4,"uint16_t" or "int16_t"=>2,_=>1};
            int size=bytes*(count.Success?int.Parse(count.Value):1);
            staticBytes+=size;
            if(m.Groups[2].Value.StartsWith("samples_",StringComparison.Ordinal))chartBytes+=size;
            if(m.Groups[2].Value.StartsWith("text_",StringComparison.Ordinal))textBytes+=size;
        }
        staticBytes+=doc.Root.Element("Variables")?.Elements().Where(v=>(string?)v.Attribute("type")=="array").Sum(v=>4L*v.Attribute("value")!.Value.Split(',').Length)??0;
        long reserveFlashBytes=((long?)display.Attribute("reserveFlashKiB")??0)*1024;
        long reserveRamBytes=((long?)display.Attribute("reserveRamKiB")??0)*1024;
        var budget=new{flashBytes,ramBytes,reserveFlashBytes,reserveRamBytes,assetBytes,externalBytes,staticBytes,chartBytes,textBytes,heapBytes,bufferBytes,backFrameBytes,
            flashUsed=assetBytes,ramUsed=staticBytes+heapBytes+bufferBytes,
            note="已知数据预算。未含引擎代码、字体索引、栈、对齐和客户业务。外部资源使用回调加载时另计 RAM。"};
        File.WriteAllText(Path.Combine(dir,"budget.json"),JsonSerializer.Serialize(budget,new JsonSerializerOptions{WriteIndented=true}));
    }

    public static object ReadMap(string path)
    {
        if(new FileInfo(path).Length>128L*1024*1024)throw new InvalidDataException("MAP 超过 128 MiB，请导出链接摘要");
        string name=Path.GetFileName(path),text=File.ReadAllText(path);
        var rom=Regex.Matches(text,@"(?im)^[ \t]*Total ROM Size[ \t]*(?:\([^\r\n]*?\))?[ \t]*[:=]?[ \t]*(\d+)");
        var rw=Regex.Matches(text,@"(?im)^[ \t]*Total RW Size[ \t]*(?:\([^\r\n]*?\))?[ \t]*[:=]?[ \t]*(\d+)");
        if(rom.Count==1&&rw.Count==1)
            return new{name,format="Keil MAP",flashBytes=long.Parse(rom[0].Groups[1].Value),ramBytes=long.Parse(rw[0].Groups[1].Value)};
        var sizes=Regex.Matches(text,@"(?i)Program Size:\s*Code=(\d+)\s+RO-data=(\d+)\s+RW-data=(\d+)\s+ZI-data=(\d+)");
        if(sizes.Count>0){
            if(sizes.Count!=1)throw new InvalidDataException("发现多组 Keil 结果，请导入单一目标的编译摘要");
            long N(int i)=>long.Parse(sizes[0].Groups[i].Value);
            return new{name,format="Keil",flashBytes=checked(N(1)+N(2)+N(3)),ramBytes=checked(N(3)+N(4))};
        }
        int start=text.IndexOf("Memory Configuration",StringComparison.Ordinal);
        int body=text.IndexOf("Linker script and memory map",StringComparison.Ordinal);
        if(start<0||body<=start)throw new InvalidDataException("请选择 GNU ld MAP 或包含 Program Size 的 Keil 编译摘要");
        static long Hex(string s)=>Convert.ToInt64(s,16);
        var regions=new List<(long lo,long hi,bool ram)>();
        foreach(Match m in Regex.Matches(text[start..body],@"(?im)^[ \t]*([\w.-]+)[ \t]+(0x[0-9a-f]+)[ \t]+(0x[0-9a-f]+)")){
            string id=m.Groups[1].Value.ToUpperInvariant();
            bool ram=id.Contains("RAM")||id.Contains("DTCM");
            if(!ram&&!id.Contains("FLASH")&&!id.Contains("ROM"))continue;
            long lo=Hex(m.Groups[2].Value);
            regions.Add((lo,checked(lo+Hex(m.Groups[3].Value)),ram));
        }
        if(!regions.Any(r=>r.ram)||!regions.Any(r=>!r.ram))throw new InvalidDataException("未识别 FLASH 和 RAM 分区，请用 tools/firmware.py map 指定分区名");
        var spans=new List<(bool ram,long lo,long hi)>();
        foreach(Match m in Regex.Matches(text[body..],@"(?im)^([^\s*=]+)(?:[ \t]*\r?\n)?[ \t]+(0x[0-9a-f]+)[ \t]+(0x[0-9a-f]+)(?:[ \t]+load address[ \t]+(0x[0-9a-f]+))?")){
            string section=m.Groups[1].Value;
            long n=Hex(m.Groups[3].Value);
            if(n==0||Regex.IsMatch(section,@"^\.(debug|zdebug|comment|ARM\.attributes|riscv\.attributes|stab|symtab|strtab|shstrtab)"))continue;
            void Add(long lo){
                var matches=regions.Where(r=>r.lo<=lo&&lo<r.hi).ToArray();
                if(matches.Length!=1)throw new InvalidDataException("分区不明确或越界 "+section+"，请用 tools/firmware.py map 核对地址");
                spans.Add((matches[0].ram,lo,checked(lo+n)));
            }
            Add(Hex(m.Groups[2].Value));
            if(m.Groups[4].Success&&!Regex.IsMatch(section,@"(?i)^\.?(bss|sbss|noinit|heap|stack|_user_heap_stack)"))Add(Hex(m.Groups[4].Value));
        }
        if(spans.Count==0)throw new InvalidDataException("未识别有效输出段");
        long Total(bool ram){
            long used=0,end=0;
            foreach(var r in spans.Where(r=>r.ram==ram).OrderBy(r=>r.lo)){
                used+=Math.Max(0,r.hi-Math.Max(end,r.lo));end=Math.Max(end,r.hi);
            }
            return used;
        }
        return new{name,format="GNU ld",flashBytes=Total(false),ramBytes=Total(true)};
    }
}
