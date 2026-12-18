// Refresh after modifying the editor palette. No third-party packages required.
const fs=require('node:fs'), vm=require('node:vm'), path=require('node:path');
const root=path.resolve(__dirname,'..'), context={};
context.window=context;
vm.runInNewContext(fs.readFileSync(path.join(root,'src/App/web/widgets.js'),'utf8'),context);
const data=JSON.stringify({widgets:context.Widgets,events:context.WidgetEvents,variants:context.VariantKinds},null,2)+'\n';
const dest=path.join(root,'src/Mcp/widgets.json');
if(process.argv.includes('--check')){
  if(fs.readFileSync(dest,'utf8').replaceAll('\r\n','\n')!==data)throw Error('Run node tools/mcp-catalog.cjs to refresh widgets.json');
}else fs.writeFileSync(dest,data);
