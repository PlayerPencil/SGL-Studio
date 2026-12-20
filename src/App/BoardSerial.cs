using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace SglStudio.Desktop;

// No serial writes or bootloader/reset sequence. Only the selected port is opened.
internal static class BoardSerial
{
    [StructLayout(LayoutKind.Sequential)]
    struct Dcb {
        public uint length,baud,flags;
        public ushort reserved,xonLim,xoffLim;
        public byte data,parity,stop,xon,xoff,error,eof,evt;
        public ushort tail;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Timeouts { public uint interval,mult,total,writeMult,writeTotal; }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr sa,uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetCommState(SafeFileHandle h, ref Dcb state);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetCommState(SafeFileHandle h, ref Dcb state);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetCommTimeouts(SafeFileHandle h, ref Timeouts timeouts);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool ReadFile(SafeFileHandle h,byte[] data,uint count,out uint read,IntPtr overlap);

    public static Task<object> Capture(string port) => Task.Run(()=>{
        port=port.Trim().ToUpperInvariant();
        if(!Regex.IsMatch(port,@"\ACOM[1-9][0-9]{0,3}\z"))throw new InvalidDataException("请输入有效串口，例如 COM12。");
        using var h=CreateFile(@"\\.\"+port,0x80000000,0,IntPtr.Zero,3,0,IntPtr.Zero);
        if(h.IsInvalid)throw new IOException("无法打开 "+port+"，请检查设备是否已连接或正在被占用。");
        var state=new Dcb{length=(uint)Marshal.SizeOf<Dcb>()};
        if(!GetCommState(h,ref state))throw new Win32Exception();
        var original=state;
        state.baud=115200;state.data=8;state.parity=0;state.stop=0;state.flags=1;
        var timeouts=new Timeouts{interval=20,total=150};
        if(!SetCommState(h,ref state))throw new Win32Exception();
        try{
            if(!SetCommTimeouts(h,ref timeouts))throw new Win32Exception();
            var clock=Stopwatch.StartNew();
            var bytes=new byte[4096];
            var buffer=new StringBuilder();
            while(clock.ElapsedMilliseconds<8000 && buffer.Length<256*1024){
                if(!ReadFile(h,bytes,(uint)bytes.Length,out uint n,IntPtr.Zero))throw new Win32Exception();
                buffer.Append(Encoding.ASCII.GetString(bytes,0,(int)n));
            }
            string sample=buffer.ToString();
            int last=sample.LastIndexOf('\n');
            if(last<1)throw new InvalidDataException(port+" 未收到完整日志，请检查 115200 8N1 和固件统计输出。");
            return Workspace.BoardReport(sample[..(last+1)]);
        }finally{SetCommState(h,ref original);}
    });
}
