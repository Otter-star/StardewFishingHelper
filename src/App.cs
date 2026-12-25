using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion(Pond.BuildInfo.Version)]
[assembly: System.Reflection.AssemblyFileVersion(Pond.BuildInfo.Version+".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(Pond.BuildInfo.Version)]

namespace Pond
{
    static class BuildInfo
    {
        public const string Version="0.20.0";
    }

    sealed class App : Form
    {
        readonly Capture capture=new Capture();
        readonly Hint hint=new Hint();
        readonly Hint badge=new Hint();
        readonly Guide guide=new Guide();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        readonly Label status=new Label();
        readonly Button change=new Button();
        readonly Label last=new Label();
        Track cast, track;
        Rectangle client;
        bool windowCapture, firstImage, noImage;
        double emptySince;
        int emptyReads;
        IntPtr window;
        bool paused, f8, looking, hooked;
        double expires, nextScan, lastSeen, lastHint;
        int biteFrames, trackFrames, castFrames, landedFrames;
        double lastCandidate, nextLocate;
        int previousX,previousY;
        bool previousUp;
#if AUTOMATIC
        readonly Automatic keys=new Automatic();
        readonly CheckBox repeat=new CheckBox();
        readonly NumericUpDown count=new NumericUpDown();
        readonly NumericUpDown energyLimit=new NumericUpDown();
        int energySamples,lastEnergy;
        double lastEnergyTime;
        string energyNotice;
        readonly ComboBox treasure=new ComboBox();
        readonly CheckBox kalman=new CheckBox();
        readonly Label saved=new Label();
        static readonly string settingsPath=System.IO.Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,"Pond.settings");
        void LogSettings()
        {
            Record("settings",treasure.SelectedIndex,(int)count.Value,repeat.Checked?1:0,kalman.Checked?1:0);
            Record("energy-limit",(int)energyLimit.Value);
        }
        void RestoreSettings(Func<string> read)
        {
            try
            {
                string[] fields=read().Trim().Split(',');
                bool continuous,kf;
                int total,mode,limit=20;
                bool legacy=fields.Length==5 && fields[0]=="v1";
                bool current=fields.Length==6 && fields[0]=="v2" &&
                    int.TryParse(fields[5],out limit) && limit>=0 && limit<=100;
                if((!legacy && !current) ||
                    !bool.TryParse(fields[1],out continuous) ||
                    !int.TryParse(fields[2],out total) || total<count.Minimum || total>count.Maximum ||
                    !int.TryParse(fields[3],out mode) || mode<0 || mode>=treasure.Items.Count ||
                    !bool.TryParse(fields[4],out kf))
                { saved.Text="设置无效，使用默认值"; return; }
                count.Value=total; repeat.Checked=continuous;
                treasure.SelectedIndex=mode; kalman.Checked=kf;
                energyLimit.Value=limit;
                saved.Text="已恢复上次设置";
            }
            catch(System.IO.FileNotFoundException) { saved.Text="更改后自动保存"; }
            catch(System.IO.IOException) { saved.Text="读取失败，使用默认值"; }
            catch(UnauthorizedAccessException) { saved.Text="读取失败，使用默认值"; }
        }
        void SaveSettings(Action<string> write)
        {
            LogSettings();
            try
            {
                write(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "v2,{0},{1},{2},{3},{4}",repeat.Checked,(int)count.Value,treasure.SelectedIndex,
                    kalman.Checked,(int)energyLimit.Value));
                saved.Text="设置已保存";
            }
            catch(System.IO.IOException) { saved.Text="保存失败，仅本次有效"; }
            catch(UnauthorizedAccessException) { saved.Text="保存失败，仅本次有效"; }
        }
        double outSince;
        bool lossCandidate;
        int waterFrames;
        int BatchSize { get { return repeat.Checked?(int)count.Value:1; } }
        bool seekUsed;
        int chestOverlap, drainedFrames;
        double peakChest, lowChestY;
        void ResetTreasure()
        {
            chestOverlap=drainedFrames=0;
            peakChest=lowChestY=0;
            seekUsed=false;
        }
        void ObserveTreasure(Reading r)
        {
            if(r.Chest<=0) { lowChestY=drainedFrames=0; return; }
            double distance=Math.Abs(guide.Filtered.Center-r.Chest);
            double half=guide.Filtered.Height/2;
            if(distance<half-10) chestOverlap++;
            double fill=r.ChestProgress??-1;
            peakChest=Math.Max(peakChest,fill);
            // Do not infer an empty chest from a missing orange strip. First
            // require a measured decline, then verify the same chest remains
            // visible well outside the bar for several observations.
            if(distance<=half+10 || fill>0.20 || peakChest>=0.85 ||
                (lowChestY>0 && Math.Abs(lowChestY-r.Chest)>12))
                lowChestY=drainedFrames=0;
            else if(fill>=0 && peakChest-fill>=0.15) lowChestY=r.Chest;
            if(lowChestY>0 && ++drainedFrames>=6 && chestOverlap>0)
            {
                Record("chest-drained",peakChest*100,r.Chest,distance,chestOverlap);
                chestOverlap=drainedFrames=0;
                peakChest=lowChestY=0;
            }
        }
        readonly Button startCast=new Button();
        double requestedUntil;
        bool initial;
        double nextReport;
        int[] prevSample;
#if PONDTEST
        readonly SessionLog log=new SessionLog(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"logs"));
        readonly Button findLog=new Button();
        string lastChestDecision;
        bool f9;
        int markers;
        void MarkProblem()
        {
            Record("marker",++markers,remaining,trackFrames,treasure.SelectedIndex);
            if(findLog.Enabled) findLog.Text="已标记 "+markers+" 次 · 定位日志";
        }
        void LocateLog()
        {
            try
            {
                if(System.IO.File.Exists(log.FileName))
                {
                    Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        "explorer.exe"),"/select,\""+log.FileName+"\"");
                    return;
                }
            }
            catch(System.ComponentModel.Win32Exception) {}
            last.Text="请查看程序旁的 logs 文件夹。";
        }
#endif
        void Record(string kind,double x=0,double y=0,double size=0,int press=0)
        {
#if PONDTEST
            if(!log.Write(clock.Elapsed.TotalSeconds,kind,x,y,size,press) && findLog.Enabled)
            {
                findLog.Enabled=false;
                findLog.Text="日志不可写";
            }
#endif
        }
        double pulseUntil, recastAt, chargeStart;
        int remaining;
        int[] scene;
        bool charging, pending, verifyBite, manualHeld;
        int stableFrames, manualMiss;
        double lastStable, lastPeak;
        Track meter;
        double firstPower, firstPowerTime, peakPower, releaseAt, lastMeterTime;
        const string Title="溪边 · 自动钓鱼 V"+BuildInfo.Version+" 测试版";
        void ClearLoss()
        {
            lossCandidate=false; outSince=0; waterFrames=0;
        }
        void CheckLoss(Vision v,double now)
        {
            if(!lossCandidate || now-lastSeen<2.6) return;
            // A vanished gauge alone can also mean a menu, lag or a catch.
            // Require a sustained final miss and the original fishing scene.
            if(now-lastSeen>4.4 || !repeat.Checked || remaining<=0 || scene==null ||
                v.Valid(track) || !v.Similar(scene))
            {
                Record("loss-stop",remaining);
                ClearLoss(); return;
            }
            if(++waterFrames<4) return;
            Record("loss-recast",remaining,now-lastSeen);
            ClearLoss();
            initial=hooked=false; pending=true;
            ResetTreasure();
            expires=0; recastAt=now+0.35;
            status.Text="疑似跑鱼，准备下一竿";
            last.Text="剩余 "+remaining+" 竿，按 F8 停止";
        }
        void LogLighting(Track t)
        {
            int p=t.Light.Rim;
            Record("rim",p>>16,(p>>8)&255,p&255);
            if(t.Light.Geometric) Record("meter-shape",t.X,t.Top,t.Scale);
        }
        void BeginCharge()
        {
            keys.Set(window,true);
            if(!keys.Held) { Record("input-blocked"); Reset(); return; }
            chargeStart=clock.Elapsed.TotalSeconds;
            meter=new Track();
            peakPower=firstPower=releaseAt=0;
            pending=verifyBite=false; charging=true;
            stableFrames=0; lastStable=0;
            nextScan=0; lastMeterTime=chargeStart;
            Record("charge",remaining);
            status.Text="正在蓄力抛竿";
        }
        // Read the HUD only while waiting to cast. Do not interrupt a fight,
        // a card acknowledgement or a manual cast, even on the last point.
        bool CanStartCast(Vision v,double now)
        {
            int limit=(int)energyLimit.Value;
            if(limit==0) return now>=recastAt;
            if(now<recastAt-0.38) return false;
            double? fraction=v.Energy();
            int level=fraction.HasValue?(int)Math.Round(100*fraction.Value,MidpointRounding.AwayFromZero):-1;
            bool consistent=level>=0 && energySamples>0 && now-lastEnergyTime<0.25 &&
                Math.Abs(level-lastEnergy)<=2 && (level<=limit)==(lastEnergy<=limit);
            energySamples=level<0?0:consistent?energySamples+1:1;
            lastEnergy=level; lastEnergyTime=now;
            if(now<recastAt) return false;
            if(energySamples<2 && now<recastAt+0.32) return false;
            bool known=energySamples>=2;
            Record(!known?"energy-unknown":level<=limit?"energy-stop":"energy-ok",
                level,limit,remaining,energySamples);
            if(known && level>limit) return true;
            Reset();
            energyNotice=known?"体力低":"体力不明";
            last.Text=known?"体力约 "+level+"%，已停止自动抛竿。":
                "未读清体力条，已停止自动抛竿。请确保右下角无遮挡。";
            return false;
        }
        void FinishCharge(string reason)
        {
            Release();
            double now=clock.Elapsed.TotalSeconds;
            Record(reason,100*peakPower,(now-chargeStart)*1000,remaining);
            verifyBite=meter.Scale<=0 && !initial && cast.Scale>0 && stableFrames>=3 &&
                now-lastStable<0.15 && now-chargeStart>=0.95;
            if(meter.Scale<=0 && !verifyBite)
            {
                Reset(); last.Text="没有确认蓄力条，已停止连钓。"; return;
            }
            if(verifyBite)
            {
                remaining=1;
                Record("verify",cast.X,cast.Top,cast.Scale);
            }
            else
            {
                cast=meter;
                if(reason=="release-peak") lastPeak=now-chargeStart;
            }
            initial=charging=false; hooked=false;
            castFrames=biteFrames=landedFrames=0;
            nextScan=nextLocate=lastCandidate=0;
            expires=now+55; remaining--; scene=null;
            if(!verifyBite) Record("cast",cast.X,cast.Top,cast.Scale,remaining);
            last.Text=verifyBite?"未看清蓄力条，等待两帧咬钩确认，停止续抛。":"已自动抛竿，剩余追加次数 "+remaining;
        }
        bool CheckCharge(double now)
        {
            if(!charging) return false;
            if(Pond.Capture.Down(Keys.LButton) || Pond.Capture.Down(Keys.RButton)
                || Pond.Capture.Down(Keys.W) || Pond.Capture.Down(Keys.A)
                || Pond.Capture.Down(Keys.S) || Pond.Capture.Down(Keys.D))
            { Record("interrupted"); Reset(); return true; }
            if(releaseAt>0 && now>=releaseAt-0.008)
            { FinishCharge("release-peak"); return true; }
            // Only a repeat cast with fresh, matching scenery can use the
            // preceding peak time. With no frames or on startup, fail closed.
            double limit=!initial && cast.Scale>0 && stableFrames>=3 && now-lastStable<0.15
                ? (lastPeak>=0.95 && lastPeak<=1.15?lastPeak:1.055) : 0.56;
            if(now-chargeStart>=1.45 || now-lastMeterTime>(meter.Scale>0?0.24:limit))
            { FinishCharge(meter.Scale>0?"release-timeout":"no-meter"); return true; }
            return false;
        }
        void MeasureCharge(Vision v)
        {
            Track found;
            if(!v.Cast(out found))
            {
                if(!initial && v.Similar(scene))
                { stableFrames++; lastStable=clock.Elapsed.TotalSeconds; }
                if(v.ProbeRim!=0) Record("meter-probe",v.ProbeRim,v.ProbeDark,v.ProbeInner);
                Record("meter-miss",stableFrames,(clock.Elapsed.TotalSeconds-chargeStart)*1000);
                return;
            }
            if(meter.Scale<=0) LogLighting(found);
            double now=clock.Elapsed.TotalSeconds;
            lastMeterTime=now; meter=found;
            double power=v.Power(found);
            Record("power",100*power,1000*(now-chargeStart),found.Scale);
            if(power>=0.99 || (peakPower>=0.9 && power<peakPower-0.02))
            { peakPower=Math.Max(peakPower,power); FinishCharge("release-full"); return; }
            peakPower=Math.Max(peakPower,power);
            if(firstPower==0 && power>=0.04) { firstPower=power; firstPowerTime=now; }
            if(power<0.78 || power-firstPower<0.32 || now<=firstPowerTime) return;
            // Fit the rising edge and estimate when the game will reach its
            // peak. Subtract the observed input-to-display delay, bounded so
            // a stalled frame can't trigger a very early release.
            double rate=Math.Max(0.65,Math.Min(1.35,(power-firstPower)/(now-firstPowerTime)));
            double lag=Math.Max(0.025,Math.Min(0.095,now-chargeStart-power/rate));
            double estimate=now+(1-power)/rate-lag;
            releaseAt=releaseAt==0?estimate:0.65*releaseAt+0.35*estimate;
            CheckCharge(now);
        }
#else
        const string Title="溪边 · 钓鱼提示 V"+BuildInfo.Version+" 测试版";
#endif
        static readonly Color Ink=Color.FromArgb(23,58,64), Jade=Color.FromArgb(13,105,92);
        [STAThread]
        static void Main()
        {
            Pond.Capture.SetDpi();
            Application.EnableVisualStyles();
            bool fresh;
            using(Mutex gate=new Mutex(true,"Local\\PondFishingDesktop",out fresh))
            {
                if(!fresh) { MessageBox.Show("已有一个钓鱼助手在运行，请先关闭它。",Title); return; }
                using(App app=new App()) Application.Run(app);
            }
        }
        void Write(Label label,string text,int y,int h,float size,Color color,bool bold)
        {
            label.SetBounds(24,y,400,h);
            label.Text=text; label.ForeColor=color;
            label.Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular);
            label.TextAlign=ContentAlignment.MiddleLeft;
            Controls.Add(label);
        }
#if AUTOMATIC
        public App() : this(()=>System.IO.File.ReadAllText(settingsPath),
            value=>System.IO.File.WriteAllText(settingsPath,value)) {}
        internal App(Func<string> readSettings,Action<string> writeSettings)
#else
        public App()
#endif
        {
            Text=Title; StartPosition=FormStartPosition.CenterScreen;
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
            ClientSize=new Size(448,302);
            BackColor=Color.FromArgb(246,249,246);
#if AUTOMATIC
            ClientSize=new Size(448,526);
            Label heading=new Label();
            Write(heading,"自动钓鱼    /    前台识别",14,30,12,Jade,true);
#if PONDTEST
            heading.Width=208;
            findLog.SetBounds(235,12,189,34);
            findLog.Font=new Font("Microsoft YaHei UI",9);
            findLog.ForeColor=Jade; findLog.Text="F9 标记问题 · 定位日志";
            findLog.Click+=delegate { LocateLog(); };
            Controls.Add(findLog);
#endif
            Write(new Label(),"切出游戏会中止本轮，切回后请重新抛竿。\n请留意体力、时间和背包，F8 暂停或恢复。",98,60,10.5f,Ink,false);
            repeat.SetBounds(26,210,274,40);
            repeat.ForeColor=Ink;
            repeat.Font=new Font("Microsoft YaHei UI",10);
            repeat.Text="连续钓鱼（总竿数含第一竿）";
            Controls.Add(repeat);
            count.SetBounds(312,217,110,32);
            count.Minimum=2; count.Maximum=99; count.Value=3;
            count.Font=repeat.Font; count.Enabled=false;
            repeat.CheckedChanged+=delegate { count.Enabled=repeat.Checked; };
            Controls.Add(count);
            treasure.SetBounds(26,256,396,32);
            treasure.ForeColor=Ink;
            treasure.Font=repeat.Font;
            treasure.DropDownStyle=ComboBoxStyle.DropDownList;
            treasure.Items.AddRange(new object[]{"只追鱼","顺带拿箱（鱼和箱子要能同时覆盖）","主动拿箱（平稳后尝试，可能丢完美或跑鱼）"});
            treasure.SelectedIndex=0;
            Controls.Add(treasure);
            kalman.SetBounds(26,292,188,36);
            kalman.ForeColor=Ink; kalman.Font=repeat.Font;
            kalman.Text="KF 估计鱼速"; kalman.Checked=true;
            Controls.Add(kalman);
            Label energyLabel=new Label();
            Write(energyLabel,"停竿体力阈值（%，0 关闭）",336,36,10,Ink,false);
            energyLabel.Width=278;
            energyLimit.SetBounds(312,338,110,32);
            energyLimit.Font=repeat.Font; energyLimit.Maximum=100; energyLimit.Value=20;
            Controls.Add(energyLimit);
            startCast.SetBounds(24,388,400,44);
            startCast.Text="切回游戏后开始抛竿（15 秒内有效）";
            startCast.Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold);
            startCast.Click+=delegate {
                if(paused) Toggle();
                Reset(); requestedUntil=clock.Elapsed.TotalSeconds+15;
                last.Text="请保持面向水面，选中鱼竿后切回游戏。";
                Record("requested");
            };
            Controls.Add(startCast);
            Version version=new Version(BuildInfo.Version);
            Record("start",version.Major,version.Minor,version.Build);
            Write(saved,"",292,36,9,Jade,false);
            saved.SetBounds(215,292,207,36);
            saved.TextAlign=ContentAlignment.MiddleRight;
            RestoreSettings(readSettings);
            LogSettings();
            EventHandler save=delegate { SaveSettings(writeSettings); };
            repeat.CheckedChanged+=save;
            count.ValueChanged+=save;
            energyLimit.ValueChanged+=save;
            treasure.SelectedIndexChanged+=save;
            kalman.CheckedChanged+=save;
#else
            Write(new Label(),"钓鱼提示    /    只读模式",14,30,12,Jade,true);
            Write(new Label(),"照常抛竿。听到提示音时提竿，按浮窗提示控条。\n保持游戏窗口在前台。本程序不会替你按键。",98,60,10.5f,Ink,false);
#endif
            Write(status,"等待游戏窗口",48,46,16,Ink,true);
            Write(last,"推荐普通窗口  ·  F8 暂停",164,44,9.5f,Color.DimGray,false);
            change.SetBounds(24,226,400,50); change.BackColor=Jade;
#if AUTOMATIC
            change.Top=449;
#endif
            change.FlatStyle=FlatStyle.Flat; change.ForeColor=Color.White;
            change.Font=new Font("Microsoft YaHei UI",11,FontStyle.Bold);
            change.Click+=delegate { Toggle(); }; Controls.Add(change);
            UpdateButton();
            timer.Interval=15;
            timer.Tick+=delegate { TickSafe(); };
            timer.Start();
        }
        void UpdateButton()
        {
            change.Text=paused?"继续识别    F8":"暂停识别    F8";
            status.Text=paused?"已暂停":"等待游戏窗口";
        }
        void Toggle() { SetPause(!paused,"button"); }
        void SetPause(bool pause,string source)
        {
            paused=pause;
#if AUTOMATIC
            Record((paused?"pause-":"resume-")+source);
#endif
            Reset();
            if(paused) { capture.Stop(); window=IntPtr.Zero; }
            UpdateButton();
        }
        void Release()
        {
#if AUTOMATIC
            keys.Release();
            pulseUntil=0;
#endif
        }
        void Reset()
        {
            Release(); guide.Reset(); hint.Hide(); badge.Hide();
#if AUTOMATIC
            pending=charging=initial=verifyBite=manualHeld=false; remaining=manualMiss=0;
            energySamples=0; energyNotice=null;
            scene=null; requestedUntil=lastPeak=0;
            ResetTreasure();
            ClearLoss();
#endif
            cast=new Track(); track=new Track(); looking=hooked=false;
            timer.Interval=15;
            trackFrames=biteFrames=castFrames=landedFrames=0;
            nextScan=lastHint=expires=nextLocate=lastCandidate=0;
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            timer.Stop();
            try { Release(); }
            finally {
#if PONDTEST
                Record("stop");
                log.Dispose();
#endif
                hint.Dispose(); badge.Dispose(); capture.Dispose(); timer.Dispose();
            }
            base.OnFormClosing(e);
        }
        void TickSafe()
        {
            try { TickGame(); }
            catch(Exception ex)
            {
#if AUTOMATIC
                Record("error-"+ex.GetType().Name);
#endif
                paused=true;
                try { Reset(); } catch { }
                UpdateButton(); status.Text="识别已停止";
                last.Text=ex.Message;
            }
        }
        // A capture session can open successfully but never supply a usable
        // frame. Count only full-client scans, not the faster tracking polls.
        void MissingImage(double now,string issue)
        {
            if(noImage) return;
            if(++emptyReads==1) emptySince=now;
            double wait=now-emptySince;
            if(emptyReads<4 || wait<0.65) return;
            if(!Pond.Capture.Foreground(window)) { Reset(); return; }
#if AUTOMATIC
            Record("capture-"+(issue??"unknown"),capture.SourceWidth,
                capture.SourceHeight,wait*1000,emptyReads);
#endif
            // Drop stale casts and scene comparisons before changing sources.
            Reset();
            firstImage=true;
            if(!windowCapture)
            {
                noImage=true;
                status.Text="没有可用画面";
                last.Text="请切换为普通窗口，确保游戏画面无遮挡。";
                return;
            }
            capture.Stop();
            windowCapture=false; emptyReads=0;
#if AUTOMATIC
            Record("desktop-fallback",client.Width,client.Height);
#endif
            status.Text="已切换到兼容捕获";
            last.Text="请保持游戏无遮挡，手动抛第一竿。";
        }
        void TickGame()
        {
            bool key=Pond.Capture.Down(Keys.F8);
            if(key && !f8) SetPause(!paused,"f8");
            f8=key;
#if PONDTEST
            bool mark=Pond.Capture.Down(Keys.F9);
            if(mark && !f9)
            {
                IntPtr game; Rectangle area;
                if(capture.Game(out game,out area)) MarkProblem();
            }
            f9=mark;
#endif
            if(paused)
            {
                IntPtr pausedGame; Rectangle pausedBounds;
                if(capture.Game(out pausedGame,out pausedBounds))
                    badge.Display(pausedBounds,-64,12,"已暂停",Color.Gold);
                else badge.Hide();
                return;
            }
            double now=clock.Elapsed.TotalSeconds;
            IntPtr handle; Rectangle bounds;
            if(!capture.Game(out handle,out bounds))
            {
                if(window!=IntPtr.Zero)
                {
#if AUTOMATIC
                    Record("focus-lost");
#endif
                    Reset(); capture.Stop();
                }
                window=IntPtr.Zero; status.Text="等待游戏切到前台"; return;
            }
            if(window!=handle || client!=bounds)
            {
#if AUTOMATIC
                bool request=window==IntPtr.Zero && requestedUntil>now;
#endif
                Reset(); client=bounds; window=handle;
                windowCapture=capture.Start(handle,bounds);
                firstImage=true; emptyReads=0; noImage=false;
                last.Text=windowCapture?"正在等待游戏画面":"兼容截图模式，请使用普通窗口";
#if AUTOMATIC
                Record(windowCapture?"window":"desktop",bounds.Width,bounds.Height);
                if(request)
                {
                    initial=pending=true; recastAt=clock.Elapsed.TotalSeconds+0.75;
                    remaining=BatchSize; Record("armed",remaining);
                }
#endif
            }
#if AUTOMATIC
            if(Pond.Capture.Down(Keys.Escape) || Pond.Capture.Down(Keys.Enter) || Pond.Capture.Down(Keys.E) ||
                (Pond.Capture.Down(Keys.Tab) && !(initial && pending && now<recastAt)))
            {
                if(pending || charging || cast.Scale>0) Record("cancel-key");
                Reset(); nextScan=now+0.5; return;
            }
            if(pulseUntil>0)
            {
                if(now<pulseUntil) return;
                Release();
            }
            if(CheckCharge(now)) return;
            if(lossCandidate && (Pond.Capture.Down(Keys.LButton) || Pond.Capture.Down(Keys.RButton)
                || Pond.Capture.Down(Keys.C) || Pond.Capture.Down(Keys.W) || Pond.Capture.Down(Keys.A)
                || Pond.Capture.Down(Keys.S) || Pond.Capture.Down(Keys.D)))
            { Record("loss-cancel"); Reset(); return; }
            if(verifyBite && !hooked && (Pond.Capture.Down(Keys.W) || Pond.Capture.Down(Keys.A)
                || Pond.Capture.Down(Keys.S) || Pond.Capture.Down(Keys.D) ||
                Pond.Capture.Down(Keys.RButton) || Pond.Capture.Down(Keys.LButton) || Pond.Capture.Down(Keys.C)))
            { Record("verify-cancel"); Reset(); return; }
            if(charging)
            {
                badge.Display(client,-64,12,"蓄力",Color.Gold);
                Vision gauge=capture.Grab(client);
                if(!Pond.Capture.Foreground(window)) { Reset(); return; }
                if(gauge!=null) MeasureCharge(gauge);
                else Record("charge-gap");
                return;
            }
#endif
            if(Pond.Capture.Down(Keys.Escape)) { Reset(); nextScan=now+0.5; return; }
            if(!badge.Visible || now>=nextScan)
            {
                string label=looking?"跟鱼":hooked?"提竿":cast.Scale>0?"等鱼":
                    noImage?"无画面":windowCapture?"待命":"兼容待命";
#if AUTOMATIC
                if(looking && guide.Seeking) label="取箱";
                else if(pending) label="准备";
                else if(!looking && !hooked && cast.Scale<=0 && energyNotice!=null) label=energyNotice;
                else if(verifyBite && !hooked && !looking) label="核验";
#endif
                badge.Display(client,-64,12,label,Color.Aquamarine);
            }
            if(now<nextScan) return;
            if(looking)
            {
                int d=(int)Math.Ceiling(track.Scale*40);
                int above=(int)Math.Ceiling(track.Scale*8);
                Rectangle area=Rectangle.Intersect(new Rectangle(0,0,client.Width,client.Height),
                    new Rectangle(track.X-d,track.Top-above,d+(int)Math.Ceiling(track.Scale*64),
                        above+(int)Math.Ceiling(track.Scale*598)));
                Track local=track; local.X-=area.Left; local.Top-=area.Top;
                area.Offset(client.Location);
                Reading r;
                Vision view=capture.Grab(area);
#if PONDTEST
                double grabbed=clock.Elapsed.TotalSeconds;
#endif
                if(view==null && now-lastSeen<0.055) return;
                if(view==null || !view.Read(local,out r) || !Pond.Capture.Foreground(window))
                {
#if AUTOMATIC
                    Record("miss");
#endif
                    Release(); hint.Hide();
                    if(now-lastSeen>0.12)
                    {
#if AUTOMATIC
                        lossCandidate=hooked && trackFrames>=12 && remaining>0 && repeat.Checked &&
                            cast.Scale>0 && scene!=null && outSince>0 && lastSeen-outSince>=0.18;
                        if(lossCandidate) Record("loss-check",remaining,lastSeen-outSince);
#endif
                        looking=false; trackFrames=0; guide.Reset(); timer.Interval=15;
                        if(hooked) expires=now+5;
                    }
                    return;
                }
#if PONDTEST
                double interval=now-lastSeen;
#endif
                if(now-lastSeen>0.25) guide.Reset();
                lastSeen=now;
#if AUTOMATIC
                guide.AllowChest=treasure.SelectedIndex>0;
                guide.SeekChest=treasure.SelectedIndex==2 && (!seekUsed || guide.Seeking);
                bool wasSeeking=guide.Seeking;
#endif
                bool up=guide.Step(r,now);
#if AUTOMATIC
                if(trackFrames>0) keys.Set(window,up);
#if PONDTEST
                if(trackFrames%12==1)
                    Record("timing",(grabbed-now)*1000,(clock.Elapsed.TotalSeconds-grabbed)*1000,
                        interval*1000,capture.LastDirect?1:0);
                if(guide.ChestDecision!=null && guide.ChestDecision!=lastChestDecision)
                    Record("box-"+guide.ChestDecision,r.Fish,r.Chest,r.FishProgress*100??-1);
                lastChestDecision=guide.ChestDecision;
#endif
                if(!r.FishProgress.HasValue && trackFrames%16==0)
                    Record("gauge-probe",view.GaugeFoot,view.GaugeColor,view.GaugeSpan);
                if(trackFrames%8==0 || r.Chest>0 || wasSeeking || guide.Seeking)
                    Record("progress",r.FishProgress*100??-1,r.ChestProgress*100??-1,
                        guide.ChestSeconds*1000,guide.Seeking?1:0);
                if(guide.Seeking!=wasSeeking)
                {
                    if(guide.Seeking) seekUsed=true;
#if PONDTEST
                    if(guide.Seeking && guide.RecoveredRun)
                        Record("seek-calm",r.Fish,r.Chest,r.FishProgress*100??-1);
#endif
                    Record(guide.Seeking?"seek-start":"seek-return",r.Fish,r.Chest,r.Center);
                    if(!guide.Seeking) Record("return-"+(guide.ReturnReason??"reset"),
                        guide.ChestSeconds*1000,guide.Filtered.Center,guide.Filtered.Height,chestOverlap);
                }
                if(guide.Filtered.Height!=r.Height)
                    Record("bar-fix",r.Center,r.Height,guide.Filtered.Center,(int)Math.Round(guide.Filtered.Height));
                ObserveTreasure(r);
                if(r.Chest>0)
                {
                    Record("chest",r.Chest,guide.ChestBias,chestOverlap,treasure.SelectedIndex);
                }
#endif
                r=guide.Filtered;
#if AUTOMATIC
                if(Math.Abs(r.Center-r.Fish-6)>r.Height/2-6 &&
                    !(r.Center>=564-r.Height/2 && r.Fish>=572-r.Height))
                { if(outSince==0) outSince=now; }
                else outSince=0;
#endif
                if(++trackFrames<2) return;
                hooked=true; expires=now+5;
                status.Text="已锁定钓鱼条";
#if AUTOMATIC
                Record("frame",r.Fish,r.Center,r.Height,up?1:0);
#endif
                if(now-lastHint>=0.09 || lastHint==0)
                {
                    if(up!=previousUp || !hint.Visible)
                    {
                        hint.Display(client,track.X,track.Top+(int)(track.Scale*240),
                            up?"▲ 按住":"▼ 松开",up?Color.Aquamarine:Color.PeachPuff,
                            (int)Math.Ceiling(64*track.Scale));
                    }
                    previousUp=up; lastHint=now;
                    last.Text=string.Format("收鱼 {0}    宝箱 {1}    鱼位 {2:F0}    绿条中心 {3:F0}",
                        r.FishProgress.HasValue?r.FishProgress.Value.ToString("0%"):"—",
                        r.ChestProgress.HasValue?r.ChestProgress.Value.ToString("0%"):"—",r.Fish,r.Center);
                }
                return;
            }
            if(expires>0 && now>=expires) Reset();
            Vision v=capture.Grab(client);
            if(v==null || v.BlackFrame())
            {
#if AUTOMATIC
                waterFrames=0;
#endif
                Release();
                MissingImage(now,v==null?capture.LastIssue:"black");
                return;
            }
            if(!Pond.Capture.Foreground(window)) { Reset(); return; }
            emptyReads=0; noImage=false;
            if(firstImage)
            {
                firstImage=false;
                last.Text=windowCapture?"窗口捕获已连接":"兼容捕获已连接，请保持画面无遮挡并手动抛竿。";
#if AUTOMATIC
                Record("capture-ready",v.W,v.H,0,windowCapture?1:0);
                nextReport=0;
#endif
            }
#if AUTOMATIC
            if(now>=nextReport)
            {
                int[] sample=v.Scene();
                int different=0;
                if(prevSample!=null) for(int i=0;i<sample.Length;i++) if(sample[i]!=prevSample[i]) different++;
                prevSample=sample;
                Record(pending?"pending":hooked?"hooked":verifyBite?"verifying":cast.Scale>0?"waiting":"idle",v.W,v.H,different);
                nextReport=now+2;
            }
#endif
            Track found;
            bool waiting=cast.Scale>0 && !hooked;
            if((!waiting || now>=nextLocate) && v.Locate(out found))
            {
#if AUTOMATIC
                initial=pending=charging=verifyBite=false;
                ClearLoss(); guide.UseKalman=kalman.Checked;
                Record("track",found.X,found.Top,found.Scale,guide.UseKalman?1:0);
#endif
                track=found; looking=true; lastSeen=now; trackFrames=0; timer.Interval=10;
                guide.Reset(); hint.Hide(); return;
            }
            bool pressing=Pond.Capture.Down(Keys.LButton)||Pond.Capture.Down(Keys.C);
            if(waiting && now>=nextLocate) nextLocate=now+0.115;
            nextScan=now+(waiting?0.018:pressing||cast.Scale>0?0.047:0.09);
#if AUTOMATIC
            if(pressing!=manualHeld)
            {
                Record(pressing?"manual-down":"manual-up",manualMiss,castFrames);
                manualHeld=pressing; manualMiss=0;
            }
            if(pending && pressing)
            {
                Record("manual-override");
                Reset(); manualHeld=true;
            }
            if(pending)
            {
                if((!initial && !repeat.Checked) || Pond.Capture.Down(Keys.RButton)
                    || Pond.Capture.Down(Keys.W) || Pond.Capture.Down(Keys.A)
                    || Pond.Capture.Down(Keys.S) || Pond.Capture.Down(Keys.D))
                { Record("cancel-move"); Reset(); return; }
                if(now>recastAt+0.45) { Record("scene-stop"); Reset(); return; }
                if(!CanStartCast(v,now)) return;
                if(v.CatchCard(cast) || (!initial && !v.Similar(scene)))
                { Record("scene-stop"); Reset(); last.Text="画面变化，已停止连续抛竿。"; return; }
                BeginCharge();
                return;
            }
#endif
            if(pressing && v.Cast(out found))
            {
                if(++castFrames>=2)
                {
                    cast=found; expires=now+55; hooked=false;
#if AUTOMATIC
                    if(castFrames==2)
                    {
                        Record("manual",found.X,found.Top,found.Scale,BatchSize); LogLighting(found);
                        energyNotice=null;
                        ResetTreasure();
                        verifyBite=false; lastPeak=0;
                    }
                    remaining=BatchSize-1; scene=null;
#endif
                    biteFrames=landedFrames=0; hint.Hide();
                    last.Text="已识别你的蓄力条，松开抛竿后等待咬钩。";
                }
                return;
            }
#if AUTOMATIC
            if(pressing)
            {
                manualMiss++;
                if(manualMiss%6==0)
                {
                    Record("meter-probe",v.ProbeRim,v.ProbeDark,v.ProbeInner);
                    if(cast.Scale<=0 && !hooked)
                        last.Text="检测到按住工具，但尚未找到蓄力条。";
                }
            }
#endif
            castFrames=0;
            if(hooked)
            {
                status.Text="已提竿，等待结算或钓鱼条";
                if(hint.Visible && now-lastHint>0.45) hint.Hide();
                if(!v.CatchCard(cast))
                {
                    landedFrames=0;
#if AUTOMATIC
                    CheckLoss(v,now);
#endif
                    return;
                }
#if AUTOMATIC
                ClearLoss();
#endif
                if(++landedFrames<3) return;
#if AUTOMATIC
                int left=remaining;
                bool checkLoot=chestOverlap>=6;
                double previousPeak=lastPeak;
                if(v.RainCard) Record("rain-card",cast.X,cast.Top,cast.Scale);
                if(v.NightCard) Record("night-card",cast.X,cast.Top,cast.Scale);
                Record("card");
                int[] before=scene;
                Track anchor=cast;
#endif
                Reset();
#if AUTOMATIC
                if(!pressing)
                {
                    keys.Set(window,true); pulseUntil=now+0.065;
                    if(checkLoot)
                    {
                        Record("loot-stop");
                        last.Text="可能获得宝箱，请手动收取物品后再抛竿。";
                        nextScan=now+0.5; return;
                    }
                    if(left>0 && before!=null && repeat.Checked)
                    {
                        remaining=left; pending=true; recastAt=now+1.25;
                        scene=before; cast=anchor; lastPeak=previousPeak; nextScan=now+0.6;
                        status.Text="收鱼完成，准备下一竿";
                        last.Text="剩余追加次数 "+remaining+"  ·  F8 停止";
                        return;
                    }
                }
#endif
                last.Text="已检测到收鱼卡片，下一竿请手动抛出。";
                nextScan=now+0.5;
                return;
            }
            if(cast.Scale<=0) { status.Text="就绪，等待抛竿"; return; }
#if AUTOMATIC
            if(remaining>0 && !pressing) scene=v.Scene();
#endif
            status.Text="等待咬钩";
            int x,y;
            if(pressing) { biteFrames=0; return; }
            int score=v.BiteScore(cast,out x,out y);
#if AUTOMATIC
            if(score>0) Record("candidate",x,y,score);
            if(v.ShapeBite) Record("bite-shape",x,y,score);
#endif
            if(score<21) { biteFrames=0; return; }
            bool close=now-lastCandidate<0.13 && Math.Abs(previousX-x)<=6*cast.Scale && Math.Abs(previousY-y)<=10*cast.Scale;
            biteFrames=close?biteFrames+1:1;
            lastCandidate=now; previousX=x; previousY=y;
            bool strong=score>=25 && Math.Abs(x-cast.X+7*cast.Scale)<13*cast.Scale &&
                Math.Abs(y-cast.Top-43*cast.Scale)<20*cast.Scale;
            if((v.ShapeBite || cast.Light.Geometric) && biteFrames<2) return;
#if AUTOMATIC
            if(verifyBite && !strong) { biteFrames=0; return; }
            if(verifyBite && biteFrames<2) return;
#endif
            if((!strong && biteFrames<2) || !Pond.Capture.Foreground(window)) return;
            hooked=true; expires=now+5; lastHint=now;
#if AUTOMATIC
            keys.Set(window,true); pulseUntil=now+0.075;
            Record("bite",x,y);
#else
            System.Media.SystemSounds.Asterisk.Play();
#endif
            hint.Display(client,x,y,"！ 提竿",Color.Gold);
        }
    }
}
