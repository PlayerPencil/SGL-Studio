using System.Buffers.Binary;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace SglStudio;

internal static class PictureEncoder
{
    internal record Packed(string Format,byte[] Data,int RawBytes,int Tint=0);
    // WIC returns individual GIF patches. Respect the logical screen and disposal modes.
    internal static IEnumerable<BitmapSource> Frames(BitmapDecoder decoder){
        if(decoder is not GifBitmapDecoder){yield return decoder.Frames[0];yield break;}
        static int Read(BitmapMetadata? m,string path,int fallback=0){
            try{return m!=null && m.ContainsQuery(path)?Convert.ToInt32(m.GetQuery(path)):fallback;}
            catch(NotSupportedException){return fallback;}
        }
        int w=Read(decoder.Metadata,"/logscrdesc/Width",decoder.Frames[0].PixelWidth);
        int h=Read(decoder.Metadata,"/logscrdesc/Height",decoder.Frames[0].PixelHeight);
        if(w is <1 or >4096 || h is <1 or >4096 || decoder.Frames.Count>65535)
            throw new InvalidDataException("GIF 画布或帧数超限");
        byte[] canvas=new byte[w*h*4];
        foreach(var part in decoder.Frames){
            var metadata=part.Metadata as BitmapMetadata;
            int x=Read(metadata,"/imgdesc/Left"),y=Read(metadata,"/imgdesc/Top"),mode=Read(metadata,"/grctlext/Disposal");
            int width=part.PixelWidth,height=part.PixelHeight;
            if(x+width>w||y+height>h)throw new InvalidDataException("GIF 子帧超出画布");
            var saved=mode==3?(byte[])canvas.Clone():null;
            var patch=new byte[width*height*4];
            new FormatConvertedBitmap(part,PixelFormats.Bgra32,null,0).CopyPixels(patch,width*4,0);
            for(int i=0;i<height;i++)for(int j=0;j<width;j++){
                int pos=(i*width+j)*4;
                if(patch[pos+3]!=0)Buffer.BlockCopy(patch,pos,canvas,((y+i)*w+x+j)*4,4);
            }
            yield return BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,canvas,w*4);
            if(saved!=null)canvas=saved;
            else if(mode==2)for(int i=0;i<height;i++)Array.Clear(canvas,((y+i)*w+x)*4,width*4);
        }
    }
    static void Word(Stream output,int value){
        output.WriteByte((byte)value);
        output.WriteByte((byte)(value>>8));
    }

    internal static Packed Encode(BitmapSource source,XElement asset,string use,int depth,byte[]? keyFrame=null)
    {
        int w=source.PixelWidth,h=source.PixelHeight;
        var pixels=new byte[checked(w*h*4)];
        new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0).CopyPixels(pixels,w*4,0);
        string fmt=(string?)asset.Attribute("format")??"auto",codec=(string?)asset.Attribute("compression")??"none";
        bool transparent=false;
        for(int i=3;i<pixels.Length;i+=4)if(pixels[i]<255){transparent=true;break;}
        if(fmt=="auto")fmt=transparent?"ARGB8888":"RGB565";
        if(fmt=="A4"||codec is "rowRle" or "rowQoi" or "delta"){
            if(use!="Image"||depth!=16)throw new InvalidDataException("增强图片编码仅支持 16 位显示上的 Image 控件");
            if(fmt=="A4"){
                var mask=new byte[(w*h+1)/2];
                int tint=0,opacity=-1;
                for(int p=0;p<w*h;p++){
                    int i=p*4,a=pixels[i+3];
                    mask[p/2]|=(byte)(((a+8)/17)<<((p&1)*4));
                    if(a>opacity){
                        opacity=a;
                        tint=((pixels[i+2]>>3)<<11)|((pixels[i+1]>>2)<<5)|(pixels[i]>>3);
                    }
                }
                return new("A4",mask,pixels.Length,tint);
            }
            if(fmt!="RGB565")throw new InvalidDataException("分行编码不能保留透明通道，请使用不透明图片或显式选择 RGB565");
        }
        if(use=="native"){
            // SGL's background draw routines cast the buffer directly to sgl_color_t.
            fmt=depth switch{8=>"RGB332",16=>"RGB565",24=>"RGB888",_=>"ARGB8888"};codec="none";
        }
        if(use=="Sprite"){fmt="ARGB4444";codec="none";}
        if(use=="UnzipImage"){fmt="RGB565";codec="none";}
        if(use=="ImageExt")codec="none";
        if(fmt=="ARGB8565" && use!="ImageExt")throw new InvalidDataException("ARGB8565 仅可用于 ImageExt");
        if(codec=="qoi" && (fmt!="RGB565"||w>240||h>512))
            throw new InvalidDataException("SGL QOI 需要 RGB565，宽度不超过 240 且行索引不超过 1024 字节");
        using var buffer=new MemoryStream();
        for(int i=0;i<pixels.Length;i+=4){
            int b=pixels[i],g=pixels[i+1],r=pixels[i+2],a=pixels[i+3];
            switch(fmt){
                case "RGB332":buffer.WriteByte((byte)((r&224)|((g>>3)&28)|(b>>6)));break;
                case "ARGB2222":buffer.WriteByte((byte)((a&192)|((r>>2)&48)|((g>>4)&12)|(b>>6)));break;
                case "ARGB4444":Word(buffer,((a>>4)<<12)|((r>>4)<<8)|(g&240)|(b>>4));break;
                case "RGB565":case "ARGB8565":
                    Word(buffer,((r>>3)<<11)|((g>>2)<<5)|(b>>3));
                    if(fmt=="ARGB8565")buffer.WriteByte((byte)a);break;
                case "RGB888":case "ARGB8888":buffer.Write(pixels,i,fmt=="RGB888"?3:4);break;
                default:throw new InvalidDataException("未知图片像素格式 "+fmt);
            }
        }
        byte[] raw=buffer.ToArray();
        if(codec=="rowRle"){
            using var rows=new MemoryStream();
            rows.SetLength(4*(h+1));
            rows.Position=rows.Length;
            for(int y=0;y<h;y++){
                BinaryPrimitives.WriteInt32LittleEndian(rows.GetBuffer().AsSpan(4*y),(int)rows.Position);
                rows.Write(Rle(raw.AsSpan(2*w*y,2*w).ToArray(),2,fmt));
            }
            BinaryPrimitives.WriteInt32LittleEndian(rows.GetBuffer().AsSpan(4*h),(int)rows.Position);
            return new("ROW_RLE",rows.ToArray(),raw.Length);
        }
        if(codec is "rowQoi" or "delta"){
            var rows=Qoi(raw,w,h,true)!;
            if(keyFrame!=null){
                using var delta=new MemoryStream();
                delta.Write(rows,0,4*(h+1));
                for(int y=0;y<h;y++){
                    BinaryPrimitives.WriteInt32LittleEndian(delta.GetBuffer().AsSpan(4*y),(int)delta.Position);
                    var row=Row(rows,y);
                    if(!row.SequenceEqual(Row(keyFrame,y)))delta.Write(row);
                }
                BinaryPrimitives.WriteInt32LittleEndian(delta.GetBuffer().AsSpan(4*h),(int)delta.Position);
                return new("DELTA_QOI",delta.ToArray(),raw.Length);
            }
            return new("ROW_QOI",rows,raw.Length);
        }
        if(use=="UnzipImage")return new("UNZIP",Unzip(raw,w),raw.Length);
        Packed best=new(fmt,raw,raw.Length);
        if((codec is "auto" or "rle")&&fmt!="ARGB8565"){
            var rle=Rle(raw,raw.Length/(w*h),fmt);
            if(codec=="rle"||rle.Length<best.Data.Length)best=new("RLE_"+fmt,rle,raw.Length);
        }
        if((codec is "auto" or "qoi")&&fmt=="RGB565"&&w<=240&&h<=512){
            var qoi=Qoi(raw,w,h);
            if(qoi!=null&&(codec=="qoi"||qoi.Length<best.Data.Length))best=new("QOI_RGB565",qoi,raw.Length);
            else if(qoi==null&&codec=="qoi")throw new InvalidDataException("SGL QOI 行索引超过 1024 字节");
        }
        return best;
    }

    static byte[] Rle(byte[] raw,int step,string fmt){
        using var stream=new MemoryStream();
        for(int p=0;p<raw.Length;){
            var token=raw.AsSpan(p,step);
            // The pinned decoder blends in place. Translucent runs must not reuse the previous blended color.
            bool opaque=fmt switch{"ARGB2222"=>token[0]>>6==3,"ARGB4444"=>token[1]>>4==15,"ARGB8888"=>token[3]==255,_=>true};
            int count=1;
            while(opaque&&count<255&&p+step*count<raw.Length&&token.SequenceEqual(raw.AsSpan(p+step*count,step)))count++;
            stream.WriteByte((byte)count);stream.Write(token);p+=count*step;
        }
        return stream.ToArray();
    }

    // The SGL QOI stream has no standard qoif header. Each row starts from black.
    static ReadOnlySpan<byte> Row(byte[] data,int y){
        int begin=BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(y*4));
        int end=BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(y*4+4));
        return data.AsSpan(begin,end-begin);
    }
    static byte[]? Qoi(byte[] pixels,int width,int height,bool indexed=false){
        using var stream=new MemoryStream();
        int[] offsets=new int[height];
        int Pixel(int p)=>BinaryPrimitives.ReadUInt16LittleEndian(pixels.AsSpan(p*2));
        for(int y=0;y<height;y++){
            offsets[y]=(int)stream.Position;
            int prev=0;
            for(int x=0;x<width;){
                int pix=Pixel(y*width+x);
                if(pix==prev){
                    int count=1;
                    while(count<62&&x+count<width&&Pixel(y*width+x+count)==pix)count++;
                    stream.WriteByte((byte)(0xc0|(count-1)));x+=count;continue;
                }
                int dr=(pix>>11)-(prev>>11),dg=((pix>>5)&63)-((prev>>5)&63),db=(pix&31)-(prev&31);
                if(dr is >=-2 and <=1 && dg is >=-2 and <=1 && db is >=-2 and <=1)
                    stream.WriteByte((byte)(0x40|((dr+2)<<4)|((dg+2)<<2)|(db+2)));
                else if(dg is >=-32 and <=31 && dr-dg is >=-8 and <=7 && db-dg is >=-8 and <=7){
                    stream.WriteByte((byte)(0x80|(dg+32)));stream.WriteByte((byte)(((dr-dg+8)<<4)|(db-dg+8)));
                }else{
                    stream.WriteByte(0xfe);stream.WriteByte((byte)(pix>>8));stream.WriteByte((byte)pix);
                }
                prev=pix;x++;
            }
        }
        if(indexed){
            int size=4*(height+1);
            byte[] rows=new byte[size+stream.Length];
            for(int y=0;y<=height;y++)
                BinaryPrimitives.WriteInt32LittleEndian(rows.AsSpan(4*y),size+(y==height?(int)stream.Length:offsets[y]));
            stream.GetBuffer().AsSpan(0,(int)stream.Length).CopyTo(rows.AsSpan(size));
            return rows;
        }
        int small=offsets.Count(i=>i<=ushort.MaxValue),large=height-small;
        int indexSize=small*2+large*3;
        if(indexSize>1024)return null;
        var output=new byte[13+indexSize+stream.Length];
        void Put(int off,int value)=>BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(off),(ushort)value);
        Put(1,width);Put(3,height);Put(7,small*2);Put(9,large*3);
        int pos=13;
        foreach(int offset in offsets){
            if(offset>ushort.MaxValue)output[pos++]=(byte)(offset>>16);
            Put(pos,offset);pos+=2;
        }
        stream.GetBuffer().AsSpan(0,(int)stream.Length).CopyTo(output.AsSpan(pos));
        return output;
    }

    static byte[] Unzip(byte[] raw,int width){
        using var stream=new MemoryStream();
        int Pixel(int i)=>BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(i*2))|0x20;
        int count=raw.Length/2;
        for(int i=0;i<count;){
            int pixel=Pixel(i++);Word(stream,pixel);
            int start=i;
            while(i<count&&Pixel(i)==pixel)i++;
            for(int rest=i-start;rest>0;rest-=65535){
                int run=Math.Min(rest,65535);
                Word(stream,pixel);stream.WriteByte((byte)(run>>8));stream.WriteByte((byte)run);
            }
        }
        // This decoder uses absolute screen y when advancing rows. Guard its final off-screen reads.
        int last=Pixel(count-1);
        for(int extra=4096*width;extra>0;extra-=65535){
            Word(stream,last);stream.WriteByte(255);stream.WriteByte(255);
        }
        return stream.ToArray();
    }
}
