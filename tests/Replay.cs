using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

namespace Pond
{
    // Use the logged fish and timing samples as exogenous inputs. The bar
    // moves in a simplified simulation, so this is not a real perfect rate.
    public static class Replay
    {
        public class Result
        {
            public string Mode;
            public int DelayMs,Frames,Switches,Outside;
            public double TotalMs,WorstMs;
        }
        public static bool SummaryOnly;
        public static readonly List<Result> Results=new List<Result>();
        struct Sample { public double T, Fish, Center, Height, Chest; public int Flags; }
        static double Num(string value) { return double.Parse(value,CultureInfo.InvariantCulture); }
        public static void Run(string path)
        {
            var batch=new List<Sample>();
            int count=0;
            double chest=0, chestTime=-1;
            int flags=0;
            foreach(string line in File.ReadLines(path))
            {
                string[] p=line.Split(',');
                if(p.Length==6 && p[1]=="track") flags=int.Parse(p[5],CultureInfo.InvariantCulture);
                if(p.Length==6 && p[1]=="chest") { chest=Num(p[2]); chestTime=Num(p[0]); }
                if(p.Length!=6 || p[1]!="frame") continue;
                var s=new Sample{ T=Num(p[0]),Fish=Num(p[2]),Center=Num(p[3]),Height=Num(p[4]),Flags=flags };
                if(s.T-chestTime<0.04) s.Chest=chest;
                chest=0;
                if(batch.Count>0 && s.T-batch[batch.Count-1].T>0.5)
                {
                    if(batch.Count>15) Compare(batch,++count);
                    batch.Clear();
                }
                batch.Add(s);
            }
            if(batch.Count>15) Compare(batch,++count);
            if(count==0) throw new Exception("No fights found");
        }
        static void Compare(List<Sample> samples,int number)
        {
            // Replay measured positions separately from the dynamics model.
            // The actual on-screen centre is unknown when the reading is bad.
            var observer=new Guide();
            double maxStep=0, maxClean=0, previous=samples[0].Center, clean=previous;
            int fixes=0;
            foreach(var s in samples)
            {
                observer.Step(new Reading{Center=s.Center,Fish=s.Fish,Height=s.Height},s.T);
                Reading result=observer.Filtered;
                if(result.Height!=s.Height) fixes++;
                maxStep=Math.Max(maxStep,Math.Abs(s.Center-previous));
                maxClean=Math.Max(maxClean,Math.Abs(result.Center-clean));
                previous=s.Center; clean=result.Center;
            }
            if(!SummaryOnly) Console.WriteLine("Fight {0}: {1} observations, bar fixes {2}, largest step {3:F1} -> {4:F1}px",number,samples.Count,fixes,maxStep,maxClean);
            bool hasChest=samples.Exists(s=>s.Chest>0);
            string[] names={"baseline","fast-brake","active","kalman","kf-v10"};
            for(int mode=0;mode<names.Length;mode++)
            foreach(double delay in new double[]{0.050,0.083,0.117})
            {
                if(mode==2 && !hasChest || SummaryOnly && (mode==0 || mode==2)) continue;
                var guide=new Guide(mode>0,mode!=4){AllowChest=mode==2,SeekChest=mode==2,UseKalman=mode>=3};
                if(mode==2)
                {
                    guide.UseKalman=(samples[0].Flags&1)!=0;
                }
                var actions=new Queue<KeyValuePair<double,bool>>();
                double t=samples[0].T, speed=0, height=samples[0].Height, half=height/2;
                double center=samples[0].Center,fish=samples[0].Fish, sum=0;
                int outside=0,switches=0;
                bool lastKey=false;
                double missed=0,run=0,longest=0;
                bool up=false;
                double begin=-1,back=-1,contact=0,prev=t,coveredAtReturn=0;
                foreach(var sample in samples)
                {
                    while(t+1/120.0<sample.T)
                    {
                        while(actions.Count>0 && actions.Peek().Key<=t) up=actions.Dequeue().Value;
                        bool ok=Math.Abs(center-fish-6)<=half-14 || (center>=564-half && fish>=572-height);
                        if(up && (center<=half || center>=568-half)) speed=0;
                        speed+=(up?-1:1)*(ok?0.15:0.25);
                        center+=speed;
                        if(center<half || center>568-half)
                        {
                            center=Math.Max(half,Math.Min(568-half,center));
                            speed*=-2.0/3;
                        }
                        t+=1/60.0;
                    }
                    fish=sample.Fish;
                    var r=new Reading{ Center=Math.Round(center), Fish=fish, Height=height, Chest=sample.Chest };
                    bool next=guide.Step(r,sample.T);
                    if(next!=lastKey) switches++;
                    lastKey=next;
                    if(guide.Seeking && begin<0) begin=sample.T;
                    if(begin>=0 && sample.Chest>0 && Math.Abs(center-sample.Chest)<half-14) contact+=sample.T-prev;
                    if(begin>=0 && !guide.Seeking && back<0)
                    { back=sample.T; coveredAtReturn=guide.ChestSeconds; }
                    actions.Enqueue(new KeyValuePair<double,bool>(sample.T+delay,next));
                    double err=Math.Abs(center-fish-6);
                    sum+=err;
                    if(err>half-14 && !(center>=564-half && fish>=572-height))
                    {
                        outside++;
                        missed+=sample.T-prev; run+=sample.T-prev; longest=Math.Max(longest,run);
                    }
                    else run=0;
                    prev=sample.T;
                }
                if(SummaryOnly)
                    Results.Add(new Result{Mode=names[mode],DelayMs=(int)Math.Round(delay*1000),Frames=samples.Count,
                        Outside=outside,TotalMs=missed*1000,WorstMs=longest*1000,Switches=switches});
                else if(mode==2)
                    Console.WriteLine("Active {0:F0}ms seek={1:F2} return-command={2:F2} chest overlap={3:F2}s credited={4:F2}s reason={5}",delay*1000,begin,back,contact,coveredAtReturn,guide.ReturnReason);
                else Console.WriteLine("{4}  {0:F0}ms   mean distance {1:F1}px   outside {2}/{3}   total {5:F0}ms longest {6:F0}ms switches {7}",delay*1000,sum/samples.Count,outside,samples.Count,names[mode],missed*1000,longest*1000,switches);
            }
        }
    }
}
