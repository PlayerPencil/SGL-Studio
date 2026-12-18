using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace SglStudio.Desktop;

// Register only the Studio-specific extension. XML stays with the user's editor.
internal static class ProjectFiles
{
    const string Extension=".sglproj", ProgId="SglStudio.Project.1";
    const string Classes=@"Software\Classes\", Preferences=@"Software\SglStudio";
    static string Exe=>Environment.ProcessPath!;
    static string Command=>$"\"{Exe}\" \"%1\"";
    static string IconPath=>$"\"{Path.Combine(AppContext.BaseDirectory,"Project.ico")}\",0";
    static string? Read(string path,string? key=null)
    {
        using var entry=Registry.CurrentUser.OpenSubKey(path);
        return entry?.GetValue(key) as string;
    }
    static void Write(string path,string value,string? key=null)
    {
        using var entry=Registry.CurrentUser.CreateSubKey(path);
        entry.SetValue(key,value);
    }
    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(uint code,uint flags,IntPtr item1,IntPtr item2);

    static string? Handler()
    {
        using var ext=Registry.ClassesRoot.OpenSubKey(Extension);
        return ext?.GetValue(null) as string;
    }
    static bool Current=>Handler()==ProgId && Read(Classes+ProgId+@"\shell\open\command")==Command
        && Read(Classes+ProgId+@"\DefaultIcon")==IconPath;

    public static void OnStartup()
    {
        // The outer portable host is the only location we register automatically.
        if(!File.Exists(Path.Combine(AppContext.BaseDirectory,"Project.ico")) ||
           !File.Exists(Path.Combine(Path.GetDirectoryName(Exe)!,"app","SglStudio.dll")))return;
        try{
            if(Read(Preferences,"ProjectAssociation")!="off" && !Current && Handler() is null or "" or ProgId)
                Change(true);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){
            // Restricted profiles can still open a project with Ctrl+O.
        }
    }
    public static object Change(bool? enable)
    {
        if(enable==true){
            if(Handler() is not (null or "" or ProgId))
                throw new InvalidOperationException(".sglproj 已关联其他程序，请在 Windows 默认应用中选择 SGL Studio。");
            Write(Classes+ProgId,"SGL Studio 工程");
            Write(Classes+ProgId+@"\DefaultIcon",IconPath);
            Write(Classes+ProgId+@"\shell\open\command",Command);
            Write(Classes+Extension,ProgId);
            Write(Preferences,"on","ProjectAssociation");
        }else if(enable==false){
            if(Current){
                using var extension=Registry.CurrentUser.OpenSubKey(Classes+Extension,true);
                if(extension?.GetValue(null) as string==ProgId)extension.DeleteValue("",false);
                Registry.CurrentUser.DeleteSubKeyTree(Classes+ProgId,false);
            }
            Write(Preferences,"off","ProjectAssociation");
        }
        if(enable!=null)SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
        return new {active=Current,command=Exe};
    }
}
