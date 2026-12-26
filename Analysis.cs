using System;
using System.Collections.Generic;

namespace Wrecklemetry {
// Start is inclusive. Stop is the first frame of the next lap, or the finish.
sealed class LapRange {
    internal int start,stop,number;
    internal double result;
    internal bool finish,partial;
}
sealed class LapIndex {
    internal readonly List<LapRange> laps=new List<LapRange>();
    Frame first;
    int processed;
    internal void Update(List<Frame> data){
        if(data.Count==0 || first!=data[0] || processed>data.Count){
            first=data.Count>0?data[0]:null;processed=0;laps.Clear();
        }
        for(;processed<data.Count;processed++){
            int i=processed;
            var v=data[i].v;
            int n=(int)v[Frame.Lap];
            if(n<=0)continue;
            var last=laps.Count==0?null:laps[laps.Count-1];
            if(last==null || n!=last.number){
                if(last!=null)last.stop=i;
                // Old CSV files did not store race status. Require a frozen
                // clock and no progress after a counter increment at the line.
                bool finish=v[Frame.Status]==3 || (v[Frame.Laps]>0 && n>v[Frame.Laps]);
                if(v[Frame.TimingLap]<0 && last!=null && v[Frame.Last]>0 &&
                   v[Frame.LapTime]<.1 && v[Frame.Progress]==0 && data[data.Count-1].time-data[i].time>.5){
                    var tail=data[data.Count-1].v;
                    finish=tail[Frame.Lap]==n && tail[Frame.Progress]==0 && tail[Frame.LapTime]==v[Frame.LapTime];
                }
                // Standing starts can spend seconds on lap 0 travelling to
                // the line. The first timed lap includes that launch.
                int start=i;
                if(last==null && n==1 && i>0 && v[Frame.LapTime]>0){
                    double green=data[i].time-v[Frame.LapTime];
                    while(start>0 && data[start-1].time>=green-.0005)start--;
                }
                last=new LapRange{start=start,number=n,finish=finish,
                    partial=start==0 && v[Frame.LapTime]>data[i].time-data[0].time+.1};
                laps.Add(last);
            }
            last.stop=i+1;
            if(laps.Count<2)continue;
            var prev=laps[laps.Count-2];
            if(prev.number+1==n && (v[Frame.TimingLap]==n || v[Frame.TimingLap]<0) && v[Frame.Last]>0)
                prev.result=v[Frame.Last];
        }
    }
}

struct ChannelStats {
    internal double min,max;
    double sum,weight;
    internal double Mean {get{return weight>0?sum/weight:double.NaN;}}
    internal void Add(double value,double dt=1){
        if(double.IsNaN(value)||double.IsInfinity(value)||dt<=0)return;
        if(weight==0){min=max=value;}
        else{min=Math.Min(min,value);max=Math.Max(max,value);}
        sum+=value*dt;weight+=dt;
    }
}
sealed class DamperStats {
    internal readonly ChannelStats[] velocity=new ChannelStats[4];
    internal readonly double[,] bins;
    internal readonly double[,] bands=new double[4,5]; // high rebound, low rebound, static, low bump, high bump
    internal readonly double[] outside=new double[4];
    internal readonly int count,range,split;
    internal readonly double width;
    internal double duration,peak;
    internal bool direct;
    internal DamperStats(List<Frame> data,int start,int stop,int limit,int crossover){
        range=limit;split=crossover;
        width=Math.Min(range/40.0,split);
        count=(int)Math.Round(2*range/width);
        bins=new double[4,count];
        // Calibrate the sign of the native channel against increasing compression.
        // On older CSVs or unclear signals use displacement over elapsed time.
        double dot=0,raw2=0,calc2=0;
        for(int i=start+1;i<stop;i++){
            var a=data[i-1];var b=data[i];double dt=b.time-a.time;
            if(dt<=0 || dt>.1)continue;
            for(int w=0;w<4;w++){
                double raw=b.v[Frame.Velocity+w],calc=(b.v[Frame.Travel+w]-a.v[Frame.Travel+w])/dt;
                dot+=raw*calc;raw2+=raw*raw;calc2+=calc*calc;
            }
        }
        direct=Math.Abs(dot)>.1*Math.Sqrt(raw2*calc2);
        for(int i=start+1;i<stop;i++){
            var a=data[i-1];var b=data[i];double dt=b.time-a.time;
            if(dt<=0 || dt>.1)continue;
            duration+=dt;
            for(int w=0;w<4;w++){
                double speed=direct?Math.Sign(dot)*b.v[Frame.Velocity+w]:(b.v[Frame.Travel+w]-a.v[Frame.Travel+w])/dt;
                velocity[w].Add(speed,dt);
                int band=speed<=-split?0:speed<0?1:speed==0?2:speed<split?3:4;
                bands[w,band]+=dt;
                if(Math.Abs(speed)>range){outside[w]+=dt;continue;}
                // Keep stationary time distinct from either direction.
                if(speed==0)continue;
                int slot=Math.Min(count/2-1,(int)(Math.Abs(speed)/width));
                int k=speed<0?count/2-1-slot:count/2+slot;
                bins[w,k]+=dt;
                peak=Math.Max(peak,bins[w,k]);
            }
        }
        if(duration==0)return;
        double factor=100/duration;
        peak*=factor;
        for(int w=0;w<4;w++){
            outside[w]*=factor;
            for(int k=0;k<count;k++)bins[w,k]*=factor;
            for(int k=0;k<5;k++)bands[w,k]*=factor;
        }
    }
}
}
