using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;

namespace SglStudio;

internal static class FontConverter
{
    internal sealed record Result(string Id,int Bpp,string Requested,bool Rle,int Count,int RawBytes,int? RleBytes,byte[] Data,string Source);
    sealed record Output(byte[] Bytes,string Tables,bool FitsDecoder);

    // Static text uses only its literal characters. Numeric substitutions also need
    // every decimal digit and, for signed ranges, the minus sign.
    static string Symbols(XDocument doc,XElement font,string id)
    {
        var chars=new StringBuilder((string?)font.Attribute("charset")??"");
        foreach(var w in doc.Root!.Element("Screens")!.Descendants().Where(w=>(string?)w.Attribute("font")==id))
        {
            foreach(string key in new[]{"text","title","items","placeholder","unit","prefix","suffix"})
                chars.Append((string?)w.Attribute(key));
            if(w.Name.LocalName is "Stepper" or "Battery" or "Gauge" or "Charge" or "DigitalClock" or "AnalogClock" or "Calendar" or "NumberKeyboard" or "Keyboard")
                chars.Append("0123456789.-+%:/ ");
            if(w.Name.LocalName=="ViewList"&&w.Attribute("itemCount")!=null)chars.Append("Item 0123456789");
            if(w.Name.LocalName=="Keyboard")chars.Append("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ");
            if(w.Attribute("expr")!=null || w.Name.LocalName=="Chart" && (string?)w.Attribute("axisLabels") is "true" or "1")chars.Append("0123456789.-");
            if((int?)w.Attribute("decimals")>0)chars.Append('.');
            if(w.Attribute("format") is XAttribute fmt)chars.Append(Regex.Replace(fmt.Value,"%[%dus]",m=>m.Value=="%%"?"%":""));
            if(w.Attribute("bind") is not XAttribute binding)continue;
            var v=doc.Descendants("Variable").FirstOrDefault(v=>(string?)v.Attribute("name")==binding.Value);
            if(v==null)continue;
            if((string?)v.Attribute("type")=="string"){
                var pending=new Queue<string>();pending.Enqueue(binding.Value);
                var seen=new HashSet<string>();
                while(pending.TryDequeue(out string? key)){
                    if(!seen.Add(key))continue;
                    chars.Append((string?)doc.Descendants("Variable").First(x=>(string?)x.Attribute("name")==key).Attribute("value"));
                    foreach(var action in doc.Descendants("Set").Where(a=>(string?)a.Attribute("variable")==key)){
                        if(action.Attribute("from") is XAttribute source)pending.Enqueue(source.Value);
                        else chars.Append((string?)action.Attribute("value"));
                    }
                }
                continue;
            }
            chars.Append((string?)v.Attribute("type")=="bool"?"01":"0123456789");
            if((long?)v.Attribute("min")<0)chars.Append('-');
        }
        if(chars.ToString().All(c=>c<=' ') && doc.Descendants().Any(w=>(string?)w.Attribute("font")==id))
            chars.Append('0'); // a blank label still needs a usable font descriptor
        return string.Concat(chars.ToString().EnumerateRunes().Where(c=>c.Value>=32).Distinct().OrderBy(c=>c.Value));
    }

    static string Resolve(XElement font,string folder)
    {
        var src=(string)font.Attribute("src")!;
        if(!src.StartsWith("system:"))return Path.GetFullPath(src,folder);
        var face=new Typeface(new FontFamily(src[7..]),FontStyles.Normal,
            (string?)font.Attribute("weight")=="bold"?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
        if(!face.TryGetGlyphTypeface(out var glyph)||!glyph.FontUri.IsFile)throw new InvalidDataException("找不到本机字体 "+src);
        return glyph.FontUri.LocalPath;
    }

    static Output Run(string file,string dir,int size,int bpp,bool compressed)
    {
        var exe=Path.Combine(AppContext.BaseDirectory,"fontconv","sgl_font_conv.exe");
        if(!File.Exists(exe))throw new FileNotFoundException("缺少官方转换器，请保留 fontconv 目录",exe);
        var start=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardError=true,RedirectStandardOutput=true,StandardErrorEncoding=Encoding.UTF8};
        foreach(var arg in new[]{"--font",file,"--symbols-file","chars.txt","--size",size.ToString(),"--bpp",bpp.ToString(),"--output","studiofont.c"})start.ArgumentList.Add(arg);
        if(compressed)start.ArgumentList.Add("--compress");
        using var proc=Process.Start(start)!;
        var err=proc.StandardError.ReadToEndAsync();
        var log=proc.StandardOutput.ReadToEndAsync();
        if(!proc.WaitForExit(60000)){proc.Kill(true);throw new TimeoutException("字体转换超时");}
        var errors=err.GetAwaiter().GetResult();
        var info=log.GetAwaiter().GetResult();
        if(proc.ExitCode!=0||errors.Contains("glyph not found")||errors.Contains("FT_Load_Glyph failed"))
            throw new InvalidDataException("字体转换失败 "+errors+info);
        // Pinned CLI output. Keep SGL's metrics and Unicode tables; namespace all
        // static symbols because the customer links a single assets.c file.
        var source=File.ReadAllText(Path.Combine(dir,"studiofont.c"));
        int bitmap=source.IndexOf("static const uint8_t font_bitmap[]",StringComparison.Ordinal);
        int table=source.IndexOf("static const sgl_font_table_t font_table[]",StringComparison.Ordinal);
        int end=source.LastIndexOf("#endif",StringComparison.Ordinal);
        if(bitmap<0||table<=bitmap||end<=table||!source.Contains("const sgl_font_t studiofont ="))
            throw new InvalidDataException("官方转换器输出格式不匹配");
        var bytes=Regex.Matches(source[bitmap..table],@"0x([0-9a-fA-F]{2})\b")
            .Select(m=>Convert.ToByte(m.Groups[1].Value,16)).ToArray();
        string tables=source[table..end];
        bool fits=Regex.Matches(tables,@"\.box_w = (\d+)").All(m=>int.Parse(m.Groups[1].Value)<=180);
        return new Output(bytes,tables,fits);
    }

    // Reuse identical subsets across preview and export, without writing font files to the project.
    static readonly Dictionary<(string,string,long,int,int,string,string),Result> Cache=new();
    public static Result? ConvertFont(XDocument doc,XElement font,string folder)
    {
        var id=(string)font.Attribute("id")!;
        string chars=Symbols(doc,font,id);
        if(chars.Length==0)return null;
        int bpp=(int?)font.Attribute("bpp")??4,size=(int)font.Attribute("size")!;
        string choice=(string?)font.Attribute("compression")??"auto";
        var file=Resolve(font,folder);
        var key=(id,file,File.GetLastWriteTimeUtc(file).Ticks,size,bpp,choice,chars);
        lock(Cache)if(Cache.TryGetValue(key,out var hit))return hit;
        var temp=Directory.CreateTempSubdirectory("sgl-font-");
        try{
            File.WriteAllText(Path.Combine(temp.FullName,"chars.txt"),chars,new UTF8Encoding(false));
            var plain=Run(file,temp.FullName,size,bpp,false);
            if(!plain.FitsDecoder&&choice=="rle")throw new InvalidDataException("字形宽度超过 SGL 解压行缓冲区的 180 像素限制");
            var packed=bpp!=1&&choice!="none"&&plain.FitsDecoder?Run(file,temp.FullName,size,bpp,true):null;
            bool rle=packed!=null&&(choice=="rle"||packed.Bytes.Length+1<plain.Bytes.Length);
            var chosen=rle?packed!:plain;
            // SGL get_bits reads the next byte even at an exact byte boundary.
            byte[] bytes=rle?[..chosen.Bytes,0]:chosen.Bytes.Length==0?[0]:chosen.Bytes;
            string tables=Regex.Replace(chosen.Tables,@"\b(font_table|font_unicode|unicode_list_\d+)\b",m=>"sgls_"+id+"_"+m.Value);
            var result=new Result(id,bpp,choice,rle,chars.EnumerateRunes().Count(),plain.Bytes.Length,
                packed?.Bytes.Length+1,bytes,tables);
            if(bytes.Length+tables.Length*2<512*1024)lock(Cache){
                if(Cache.Count>=48)Cache.Clear();
                Cache[key]=result;
            }
            return result;
        }catch(Exception ex){throw new InvalidDataException($"字体 {id} · {ex.Message}",ex);}
        finally{temp.Delete(true);}
    }
}
