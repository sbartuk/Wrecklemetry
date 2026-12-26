using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Wrecklemetry {
sealed partial class Dashboard {
    readonly LapIndex index=new LapIndex();
    // WinForms still accesses the drop-down handle after the Closed event.
    // Keep it alive for the lifetime of the dashboard.
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    LapRange selected;
    int limit=1000,split=100;
    DamperStats stats;
    Frame cachedFirst,cachedLast;

    internal void LoadRun(string file){
        review=Frame.Open(file);reviewName=Path.GetFileNameWithoutExtension(file);
        demo=false;selected=null;end=span=Math.Max(3,Last);index.Update(Data);
    }
    bool Finished(Frame f){
        var list=index.laps;
        return list.Count>0 && list[list.Count-1].finish && f.time>=Data[list[list.Count-1].start].time;
    }
    void SelectLap(LapRange lap){
        if(Data.Count==0 || (lap!=null && !index.laps.Contains(lap)))return;
        Freeze();selected=lap;
        if(lap==null)end=span=Math.Max(2,Last);
        else{
            end=lap.stop<Data.Count?Data[lap.stop].time:Last;
            span=Math.Max(.1,end-Data[lap.start].time);
        }
        Invalidate();
    }
    void PrepareMenu(){
        if(menu.Visible)menu.Close();
        while(menu.Items.Count>0)menu.Items[menu.Items.Count-1].Dispose();
        menu.Font=Face(Math.Max(14,(int)Math.Round(15*scale)),false,false);
    }
    void Popup(int x){
        menu.Show(this,new Point((int)(x*scale),(int)(186*scale)));
    }
    void LapMenu(){
        PrepareMenu();
        menu.Items.Add(page==6?"All laps":"Full recording",null,delegate{SelectLap(null);});
        foreach(var lap in index.laps){
            if(lap.finish)continue;
            LapRange item=lap;
            string desc="Lap "+lap.number+"     "+(lap.result>0?Clock(lap.result):"Open");
            if(lap.partial)desc+="   (partial)";
            menu.Items.Add(desc,null,delegate{SelectLap(item);});
        }
        Popup(913);
    }
    void Options(bool threshold){
        PrepareMenu();
        foreach(int value in threshold?new[]{25,50,100,200}:new[]{250,500,1000,2000}){
            int choice=value;
            menu.Items.Add((threshold?"":"±")+value+" mm/s",null,delegate{
                if(threshold)split=choice;else limit=choice;Invalidate();
            });
        }
        Popup(threshold?1045:1187);
    }
    void MarkLaps(){
        float right=L-1;
        var laps=index.laps;
        for(int i=0;i<laps.Count;i++){
            var lap=laps[i];double t=Data[lap.start].time;
            if(lap.partial || t<LeftTime-.0001 || t>RightTime+.0001)continue;
            float x=X(t);
            Color c=lap.finish?Gold:Mint;
            using(var p=new Pen(Color.FromArgb(190,c),1.3f)){
                p.DashPattern=new float[]{5,4};
                float step=(PlotBottom-PlotTop)/Pages[page].Length;
                for(int row=0;row<Pages[page].Length;row++)
                    g.DrawLine(p,x,PlotTop+row*step+19,x,PlotTop+(row+1)*step-2);
            }
            Box(c,x-1,PlotTop-6,2,6);
            string name=lap.finish?"FINISH":"LAP "+lap.number;
            double result=i>0?laps[i-1].result:0;
            float next=i+1<laps.Count?Math.Min(R,X(Data[laps[i+1].start].time)):R;
            bool full=result>0 && (next-x>139 || next==R);
            float w=full?134:60;
            float left=Math.Max(L,Math.Min(x-w/2,R-w));
            if(left<=right && full && !lap.finish){
                full=false;w=60;left=Math.Max(L,Math.Min(x-w/2,R-w));
            }
            if(left<=right)continue;
            Box(c,left,PlotTop-28,w,22);
            Label(name,left+7,PlotTop-17,12,Bg,true);
            if(full)Label(Clock(result),left+55,PlotTop-17,13,Bg,true,true);
            right=left+w+3;
        }
        Label("LAP START   /   PREVIOUS TIME",33,PlotTop-17,11,Dim,true);
    }
    void DrawDampers(){
        var laps=index.laps;
        int a=0,b=Data.Count;
        if(selected!=null){a=selected.start;b=selected.stop;}
        else if(laps.Count>0){
            a=laps[0].start;
            if(laps[laps.Count-1].finish)b=laps[laps.Count-1].start;
        }
        if(b-a<2){
            Label("Waiting for suspension data",482,h/2-17,22,Ink,true);
            Label("Start driving, open a recorded CSV or choose Example.",482,h/2+17,15,Mint);
            return;
        }
        if(stats==null || cachedFirst!=Data[a] || cachedLast!=Data[b-1] || stats.split!=split || stats.range!=limit){
            stats=new DamperStats(Data,a,b,limit,split);cachedFirst=Data[a];cachedLast=Data[b-1];
        }
        var d=stats;
        string scope=selected==null?(laps.Count==0?"Full recording":"All laps"):"Lap "+selected.number;
        Label("DAMPER VELOCITY    /    mm/s",24,211,14,Ink,true);
        Label(scope+"    /    "+Num(d.duration,"0.00")+" s    /    "+Num(d.width,"0.##")+" mm/s bins",292,211,14,Dim);
        Label(d.direct?"From suspension velocity":"Calculated from suspension travel",828,211,14,Mint,true,false,504,true);
        double ceiling=Math.Max(2,Math.Ceiling(d.peak/2)*2);
        float height=(h-292)/2;
        string[] names={"Front left","Front right","Rear left","Rear right"};
        Color[] colors={Blue,Hex("84D9FA"),Dim,Mint,Gold};
        string[] labels={"Fast rebound","Slow rebound","Still","Slow bump","Fast bump"};
        for(int w=0;w<4;w++){
            float x=20+(w%2)*665,y=232+(w/2)*(height+10);
            float x0=x+53,x1=x+636,y0=y+51,y1=y+height-61;
            float dx=(x1-x0)/d.count,zero=(x0+x1)/2;
            Box(Panel,x,y,655,height);
            Label(names[w],x+15,y+18,17,Ink,true);
            Label(Readout(d.velocity[w],"0.#")+" mm/s",x+15,y+36,11,Mint,false,true);
            bool hover=mx>=x0 && mx<x1 && my>=y0 && my<=y1;
            int hot=hover?(int)((mx-x0)/dx):-1;
            string info="Outside range  "+Num(d.outside[w],"0.0")+"%";
            if(hot>=0 && hot<d.count)info=Num(hot*d.width-limit,"0.##")+" to "+Num((hot+1)*d.width-limit,"0.##")+" mm/s    "+Num(d.bins[w,hot],"0.00")+"%";
            Label(info,x+250,y+18,13,hover?Ink:Dim,true,true,385,true);
            float band=(x1-x0)*split/(2*limit);
            Box(Hex("192832"),zero-band,y0,band*2,y1-y0);
            for(int j=0;j<=2;j++){
                float yy=y1-(y1-y0)*j/2;
                Stroke(Line,x0,yy,x1,yy);
                Label(Num(ceiling*j/2)+"%",x+3,yy,11,Dim,false,true,43,true);
            }
            foreach(float line in new[]{zero-band,zero+band})Stroke(Hex("445763"),line,y0,line,y1);
            for(int k=0;k<d.count;k++){
                double speed=(k+.5)*d.width-limit;
                int group=speed< -split?0:speed<0?1:speed<split?3:4;
                float bar=(float)(d.bins[w,k]/ceiling)*(y1-y0);
                if(bar>0)Box(k==hot?Ink:colors[group],x0+k*dx,y1-bar,dx-1,bar);
            }
            Stroke(Dim,zero,y0,zero,y1);
            for(int j=-2;j<=2;j++){
                string tick=Num(j*limit/2);
                Label(tick,zero+j*(x1-x0)/4-g.MeasureString(tick,Face(11,false,true)).Width/2,y1+12,11,Dim,false,true);
            }
            for(int k=0;k<5;k++){
                float xx=x+13+new int[]{0,148,294,374,504}[k];
                Label(labels[k],xx,y+height-18,12,colors[k],true);
                Label(Num(d.bands[w,k],"0.0")+"%",xx+(k==2?30:k>2?75:88),y+height-18,13,Ink,true,true);
            }
        }
        Box(Panel,0,h-42,W,42);
        Label("Time in each speed range    /    Rebound (−)     Bump (+)    /    Split sets the slow–fast threshold. Totals include speeds outside the plot.",22,h-21,14,Dim);
    }
}
}
