namespace Pond
{
    class SessionLog
    {
        public string FileName { get { return ""; } }
        public int Marks;
        public int Fallbacks,DesktopFrames,Missing,Black;
        public int EnergyStops,EnergyUnknown,EnergyOK,NightCards;
        public int SceneStops,CardStill;
        public SessionLog(string directory) {}
        public bool Write(double time,string kind,double x,double y,double size,int press)
        {
            if(kind=="marker" && ++Marks!=x) throw new Exception("marker sequence");
            if(kind=="desktop-fallback") Fallbacks++;
            if(kind=="capture-ready" && press==0) DesktopFrames++;
            if(kind=="capture-empty") Missing++;
            if(kind=="capture-black") Black++;
            if(kind=="energy-stop") EnergyStops++;
            if(kind=="energy-unknown") EnergyUnknown++;
            if(kind=="energy-ok") EnergyOK++;
            if(kind=="night-card") NightCards++;
            if(kind=="scene-stop") SceneStops++;
            if(kind=="card-still") CardStill++;
            return true;
        }
        public void Dispose() {}
    }
    class Stopwatch
    {
        public static double Now;
        public TimeSpan Elapsed { get { return TimeSpan.FromSeconds(Now); } }
        public static Stopwatch StartNew() { return new Stopwatch(); }
    }
    class Automatic
    {
        public static string Events="";
        public static bool IsDown;
        public bool Held { get { return IsDown; } }
        public void Set(IntPtr h,bool down)
        {
            if(down==IsDown) return;
            IsDown=down;
            Events+=down?"D":"U";
        }
        public void Release() { Set(IntPtr.Zero,false); }
    }
    class Capture
    {
        bool live;
        public string LastIssue { get { return "empty"; } }
        public int SourceWidth { get { return 1920; } }
        public int SourceHeight { get { return 1017; } }
        public bool LastDirect { get { return false; } }
        public static bool Mark;
        public static void SetDpi() {}
        public bool Start(IntPtr h,Rectangle b) { live=true; return true; }
        public void Stop() { live=false; }
        public void Dispose() {}
        public static bool Down(Keys key)
        {
            return (key==Keys.LButton && Vision.Frame=="cast") || (key==Keys.C && Automatic.IsDown)
                || (key==Keys.F8 && Vision.Frame=="pause") || (key==Keys.F9 && Mark)
                || (key==Keys.Tab && Vision.Frame=="switch");
        }
        public static bool Foreground(IntPtr window) { return Vision.Frame!="away"; }
        public bool Game(out IntPtr h,out Rectangle b)
        {
            h=new IntPtr(22); b=new Rectangle(0,0,1920,1080);
            return Foreground(h);
        }
        public Vision Grab(Rectangle region)
        {
            if(Vision.Frame=="gap" || live && Vision.Frame=="no-window-frame") return null;
            return new Vision();
        }
    }
    class Guide
    {
        public void Reset() {}
        public Reading Filtered { get; private set; }
        public bool AllowChest { get; set; }
        public bool SeekChest { get; set; }
        public bool RecoveredRun { get { return false; } }
        public string ChestDecision { get { return null; } }
        public bool UseKalman { get; set; }
        public bool Seeking { get { return false; } }
        public string ReturnReason { get { return null; } }
        public double ChestSeconds { get { return 0; } }
        public double ChestBias { get { return 0; } }
        public bool Step(Reading r,double now) { Filtered=r; return Vision.Frame=="up"; }
    }
    struct Reading { public double Fish,Center,Height,Chest; public double? FishProgress,ChestProgress; }
    struct Lighting { public int Rim { get { return 0xdc7b05; } } public bool Geometric { get { return false; } } }
    struct Track { public int X,Top; public double Scale; public Lighting Light { get { return new Lighting(); } } }
    class Hint
    {
        public bool Visible;
        public void Display(Rectangle game,int x,int y,string label,Color c,int clearance=0) { Visible=true; }
        public void Hide() { Visible=false; }
        public void Dispose() {}
    }
    class Vision
    {
        public int W=1920,H=1080;
        public int ProbeRim=0,ProbeDark=0,ProbeInner=0;
        public int GaugeFoot=0,GaugeColor=0;
        public double GaugeSpan=0;
        public static string Frame;
        public bool BlackFrame() { return Frame=="black"; }
        public bool ShapeBite { get { return Frame=="shape"; } }
        public bool RainCard { get { return Frame=="rain-card"; } }
        public bool NightCard { get { return Frame=="night-card"; } }
        public static double? Stamina=0.75;
        public double? Energy() { return Stamina; }
        static Track TestTrack() { return new Track { X=900,Top=200,Scale=1 }; }
        public bool Locate(out Track t) { t=TestTrack(); return Frame=="up"||Frame=="down"; }
        public bool Valid(Track t) { return Frame=="up" || Frame=="down" || Frame=="rails"; }
        public bool Cast(out Track t) { t=TestTrack(); return Frame=="cast"||Frame=="charge"; }
        public int BiteScore(Track t,out int x,out int y)
        {
            x=t.X-7; y=t.Top+43;
            return Frame=="strong"||ShapeBite?26:Frame=="bite"?22:0;
        }
        public bool CatchCard(Track t) { return Frame=="catch"||RainCard||NightCard; }
        public static double Fill=1;
        public static double Chest { get; set; }
        public static double? Level=0.4;
        public double Power(Track t) { return Fill; }
        public bool Read(Track t,out Reading r)
        {
            r=new Reading{Fish=Frame=="escape-fish"?260:100,Center=120,Height=96,Chest=Chest,
                FishProgress=0.7, ChestProgress=Chest>0?Level:null};
            return Frame=="up"||Frame=="down"||Frame=="escape-fish";
        }
        public int[] Scene() { return new int[1]; }
        public bool Similar(int[] stamp) { return Frame=="water"; }
        public bool Similar(int[] stamp,out int matches,out int mid)
        { matches=mid=0; return Similar(stamp); }
    }
    public static class Flow
    {
        static App app;
        static void Frames(string name,int n)
        {
            Vision.Frame=name;
            for(int i=0;i<n;i++)
            {
                Stopwatch.Now+=0.04;
                typeof(App).GetMethod("TickGame",(System.Reflection.BindingFlags)36).Invoke(app,null);
            }
        }
        static void AssertEvents(string expected)
        {
            if(Automatic.Events!=expected) throw new Exception("Expected "+expected+", saw "+Automatic.Events);
        }
        static void LoseFish()
        {
            Frames("away",1); Automatic.Events="";
            Frames("water",12); Frames("cast",10); Frames("water",10);
            Frames("strong",6); Frames("up",14); Frames("escape-fish",12);
            AssertEvents("DUDU");
        }
        static T Field<T>(string name)
        {
            return (T)typeof(App).GetField(name,(System.Reflection.BindingFlags)36).GetValue(app);
        }
        static void Settings()
        {
            string config=null;
            int writes=0;
            Action<string> write=s=>{config=s; writes++;};
            using(app=new App(()=>{throw new System.IO.FileNotFoundException();},write))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                if(Field<CheckBox>("repeat").Checked || Field<ComboBox>("treasure").SelectedIndex!=0 ||
                    !Field<Guide>("guide").UseKalman || Field<NumericUpDown>("energyLimit").Value!=20 ||
                    writes!=0) throw new Exception("first launch");
                Field<CheckBox>("repeat").Checked=true;
                Field<NumericUpDown>("count").Value=20;
                Field<ComboBox>("treasure").SelectedIndex=2;
                Field<NumericUpDown>("energyLimit").Value=25;
                if(writes!=4 || config!="v2,True,20,2,True,25") throw new Exception("did not save immediately");
            }
            foreach(string settings in new[]{config,"v2,True,20,2,False,25"})
            using(app=new App(()=>settings,write))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                if(!Field<CheckBox>("repeat").Checked || !Field<NumericUpDown>("count").Enabled ||
                    Field<NumericUpDown>("count").Value!=20 || Field<ComboBox>("treasure").SelectedIndex!=2 ||
                    !Field<Guide>("guide").UseKalman || Field<NumericUpDown>("energyLimit").Value!=25 ||
                    writes!=4) throw new Exception("restore preferences");
                Frames("water",50); AssertEvents("");
                if(Field<int>("remaining")!=0 || Field<bool>("pending") || Field<double>("requestedUntil")!=0)
                    throw new Exception("armed on restart");
            }
            using(app=new App(()=>"v1,True,14,2,False",write))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                if(!Field<Guide>("guide").UseKalman || Field<NumericUpDown>("energyLimit").Value!=20 || Field<int>("remaining")!=0 ||
                    Field<NumericUpDown>("count").Value!=14 || Field<ComboBox>("treasure").SelectedIndex!=2)
                    throw new Exception("legacy preferences");
            }
            foreach(string bad in new[]{"","v1,True,100,2,True","v1,True,20,3,False","v1,True,20,2,bad",
                "v2,True,14,2,True,101","v2,True,14,2,True,-1"})
            using(app=new App(()=>bad,s=>{throw new UnauthorizedAccessException();}))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                if(Field<CheckBox>("repeat").Checked || Field<NumericUpDown>("count").Value!=3 ||
                    Field<ComboBox>("treasure").SelectedIndex!=0 || !Field<Guide>("guide").UseKalman)
                    throw new Exception("invalid settings applied");
                Field<ComboBox>("treasure").SelectedIndex=2;
                if(Field<ComboBox>("treasure").SelectedIndex!=2 || !Field<Label>("saved").Text.Contains("失败"))
                    throw new Exception("read-only settings");
            }
            Stopwatch.Now=0;
            Console.WriteLine("settings round trip, idle restart, invalid file and write denial OK");
        }
        static void CaptureRecovery()
        {
            using(app=new App(()=>"",s=>{}))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                var log=Field<SessionLog>("log");
                Field<CheckBox>("repeat").Checked=true;
                Field<NumericUpDown>("count").Value=20;
                typeof(App).GetField("requestedUntil",(System.Reflection.BindingFlags)36).SetValue(app,Stopwatch.Now+15);
                Frames("no-window-frame",12);
                if(!Field<bool>("pending") || log.Fallbacks!=0) throw new Exception("short startup gap");
                Frames("no-window-frame",30);
                if(log.Fallbacks!=1 || log.Missing!=1 || log.DesktopFrames!=1 ||
                    Field<bool>("pending") || Field<int>("remaining")!=0)
                    throw new Exception("capture fallback or stale charge");
                AssertEvents("");
                Frames("cast",8); Frames("water",10);
                if(Field<Track>("cast").Scale==0) throw new Exception("manual cast after fallback");
                Frames("strong",6); Frames("up",6); Frames("down",5);
                AssertEvents("DUDU");
                Frames("away",1); Automatic.Events="";
                Frames("gap",10); Frames("water",6); Frames("gap",10); Frames("away",1);
                if(log.Fallbacks!=1) throw new Exception("nonconsecutive gaps");
                Frames("black",55);
                if(log.Fallbacks!=2 || log.Black!=2 || !Field<bool>("noImage"))
                    throw new Exception("persistent black screen");
                AssertEvents("");
                // Already in the minigame when the first good image arrives.
                Frames("up",8); Frames("down",8); Frames("away",1);
                if(log.DesktopFrames!=2 || Field<bool>("noImage")) throw new Exception("desktop recovery");
                AssertEvents("DU");
                Automatic.Events="";
                Frames("water",6);
                if(!Field<bool>("windowCapture")) throw new Exception("retry on refocus");
                Frames("away",1);
            }
            Stopwatch.Now=0;
            Console.WriteLine("camera startup stall, fallback, manual cast, black screen, late tracking and refocus OK");
        }
        static void EnergyGuard()
        {
            foreach(string mode in new[]{"ok","low","limit","missing","off","initial","loss","custom"})
            using(app=new App(()=>"v1,True,14,0,True",s=>{}))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                var log=Field<SessionLog>("log");
                if(mode=="off") Field<NumericUpDown>("energyLimit").Value=0;
                if(mode=="custom") Field<NumericUpDown>("energyLimit").Value=35;
                Vision.Stamina=mode=="ok"?0.50:mode=="limit"?0.20:mode=="custom"?0.31:
                    mode=="missing" || mode=="off"?(double?)null:0.10;
                Automatic.Events="";
                if(mode=="initial")
                {
                    typeof(App).GetField("requestedUntil",(System.Reflection.BindingFlags)36).SetValue(app,Stopwatch.Now+15);
                    Frames("water",45); AssertEvents("");
                }
                else if(mode=="loss")
                {
                    LoseFish(); Frames("water",130); AssertEvents("DUDU");
                }
                else
                {
                    Frames("cast",10); Frames("water",10); Frames("strong",6);
                    Frames("up",12); Frames("down",6); Frames("night-card",16);
                    for(int i=0;i<55 && !Automatic.IsDown;i++) Frames("water",1);
                    if(log.NightCards!=1) throw new Exception("night card acknowledgement");
                    AssertEvents(mode=="ok" || mode=="off"?"DUDUDUD":"DUDUDU");
                }
                if(mode=="missing"?log.EnergyUnknown!=1:mode=="ok"?log.EnergyOK!=1:
                    mode=="off"?log.EnergyStops+log.EnergyUnknown!=0:log.EnergyStops!=1)
                    throw new Exception("energy check "+mode);
                if(mode!="off" && mode!="ok" && (Field<int>("remaining")!=0 || Field<bool>("pending")))
                    throw new Exception("low energy left batch armed");
                Frames("away",1);
            }
            Automatic.Events=""; Vision.Stamina=0.75; Stopwatch.Now=0;
            Console.WriteLine("night card, finish current fish, energy cutoff, missing HUD, off, initial and loss OK");
        }
        public static void Run()
        {
            Settings();
            EnergyGuard();
            CaptureRecovery();
            foreach(string frame in new[]{"catch","menu","water"})
            using(app=new App(()=>"v2,True,12,1,False,0",s=>{}))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                var log=Field<SessionLog>("log");
                Automatic.Events="";
                Frames("cast",10); Frames("water",10); Frames("strong",6);
                Frames("up",12); Frames("down",6); Frames("catch",16);
                for(int i=0;i<55 && !Automatic.IsDown;i++) Frames(frame,1);
                AssertEvents(frame=="water"?"DUDUDUD":"DUDUDU");
                if(log.SceneStops!=(frame=="menu"?1:0) || log.CardStill!=(frame=="catch"?1:0))
                    throw new Exception("recast guard "+frame);
                Frames("away",1); Automatic.Events=""; Stopwatch.Now=0;
            }
            Console.WriteLine("12-cast setting, energy off, lingering card and scene guard OK");
            using(app=new App(()=>"",s=>{}))
            {
                Field<System.Windows.Forms.Timer>("timer").Dispose();
                Capture.Mark=true; Frames("away",5); Capture.Mark=false; Frames("water",3);
                Capture.Mark=true; Frames("water",10); Capture.Mark=false; Frames("pause",2);
                Capture.Mark=true; Frames("water",6); Capture.Mark=false; Frames("water",2);
                if(Field<SessionLog>("log").Marks!=2 || !Field<bool>("paused"))
                    throw new Exception("foreground, pause or marker debounce");
                AssertEvents("");
                Console.WriteLine("foreground-only F9 marker, held key and paused state OK");
            }
            Stopwatch.Now=0;
            using(app=new App(()=>"",s=>{}))
            {
                ((CheckBox)typeof(App).GetField("repeat",(System.Reflection.BindingFlags)36).GetValue(app)).Checked=true;
                Frames("bite",10); AssertEvents("");
                Frames("cast",10);
                for(int i=0;i<3;i++)
                {
                    Frames("water",10);
                    Frames("bite",8);
                    Frames("up",8);
                    Frames("down",5);
                    Frames("catch",14);
                    for(int j=0;j<45 && !Automatic.IsDown;j++) Frames("water",1);
                    if(Automatic.IsDown!=(i<2)) throw new Exception("batch length at "+i);
                    if(i<2)
                    {
                        double start=Stopwatch.Now;
                        for(int j=1;j<=30 && Automatic.IsDown;j++)
                        {
                            Vision.Fill=Math.Max(0,(j-2)*0.04);
                            Frames(j==1 || j==11 || j==22?"gap":"charge",1);
                        }
                        double duration=Stopwatch.Now-start;
                        if(Automatic.IsDown || Math.Abs(duration-1)>0.041) throw new Exception("peak timing "+duration);
                    }
                }
                AssertEvents("DUDUDUDUDUDUDUDUDUDUDU");
                // Repeat the reported sequence without restarting the helper.
                Automatic.Events="";
                Frames("water",20);
                Frames("cast",10); Frames("water",10); Frames("strong",4);
                Frames("up",8); Frames("down",5); Frames("catch",14);
                for(int j=0;j<45 && !Automatic.IsDown;j++) Frames("water",1);
                AssertEvents("DUDUDUD");
                for(int j=1;j<=30 && Automatic.IsDown;j++)
                {
                    Vision.Fill=Math.Max(0,(j-2)*0.04/1.04);
                    Frames("charge",1);
                }
                Frames("water",10); Frames("strong",4); Frames("catch",14);
                for(int j=0;j<45 && !Automatic.IsDown;j++) Frames("water",1);
                AssertEvents("DUDUDUDUDUDUD");
                double third=Stopwatch.Now;
                for(int j=1;j<=35 && Automatic.IsDown;j++)
                    Frames(j==2 || j==3 || j==6?"gap":"water",1);
                if(Automatic.IsDown || Math.Abs(Stopwatch.Now-third-1.04)>0.041)
                    throw new Exception("unreadable repeat timing");
                Frames("water",10); Frames("bite",6); Frames("strong",1);
                AssertEvents("DUDUDUDUDUDUDU");
                Frames("strong",5); Frames("catch",14); Frames("water",50);
                AssertEvents("DUDUDUDUDUDUDUDUDU");
                Automatic.Events="";
                Frames("cast",10); Frames("water",10); Frames("strong",6);
                AssertEvents("DU");
                Frames("away",1);
                Console.WriteLine("Direct second catch, third unreadable meter, strong confirmation and next manual round OK");
                Automatic.Events="";
                Vision.Chest=125;
                Frames("cast",10); Frames("water",10); Frames("strong",4);
                Frames("up",14); Frames("down",5); Frames("catch",14); Frames("water",60);
                AssertEvents("DUDUDU");
                Vision.Chest=0; Frames("away",1);
                Console.WriteLine("No recast after potential treasure OK");
                foreach(string mode in new[]{"drained","nearly-full","occluded","disappeared","menu"})
                {
                    Automatic.Events="";
                    Frames("cast",10); Frames("water",10); Frames("strong",5);
                    Vision.Chest=125; Vision.Level=mode=="nearly-full"?0.95:0.70;
                    Frames("up",14);
                    Vision.Chest=330; Vision.Level=mode=="occluded"?(double?)null:0.15;
                    Frames("down",3);
                    Vision.Level=null;
                    if(mode=="disappeared") Vision.Chest=0;
                    Frames("down",12); Frames("catch",14);
                    for(int j=0;j<45 && !Automatic.IsDown;j++) Frames(mode=="menu"?"menu":"water",1);
                    AssertEvents(mode=="drained"?"DUDUDUD":"DUDUDU");
                    Vision.Chest=0; Vision.Level=0.4; Frames("away",1);
                }
                Console.WriteLine("Drained chest recovery, near-full, occlusion, lost icon and menu guards OK");
                Automatic.Events="";
                Frames("cast",10); Frames("water",10); Frames("bite",8);
                Frames("catch",14); Frames("menu",45);
                AssertEvents("DUDU");
                Frames("up",8); Frames("away",1);
                AssertEvents("DUDUDU");
                Automatic.Events="";
                typeof(App).GetField("requestedUntil",(System.Reflection.BindingFlags)36).SetValue(app,Stopwatch.Now+15);
                Frames("switch",4); Frames("water",18);
                Vision.Fill=1;
                Frames("charge",4);
                AssertEvents("DU");
                Frames("away",1);
                Frames("water",35);
                AssertEvents("DU");
                Automatic.Events="";
                Frames("away",1);
                typeof(App).GetField("requestedUntil",(System.Reflection.BindingFlags)36).SetValue(app,Stopwatch.Now+15);
                Frames("water",22);
                Frames("gap",22);
                AssertEvents("DU");
                Frames("bite",6); AssertEvents("DU");
                Frames("away",1);
                typeof(App).GetField("requestedUntil",(System.Reflection.BindingFlags)36).SetValue(app,Stopwatch.Now+15);
                Frames("water",22);
                Frames("away",1);
                AssertEvents("DUDU");
                Console.WriteLine("Three casts with capture gaps, peak timing, no meter, menu stop and focus loss OK");
                Frames("away",1);
                Automatic.Events="";
                var count=(NumericUpDown)typeof(App).GetField("count",(System.Reflection.BindingFlags)36).GetValue(app);
                if(!count.Enabled || count.Value!=3) throw new Exception("batch spinner");
                foreach(int size in new int[]{2,10,99})
                {
                    count.Value=size;
                    Frames("water",20); Frames("cast",10);
                    for(int k=0;k<size;k++)
                    {
                        Frames("water",10); Frames("strong",4); Frames("catch",14);
                        for(int j=0;j<45 && !Automatic.IsDown;j++) Frames("water",1);
                        if(Automatic.IsDown!=(k+1<size)) throw new Exception("custom count "+size+" at "+k);
                        if(k+1<size) Frames("charge",3);
                    }
                }
                Frames("water",20); Frames("cast",10); Frames("water",10);
                Frames("strong",4); Frames("catch",14);
                for(int j=0;j<45 && !Automatic.IsDown;j++) Frames("water",1);
                if(!Automatic.IsDown) throw new Exception("charge before pause");
                Frames("pause",3);
                if(Automatic.IsDown) throw new Exception("pause did not release");
                Automatic.Events="";
                Frames("up",10); Frames("pause",3); Frames("water",35);
                AssertEvents("");
                Frames("cast",10); Frames("water",10); Frames("strong",6);
                AssertEvents("DU");
                Console.WriteLine("2/10/99 casts and F8 pause/resume OK");
                count.Value=2;
                LoseFish();
                Frames("water",60); AssertEvents("DUDU");
                Frames("water",26); AssertEvents("DUDUD");
                Frames("charge",3); Frames("water",12); Frames("strong",6);
                Frames("up",14); Frames("escape-fish",12); Frames("water",155);
                AssertEvents("DUDUDUDUDU");
                foreach(string interrupt in new string[]{"menu","away","gap","rails","pause"})
                {
                    LoseFish();
                    Frames("water",15); Frames(interrupt,120); Frames("water",80);
                    AssertEvents("DUDU");
                    if(interrupt=="pause") Frames("pause",2);
                }
                LoseFish(); Frames("water",36); Frames("catch",12);
                AssertEvents("DUDUDU");
                Frames("away",1); Automatic.Events="";
                Frames("cast",10); Frames("water",10); Frames("strong",6); Frames("down",16);
                Frames("water",160); AssertEvents("DU");
                Console.WriteLine("Escape recovery, batch limit, late card, no evidence, menu, focus and F8 OK");
                Frames("away",1); Frames("up",6);
                if(!Field<Guide>("guide").UseKalman) throw new Exception("KF disabled on refocus");
                Frames("away",1);
                Console.WriteLine("KF always on after refocus OK");
                Automatic.Events="";
                Frames("shape",8); AssertEvents("");
                Frames("cast",10); Frames("water",10); Frames("shape",1);
                AssertEvents("");
                Frames("water",1); Frames("shape",1); AssertEvents("");
                Frames("shape",4); AssertEvents("DU");
                Console.WriteLine("Shape bite requires local cast and two consecutive observations OK");
                Frames("away",1); Automatic.Events="";
                Frames("cast",10); Frames("water",10); Frames("strong",6);
                Frames("rain-card",2); Frames("water",6); AssertEvents("DU");
                Frames("rain-card",14); Frames("water",36); AssertEvents("DUDUD");
                Frames("away",1);
                Console.WriteLine("Rain card needs three confirmations before recast OK");
            }
        }
    }
}
