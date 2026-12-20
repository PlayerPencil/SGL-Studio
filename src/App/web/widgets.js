// The palette, live preview, inspector and XML completion share one registry.
window.Widgets={
  Label:{"title":"文本","group":"基础控件","icon":"text","w":140,"h":40,"fields":["text","font","color","bg","align","radius","alpha","offsetX","scrollSpeed","bind","mode","format","decimals","expr"],"bind":"any","twoWay":false},
  Button:{"title":"按钮","group":"基础控件","icon":"button","w":140,"h":46,"fields":["text","font","color","bg","align","radius","alpha","borderWidth","borderColor","pixmap"],"bind":null,"twoWay":false},
  Switch:{"title":"开关","group":"基础控件","icon":"switch","w":64,"h":32,"fields":["value","bind","mode","color","bg","radius","alpha","borderWidth","borderColor","knobColor","knobMargin","pixmap"],"bind":"bool","twoWay":true},
  Slider:{"title":"滑块","group":"基础控件","icon":"slider","w":160,"h":28,"fields":["value","bind","mode","color","bg","radius","min","max","borderWidth","knobColor","direction","thickness"],"bind":"number","twoWay":true},
  Progress:{"title":"进度条","group":"基础控件","icon":"progress","w":160,"h":18,"fields":["value","bind","mode","color","bg","radius","min","max","fillGap","fillRadius","fillWidth","fillAlpha","trackAlpha","borderWidth","borderColor","pixmap"],"bind":"number","twoWay":false},
  Image:{"title":"图片","group":"基础控件","icon":"photo","w":80,"h":80,"fields":["src","alpha","images","imageIndex"],"bind":null,"twoWay":false},
  Checkbox:{"title":"复选框","group":"输入与选择","icon":"check","w":148,"h":36,"fields":["text","font","color","bg","value","radius","checkColor","alpha"],"bind":"bool","twoWay":true},
  Dropdown:{"title":"下拉框","group":"输入与选择","icon":"down","w":164,"h":40,"fields":["items","font","color","bg","radius","rows","value","selectedColor","borderColor","borderWidth","alpha"],"bind":"number","twoWay":true},
  Roller:{"title":"滚轮","group":"输入与选择","icon":"align","w":140,"h":128,"fields":["items","font","color","bg","radius","rows","value","selectedColor","borderColor","borderWidth","alpha"],"bind":"number","twoWay":true},
  Stepper:{"title":"步进器","group":"输入与选择","icon":"slider","w":182,"h":42,"fields":["font","color","bg","radius","value","min","max","step","decimals","buttonColor","signColor","borderColor","borderWidth"],"bind":"number","twoWay":true},
  NumberKeyboard:{"title":"数字键盘","group":"输入与选择","icon":"hash","w":168,"h":182,"fields":["font","color","bg","radius","target"],"bind":"number","twoWay":true},
  Keyboard:{"title":"键盘","group":"输入与选择","icon":"grid","w":330,"h":154,"fields":["font","color","bg","radius","target"],"bind":null,"twoWay":false},
  TextEdit:{"title":"文本输入","group":"输入与选择","icon":"text","w":186,"h":38,"fields":["text","font","color","bg","radius"],"bind":null,"twoWay":false},
  Calendar:{"title":"日历","group":"输入与选择","icon":"grid","w":244,"h":202,"fields":["font","color","bg","year","month","day"],"bind":null,"twoWay":false},
  Box:{"title":"容器","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["bg","radius"],"bind":null,"twoWay":false},
  ScrollView:{"title":"滚动视图","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["bg","radius","contentHeight"],"bind":null,"twoWay":false},
  TabView:{"title":"选项卡","group":"容器与导航","icon":"layout","w":284,"h":150,"fields":["items","font","color","bg","value"],"bind":"number","twoWay":true},
  ViewList:{"title":"虚拟列表","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["items","itemCount","rowHeight","value","font","color","bg","selectedColor","radius"],"bind":"number","twoWay":true},
  TextList:{"title":"文字列表","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["items","font","color","bg","radius"],"bind":null,"twoWay":false},
  Table:{"title":"表格","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["items","font","color","bg","columns","rowHeight"],"bind":null,"twoWay":false},
  Menu:{"title":"菜单","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["items","font","color","bg","title"],"bind":null,"twoWay":false},
  Window:{"title":"窗口","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["title","font","color","bg","radius"],"bind":null,"twoWay":false},
  WinSlate:{"title":"窗格","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["title","font","color","bg"],"bind":null,"twoWay":false},
  Launcher:{"title":"启动器","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["items","color","bg"],"bind":null,"twoWay":false},
  CoverFlow:{"title":"卡片流","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["items","radius"],"bind":null,"twoWay":false},
  StatusBar:{"title":"状态栏","group":"容器与导航","icon":"layout","w":300,"h":36,"fields":["text","font","color","bg"],"bind":null,"twoWay":false},
  MessageBox:{"title":"消息框","group":"容器与导航","icon":"layout","w":234,"h":144,"fields":["title","text","font","color","bg","radius"],"bind":null,"twoWay":false},
  Toast:{"title":"提示条","group":"容器与导航","icon":"text","w":196,"h":40,"fields":["text","font","color","bg","duration"],"bind":null,"twoWay":false},
  Arc:{"title":"圆弧","group":"动态仪表","icon":"gauge","w":128,"h":128,"fields":["value","bind","mode","color","bg","min","max","alpha","startAngle","sweep","thickness","arcMode"],"bind":"number","twoWay":false},
  Chart:{"title":"曲线图","group":"动态仪表","icon":"pulse","w":300,"h":110,"fields":["value","bind","mode","color","bg","min","max","points","history","series","seriesColors","grid","axisLabels","lineWidth","plotMode","fill","font"],"bind":"number","twoWay":false},
  Gauge:{"title":"仪表盘","group":"动态仪表","icon":"gauge","w":160,"h":160,"fields":["font","bg","color","value","min","max"],"bind":"number","twoWay":false},
  Bar:{"title":"条形进度","group":"动态仪表","icon":"slider","w":180,"h":28,"fields":["bg","color","radius","value","min","max"],"bind":"number","twoWay":false},
  Led:{"title":"指示灯","group":"动态仪表","icon":"circle","w":36,"h":36,"fields":["bg","color","value"],"bind":"bool","twoWay":false},
  Battery:{"title":"电池","group":"动态仪表","icon":"progress","w":130,"h":64,"fields":["bg","color","value","min","max","font","charging"],"bind":"number","twoWay":false},
  Charge:{"title":"充电动画","group":"动态仪表","icon":"bolt","w":110,"h":110,"fields":["bg","color","value","min","max","font"],"bind":"number","twoWay":false},
  Scope:{"title":"示波器","group":"动态仪表","icon":"pulse","w":228,"h":112,"fields":["bg","color","value","min","max","history"],"bind":"number","twoWay":false},
  Spectrum:{"title":"频谱","group":"动态仪表","icon":"align","w":212,"h":98,"fields":["color","values"],"bind":null,"twoWay":false},
  BarChart:{"title":"柱状图","group":"动态仪表","icon":"align","w":220,"h":116,"fields":["values","bg","color"],"bind":null,"twoWay":false},
  PieChart:{"title":"饼图","group":"动态仪表","icon":"pulse","w":138,"h":138,"fields":["values","color"],"bind":null,"twoWay":false},
  Spinner:{"title":"加载动画","group":"动态仪表","icon":"reload","w":60,"h":60,"fields":["color","thickness","period"],"bind":null,"twoWay":false},
  AnalogClock:{"title":"模拟时钟","group":"动态仪表","icon":"timer","w":138,"h":138,"fields":["font","color","bg","hour","minute","second"],"bind":null,"twoWay":false},
  DigitalClock:{"title":"数字时钟","group":"动态仪表","icon":"timer","w":158,"h":48,"fields":["font","color","bg","hour","minute","second","radius"],"bind":null,"twoWay":false},
  Rect:{"title":"矩形","group":"静态绘制","icon":"layout","w":160,"h":96,"fields":["bg","radius","alpha","mainAlpha","borderAlpha","borderWidth","borderColor","pixmap"],"bind":null,"twoWay":false},
  Line:{"title":"线条","group":"静态绘制","icon":"minus","w":140,"h":2,"fields":["color","alpha","thickness","dashed","dash","gap","x2","y2"],"bind":null,"twoWay":false},
  Circle:{"title":"圆","group":"静态绘制","icon":"circle","w":104,"h":104,"fields":["color"],"bind":null,"twoWay":false},
  Ring:{"title":"圆环","group":"静态绘制","icon":"circle","w":104,"h":104,"fields":["color","thickness"],"bind":null,"twoWay":false},
  Polygon:{"title":"多边形","group":"静态绘制","icon":"circle","w":104,"h":104,"fields":["color","vertices"],"bind":null,"twoWay":false},
  Curve:{"title":"曲线","group":"静态绘制","icon":"circle","w":104,"h":104,"fields":["color","thickness"],"bind":null,"twoWay":false},
  Canvas:{"title":"画布","group":"静态绘制","icon":"circle","w":104,"h":104,"fields":["bg","color"],"bind":null,"twoWay":false},
  RectExt:{"title":"多圆角矩形","group":"静态绘制","icon":"circle","w":104,"h":104,"fields":["bg","radiusTL","radiusTR","radiusBL","radiusBR"],"bind":null,"twoWay":false},
  Ball:{"title":"球体","group":"静态绘制","icon":"circle","w":104,"h":104,"fields":["color","bg"],"bind":null,"twoWay":false},
  LabelExt:{"title":"旋转文本","group":"文本与图标","icon":"text","w":186,"h":46,"fields":["text","font","color","bg","rotation"],"bind":null,"twoWay":false},
  SlimLabel:{"title":"紧凑文本","group":"文本与图标","icon":"text","w":186,"h":46,"fields":["text","font","color"],"bind":null,"twoWay":false},
  ArcLabel:{"title":"弧形文本","group":"文本与图标","icon":"text","w":170,"h":132,"fields":["text","font","color","angle"],"bind":null,"twoWay":false},
  Span:{"title":"混排文本","group":"文本与图标","icon":"text","w":186,"h":46,"fields":["text","font","color","bg"],"bind":null,"twoWay":false},
  TextLine:{"title":"单行文本","group":"文本与图标","icon":"text","w":186,"h":46,"fields":["text","font","color","bg"],"bind":null,"twoWay":false},
  TextBox:{"title":"文本框","group":"文本与图标","icon":"text","w":186,"h":46,"fields":["text","font","color","bg","radius"],"bind":null,"twoWay":false},
  Icon:{"title":"图标","group":"文本与图标","icon":"bolt","w":40,"h":40,"fields":["color"],"bind":null,"twoWay":false},
  ImageExt:{"title":"旋转图片","group":"图像与媒体","icon":"photo","w":128,"h":128,"fields":["src","rotation","scale"],"bind":null,"twoWay":false},
  UnzipImage:{"title":"压缩图片","group":"图像与媒体","icon":"photo","w":128,"h":128,"fields":["src"],"bind":null,"twoWay":false},
  Sprite:{"title":"精灵图","group":"图像与媒体","icon":"photo","w":128,"h":128,"fields":["src"],"bind":null,"twoWay":false},
  Gif:{"title":"GIF动画","group":"图像与媒体","icon":"photo","w":128,"h":128,"fields":["src","interval"],"bind":null,"twoWay":false},
  GifDec:{"title":"GIF解码","group":"图像与媒体","icon":"photo","w":128,"h":128,"fields":["path","interval"],"bind":null,"twoWay":false},
  Avi:{"title":"AVI视频","group":"图像与媒体","icon":"photo","w":128,"h":128,"fields":["path","loop"],"bind":null,"twoWay":false},
  QRCode:{"title":"二维码","group":"图像与媒体","icon":"photo","w":128,"h":128,"fields":["text","color","bg"],"bind":null,"twoWay":false},
  Barcode:{"title":"条形码","group":"图像与媒体","icon":"align","w":194,"h":78,"fields":["text","color","bg","font"],"bind":null,"twoWay":false},
  FileBrowser:{"title":"文件浏览","group":"文件系统","icon":"folder","w":240,"h":156,"fields":["device","font","color","bg"],"bind":null,"twoWay":false},
  Explorer:{"title":"资源浏览","group":"文件系统","icon":"folder","w":240,"h":156,"fields":["device","font","color","bg"],"bind":null,"twoWay":false},
  FileDialog:{"title":"文件对话框","group":"文件系统","icon":"folder","w":240,"h":156,"fields":["device","font","color","bg","directory"],"bind":null,"twoWay":false}
};

window.WidgetEvents={clicked:'点击',valueChanged:'数值变化',pressed:'按下',released:'释放',longPressed:'长按',longClicked:'长按后松开',motion:'移动',moveUp:'上滑',moveDown:'下滑',moveLeft:'左滑',moveRight:'右滑',focused:'获得焦点',unfocused:'失去焦点',keyUp:'方向键上',keyDown:'方向键下',keyLeft:'方向键左',keyRight:'方向键右',keyEsc:'退出键',keyCancel:'取消键',destroyed:'销毁',drawInit:'绘制初始化',drawMain:'主绘制'};
window.displayFormat=()=>({8:'RGB332',16:'RGB565',24:'RGB888',32:'ARGB8888'})[S.doc.querySelector('Display')?.getAttribute('colorDepth')||16];
window.ContainerKinds=['Rect','Box','Window','WinSlate','ScrollView'];

// Optional SGL settings. One palette entry per XML tag, independent of its defaults.
const keyboardFields='buttonColor buttonRadius buttonBorderColor buttonBorderWidth borderColor borderWidth onKey';
const browserFields='selectedColor borderColor borderWidth pathColor iconWidth radius onSelect';
for(const [tag,attrs] of Object.entries({
    Rect:'gradientColor shadowSize shadowColor',Button:'gradientColor shadowSize shadowColor',Icon:'glyph',
    Chart:'gridColor gridAlpha gridDashed axisColor axisTicks xStep yStep pointShape pointSize fillAlpha borderColor openAnim',
    Gauge:'pointerColor scaleColor hubColor textColor arcWidth pointerWidth scaleWidth scaleLength hubRadius startAngle sweep scaleAngle scaleStep textInterval warningValue',
    Battery:'borderColor lowColor mediumColor highColor chargingColor textColor vertical cells',
    Table:'header zebra cellPadding headerColor lineColor lineWidth selectedColor selectedTextColor selectedRow borderColor borderWidth columnWidths columnAlign',
    Keyboard:keyboardFields,NumberKeyboard:keyboardFields+' buttonMargin',FileBrowser:browserFields,Explorer:browserFields,
    FileDialog:'iconWidth onConfirm',Gif:'repeatCount finishDelay onStart onReady onComplete',GifDec:'repeatCount bg onStart onReady onComplete',Avi:'fps onLoad'
}))Widgets[tag].fields=[...new Set([...Widgets[tag].fields,...attrs.split(' ')])];
window.SglStates={Checked:'选中',Focused:'聚焦',Editing:'编辑',Pressed:'按下',Warning:'警告',Error:'错误',Disabled:'禁用'};
window.SglChannels={Button:['bg','color','borderColor'],Label:['bg','color'],Rect:['bg','borderColor'],Switch:['bg','color','borderColor','knobColor'],Slider:['bg','color','knobColor'],Checkbox:['bg','color'],Progress:['bg','color','borderColor']};
window.stateField=(state,key)=>state[0].toLowerCase()+state.slice(1)+key[0].toUpperCase()+key.slice(1);
const panel={color:'#E3EEFB',bg:'#283C56',borderColor:'#365573',borderWidth:1,radius:7};
const keyboard={...panel,buttonColor:'#365573',buttonRadius:4,buttonBorderWidth:1,buttonBorderColor:'#446887'};
const list={...panel,selectedColor:'#23615F'};
window.SglPresets={
    Button:{bg:'#2563EB',color:'#FFFFFF',radius:8,pressedBg:'#1D4ED8',focusedBg:'#3379E8',disabledBg:'#63748A'},
    Switch:{bg:'#41546D',color:'#21C5A4',knobColor:'#FFFFFF',knobMargin:3},
    Slider:{bg:'#354E68',color:'#40DCBE',knobColor:'#F3F8FF',editingKnobColor:'#FFC16C',radius:5,thickness:6},
    Progress:{bg:'#354E68',color:'#40DCBE',radius:5,fillRadius:4,fillGap:1},
    Stepper:{...panel,buttonColor:'#234868',signColor:'#48E4C1'},Checkbox:{color:'#C3D6E9',bg:'#48E4C1',checkColor:'#102237'},
    Dropdown:list,Roller:list,Keyboard:keyboard,NumberKeyboard:{...keyboard,buttonMargin:3},
    Chart:{bg:'#192C45',color:'#40DCBE',grid:true,gridColor:'#80A7C7',gridAlpha:56,fill:true,fillAlpha:40,lineWidth:2,points:40,history:'30,38,56,49,47,61,72,66,72,85'},
    Gauge:{bg:'#192C45',color:'#40DCBE',pointerColor:'#F3F8FF',scaleColor:'#92AFC9',hubColor:'#40DCBE',arcWidth:7,pointerWidth:3},
    Battery:{bg:'#192C45',borderColor:'#92AFC9',lowColor:'#F26969',mediumColor:'#F4B84D',highColor:'#40DCBE',textColor:'#FFFFFF',cells:5},
    Table:{bg:'#192C45',color:'#E3EEFB',header:true,headerColor:'#28486A',lineColor:'#395271',zebra:true,cellPadding:6,columns:2,items:'Item|Value|SOC|72%|Temp|23 C'},
    FileBrowser:{...list,pathColor:'#40DCBE',iconWidth:18},Explorer:{...list,pathColor:'#40DCBE',iconWidth:18}
};

// Existing projects without a variant keep the SGL default. Only the new-widget preset opts in.
window.AlphaWidgets=new Set('Label Button Switch Image Checkbox Dropdown Roller Rect Line NumberKeyboard Keyboard Calendar Box ScrollView TabView ViewList Table Menu MessageBox Toast Led Scope BarChart Spinner DigitalClock Circle Ring Polygon Curve Icon QRCode Barcode FileBrowser'.split(' '));
for(const kind of AlphaWidgets)if(!Widgets[kind].fields.includes('alpha'))Widgets[kind].fields.push('alpha');
window.VariantKinds=['Button','Switch','Slider','Gauge','Chart','Battery'];
for(const kind of VariantKinds){
    Widgets[kind].fields.push('variant');
    SglPresets[kind].variant='modern';
}
