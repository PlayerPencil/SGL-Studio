param([Parameter(Mandatory=$true)][string]$Cli,[string]$BaselineCli,[switch]$SkipPages,[switch]$Library)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$d=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/scheduling").FullName
$engine="$d/native"
$sgl="$repo/third_party/sgl/source"
$preview=Get-Content "$repo/native/preview.c" -Raw
$flow=Get-Content "$repo/samples/StudioFlow/project.xml" -Raw
$volt=Get-Content "$repo/samples/Volt/project.xml" -Raw
function Invoke-Case([string]$name,[string]$xml,[string]$probe,[switch]$Old){
    $dir="$d/$name"
    $xml|Set-Content "$dir.xml" -Encoding utf8
    $compiler=if($Old){$BaselineCli}else{$Cli}
    & $compiler generate "$dir.xml" --output $dir |Out-Null
    if($LASTEXITCODE){throw "Generation failed $name"}
    if(!$script:built){
        & "$repo/native/build.ps1" -Generated $dir -BuildDir $engine |Out-Null
        $script:built=$true
    }
    $options=@('-O2','-std=c99','-DSGL_STUDIO_PREVIEW=1','-DCONFIG_SGL_FOCUSED_WIDTH=2','-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)',"-I$dir","-I$engine","-I$sgl","-I$sgl/include")
    & gcc @options -c "$dir/ui.c" -o "$dir/ui.o"
    if($LASTEXITCODE){throw "Compile failed $name"}
    $size=(& size "$dir/ui.o")[1].Trim()
    Write-Output "$name object text,data,bss $size"
    $source=Get-Content "$dir/ui.c" -Raw
    $source=$source -replace '(?m)^(\s*)((?:ui_label_uint|sgl_label_set_text_fmt)\(obj_\d+_readout,)', '$1++writes; $2'
    $source=$source -replace '(?m)^(\s*)(sgl_rect_set_alpha\(obj_\d+_signal,)', '$1++animations; $2'
    $source=$source.Replace('screen_settings = sgl_obj_create(NULL);','screen_settings = failing ? NULL : sgl_obj_create(NULL);')
    $source=$source.Replace('screen_cells = sgl_obj_create(NULL);','screen_cells = failing ? NULL : sgl_obj_create(NULL);')
    "static unsigned writes,animations,failing;"+[Environment]::NewLine+$source | Set-Content "$dir/test.inc"
    $harness=$preview.Replace('#include "ui.h"','#include "test.inc"').Replace('syncing = getenv("SGL_STUDIO_SYNC") != NULL;', $probe+[Environment]::NewLine+'return 0;')
    $harness|Set-Content "$dir/probe.c"
    & gcc @options "$dir/probe.c" "$dir/assets.c" "$engine/libengine.a" -o "$dir/probe.exe"
    if($LASTEXITCODE){throw "Probe compile failed $name"}
    & "$dir/probe.exe"
    if($LASTEXITCODE){throw "Probe failed $name at check $LASTEXITCODE"}
}
if($Library){return}
$ten=($flow.Replace('bind="power"/>','expr="{soc + power + limit + delta + live + visits + seconds + records[0]}"/>'))
$batch=@"
    LARGE_INTEGER before,after,freq;
    QueryPerformanceFrequency(&freq);
    for (int trial=0; trial<6; ++trial) {
        writes=0;
        QueryPerformanceCounter(&before);
        for (int i=0; i<10000; ++i) {
            int d=i&1;
#ifdef UI_BATCH_BINDINGS
            ui_begin_update();
            ui_begin_update();
#endif
            ui_set_soc(70+d); ui_set_power(900+d); ui_set_delta(10+d);
            ui_set_limit(ui_get_soc()+1); ui_set_live(d); ui_set_visits(4+d);
            ui_set_seconds(5+d); ui_set_records(0,11+d);
            ui_set_status(d?"A":"B"); ui_set_saved(ui_get_status());
#ifdef UI_BATCH_BINDINGS
            ui_end_update(); ui_end_update();
#endif
        }
        QueryPerformanceCounter(&after);
        printf("trial %d: %.3f ms, %u label writes\n",trial,1000.0*(after.QuadPart-before.QuadPart)/freq.QuadPart,writes);
#if UI_BATCH_BINDINGS
        if(writes!=10000) return 10;
#endif
        if(ui_get_limit()!=72||strcmp(ui_get_saved(),"A"))return 11;
    }
    advance(40);
    preview_touch(48,224,true); advance(60); preview_touch(48,224,false); advance(40);
    if(ui_get_live() || ui_get_power()!=0) return 12;
    writes=0;
    for(int i=0;i<1000;i++){ui_set_power(0);ui_set_records(0,12);ui_set_status("A");}
    if(writes)return 13;
#if UI_BATCH_BINDINGS
    ui_begin_update(); ui_set_soc(72); ui_set_delta(10); ui_end_update();
    if(writes)return 14;
#endif
"@
if($BaselineCli){Invoke-Case old $ten $batch -Old}
Invoke-Case batch $ten $batch
$tasks=@"
    <Timer id="globalTask" scope="global" interval="40" catchUp="3"><Increment variable="seconds" value="1"/></Timer>
    <Timer id="sharedTask" scope="shared" screens="setup,review" interval="40"><Increment variable="delta" value="1"/></Timer>
    <Timer id="delayed" scope="once" screen="setup" interval="100"><Set variable="power" value="1"/></Timer>
"@
$scoped=($flow -replace '(?s)<Timer id="sample".*?</Timer>',$tasks).Replace('<Screens ','<Screens cachePages="0" ').Replace('<Screen id="home"','<Screen id="home" resident="true"').Replace('<Animation id="pulse"','<Animation id="pulse" scope="page"')
foreach($bad in @($scoped.Replace('catchUp="3"','catchUp="9"'),$scoped.Replace('setup,review','setup,missing'),$scoped.Replace('scope="once"','scope="once" repeat="true"'),$scoped.Replace('scope="page"','scope="global"'))){
    $bad|Set-Content "$d/bad.xml"
    & $Cli check "$d/bad.xml" 2>&1|Out-Null
    if(!$LASTEXITCODE){throw 'Invalid scope accepted'}
}
Invoke-Case scoped $scoped @"
    uint32_t last=UINT32_MAX-119u;
    ui_tick_at(&last,120);
    if(ui_get_seconds()!=3||ui_get_delta()!=0||ui_missed_periods()!=3||!animations||task_pulse_time!=240)return 20;
    animations=0;
    for (int i=0;i<1500;++i){
        if(i%2)ui_show_review();else ui_show_setup();
        ui_tick(40);
        if(ui_page_load_failed()||ui_loaded_pages()!=2)return 21;
    }
    if(animations||ui_get_seconds()!=1503||ui_get_delta()!=1500||ui_get_power()!=935||task_delayed_active)return 22;
    ui_show_home();ui_tick(40);
    if(!animations||ui_get_delta()!=1500||ui_get_seconds()!=1504||ui_loaded_pages()!=1)return 23;
    printf("PASS wrap, missed=%u, shared=%ld, global=%u, hidden animation updates=0, delayed canceled\n",ui_missed_periods(),(long)ui_get_delta(),ui_get_seconds());
"@
if($SkipPages){return}
$pages=@"
    size_t stable[3]={0},peak=0;
    LARGE_INTEGER start,stop,freq;
    QueryPerformanceFrequency(&freq);
    QueryPerformanceCounter(&start);
    for(int i=0;i<1002;i++){
        switch(i%3){case 0:ui_show_cells();break; case 1:ui_show_settings();break; default:ui_show_home();break;}
        advance(40);
#ifdef UI_HAS_PAGE_CACHE
        if(ui_page_load_failed())return 30;
#endif
        size_t used=sgl_mm_get_monitor().used_size;
        if(i<9)stable[i%3]=used;
        else if(stable[i%3]!=used)return 31;
        if(used>peak)peak=used;
    }
    QueryPerformanceCounter(&stop);
    printf("PASS transitions=1002 stable=%zu/%zu/%zu sampledMax=%zu elapsed=%.3f ms\n",stable[0],stable[1],stable[2],peak,1000.0*(stop.QuadPart-start.QuadPart)/freq.QuadPart);
#ifdef UI_HAS_PAGE_CACHE
    failing=1;
    ui_show_cells();
    if(!ui_page_load_failed()||sgl_screen_act()!=screen_home)return 32;
    failing=0;
    ui_set_power(1234); advance(40);
    if(ui_get_power()!=1234)return 33;
    ui_show_cells();advance(40);
    if(ui_page_load_failed()||sgl_screen_act()!=screen_cells)return 34;
    printf("PASS failed build retained home, next load succeeded\n");
#endif
"@
$lazy=$volt.Replace('<Screens ','<Screens cachePages="0" ')
$cases=[ordered]@{
    all=$volt
    lazy=$lazy
    pinned=$lazy.Replace('<Screen id="home"','<Screen id="home" resident="true"')
    lru=$lazy.Replace('cachePages="0"','cachePages="1"')
}
foreach($item in $cases.GetEnumerator()){
    if($BaselineCli){Invoke-Case ("old-"+$item.Key) $item.Value $pages -Old}
    Invoke-Case $item.Key $item.Value $pages
}
Invoke-Case admission ($cases.lru.Replace('<Screen id="settings"','<Screen id="settings" peakBytes="20000000"')) @"
    ui_show_cells();advance(40);
    if(ui_loaded_pages()!=2)return 40;
    ui_show_settings();advance(40);
    if(!ui_page_load_failed()||ui_loaded_pages()!=1||sgl_screen_act()!=screen_cells)return 41;
    ui_show_home();advance(40);
    if(ui_page_load_failed()||sgl_screen_act()!=screen_home)return 42;
    puts("PASS LRU eviction, admission refusal and recovery");
"@
