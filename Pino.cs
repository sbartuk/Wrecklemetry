using System;
using System.Text;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Wrecklemetry {
// Read only the local player's numeric data from Bugbear Pino revision 7.
// Packed little-endian structs, with offsets checked against the game's header.
sealed class Frame {
    internal static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    internal const int Port=23123, Bytes=1218, Car=350, Tire=580, Stride=72;
    internal int tick;
    internal string vehicle,track;
    internal double time;
    internal const int Speed=0, Rpm=1, Gear=2, Lap=3, LapTime=4, Throttle=5, Brake=6,
      Clutch=7, Steering=8, Handbrake=9, ShaftSpeed=10, Torque=11, Hp=12, Manifold=13,
      Oil=14, Block=15, Water=16, Lat=17, Accel=18, Rear=19, Drive=20, Limit=21,
      Position=22, Health=23, Progress=24, Last=25, Best=26, Fl=27, Fr=28, Rl=29, Rr=30,
      Load=31, Force=35, Travel=39, Wheel=43, Side=47, Camber=51, Angle=55, Stroke=59,
      Surface=63, FrontN=67, RearN=68, TC=69, ABS=70, Yaw=71, FFB=72, Inner=73, Tread=77,
      Velocity=81, Status=85, Laps=86, TimingLap=87, Count=88;
    internal readonly double[] v=new double[Count];
    internal static readonly string LegacyHeader=Columns();
    internal static readonly string Header=LegacyHeader+",fl_susp_mm_s,fr_susp_mm_s,rl_susp_mm_s,rr_susp_mm_s,race_status,race_laps,timing_lap";
    static string Columns() {
        var h="time_s,speed_kmh,rpm,gear,lap,lap_s,throttle_pct,brake_pct,clutch_pct,steering_pct,handbrake_pct,driveline_kmh,torque_nm,power_hp,manifold_kpa,oil_kpa,block_c,water_c,lateral_g,longitudinal_g,rear_force_pct,drive_type,limiter_rpm,position,health_pct,lap_progress_pct,last_lap_s,best_lap_s";
        foreach(string c in "slip_pct,load_n,long_force_n,travel_mm,wheel_rpm,lat_force_n,camber_deg,slip_deg,suspension_pct,surface".Split(','))
            foreach(string w in new[]{"fl","fr","rl","rr"}) h+=","+w+"_"+c;
        h+=",front_force_n,rear_force_n,tcs_level,abs_level,yaw_deg_s,ffb_pct";
        foreach(string c in new[]{"inner_c","tread_c"})
            foreach(string w in new[]{"fl","fr","rl","rr"}) h+=","+w+"_"+c;
        if(h.Split(',').Length!=Velocity+1) throw new Exception("CSV field count mismatch");
        return h;
    }
    static string Label(byte[] b,int at,int n) {
        int end=Array.IndexOf(b,(byte)0,at,n);
        return Encoding.UTF8.GetString(b,at,(end<0?at+n:end)-at).Trim();
    }
    static double F(byte[] b,int at) { return BitConverter.ToSingle(b,at); }
    internal static Frame Decode(byte[] b, int length) {
        if(length!=Bytes || BitConverter.ToUInt32(b,0)!=1869769584 || b[4]!=0 ||
            (b[5]&39)!=32) return null; // only actual driving, no menus, replay or spectator
        Frame s=new Frame();
        s.tick=BitConverter.ToInt32(b,6);
        s.vehicle=Label(b,180,96); if(s.vehicle=="") s.vehicle=Label(b,116,64);
        s.track=Label(b,946,96); if(s.track=="") s.track=Label(b,882,64);
        var a=s.v;
        double vx=F(b,544),vy=F(b,548),vz=F(b,552);
        a[Speed]=3.6*Math.Sqrt(vx*vx+vy*vy+vz*vz);
        a[Drive]=b[410]; a[Gear]=b[411]-1; a[ShaftSpeed]=Math.Abs(F(b,413)*3.6);
        a[Rpm]=BitConverter.ToInt32(b,435); a[Limit]=BitConverter.ToInt32(b,439);
        a[Torque]=F(b,451); a[Hp]=F(b,455)/745.69987158;
        a[Block]=F(b,459); a[Water]=F(b,463);
        a[Manifold]=F(b,467); a[Oil]=F(b,471);
        a[Throttle]=F(b,490)*100; a[Brake]=F(b,494)*100; a[Clutch]=F(b,498)*100;
        a[Handbrake]=F(b,502)*100; a[Steering]=F(b,506)*100;
        a[Lat]=F(b,568)/9.80665; a[Accel]=F(b,576)/9.80665;
        a[Yaw]=F(b,560)*180/Math.PI;
        a[TC]=b[353]; a[ABS]=b[352]; a[FFB]=(b[1092]&1)==0?0:F(b,1093)*100;
        a[Lap]=BitConverter.ToUInt16(b,18); a[LapTime]=BitConverter.ToUInt32(b,48)*.001;
        a[Status]=b[16]; a[Laps]=BitConverter.ToInt16(b,1046); a[TimingLap]=BitConverter.ToUInt16(b,40);
        a[Position]=b[20]; a[Health]=b[21]; a[Progress]=F(b,73)*100;
        a[Last]=BitConverter.ToUInt32(b,56)*.001; a[Best]=BitConverter.ToUInt32(b,60)*.001;
        if(a[Rpm]<0 || a[Rpm]>40000 || a[Drive]>2 || a[Speed]>1500 || a[Gear]>20) return null;
        for(int w=0;w<4;w++){
            int p=Tire+w*Stride;
            a[Fl+w]=100*F(b,p+8); a[Load+w]=F(b,p+20); a[Force+w]=F(b,p+28);
            a[Travel+w]=F(b,p+44)*1000; a[Wheel+w]=F(b,p)*30/Math.PI;
            a[Side+w]=F(b,p+24); a[Camber+w]=F(b,p+4)*180/Math.PI;
            a[Angle+w]=F(b,p+12)*180/Math.PI; a[Stroke+w]=100*F(b,p+48);
            a[Surface+w]=b[p+56];
            a[Inner+w]=F(b,p+32); a[Tread+w]=F(b,p+36);
            a[Velocity+w]=F(b,p+40)*1000;
        }
        for(int i=0;i<Count;i++) if(double.IsNaN(a[i])||Math.Abs(a[i])>1e9) return null;
        for(int i=Block;i<Velocity;i++) if(i==Block || i==Water || i>=Inner)
            a[i]=a[i]>0?a[i]-273.15:double.NaN;
        s.Calculate();
        return s;
    }
    internal void Calculate(){
        // Contact-patch longitudinal force, never inferred centre-diff torque.
        v[Rear]=double.NaN;
        double f=v[FrontN]=v[Force]+v[Force+1], r=v[RearN]=v[Force+2]+v[Force+3];
        if(v[Speed]<15 || v[Gear]<1 || v[Throttle]<65 || v[Brake]>2 || v[Handbrake]>2 ||
           Math.Abs(v[Steering])>10 || Math.Abs(v[Lat])>.20 || f*r<0 || Math.Abs(f+r)<1000) return;
        for(int i=0;i<4;i++) if(v[Load+i]<100 || Math.Abs(v[Fl+i])>15) return;
        v[Rear]=100*r/(f+r);
    }
    internal string Row(){
        var s=new StringBuilder(time.ToString("F3",Inv));
        foreach(double d in v){s.Append(',');if(!double.IsNaN(d))s.Append(d.ToString("0.###",Inv));}
        return s.ToString();
    }
    internal static List<Frame> Open(string path) {
        var result=new List<Frame>();
        using(var sr=new StreamReader(path)){
            var header=sr.ReadLine();
            if(header!=Header && header!=LegacyHeader)throw new InvalidDataException("Choose a Wrecklemetry CSV recording.");
            int fields=header==Header?Count:Velocity;
            string line; double last=-1;
            while((line=sr.ReadLine())!=null){
                string[] x=line.Split(',');
                if(x.Length!=fields+1 || result.Count>=300000) throw new InvalidDataException("Incomplete or oversized recording.");
                Frame f=new Frame();f.time=double.Parse(x[0],Inv);
                if(!(f.time>last && f.time<86400)) throw new InvalidDataException("Invalid time axis.");
                last=f.time;
                for(int i=0;i<fields;i++){
                    bool optional=i==Rear || i==Block || i==Water || (i>=Inner && i<Velocity);
                    double d=x[i+1].Length==0 && optional ? double.NaN : double.Parse(x[i+1],Inv);
                    if(!(Math.Abs(d)<1e10) && !(double.IsNaN(d) && optional)) throw new InvalidDataException("Invalid reading.");
                    f.v[i]=d;
                }
                if(fields==Velocity)f.v[TimingLap]=-1;
                f.Calculate(); result.Add(f);
            }
        }
        if(result.Count<2) throw new InvalidDataException("This run has no usable samples.");
        return result;
    }
}

sealed class Feed : IDisposable {
    internal readonly List<Frame> frames=new List<Frame>();
    internal readonly string folder;
    internal string error="",file="";
    internal bool logging=true;
    internal DateTime lastData=DateTime.MinValue;
    internal bool live { get { return (DateTime.UtcNow-lastData).TotalSeconds<2; } }
    Socket socket;
    StreamWriter output;
    int start,flush;
    byte[] packet=new byte[65536];
    internal Feed(string dest){ folder=dest; }
    internal int Port {get{return ((IPEndPoint)socket.LocalEndPoint).Port;}}
    internal void Connect(int port=Frame.Port){
        try{
            socket=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            socket.ExclusiveAddressUse=true;socket.ReceiveBufferSize=1048576;
            socket.Bind(new IPEndPoint(IPAddress.Loopback,port));
            socket.Blocking=false;error="";
        } catch(SocketException) {error="Port 23123 busy. Close the other receiver and restart.";if(socket!=null)socket.Close();socket=null;}
    }
    internal void StopLog(){
        if(output!=null){try{output.Dispose();}catch(IOException){error="Could not finish CSV.";}output=null;}
    }
    internal void Pump(){
        if(socket==null)return;
        try{
            for(int n=0;n<1024 && socket.Poll(0,SelectMode.SelectRead);n++){
                int len=socket.Receive(packet);
                if(len>=5 && BitConverter.ToUInt32(packet,0)==1869769584 && packet[4]==0 && len!=Frame.Bytes)
                    error="Unexpected Pino packet size "+len+". Check game version.";
                Frame f=Frame.Decode(packet,len); if(f!=null)Add(f);
            }
        }catch(SocketException ex){if(ex.SocketErrorCode!=SocketError.WouldBlock)error=ex.Message;}
        if(!live) StopLog();
    }
    internal void Add(Frame f){
        Frame prev=frames.Count==0?null:frames[frames.Count-1];
        if(prev!=null && live && prev.vehicle==f.vehicle && prev.track==f.track &&
           f.tick<=prev.tick && prev.tick-f.tick<500) return;
        if(prev==null || !live || prev.vehicle!=f.vehicle || prev.track!=f.track || prev.tick>=f.tick ||
           f.tick-prev.tick>3500 || frames.Count>=108000){
            StopLog(); frames.Clear(); start=f.tick;
        }
        f.time=(f.tick-start)/1000.0;frames.Add(f);lastData=DateTime.UtcNow;
        if(!logging)return;
        try{
            if(output==null){
                Directory.CreateDirectory(folder);
                file=Path.Combine(folder,"Run_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".csv");
                output=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false));
                output.WriteLine(Frame.Header);flush=0;
            }
            output.WriteLine(f.Row());
            if(++flush>=30){output.Flush();flush=0;}
        }catch(Exception ex){StopLog();logging=false;error="CSV stopped. "+ex.Message;}
    }
    public void Dispose(){StopLog();if(socket!=null)socket.Close();}
}
}
