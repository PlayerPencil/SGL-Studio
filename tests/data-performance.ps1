param([Parameter(Mandatory=$true)][string]$Cli,[string]$BaselineCli)
. "$PSScriptRoot/scheduling.ps1" -Cli $Cli -BaselineCli $BaselineCli -Library
$gauge=$volt.Replace('<Arc id="gauge"', '<Gauge id="gauge" variant="modern" warningValue="85" scaleAngle="15"').Replace('sweep="270" thickness="12"','sweep="270" arcWidth="12"')
$probe=@'
    int steps[]={0,1,9,10,35,84,85,86,100,99,84,56,20,1,0,99,50};
    uint64_t times[1000],hash=1469598103934665603ULL;
    LARGE_INTEGER freq;
    QueryPerformanceFrequency(&freq);
    advance(40);
    for(int i=0;i<1020;++i){
        ui_set_soc(steps[i%17]);
        uint64_t start=counter();
        advance(40);
        if(i>=20)times[i-20]=counter()-start;
        if(i<17){
            static uint32_t saved[UI_HEIGHT][UI_WIDTH];
            memcpy(saved,frame,sizeof(frame));
            sgl_obj_set_dirty(screen_home);advance(40);
            if(memcmp(saved,frame,sizeof(frame)))return 51;
            for(int y=0;y<UI_HEIGHT;++y)for(int x=0;x<UI_WIDTH;++x)hash=(hash^frame[y][x])*1099511628211ULL;
        }
    }
    for(int i=1;i<1000;i++){
        int j=i; uint64_t t=times[j];
        while(j && times[j-1]>t){times[j]=times[j-1];--j;}
        times[j]=t;
    }
    printf("Gauge hash=%llx P50=%.3f P95=%.3f us heap=%zu\n",(unsigned long long)hash,1e6*times[499]/freq.QuadPart,1e6*times[949]/freq.QuadPart,sgl_mm_get_monitor().used_size);
'@
if($BaselineCli){$before=Invoke-Case oldDial $gauge $probe -Old;$before}
$after=Invoke-Case newDial $gauge $probe
$after
if($BaselineCli -and (($before[-1] -split ' ')[1] -ne ($after[-1] -split ' ')[1])){throw 'Gauge pixels changed'}
$helio=Get-Content "$repo/samples/Helio/project.xml" -Raw
$chart=($helio -replace 'id="item37" x="322" y="244" width="440"','id="item37" x="322" y="244" width="416"') -replace '(<Chart id="item37" [^>]*?)points="60"','$1points="1000"'
$timed=@'
    LARGE_INTEGER freq;
    QueryPerformanceFrequency(&freq);
    advance(40);
    uint64_t start=counter();
    for(int i=0;i<100000;i++)ui_set_power((i*37)%5001);
    printf("100k model changes %.3f ms, heap=%zu\n",1000.0*(counter()-start)/freq.QuadPart,sgl_mm_get_monitor().used_size);
'@
if($BaselineCli){Invoke-Case oldChart $chart $timed -Old}
Invoke-Case newChart $chart $timed
$stream=$chart.Replace('<Chart id="item37"', '<Chart feed="scope" id="item37"')
Invoke-Case feedChart $stream @'
    advance(40);
    int v[10000],frames=0;
    for(unsigned i=0;i<10000;i++){
        int value=(i%503==0)?5000:(i%421==0)?0:(int)(i/4)%200+200;
        v[i]=value;
        ui_feed_scope(value,i%40==39);
        if(i%40!=39)continue;
        advance(40);
        ++frames;
        if(i<999)continue;
        unsigned head=head_obj_38_item37;
        if(head>=1000)return 60;
        for(int x=0;x<400;x++){
            int begin=x*1000/400,end=(x+1)*1000/400,low=5000,high=0,actualLow,actualHigh;
            for(int j=begin;j<end;j++){
                int sample=v[i+1-1000+j];
                if(sample<low)low=sample;
                if(sample>high)high=sample;
            }
            ui_plot_extrema(samples_obj_38_item37,1000,head,begin,end,&actualLow,&actualHigh);
            if(low!=actualLow||high!=actualHigh)return 61;
        }
    }
    printf("PASS 10000 samples, %d published frames, 90400 column comparisons\n",frames);
'@
