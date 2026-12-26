using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Wrecklemetry {
sealed class Plot {
    internal string name,unit;
    internal string[] labels;
    internal int[] channels;
    internal int low,high;
    internal bool adaptive;
    internal Plot(string title,string units,int floor,int ceil,string legend,params int[] ids){
        name=title;unit=units;low=floor;high=ceil;labels=legend.Split('|');channels=ids;
        adaptive=!(units=="%" && floor==0 && ceil==100);
    }
    internal static Plot Wheels(string title,string units,int floor,int ceil,int c){
        return new Plot(title,units,floor,ceil,"FL|FR|RL|RR",c,c+1,c+2,c+3);
    }
}

sealed partial class Dashboard : Form {
    static Color Hex(string s){return ColorTranslator.FromHtml("#"+s);}
    static readonly Color Bg=Hex("0B1016"),Panel=Hex("101820"),Line=Hex("273440"),
        Ink=Hex("E9F2F6"),Dim=Hex("91A4B3"),Mint=Hex("59E4BB"),Blue=Hex("67B9FF"),
        Coral=Hex("FF8678"),Gold=Hex("FFC771"),Purple=Hex("C0A1FF"),Light=Hex("192531");
    static readonly Color[] Palette={Mint,Blue,Gold,Purple};
    static readonly string[] Tabs={"Driving","Traction","Powertrain","Suspension","Dynamics","Temperatures","Dampers"};
    static readonly Plot Speed = new Plot("Speed","km/h",0,180,"Road|Driveline",Frame.Speed,Frame.ShaftSpeed);
    static readonly Plot Pedals = new Plot("Pedals","%",0,100,"Throttle|Brake|Clutch",Frame.Throttle,Frame.Brake,Frame.Clutch);
    static readonly Plot RPM = new Plot("Engine","rpm",0,8000,"RPM|Limiter",Frame.Rpm,Frame.Limit);
    static readonly Plot Gears = new Plot("Gear","",-1,6,"Gear",Frame.Gear);
    static readonly Plot[][] Pages={
        new[]{Speed,RPM,Pedals,Gears,new Plot("Steering","%",-100,100,"Steer|Handbrake",Frame.Steering,Frame.Handbrake)},
        new[]{new Plot("Wheel slip · front","%",-15,45,"Left|Right",Frame.Fl,Frame.Fr),
              new Plot("Wheel slip · rear","%",-15,45,"Left|Right",Frame.Rl,Frame.Rr),
              new Plot("Driving force","N",-2000,8000,"Front|Rear",Frame.FrontN,Frame.RearN),
              new Plot("Rear force share","%",0,100,"Rear",Frame.Rear),
              new Plot("Driver inputs","%",-100,100,"Throttle|Steer",Frame.Throttle,Frame.Steering)},
        new[]{Speed,RPM,Gears,new Plot("Engine torque","Nm",0,800,"Torque",Frame.Torque),
              new Plot("Power","hp",0,600,"Power",Frame.Hp),Pedals},
        new[]{Plot.Wheels("Vertical load","N",0,6000,Frame.Load),Plot.Wheels("Suspension","mm",-120,120,Frame.Travel),
              Plot.Wheels("Travel used","%",0,100,Frame.Stroke),Plot.Wheels("Camber","deg",-5,5,Frame.Camber)},
        new[]{new Plot("Acceleration","g",-2,2,"Lateral|Long.",Frame.Lat,Frame.Accel),
              new Plot("Yaw rate","deg/s",-60,60,"Yaw",Frame.Yaw),
              Plot.Wheels("Slip angle","deg",-20,20,Frame.Angle),Plot.Wheels("Wheel speed","rpm",0,1800,Frame.Wheel),
              Plot.Wheels("Lateral force","N",-5000,5000,Frame.Side)},
        new[]{new Plot("Engine heat","°C",0,140,"Block|Water",Frame.Block,Frame.Water),
              new Plot("Pressure","kPa",0,500,"Oil|Manifold",Frame.Oil,Frame.Manifold),
              Plot.Wheels("Tread","°C",0,120,Frame.Tread),Plot.Wheels("Inner tyre","°C",0,120,Frame.Inner)}
    };
    class Hit {
        internal RectangleF box;
        internal Action fn;
    }
    readonly List<Hit> buttons=new List<Hit>();
    readonly HashSet<int> muted=new HashSet<int>();
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    readonly Feed feed;
    readonly Timer timer=new Timer();
    List<Frame> review;
    string reviewName="";
    bool demo,drag;
    double span=20, end,anchor,dragEnd;
    int page;
    float scale=1,h=810,mx=-1,my=-1;
    const int W=1360,L=268,R=1332,PlotTop=226;
    float PlotBottom { get {return h-92;} }
    Graphics g;
    List<Frame> Data {get{return review??feed.frames;}}
    double Last {get{return Data.Count==0?0:Data[Data.Count-1].time;}}
    double RightTime {get{return Math.Max(span,review==null?Last:end);}}
    double LeftTime {get{return RightTime-span;}}
    internal Dashboard(bool test,string folder) {
        Text="Wrecklemetry 0.1    /    Wreckfest 2 telemetry";
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Bg;DoubleBuffered=true;KeyPreview=true;
        AutoScaleMode=AutoScaleMode.None;
        MinimumSize=new Size(1010,660);
        var desk=Screen.PrimaryScreen.WorkingArea;
        ClientSize=test?new Size(W,830):new Size(Math.Min(2000,(int)(desk.Width*.9)),Math.Min(1230,(int)(desk.Height*.87)));
        StartPosition=FormStartPosition.CenterScreen;
        SetStyle(ControlStyles.ResizeRedraw,true);
        feed=new Feed(folder);
        if(!test){
            feed.Connect();
            timer.Interval=33;
            bool wasLive=false;
            timer.Tick+=delegate {
                int count=feed.frames.Count;
                string error=feed.error;
                feed.Pump();
                bool active=feed.live;
                if((review==null && count!=feed.frames.Count) || active!=wasLive || error!=feed.error)Invalidate();
                wasLive=active;
            };
            timer.Start();
        }
        MouseMove+=MoveCursor;
        MouseLeave+=delegate{ if(!drag)mx=my=-1;Invalidate(); };
        MouseWheel+=delegate(object o,MouseEventArgs e){Zoom(e.Delta>0?.75:1.333333, Math.Max(0,Math.Min(1,(e.X/scale-L)/(R-L))));};
        MouseDown+=delegate(object o,MouseEventArgs e){
            float x=e.X/scale,y=e.Y/scale;
            foreach(Hit a in buttons)if(a.box.Contains(x,y)){a.fn();Invalidate();return;}
            if(page!=6 && x>=L && x<=R && y>=PlotTop && y<=PlotBottom && Data.Count>0){
                Freeze();drag=true;anchor=x;dragEnd=RightTime;Capture=true;
            }
        };
        MouseUp+=delegate{drag=false;Capture=false;};
        KeyDown+=delegate(object o,KeyEventArgs e){
            if(e.KeyCode==Keys.Space)Toggle();
            if(e.KeyCode==Keys.End || e.KeyCode==Keys.Escape) Live();
            if(page!=6 && (e.KeyCode==Keys.Left || e.KeyCode==Keys.Right)){Freeze();Pan(RightTime+(e.KeyCode==Keys.Left?-1:1)*span*.25);}
            if(e.KeyCode==Keys.Oemplus || e.KeyCode==Keys.Add)Zoom(.5,.5);
            if(e.KeyCode==Keys.OemMinus || e.KeyCode==Keys.Subtract)Zoom(2,.5);
            Invalidate();
        };
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();feed.Dispose();menu.Dispose();foreach(Font f in fonts.Values)f.Dispose();fonts.Clear();}
        base.Dispose(disposing);
    }
    void MoveCursor(object sender,MouseEventArgs e){
        mx=e.X/scale; my=e.Y/scale;
        if(drag)Pan(dragEnd-(mx-anchor)*span/(R-L));
        bool hot=buttons.Exists(a=>a.box.Contains(mx,my));
        Cursor=hot?Cursors.Hand:drag?Cursors.SizeWE:InPlot()?Cursors.Cross:Cursors.Default;
        Invalidate();
    }
    bool InPlot(){return page!=6 && mx>=L && mx<=R && my>=PlotTop && my<=PlotBottom;}
    void Pan(double t){end=Math.Max(span,Math.Min(t,Last));}
    void Freeze(){
        if(review==null && Data.Count>0){
            end=RightTime;review=new List<Frame>(feed.frames);reviewName="Paused";demo=false;
        }
    }
    void Live(){review=null;demo=false;span=20;selected=null;}
    void Toggle(){if(review==null)Freeze();else Live();}
    void Zoom(double k,double fraction){
        if(page==6)return;
        double at=LeftTime+span*fraction;
        span=Math.Max(2,Math.Min(1800,span*k));
        if(review!=null)Pan(at+span*(1-fraction));
        Invalidate();
    }
    void OpenRun(){
        if(!EnsureFolder())return;
        using(var dlg=new OpenFileDialog{InitialDirectory=feed.folder,Filter="Wrecklemetry recordings|*.csv"}){
            if(dlg.ShowDialog()!=DialogResult.OK)return;
            try{
                LoadRun(dlg.FileName);
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"Unable to open recording");}
        }
    }
    bool EnsureFolder(){
        try{Directory.CreateDirectory(feed.folder);return true;}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"Recordings folder unavailable");return false;}
    }
    void ShowFolder(){if(EnsureFolder())Process.Start("explorer.exe","\""+feed.folder+"\"");}
    void Example(){
        selected=null;demo=true;reviewName="Example";review=new List<Frame>();span=end=20;
        for(int i=0;i<=1200;i++){
            double t=i/60.0,u=(t+1.5)%11,gas=u<6?.94:.18;
            Frame f=new Frame{time=t,vehicle="Example data",track="Simulated run"};
            double[] v=f.v;
            double speed=u<6?62+u*16:158-(u-6)*19.2;
            v[0]=speed; v[1]=2700+speed*17+1900*((u*0.52)%1);
            v[2]=2+Math.Floor((speed-60)/28);v[3]=t<12?3:4;v[4]=t<12?t+18:t-12;
            v[Frame.TimingLap]=v[3];v[Frame.Last]=t<12?31:30;
            v[5]=gas*100+4*Math.Sin(t*8);v[6]=u<6?0:70*Math.Sin((u-6)*Math.PI/5);
            v[7]=0;v[8]=u<6?2*Math.Sin(t):54*Math.Sin((u-6)*Math.PI/5);
            v[10]=speed*(1+gas*.045);v[11]=gas*485;v[12]=gas*speed*2.6;
            v[13]=100+gas*70;v[14]=300+v[1]*.03;v[15]=96;v[16]=86;v[17]=v[8]/60;
            v[18]=gas-.45;v[20]=2;v[21]=7300;v[71]=v[8]*.8;
            for(int w=0;w<4;w++){
                double wave=Math.Sin(t*7+w);
                v[27+w]=u<6?(w<2?7:4)+wave*2+Math.Exp(-u*3)*(w<2?32:8):-4+wave;
                v[31+w]=2500+750*wave;v[35+w]=(u<6?1:-.5)*((w<2?1280:2750)+100*wave+240*Math.Sin(2*t));
                v[39+w]=wave*42+Math.Sin(t*17+w)*Math.Sin(t*4)*13+Math.Cos(t*34+w)*4;v[43+w]=speed*8.5;v[47+w]=wave*2000;v[51+w]=-2+wave;
                v[55+w]=wave*6;v[59+w]=46+32*wave;v[73+w]=v[77+w]=double.NaN;
            }
            f.Calculate();review.Add(f);
        }
    }
    Font Face(int size,bool bold,bool mono){
        string k=size+"-"+bold+"-"+mono;
        if(!fonts.ContainsKey(k))fonts[k]=new Font(mono?"Consolas":"Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        return fonts[k];
    }
    void Box(Color c,float x,float y,float w,float z){
        using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,z);
    }
    void Stroke(Color c,float x,float y,float a,float b,float width=1){
        using(var p=new Pen(c,width))g.DrawLine(p,x,y,a,b);
    }
    void Label(string s,float x,float y,int size,Color color,bool bold=false,bool mono=false,float width=0,bool right=false){
        using(var b=new SolidBrush(color))
        using(var fmt=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter,
              Alignment=right?StringAlignment.Far:StringAlignment.Near,LineAlignment=StringAlignment.Center})
            g.DrawString(s,Face(size,bold,mono),b,new RectangleF(x,y-size,width>0?width:W-x,2*size),fmt);
    }
    void Button(string title,float x,float y,float width,Action action,bool on=false,bool plain=false){
        RectangleF rect=new RectangleF(x,y,width,31);buttons.Add(new Hit{box=rect,fn=action});
        if(!plain || on || rect.Contains(mx,my))Box(on?Mint:rect.Contains(mx,my)?Line:Light,x,y,width,31);
        var font=Face(14,true,false);
        Label(title,x+(width-g.MeasureString(title,font).Width)/2,y+15,14,on?Bg:Ink,true);
    }
    static int Find(List<Frame> f,double t){
        int i=0,j=f.Count-1;
        while(i<j){int k=(i+j)/2;if(f[k].time<t)i=k+1;else j=k;}
        return i;
    }
    static string Num(double v,string pattern="0"){
        return double.IsNaN(v)?"—":v.ToString(pattern,Frame.Inv);
    }
    static string Gear(double v){return v==0?"N":v<0?"R":Num(v);}
    static string Clock(double d){return ((int)(d/60)).ToString("00")+":"+(d%60).ToString("00.000",Frame.Inv);}
    void Metric(string title,string value,float x,Color c){
        Stroke(Line,x-17,72,x-17,125);
        Label(title,x,80,12,Dim,true); Label(value,x,109,25,c,true,true);
    }
    void Chrome(Frame f){
        Box(Panel,0,0,W,56);Stroke(Line,0,55,W,55);
        if(Icon!=null)g.DrawIcon(Icon,new Rectangle(24,10,36,36));
        Label("WRECKLEMETRY",69,28,18,Ink,true);Label("v0.1",234,29,14,Mint,true);
        string status=demo?"EXAMPLE":review!=null?"REVIEW":feed.live?"LIVE":feed.error!=""?"CHECK FEED":"WAITING";
        Color sc=demo?Gold:review!=null?Blue:feed.live?Mint:Dim;
        Box(sc,335,25,7,7);Label(status,352,28,13,sc,true);
        Label(feed.error!=""?feed.error:feed.live&&feed.logging?"Recording local CSV":review!=null?reviewName:"Pino   /   127.0.0.1   /   23123",460,28,13,feed.error!=""?Coral:Dim,false,false,335);
        Button(review==null?"Pause":"Go live",807,13,94,Toggle,review!=null);
        Button("Open CSV",910,13,101,OpenRun);
        Button("Recordings",1020,13,113,ShowFolder);
        Button(feed.logging?"CSV on":"CSV off",1142,13,90,delegate{feed.logging=!feed.logging;if(!feed.logging)feed.StopLog();});
        Button("Example",1241,13,95,Example,demo);
        string title=f==null?"Ready to drive":f.vehicle??reviewName;
        string desc=f==null?"Start a race to see the live feed":f.track??"Saved telemetry";
        Label(title,22,84,22,Ink,true,false,325);
        Label(desc,23,113,14,Dim,false,false,325);
        double[] v=f==null?new double[Frame.Count]:f.v;
        Metric("ROAD   /   KM/H",f==null?"—":Num(v[Frame.Speed],"0.0"),377,Mint);
        Metric("ENGINE   /   RPM",f==null?"—":Num(v[Frame.Rpm],"#,0"),562,Gold);
        Metric("GEAR",f==null?"—":Gear(v[Frame.Gear]),746,Ink);
        Metric("DRIVE",f==null?"—":v[20]==2?"AWD":v[20]==1?"RWD":"FWD",866,Blue);
        bool done=f!=null && Finished(f);
        bool launch=f!=null && v[3]==0 && index.laps.Count>0 && index.laps[0].number==1 && f.time>=Data[index.laps[0].start].time;
        Metric("LAP",f==null?"—":done?"FIN":launch?"1":v[3]==0?"—":Num(v[3]),1005,Ink);
        double seconds=done?(index.laps.Count>1?index.laps[index.laps.Count-2].result:0):
            launch?f.time-Data[index.laps[0].start].time:v[4];
        Metric(done?"LAST LAP":"LAP TIME",f==null || (done && seconds==0)?"—":Clock(seconds),1125,Ink);
        Stroke(Line,0,139,W,139);
        int x=20;
        for(int i=0;i<Tabs.Length;i++){
            int idx=i,w=Tabs[i].Length*9+34;
            Button(Tabs[i],x,152,w,delegate{page=idx;},page==i,true);x+=w+5;
        }
        Button(selected==null?(page==6?"All laps  ▾":"Laps  ▾"):"Lap "+selected.number+"  ▾",913,152,121,LapMenu,selected!=null);
        if(page==6){
            Button("Split  "+split+"  ▾",1045,152,132,delegate{Options(true);});
            Button("Range  ±"+limit+"  ▾",1187,152,149,delegate{Options(false);});
            return;
        }
        Button("−",1045,152,38,delegate{Zoom(2,.5);});
        Label(Num(span,span<10?"0.0":"0")+" s",1092,167,15,Ink,true,true,74,true);
        Button("+",1178,152,38,delegate{Zoom(.5,.5);});
        Button("Fit run",1226,152,110,delegate{SelectLap(null);});
    }
    static Color Tint(int id,int idx){
        if(id==Frame.Brake || id==Frame.Limit || id==Frame.Rr)return Coral;
        if(id==Frame.Rpm || id==Frame.Gear || id==Frame.Clutch)return Gold;
        if(id==Frame.Rl)return Purple;
        return Palette[idx%Palette.Length];
    }
    static string Readout(ChannelStats s,string fmt){
        if(double.IsNaN(s.Mean))return "Max —   Min —   Avg —";
        return "Max "+Num(s.max,fmt)+"  Min "+Num(s.min,fmt)+"  Avg "+Num(s.Mean,fmt=="0"?"0.#":fmt);
    }
    float X(double t){return L+(float)((t-LeftTime)/span*(R-L));}
    void Chart(Plot p,int row,float yy,float hh,int first,int last,int cursor,double step){
        float y0=yy+23,y1=yy+hh-9;
        Box(Panel,20,yy,L-20,hh-2);
        Box(row%2==0?Hex("10171F"):Hex("0E151D"),L,yy,R-L,hh-2);
        Label(p.name,34,yy+17,15,Ink,true,false,144);
        Label(p.unit,165,yy+17,12,Dim,false,false,46,true);
        double low=p.low,high=p.high;
        bool available=false;
        var readings=new ChannelStats[p.channels.Length];
        int stop=last;
        if(stop>=first && Data[stop].time>RightTime+1e-8)stop--;
        if(selected!=null)stop=Math.Min(stop,selected.stop-1);
        for(int ci=0;ci<p.channels.Length;ci++){
            int ch=p.channels[ci];
            for(int i=first;i<=stop;i++)readings[ci].Add(Data[i].v[ch]);
            if(double.IsNaN(readings[ci].Mean))continue;
            available=true;
            if(p.adaptive){low=Math.Min(low,readings[ci].min);high=Math.Max(high,readings[ci].max);}
        }
        double round=Math.Max(.5,Math.Pow(10,Math.Floor(Math.Log10((high-low)/4))));
        if(low<p.low)low=Math.Floor(low/round)*round;
        if(high>p.high)high=Math.Ceiling(high/round)*round;
        for(int i=0;i<3;i++){
            float y=y0+(y1-y0)*i/2;
            Stroke(i==1?Line:Light,L,y,R,y);
            if(p.channels[0]!=Frame.Gear || i!=1)
                Label(Num(high-(high-low)*i/2,"0.#"),L-64,y,11,Dim,false,true,55,true);
        }
        for(double t=Math.Ceiling(LeftTime/step)*step;t<=RightTime+.0001;t+=step)Stroke(Line,X(t),y0,X(t),yy+hh-2);
        float left=L+6;
        string format=high-low<=10?"0.##":high-low<=350?"0.#":"0";
        for(int ci=0;ci<p.channels.Length;ci++){
            int ch=p.channels[ci];
            if(muted.Contains(ch))continue;
            string line=(p.channels.Length>1?p.labels[ci]+"   ":"")+Readout(readings[ci],format);
            float slot=Math.Min((R-L-8)/p.channels.Length,g.MeasureString(line,Face(11,false,true)).Width+17);
            Label(line,left,yy+10,11,Tint(ch,ci),false,true,slot-4);
            left+=slot;
        }
        if(p.channels[0]==Frame.Rear){
            float y=y0+(y1-y0)*.25f;
            using(var pen=new Pen(Gold,1)){pen.DashStyle=DashStyle.Dash;g.DrawLine(pen,L,y,R,y);}
            Label("75% target",R-93,y-8,11,Gold,true);
        }
        if(!available && Data.Count>0)Label(p.channels[0]==Frame.Rear?"Waiting for clean acceleration":"Unavailable",L+24,yy+hh/2,14,Dim,true);
        for(int ci=0;ci<p.channels.Length;ci++){
            int ch=p.channels[ci];bool off=muted.Contains(ch);
            Color c=off?Dim:Tint(ch,ci);
            float gap=Math.Min(21,(hh-31)/p.channels.Length), y=yy+29+gap*(ci+.5f);
            if(p.channels.Length==1)y=yy+hh*.61f;
            buttons.Add(new Hit{box=new RectangleF(29,y-gap/2,167,gap),fn=delegate{if(!muted.Add(ch))muted.Remove(ch);}});
            Stroke(c,35,y,47,y,off?1:3);
            Label(p.labels[ci],54,y,13,c);
            double val=cursor<0?double.NaN:Data[cursor].v[ch];
            Label(off?"off":ch==Frame.Gear&&!double.IsNaN(val)?Gear(val):Num(val,high-low<=10?"0.00":high-low<=350?"0.0":"#,0"),
                  121,y,14,c,true,true,75,true);
            if(off || !available)continue;
            var state=g.Save();g.SetClip(new RectangleF(L,yy,R-L,hh-2));
            using(var pen=new Pen(c,1.7f)){
                var pts=new List<PointF>();
                double prev=-10;
                int stride=Math.Max(1,(last-first)/3200);
                for(int i=first;i<=last;i+=stride){
                    Frame f=Data[i];double v=f.v[ch];
                    if(double.IsNaN(v) || f.time-prev>.18*stride){
                        if(pts.Count>1)g.DrawLines(pen,pts.ToArray());pts.Clear();
                    }
                    if(!double.IsNaN(v)){
                        float x=X(f.time),py=y1-(float)((v-low)/(high-low))*(y1-y0);
                        if(ch==Frame.Gear && pts.Count>0)pts.Add(new PointF(x,pts[pts.Count-1].Y));
                        pts.Add(new PointF(x,py));
                    }
                    prev=f.time;
                }
                if(pts.Count>1)g.DrawLines(pen,pts.ToArray());
            }
            g.Restore(state);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        Draw(e.Graphics,ClientSize.Width,ClientSize.Height);
    }
    void Draw(Graphics graphics,int width,int height){
        if(width<100||height<100)return;
        g=graphics;g.Clear(Bg);buttons.Clear();
        scale=Math.Min(width/(float)W,height/714f);h=height/scale;
        g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
        index.Update(Data);
        bool has=Data.Count>0;
        int first=has?Find(Data,LeftTime):0,last=has?Find(Data,RightTime):-1;
        int cursor=has?(InPlot()?Find(Data,LeftTime+(mx-L)/(R-L)*span):last):-1;
        if(selected!=null && (page==6 || (!InPlot() && Math.Abs(RightTime-(selected.stop<Data.Count?Data[selected.stop].time:Last))<.001)))cursor=selected.stop-1;
        Chrome(has?Data[cursor]:null);
        if(page==6){DrawDampers();return;}
        var charts=Pages[page];
        float rh=(PlotBottom-PlotTop)/charts.Length;
        double step=.5;
        foreach(double tick in new double[]{.25,.5,1,2,5,10,15,30,60,120,180,300,600,900}){
            step=tick;if(span/tick<=11)break;
        }
        for(int i=0;i<charts.Length;i++)Chart(charts[i],i,PlotTop+rh*i,rh,first,last,cursor,step);
        MarkLaps();
        for(double t=Math.Ceiling(LeftTime/step)*step;t<=RightTime+.0001;t+=step)
            Label(Num(t,"0.##")+"s",X(t)-44,PlotBottom+13,12,Dim,false,true,56,true);
        if(has && InPlot()){
            float x=X(Data[cursor].time);Stroke(Ink,x,PlotTop,x,PlotBottom,1.3f);
            x=Math.Max(L,Math.Min(R-105,x-52));Box(Ink,x,PlotBottom,105,24);
            Label(Clock(Data[cursor].time),x+11,PlotBottom+12,14,Bg,true,true);
        }
        Label("SESSION TIME",34,PlotBottom+14,11,Dim,true);
        string hint="Hover to read    /    Scroll to zoom    /    Drag to review    /    Click a channel to hide    /    Space to pause";
        if(page==1){
            double fr=0,rr=0;int valid=0;
            for(int i=first;i<=last;i++)if(!double.IsNaN(Data[i].v[Frame.Rear])){
                fr+=Math.Abs(Data[i].v[Frame.FrontN]);rr+=Math.Abs(Data[i].v[Frame.RearN]);valid++;
            }
            string share=valid>=15?Num(100*rr/(fr+rr),"0.0")+"% rear":"Awaiting clean samples";
            hint=share+"    /    Tyre force only. Straight runs above 15 km/h, throttle ≥65%, slip ≤15%.";
        }
        if(page==5)hint="Tyre temperatures are shown only when the game reports a positive Kelvin reading.";
        if(!has){
            Box(Line,486,PlotTop+(PlotBottom-PlotTop)/2-61,626,122);Box(Panel,487,PlotTop+(PlotBottom-PlotTop)/2-60,624,120);
            float cy=PlotTop+(PlotBottom-PlotTop)/2;
            Label("Waiting for Wreckfest 2",517,cy-23,22,Ink,true);
            Label("Start driving with Pino UDP enabled on 127.0.0.1, port 23123.",517,cy+9,16,Dim);
            Label("Choose Example to explore the graphs without the game.",517,cy+33,15,Mint);
        }
        Box(Panel,0,h-48,W,48);Label(hint,22,h-24,14,Ink,false,false,1024);
        Label(demo?"SIMULATED  /  NO EXAMPLE LOG":review!=null?"REVIEW   /   END FOR LIVE":Num(Data.Count,"#,0")+" SAMPLES",1030,h-24,13,demo?Gold:Dim,true,true,303,true);
    }
    internal void TestMenus(){
        ShowInTaskbar=false;Opacity=0;menu.Opacity=0;
        Show();
        Example();index.Update(Data);
        for(int cycle=0;cycle<3;cycle++){
            foreach(var reason in new[]{ToolStripDropDownCloseReason.AppClicked,
                    ToolStripDropDownCloseReason.Keyboard,ToolStripDropDownCloseReason.ItemClicked}){
                for(int i=0;i<3;i++){
                    if(i==0)LapMenu();else Options(i==1);
                    if(!menu.Visible || menu.Items.Count<2)throw new Exception("Menu did not open");
                    if(reason==ToolStripDropDownCloseReason.ItemClicked)menu.Items[1].PerformClick();
                    if(menu.Visible)menu.Close(reason);
                    Application.DoEvents();
                    if(menu.IsDisposed || menu.Visible)throw new Exception("Menu failed to close safely");
                }
            }
            if(selected!=index.laps[0] || split!=50 || limit!=500)throw new Exception("Menu choice did not apply");
            SelectLap(null);split=100;limit=1000;
        }
        Hide();
    }
    internal void Preview(string folder,string run) {
        Example();
        if(run!=null)LoadRun(run);
        foreach(int i in new[]{0,1,2,3,4,5,6}){
            page=i;
            using(var bmp=new Bitmap(1360,830)){
                using(var gr=Graphics.FromImage(bmp))Draw(gr,1360,830);
                bmp.Save(Path.Combine(folder,(run==null?"example-":"run-")+i+".png"));
            }
        }
        for(int w=0;w<4;w++){
            double bars=stats.outside[w]+stats.bands[w,2],total=0;
            for(int j=0;j<stats.count;j++)bars+=stats.bins[w,j];
            for(int j=0;j<5;j++)total+=stats.bands[w,j];
            if(Math.Abs(total-100)>.001 || Math.Abs(bars-100)>.001)throw new Exception("Histogram totals");
        }
        using(var sw=new StreamWriter(Path.Combine(folder,"laps.txt"))){
            foreach(var lap in index.laps){
                if(lap.finish){sw.WriteLine("Finish at "+Data[lap.start].time);continue;}
                SelectLap(lap);
                using(var bmp=new Bitmap(1360,830)){
                    using(var gr=Graphics.FromImage(bmp))Draw(gr,1360,830);
                }
                sw.WriteLine("Lap {0} at {1}, result {2}, histogram {3:F3}s, FL fast rebound {4:F3}%",lap.number,Data[lap.start].time,lap.result,stats.duration,stats.bands[0,0]);
            }
        }
    }
}
}
