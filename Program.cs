using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Net.Sockets;
using System.Net;
using System.Threading;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("Wrecklemetry")]
[assembly:System.Reflection.AssemblyProduct("Wrecklemetry")]
[assembly:System.Reflection.AssemblyVersion("0.1.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.1.0.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("0.1")]

namespace Wrecklemetry {
static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static void Put(byte[] b,int i,byte[] v){Buffer.BlockCopy(v,0,b,i,v.Length);}
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void SelfTest(string path,string run){
        var summary=new ChannelStats();
        summary.Add(double.NaN);
        Check(double.IsNaN(summary.Mean),"Missing samples");
        summary.Add(-3);summary.Add(1);summary.Add(4);
        Check(summary.min==-3 && summary.max==4 && Math.Abs(summary.Mean-2.0/3)<1e-9,"Channel summary");
        var sample=new byte[1218];
        Put(sample,0,BitConverter.GetBytes(1869769584)); sample[5]=32;
        Put(sample,180,System.Text.Encoding.UTF8.GetBytes("Test car"));
        sample[410]=2;sample[411]=3;sample[412]=6;
        Put(sample,435,BitConverter.GetBytes(3800));Put(sample,439,BitConverter.GetBytes(7300));
        Put(sample,490,BitConverter.GetBytes(.9f));Put(sample,552,BitConverter.GetBytes(20f));
        sample[16]=2; sample[18]=1; sample[40]=1; sample[1046]=5;
        for(int w=0;w<4;w++){
            Put(sample,600+72*w,BitConverter.GetBytes(2700f));
            Put(sample,608+72*w,BitConverter.GetBytes(w<2?500f:1500f));
            Put(sample,620+72*w,BitConverter.GetBytes(.125f));
        }
        Frame f=Frame.Decode(sample,1218);
        Check(f.vehicle=="Test car" && f.v[0]==72 && f.v[1]==3800 && f.v[2]==2,"Decode header");
        Check(f.v[Frame.Laps]==5 && f.v[Frame.TimingLap]==1 && f.v[Frame.Velocity+3]==125,"Lap and velocity decode");
        Check(f.v[Frame.Rear]==75 && double.IsNaN(f.v[Frame.Tread]),"Rear share / missing temperature");
        Check(Frame.Decode(sample,500)==null,"Bad length");
        sample[5]=33;Check(Frame.Decode(sample,1218)==null,"Paused");sample[5]=32;
        sample[4]=2;Check(Frame.Decode(sample,1218)==null,"Packet type");sample[4]=0;
        Put(sample,588,BitConverter.GetBytes(.4f));Put(sample,616,BitConverter.GetBytes(313.15f));
        f=Frame.Decode(sample,1218);
        Check(double.IsNaN(f.v[Frame.Rear]) && Math.Abs(f.v[Frame.Tread]-40)<.01,"Slip gate and valid heat");
        Put(sample,588,BitConverter.GetBytes(.04f));
        string file;
        using(var feed=new Feed(path)){
            feed.Connect(0);Check(feed.error=="",feed.error);
            using(var sender=new UdpClient()){
                sender.Connect(IPAddress.Loopback,feed.Port);
                for(int i=0;i<24;i++){
                    if(i==12){sample[18]=2;sample[16]=3;}
                    if(i==15){sample[40]=2;Put(sample,56,BitConverter.GetBytes(31030));}
                    Put(sample,624,BitConverter.GetBytes(i*.002f));
                    Put(sample,6,BitConverter.GetBytes(17*i));
                    sender.Send(sample,sample.Length);
                }
                Thread.Sleep(100);feed.Pump();
            }
            Check(feed.frames.Count==24 && feed.live,"Local UDP capture");
            file=feed.file;
        }
        var data=Frame.Open(file);
        Check(data.Count==24 && data[23].v[Frame.Rear]==75 && Math.Abs(data[23].time-.391)<.001,"CSV replay");
        var index=new LapIndex();index.Update(data.GetRange(0,15));
        Check(index.laps.Count==2 && index.laps[1].finish && index.laps[0].result==0,"Finish with delayed timing");
        index.Update(data);
        Check(Math.Abs(index.laps[0].result-31.03)<.001,"Late lap time");
        var stats=new DamperStats(data,0,12,1000,100);
        Check(stats.direct && Math.Abs(stats.bands[0,4]-100)<.001,"Native bump velocity");
        using(var ui=new Dashboard(true,path)){
            ui.TestMenus();
            ui.Preview(path,run);
        }
    }
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware();
        if(args.Length>=2 && args[0]=="--self-test")
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length>=2 && args[0]=="--self-test"){
            try{SelfTest(args[1],args.Length>2?args[2]:null);File.WriteAllText(Path.Combine(args[1],"check.txt"),"PASS");return 0;}
            catch(Exception e){File.WriteAllText(Path.Combine(args[1],"check.txt"),e.ToString());return 1;}
        }
        string logs=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Recordings");
        using(var ui=new Dashboard(false,logs)){
            if(args.Length==1)try{ui.LoadRun(args[0]);}catch(Exception ex){MessageBox.Show(ex.Message,"Could not load run");}
            Application.Run(ui);
        }
        return 0;
    }
}
}
