using System.Text;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace SglStudio;

internal static class Assets
{
    static string Header(string name)=>$"""
        /**
          * @file      {name}
          * @brief     工程图片及字形子集资源
          * @note      由 SGL Studio 自动生成
          * @author    SGL Studio
          * @date      {DateTime.Today:yyyy-MM-dd}
          * @version   V1.0 - 自动生成资源
          */
        #include "sgl.h"
        """+Environment.NewLine;
    public static void Write(XDocument doc,string folder,string dest)
    {
        var header=new StringBuilder(Header("assets.h")+"#pragma once\n");
        var body=new StringBuilder(Header("assets.c"));
        StudioHardware.Write(doc,dest);
        var hashes=new Dictionary<string,string>();
        using var payload=new MemoryStream();
        var manifest=new List<object>();
        var images=new List<object>();
        var external=new StringBuilder();
        body.AppendLine("#if defined(__GNUC__) || defined(__clang__)\n#define SGLS_ALIGNED __attribute__((aligned(4)))\n#else\n#define SGLS_ALIGNED\n#endif");
        var advanced=new List<string>();
        var keysBySize=new Dictionary<(int,int,bool),(byte[]? Data,int Index)>();
        string Bitmap(string name,byte[] data,bool outside=false,string format="font")
        {
            var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
            var signature=(outside?"ext":"int")+format+":"+key;
            if(hashes.TryGetValue(signature,out string? prev)){
                manifest.Add(new{name,alias=prev});return prev;
            }
            while(payload.Length%4!=0)payload.WriteByte(0);
            long offset=payload.Length;
            manifest.Add(new{name,offset,bytes=data.Length,sha256=key,external=outside});
            payload.Write(data);
            if(outside){
                body.AppendLine("#if !defined(SGL_STUDIO_PREVIEW)");
                body.AppendLine("#ifdef UI_ASSET_BASE");
                body.AppendLine($"#define {name} ((const uint8_t *)((uintptr_t)(UI_ASSET_BASE) + {offset}u))");
                body.AppendLine("#else");
                body.AppendLine($"static uint8_t {name}[{data.Length}] SGLS_ALIGNED;");
                body.AppendLine("#endif\n#else");
                external.AppendLine($"    if (!read_bytes({offset}u, {name}, {data.Length}u)) return false;");
            }
            body.AppendLine($"static const uint8_t {name}[] SGLS_ALIGNED = {{");
            foreach(var chunk in data.Chunk(24))body.AppendLine(string.Join(",",chunk)+",");
            body.AppendLine("};");
            if(outside)body.AppendLine("#endif");
            return hashes[signature]=name;
        }
        var display=doc.Root!.Element("Display")!;
        int depth=(int?)display.Attribute("colorDepth")??16;
        var screens=doc.Root.Element("Screens")!;
        var uses=new List<(XElement Node,string Attr,int Index,string Key,int W,int H,string Use)>();
        foreach(var node in screens.Descendants()){
            string kind=node.Name.LocalName;
            bool screen=kind=="Screen";
            var size=screen?display:node;
            void Add(string attr,string use){
                if(node.Attribute(attr) is not XAttribute a)return;
                var keys=a.Value.Split(',',StringSplitOptions.TrimEntries);
                for(int i=0;i<keys.Length;i++)
                    uses.Add((node,attr,i,keys[i],(int?)size.Attribute("width")??100,(int?)size.Attribute("height")??40,use));
            }
            Add("pixmap","native");
            if(kind is "Image" or "Gif" or "Sprite" or "ImageExt" or "UnzipImage"){
                string use=kind;
                Add("src",use);Add("images",use);
            }
        }
        foreach(var image in doc.Root.Element("Images")?.Elements("Image").ToList()??[])
        {
            string id=(string)image.Attribute("id")!;
            using var file=File.OpenRead(Path.GetFullPath((string)image.Attribute("src")!,folder));
            var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            var frame=decoder.Frames[0];
            int w=frame.PixelWidth,h=frame.PixelHeight;
            if(w>4096||h>4096)throw new InvalidDataException("图片尺寸超限 "+id);
            var groups=uses.Where(e=>e.Key==id).GroupBy(e=>(e.W,e.H,e.Use));
            int variant=0;
            foreach(var group in groups)
            {
                var (width,height,use)=group.Key;
                string symbol=variant++==0?id:$"sgls_img_{id}_{variant}";
                foreach(var request in group){
                    var a=request.Node.Attribute(request.Attr)!;
                    var keys=a.Value.Split(',',StringSplitOptions.TrimEntries);
                    keys[request.Index]=symbol;
                    a.Value=string.Join(",",keys);
                }
                if(use=="Gif"){
                    if((long)width*height*decoder.Frames.Count>33554432)throw new InvalidDataException("GIF 帧数据超过 3200 万像素 "+id);
                    int index=0;
                    var rows=new StringBuilder();
                    foreach(var frameSource in PictureEncoder.Frames(decoder)){
                        BitmapSource scaled=frameSource;
                        if(frameSource.PixelWidth!=width||frameSource.PixelHeight!=height)
                            scaled=new TransformedBitmap(frameSource,new ScaleTransform((double)width/frameSource.PixelWidth,(double)height/frameSource.PixelHeight));
                        var packed=PictureEncoder.Encode(scaled,image,use,depth);
                        bool offchip=(string?)image.Attribute("storage")=="external";
                        var ptr=Bitmap($"{symbol}_frame_{index}",packed.Data,offchip,packed.Format);
                        images.Add(new{id,symbol,width,height,use,frame=index,format=packed.Format,bytes=packed.Data.Length,rawBytes=packed.RawBytes,external=offchip});
                        rows.AppendLine($"    {{.width={width}, .height={height}, .format=SGL_PIXMAP_FMT_{packed.Format}, .bitmap.array={ptr}}},");index++;
                    }
                    header.AppendLine($"#define {symbol}_frame_count {index}\nextern const sgl_pixmap_t {symbol}_frames[{index}];");
                    body.AppendLine($"const sgl_pixmap_t {symbol}_frames[{index}] = {{\n{rows}}};");
                    continue;
                }
                BitmapSource source=frame;
                if(w!=width||h!=height)source=new TransformedBitmap(frame,new ScaleTransform((double)width/w,(double)height/h));
                if(source.PixelWidth!=width||source.PixelHeight!=height)throw new InvalidDataException("图片缩放尺寸错误 "+id);
                bool outside=(string?)image.Attribute("storage")=="external";
                bool delta=(string?)image.Attribute("compression")=="delta";
                var key=delta?keysBySize.GetValueOrDefault((width,height,outside)):default;
                var encoded=PictureEncoder.Encode(source,image,use,depth,key.Data);
                var data=Bitmap(symbol+"_pixels",encoded.Data,outside,encoded.Format);
                images.Add(new{id,symbol,width,height,use,format=encoded.Format,bytes=encoded.Data.Length,rawBytes=encoded.RawBytes,external=outside,
                    tint565=encoded.Format=="A4"?(int?)encoded.Tint:null,baseImage=key.Data!=null?(int?)key.Index:null});
                if(use=="UnzipImage"){
                    header.AppendLine($"extern const sgl_unzip_img_pixmap_t {symbol}_unzip;");
                    body.AppendLine($"const sgl_unzip_img_pixmap_t {symbol}_unzip = {{.width={width}, .height={height}, .map={data}}};");
                }else{
                    header.AppendLine($"extern const sgl_pixmap_t {symbol};");
                    string format=encoded.Format;
                    if(format is "ROW_RLE" or "ROW_QOI" or "DELTA_QOI" or "A4"){
                        if(delta&&key.Data==null)keysBySize[(width,height,outside)]=(encoded.Data,advanced.Count);
                        string parent=key.Data==null?"NULL":$"&sgls_rows[{key.Index}]";
                        advanced.Add($"    {{&{symbol}, {parent}, {encoded.Data.Length}u, {encoded.Tint}, SGLS_{format}}},");
                        format="RGB565"; // Encoded data is consumed only by the Image callback.
                    }
                    body.AppendLine($"const sgl_pixmap_t {symbol} = {{.width={width}, .height={height}, .format=SGL_PIXMAP_FMT_{format}, .bitmap.array={data}}};");
                }
            }
        }
        File.WriteAllText(Path.Combine(dest,"images.json"),System.Text.Json.JsonSerializer.Serialize(images,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        var fonts=doc.Root.Element("Fonts")?.Elements("Font").ToArray()??[];
        var stats=new List<object>();
        if(fonts.Length!=0)body.AppendLine(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fontconv","GeneratedNotice.txt")));
        bool compressed=false;
        foreach(var font in fonts)
        {
            var result=FontConverter.ConvertFont(doc,font,folder);
            if(result==null)continue;
            var id=result.Id;
            bool outside=(string?)font.Attribute("storage")=="external";
            var data=Bitmap(id+"_glyphs",result.Data,outside);
            body.AppendLine(result.Source.Replace("font_bitmap",data).Replace("sgl_font_t studiofont =", $"sgl_font_t {id} ="));
            header.AppendLine($"extern const sgl_font_t {id};");
            compressed|=result.Rle;
            stats.Add(new{id,external=outside,bpp=result.Bpp,requested=result.Requested,compression=result.Rle?"rle":"none",
                glyphs=result.Count,rawBytes=result.RawBytes,rleBytes=result.RleBytes,bytes=result.Data.Length});
        }
        if(advanced.Count>0){
            header.AppendLine(ImageRuntime.Header);
            body.AppendLine(ImageRuntime.Source.Replace("/*ROWS*/",string.Join("\n",advanced)));
            if(external.Length>0)external.Insert(0,"    sgls_image_invalidate();\n");
        }
        if(uses.Any(u=>u.Use=="Image"))
            header.AppendLine(ImageRuntime.Refresh.Replace("/*INVALIDATE*/",advanced.Count>0?"sgls_image_invalidate();":""));
        if(advanced.Count>0)
            header.AppendLine("#ifdef SGLS_GENERATED_UI\n#define sgl_img_set_pixmap sgls_image_bind\n#endif");
        if(external.Length>0){
            const string declaration="""
                /**
                  * @brief 读取外置图片和字形资源到静态缓冲
                  * @details 在 ui_init 之前调用，按 assets.bin 的字节偏移和长度读取。
                  * @param[in] read_bytes 读取回调，参数为偏移、可写缓冲、读取字节数，完整读取返回 true
                  * @return 全部数据读取成功返回 true，任意读取失败返回 false
                  * @note 同步调用，写入静态资源数组，请勿在绘制或中断期间使用。
                  */
                bool ui_assets_load(bool (*read_bytes)(uint32_t, uint8_t *, uint32_t))
                """;
            const string guard="#if !defined(SGL_STUDIO_PREVIEW) && !defined(UI_ASSET_BASE)\n";
            header.AppendLine(guard+declaration+";\n#endif");
            body.AppendLine(guard+declaration+"\n{\n    if (!read_bytes) return false;\n"+external+"    return true;\n}\n#endif");
        }
        if(compressed)body.AppendLine("#if !CONFIG_SGL_FONT_COMPRESSED\n#error Enable CONFIG_SGL_FONT_COMPRESSED for these SGL Studio assets\n#endif");
        File.WriteAllText(Path.Combine(dest,"fonts.json"),System.Text.Json.JsonSerializer.Serialize(stats,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(dest,"assets.h"),header.ToString());
        File.WriteAllText(Path.Combine(dest,"assets.c"),body.ToString());
        File.WriteAllBytes(Path.Combine(dest,"assets.bin"),payload.ToArray());
        File.WriteAllText(Path.Combine(dest,"assets.json"),System.Text.Json.JsonSerializer.Serialize(manifest,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
    }
}
