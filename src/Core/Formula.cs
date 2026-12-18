using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SglStudio;

/// <summary>Small, typed expression tree shared by the simulator and C generator. No user code evaluation.</summary>
internal sealed class Formula
{
    internal readonly HashSet<string> Dependencies=[];
    readonly Dictionary<string,string> types;
    readonly bool parameters;
    readonly string[] tokens;
    readonly Node root;
    int pos;
    sealed record Node(string Op,Node? Left=null,Node? Right=null,Node? Other=null,bool Color=false);
    string Peek=>pos<tokens.Length?tokens[pos]:"";
    string Take()=>pos<tokens.Length?tokens[pos++]:throw new InvalidDataException("表达式不完整");
    void Expect(string t){if(Take()!=t)throw new InvalidDataException("表达式需要 "+t);}
    static int Prec(string t)=>t switch{"||"=>1,"&&"=>2,"==" or "!="=>3,"<" or ">" or "<=" or ">="=>4,"+" or "-"=>5,"*" or "/" or "%"=>6,_=>0};
    public Formula(string text,IEnumerable<XElement> variables,bool color=false,bool parameters=false)
    {
        if(text.Length>512||!text.StartsWith('{')||!text.EndsWith('}'))throw new InvalidDataException("表达式需用 { } 包围，最长 512 字符");
        this.parameters=parameters;
        types=variables.ToDictionary(v=>(string)v.Attribute("name")!,v=>(string)v.Attribute("type")!);
        if(parameters)types["eventValue"]=types["eventPrevious"]="int32";
        tokens=Regex.Matches(text[1..^1],@"'#[a-fA-F0-9]{6}'|[A-Za-z][A-Za-z0-9_]*|[0-9]+|==|!=|>=|<=|&&|\|\||\S").Select(m=>m.Value).ToArray();
        if(tokens.Length>100)throw new InvalidDataException("表达式过于复杂");
        root=Parse(1);
        if(Peek!=""||color!=root.Color)throw new InvalidDataException("表达式类型不匹配或多余内容 "+Peek);
    }
    Node Parse(int min)
    {
        var t=Take();
        Node n;
        if(t=="("){n=Parse(1);Expect(")");}
        else if(t is "-" or "+" or "!"){
            var child=Parse(7);if(child.Color)throw new InvalidDataException("颜色不能参与运算");
            n=new("u"+t,child);
        }
        else if(t.StartsWith("'#"))n=new(t[1..^1],Color:true);
        else if(int.TryParse(t,out int value))n=new(value.ToString());
        else if(t is "true" or "false")n=new(t=="true"?"1":"0");
        else{
            if(!types.TryGetValue(t,out var type)||type=="string")throw new InvalidDataException("未知数值变量 "+t);
            Dependencies.Add(t);
            if(type=="array"){
                Expect("[");var index=Parse(1);Expect("]");
                if(index.Color)throw new InvalidDataException("下标需要整数");
                n=new(t,index);
            }else n=new(t);
        }
        while(Prec(Peek)>=min){
            var op=Take();var r=Parse(Prec(op)+1);
            if(n.Color||r.Color)throw new InvalidDataException("颜色不能参与运算");
            n=new(op,n,r);
        }
        if(min==1&&Peek=="?"){
            Take();var yes=Parse(1);Expect(":");var no=Parse(1);
            if(n.Color||yes.Color!=no.Color)throw new InvalidDataException("条件表达式类型不一致");
            n=new("?",n,yes,no,yes.Color);
        }
        return n;
    }
    public string Emit()
    {
        string Visit(Node n){
            string t=n.Op;
            if(t[0]=='#')return $"sgl_rgb(0x{t[1..3]},0x{t[3..5]},0x{t[5..]})";
            if(char.IsDigit(t[0]))return t+"LL";
            if(parameters&&t is "eventValue" or "eventPrevious")return t;
            if(n.Left==null)return $"((int64_t)ui_get_{t}())";
            var a=Visit(n.Left);
            if(t=="?")return $"({a} ? {Visit(n.Right!)} : {Visit(n.Other!)})";
            if(n.Right==null && t is "u+" or "u-" or "u!")return $"ui_sat({t[1]}({a}))";
            if(n.Right==null)return $"((int64_t)ui_get_{t}({a}))";
            var b=Visit(n.Right);
            return t switch{"/"=>$"ui_divsafe({a},{b})","%"=>$"ui_modsafe({a},{b})",_=>$"ui_sat(({a}) {t} ({b}))"};
        }
        return Visit(root);
    }
    public long Evaluate(IReadOnlyDictionary<string,long> values,IReadOnlyDictionary<string,int[]> arrays)
    {
        long Visit(Node n){
            string t=n.Op;
            if(t[0]=='#')return Convert.ToInt32(t[1..],16);
            if(char.IsDigit(t[0]))return int.Parse(t);
            if(n.Left==null)return values[t];
            long a=Visit(n.Left);
            if(t=="?")return Visit(a!=0?n.Right!:n.Other!);
            if(n.Right==null && arrays.TryGetValue(t,out var ar))return a>=0&&a<ar.Length?ar[a]:0;
            long b=n.Right==null?0:Visit(n.Right);
            return Math.Clamp(t switch{
                "+"=>a+b,"-"=>a-b,"*"=>a*b,"/"=>b==0?0:a/b,"%"=>b==0?0:a%b,
                "u+"=>a,"u-"=>-a,"u!"=>a==0?1:0,
                "=="=>a==b?1:0,"!="=>a!=b?1:0,">"=>a>b?1:0,"<"=>a<b?1:0,
                ">="=>a>=b?1:0,"<="=>a<=b?1:0,"&&"=>a!=0&&b!=0?1:0,"||"=>a!=0||b!=0?1:0,
                _=>throw new InvalidDataException("不支持的运算符")},int.MinValue,int.MaxValue);
        }
        return Visit(root);
    }
}
