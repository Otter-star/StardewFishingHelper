using System;

namespace Pond
{
    // Damped velocity Kalman filter. Only the fish position is measured.
    // Process noise is integrated white acceleration with variable frame time.
    public sealed class FishKalman
    {
        double position,velocity,p00,p01,p11,activity;
        const double variance=2.25;
        public void Start(double y)
        {
            position=y; velocity=activity=p01=0;
            p00=variance; p11=40000;
        }
        public double Update(double y,double dt)
        {
            // F = [[1,dt*f],[0,f]]. Do not assume a dart persists forever.
            double f=Math.Exp(-dt);
            velocity*=f; p01*=f; p11*=f*f;
            double predicted=position+velocity*dt;
            double innovation=y-predicted;
            // Adapt to successive prediction errors, while bounding the
            // influence of a single implausible displacement.
            double limit=10+550*dt;
            innovation=Math.Max(-limit,Math.Min(limit,innovation));
            double q=60000+2000000*activity;
            double a=p00+2*dt*p01+dt*dt*(p11+dt*q/3);
            double b=p01+dt*(p11+dt*q/2);
            double c=p11+dt*q;
            double s=a+variance;
            double surprise=Math.Min(1,Math.Max(0,(innovation*innovation/s-1)/4));
            activity+=(surprise-activity)*(1-Math.Exp(-dt/0.09));
            position=predicted+a/s*innovation;
            velocity=Math.Max(-520,Math.Min(520,velocity+b/s*innovation));
            p00=variance*a/s; p01=variance*b/s; p11=Math.Max(0,c-b*b/s);
            return velocity;
        }
    }

    // Units are unscaled screen pixels and seconds, with Y increasing downward.
    public sealed class Guide
    {
        double time=-1, center, fish, speed, drift, safetyDrift;
        const double delay=0.080;
        readonly double[] commandTimes=new double[32];
        readonly double[] accelerations=new double[32];
        int cursor;
        bool up;
        readonly double[] heights=new double[7];
        int heightCount;
        double normalHeight;
        public Reading Filtered { get; private set; }
        public bool AllowChest { get; set; }
        public bool UseKalman { get; set; }
        readonly FishKalman estimator=new FishKalman();
        public bool SeekChest { get; set; }
        public bool Seeking { get; private set; }
        public string ReturnReason { get; private set; }
        public double ChestSeconds { get { return contact; } }
        public double ChestBias { get; private set; }
        double quietSince, chestY, calmSeconds;
        public string ChestDecision { get; private set; }
        double started, safeSeconds, seekStart, contact, chestLast, lastGoodBar, awaySeconds, awayLimit;
        double fishLevel, lastGauge, boxLevel, lastFill;
        int gaugeFrames, fillFrames;
        bool measuredTrip;
        bool attempted;
        int chestFrames;
        bool fastFish, hardDart;
        bool dartMiss;
        double lastMove,lastDt;
        public bool RecoveredRun { get; private set; }
        readonly bool fastBrake, catchUp;
        public Guide() : this(true) {}
        public Guide(bool fastBrake,bool catchUp=true) { this.fastBrake=fastBrake; this.catchUp=catchUp; }
        public void Reset()
        {
            time=-1; speed=drift=safetyDrift=0; up=false; cursor=0;
            normalHeight=0; heightCount=0;
            quietSince=chestY=ChestBias=calmSeconds=0; chestFrames=0;
            ChestDecision=null;
            fastFish=hardDart=RecoveredRun=false;
            dartMiss=false; lastMove=lastDt=0;
            started=safeSeconds=seekStart=contact=chestLast=0;
            lastGoodBar=awaySeconds=awayLimit=0; ReturnReason=null;
            fishLevel=boxLevel=gaugeFrames=fillFrames=0;
            lastGauge=lastFill=-1; measuredTrip=false;
            attempted=Seeking=false;
        }

        // Require consistent readings before granting extra time. A single
        // low reading can still trigger a protective return.
        void ObserveProgress(Reading r,double now,bool validBox)
        {
            if(r.FishProgress.HasValue)
            {
                double value=r.FishProgress.Value;
                gaugeFrames=now-lastGauge<0.12 && Math.Abs(value-fishLevel)<0.05?gaugeFrames+1:1;
                fishLevel=value; lastGauge=now;
            }
            if(validBox && r.ChestProgress.HasValue)
            {
                double value=r.ChestProgress.Value;
                fillFrames=now-lastFill<0.12 && Math.Abs(value-boxLevel)<0.16?fillFrames+1:1;
                boxLevel=value; lastFill=now;
            }
        }

        // One excursion on a calm track. Use the old timing policy only
        // when the right-hand gauge has never been available in this fight.
        double SharedTarget(Reading r,double target,double velocity,double now,double dt,bool suspect,bool sudden)
        {
            if(cursor==0) { started=now; dt=0; }
            double half=r.Height/2;
            bool inside=Math.Abs(r.Center-r.Fish-6)<=half-14 ||
                (r.Center>=564-half && r.Fish>=572-r.Height);
            safeSeconds=Math.Max(0,safeSeconds+Math.Min(0.065,dt)*(inside && !suspect?1:-2));
            // Preserve the established speed guard even if KF damps a dart.
            double motion=Math.Max(Math.Abs(safetyDrift),Math.Abs(drift));
            if(motion>175)
            {
                fastFish=true;
                if(now-started>1.25 || motion>260) hardDart=true;
            }
            if(quietSince==0 || dt>0.09 || suspect || sudden || motion>75 || Math.Abs(velocity)>145 ||
                Math.Abs(r.Center-r.Fish-6)>r.Height/2-20) quietSince=now;
            // For active mode only, a small speed fluctuation costs some
            // quiet time. A dart, unreliable observation or miss costs it all.
            if(dt>0.09 || suspect || sudden || !inside || motion>120 || Math.Abs(velocity)>200)
                calmSeconds=0;
            else if(motion>85 || Math.Abs(velocity)>145)
                calmSeconds=Math.Max(0,calmSeconds-dt*1.5);
            else calmSeconds=Math.Min(1,calmSeconds+dt);
            bool jumped=Seeking && r.Chest>0 && Math.Abs(chestY-r.Chest)>14;
            if(r.Chest>0 && !jumped)
            {
                chestFrames=Math.Abs(chestY-r.Chest)<(SeekChest?9:5)?chestFrames+1:1;
                chestY=chestFrames==1?r.Chest:0.8*chestY+0.2*r.Chest;
                chestLast=now;
            }
            else chestFrames=0;
            // Leave earlier for nearby chests. Farther trips need a larger
            // reserve for braking and getting back to the fish.
            double distance=Math.Abs(target-chestY);
            double reserve=3.05+Math.Min(1.25,Math.Max(0,distance-90)*0.004);
            ObserveProgress(r,now,r.Chest>0 && !jumped);
            bool gauge=gaugeFrames>=3 && now-lastGauge<0.09;
            bool filling=fillFrames>=2 && now-lastFill<0.12;
            double required=0.55+Math.Min(0.14,Math.Max(0,distance-90)*0.00045);
            bool ready=lastGauge<0 ? now-started<6.10 && safeSeconds>=reserve :
                gauge && safeSeconds>=1.35 && fishLevel>=required && fishLevel<0.96;
            bool difficult=normalHeight<140 || distance>300;
            double calmNeeded=(hardDart?0.60:0.40)+(difficult?0.20:0);
            double floor=difficult?0.65:hardDart?0.61:0.58;
            bool fresh=gauge && r.FishProgress.HasValue;
            bool settled=fastFish && calmSeconds>=calmNeeded && fresh &&
                fishLevel>=floor && fishLevel<0.94;
            if(SeekChest && AllowChest && !attempted && r.Chest>0)
            {
                double fishAim=Math.Max(half,Math.Min(568-half,r.Fish+6));
                if(normalHeight<90 || suspect || !inside || Math.Abs(r.Center-fishAim)>=half-22)
                    ChestDecision="bar";
                else if(chestFrames<(fresh?4:5)) ChestDecision="icon";
                else if(motion>=100 || Math.Abs(velocity)>=150) ChestDecision="speed";
                else
                {
                    // If there is room for both, move only as far as needed
                    // to cover the chest. This does not consume the one trip.
                    double reach=half-22;
                    double joint=Math.Max(half,Math.Min(568-half,
                        Math.Max(chestY-reach,Math.Min(chestY+reach,target))));
                    if(fresh && fishLevel>=0.48 && fishLevel<0.99 && calmSeconds>=0.20 &&
                        Math.Abs(joint-chestY)<=half-14 && Math.Abs(joint-r.Fish-6)<=reach &&
                        Math.Abs(joint-r.Fish-6-0.25*drift)<=reach)
                    {
                        ChestDecision=Math.Abs(joint-target)>1?"share":"covered";
                        return joint;
                    }
                    if(distance<=half-16) ChestDecision="near";
                    else if(lastGauge>=0 && !fresh) ChestDecision="gauge";
                    else if(!ready || fastFish && (!fresh || fishLevel<floor || fishLevel>=0.94))
                        ChestDecision="reserve";
                    else if(fastFish && !settled) ChestDecision="calm";
                    else
                    {
                        RecoveredRun=settled;
                        fastFish=false;
                        attempted=Seeking=true; seekStart=lastGoodBar=now;
                        measuredTrip=gauge;
                        awayLimit=gauge?3.05:Math.Min(3.05,1.2+0.43*safeSeconds);
                    }
                }
            }
            if(Seeking)
            {
                // The chest masks one end of the bar as the two first touch.
                // Trust CheckBar's corrected edge only near the confirmed icon.
                half=normalHeight/2;
                double offset=Math.Abs(r.Center-chestY);
                bool visible=r.Chest>0 && !jumped;
                if(!suspect || (visible && offset<=half+40)) lastGoodBar=now;
                if(!inside) awaySeconds+=dt;
                if(visible && offset<half-10) contact+=Math.Min(0.05,dt);
                else if(visible) contact=Math.Max(0,contact-dt);
                if(gauge) measuredTrip=true;
                bool finish=gauge && fishLevel>=0.50 && filling && boxLevel>=0.65;
                double extra=finish?0.45:0;
                if(!SeekChest || !AllowChest) ReturnReason="disabled";
                else if(fastFish || motion>(RecoveredRun && hardDart?120:145)) ReturnReason="dart";
                else if(lastGauge>=0 && fishLevel<=(RecoveredRun && hardDart?0.47:0.40)) ReturnReason="low-fish";
                else if(measuredTrip && now-lastGauge>=0.09) ReturnReason="gauge-lost";
                else if(now-lastGoodBar>0.10) ReturnReason="bar";
                else if(boxLevel>=0.85 && fillFrames>=2 && now-lastFill>0.09) ReturnReason="fill-ended";
                else if(now-chestLast>0.16) ReturnReason="gone";
                else if(awaySeconds>=awayLimit+extra || now-seekStart>=3.40+extra) ReturnReason="budget";
                else if(contact>=1.65 && !(gauge && fishLevel>=0.50 && filling)) ReturnReason="covered";
                else return Math.Max(half,Math.Min(568-half,chestY));
                Seeking=false;
            }
            if(attempted) return target;
            if(!AllowChest || fastFish || normalHeight==0 || chestFrames<4 || now-quietSince<0.65) return target;
            half=normalHeight/2;
            double radius=half-24;
            double lo=Math.Max(half,chestY-radius), hi=Math.Min(568-half,chestY+radius);
            if(lo>hi) return target;
            double shared=Math.Max(lo,Math.Min(hi,target));
            double guard=radius-0.12*motion;
            if(Math.Abs(shared-target)>24 || Math.Abs(shared-r.Fish-6)>guard ||
                Math.Abs(shared-r.Fish-6-drift*0.25)>guard) return target;
            return shared;
        }

        // The bar has a fixed height during one fight. An extra patch of
        // green near one edge can extend Vision.Read's bounding interval.
        Reading CheckBar(Reading r,double expected)
        {
            if(normalHeight==0)
            {
                heights[heightCount++]=r.Height;
                if(heightCount<heights.Length) return r;
                Array.Sort(heights);
                heightCount=0;
                if(heights[5]-heights[1]>10) return r;
                normalHeight=heights[3];
            }
            double excess=r.Height-normalHeight;
            if(Math.Abs(excess)<=14) return r;
            // Keep the edge that agrees with motion already in flight.
            // If neither edge fits, limit the effect of the suspect frame.
            double a=r.Center-excess/2, b=r.Center+excess/2;
            double candidate=Math.Abs(a-expected)<Math.Abs(b-expected)?a:b;
            double bounded=expected+Math.Max(-10,Math.Min(10,candidate-expected));
            r.Center=Math.Max(normalHeight/2,Math.Min(568-normalHeight/2,bounded));
            r.Height=normalHeight;
            return r;
        }

        // Integrate only commands already issued but not yet visible in the
        // captured frame. The first command has no motion history.
        void Predict(ref double pos,ref double velocity,double start,double end)
        {
            double until=end;
            for(int i=cursor-1;i>=Math.Max(0,cursor-32) && until>start;i--)
            {
                int index=i%32;
                double from=Math.Max(start,commandTimes[index]);
                if(from>=until) continue;
                double a=accelerations[index], dt=until-from;
                pos+=a*dt*(end-0.5*(from+until));
                velocity+=a*dt;
                until=from;
            }
        }

        // After a fast fish has escaped the bar, leave some room for its
        // return sprint. Fade the offset to zero at both physical stops.
        double TurnTarget(Reading r,double target,double move,double dt)
        {
            double half=r.Height/2;
            double offset=r.Fish+6-284;
            double room=284-half-Math.Abs(offset);
            double reserve=18*Math.Max(0,Math.Min(1,room/40))*
                Math.Max(0,Math.Min(1,(Math.Abs(offset)-75)/65));
            // Two consecutive moves can reveal a turn before KF catches up.
            // The short correction affects aiming only, never chest safety.
            if(lastDt>0 && lastDt<0.05 && dt<0.05 && move*lastMove>0 &&
                Math.Abs(move+lastMove)>=5 && Math.Abs(move+lastMove)<45)
            {
                double burst=(move+lastMove)/(dt+lastDt);
                if((burst-drift)*burst>0)
                {
                    double extra=Math.Max(-24,Math.Min(24,0.08*(burst-drift)));
                    target=Math.Max(half,Math.Min(568-half,r.Fish+6+0.20*drift+extra));
                }
            }
            return Math.Max(half,Math.Min(568-half,target-Math.Sign(offset)*reserve));
        }

        public bool Step(Reading r, double now)
        {
            ChestDecision=null;
            bool sudden=false;
            double dt=now-time;
            double rawHeight=r.Height;
            ChestBias=0;
            if(time<0 || dt>0.16)
            {
                Reset(); center=r.Center;
                if(UseKalman) estimator.Start(r.Fish);
                r=CheckBar(r,center);
            }
            else
            {
                if(dt<=0.005) { Filtered=r; return up; }
                center+=speed*dt;
                Predict(ref center,ref speed,time-delay,now-delay);
                r=CheckBar(r,center);
                double residual=r.Center-center;
                center+=0.65*residual;
                speed+=0.19*residual/Math.Max(0.020,dt);
                if(Math.Abs(residual)>18) { center=r.Center; speed=0; }
                double weight=1-Math.Exp(-dt/0.050);
                sudden=SeekChest && Math.Abs(r.Fish-fish)>Math.Max(16,320*dt);
                if(sudden) fastFish=hardDart=true;
                double observed=Math.Max(-520,Math.Min(520,(r.Fish-fish)/dt));
                safetyDrift+=weight*(observed-safetyDrift);
                drift=UseKalman?estimator.Update(r.Fish,dt):safetyDrift;
            }
            Filtered=r;
            double move=r.Fish-fish;
            fish=r.Fish; time=now;
            double half=r.Height/2;
            if(r.Center>=567-half && speed>0 || r.Center<=half+1 && speed<0) speed=0;
            double projected=center+delay*speed, velocity=speed;
            Predict(ref projected,ref velocity,now-delay,now);
            double target=Math.Max(half,Math.Min(568-half,fish+6+0.20*drift));
            double shared=SharedTarget(r,target,velocity,now,dt,rawHeight!=r.Height,sudden);
            ChestBias=shared-target;
            target=shared;
            if(UseKalman && r.Height>=160 && !Seeking && ChestBias==0 && r.Chest<=0 &&
                rawHeight==r.Height && cursor>0 && dt<0.05)
            {
                if(Math.Abs(drift)>320 && Math.Abs(safetyDrift)>250 &&
                    Math.Abs(r.Center-fish-6)>half-14 && !(r.Center>=564-half && fish>=572-r.Height))
                    dartMiss=true;
                if(dartMiss) target=TurnTarget(r,target,move,dt);
            }
            lastMove=move; lastDt=cursor>0 && rawHeight==r.Height?dt:0;
            double lead=fastBrake?0.08*Math.Min(1,Math.Max(0,(Math.Abs(velocity)-320)/150)):0;
            // On a long bar, delay braking slightly only during a wide chase.
            double chase=catchUp && UseKalman && !Seeking && ChestBias==0 && r.Height>=180
                ?0.03*Math.Max(0,Math.Min(1,(Math.Abs(fish+6-center)-half*0.85)/40)):0;
            projected+=velocity*(lead+0.21-chase+Math.Min(0.13,Math.Abs(velocity-drift)/2300));
            double error=projected-target;
            if(r.Center>565-half && target>=567-half) up=false;
            else if(r.Center<half+3 && target<=half+1) up=true;
            else if(Math.Abs(error)>2) up=error>0;
            commandTimes[cursor%32]=now;
            double acceleration=Math.Abs(center-fish-6)>half-14?895:550;
            if((!up && center>=567-half && Math.Abs(speed)<12) ||
               (up && center<=half+1 && Math.Abs(speed)<12)) acceleration=0;
            accelerations[cursor++%32]=up?-acceleration:acceleration;
            return up;
        }
    }
}
