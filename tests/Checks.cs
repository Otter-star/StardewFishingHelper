using System;
namespace Pond
{
    public static class Checks
    {
        static Vision v=new Vision(560,1050);
        static int width;
        static byte[] data;
        static void Sample(int x,int y,int a,int b,int w,int h,double scale,double opacity=1,int height=0)
        {
            for(int j=0;j<(height==0?h*scale:height);j++)
            for(int i=0;i<w*scale;i++)
            {
                int p=4*(a+(int)(i/scale)+width*(b+(height==0?(int)(j/scale):0)));
                int k=(y+j)*v.W+x+i;
                int old=v.Pixels[k];
                double bg=1-opacity*data[p+3]/255;
                int color=0;
                for(int c=0;c<3;c++)
                    color=(color<<8)+(int)(opacity*data[p+c]+bg*((old>>(16-8*c))&255));
                v.Pixels[k]=color;
            }
        }
        // Simulated illumination only. No captured game frames are persisted.
        static void Tint(double gain,int blue,int red=0,int green=0)
        {
            for(int i=0;i<v.Pixels.Length;i++)
            {
                int p=v.Pixels[i];
                if(p==0) continue;
                int r=(int)((p>>16)*gain)+red, g=(int)(((p>>8)&255)*gain)+green;
                int b=Math.Min(255,(int)((p&255)*gain)+blue);
                v.Pixels[i]=(r<<16)+(g<<8)+b;
            }
        }
        static void Evening()
        {
            int n=0;
            foreach(double gain in new double[]{1,0.94,0.75,0.55,0.35})
            foreach(double s in new double[]{0.75,0.9,1,1.1,1.25,1.5})
            foreach(bool covered in new bool[]{false,true})
            {
                int blue=(int)(85*(1-gain));
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(130,300,193,1868,47,12,4*s);
                int left=130+(int)Math.Ceiling(12*s);
                for(int j=0;j<(int)(24*s);j++)
                for(int i=0;i<(int)(150*s);i++)
                    v.Pixels[(300+(int)Math.Ceiling(12*s)+j)*v.W+left+i]=0x16e900;
                if(covered) for(int j=0;j<Math.Ceiling(8*s);j++)
                    Array.Clear(v.Pixels,(300+j)*v.W+left+20,12);
                Tint(gain,blue);
                Track a;
                if(!v.Cast(out a) || Math.Abs(a.X-(130+94*s))>2 || Math.Abs(a.Top-(300+4*s))>4*s ||
                    Math.Abs(v.Power(a)-150.0/164)>0.022)
                    throw new Exception("meter gain="+gain+" s="+s+" covered="+covered+" power="+v.Power(a));
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(a.X-(int)(15*s),a.Top+(int)(33*s),395,497,3,8,5*s);
                Tint(gain,blue);
                int x,y;
                if(!v.Bite(a,out x,out y)) throw new Exception("evening bite "+gain+" "+s);
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=0x4285b1;
                Sample(a.X-(int)(166*s),a.Top-(int)(134*s),31,1870,73,49,4*s,0.8);
                Tint(gain,blue);
                if(!v.CatchCard(a)) throw new Exception("evening card "+gain+" "+s);
                n++;
            }
            Console.WriteLine("meter, fill, bite and card under simulated lighting {0} cases",n);
        }
        static void Darken(int loss)
        {
            for(int i=0;i<v.Pixels.Length;i++)
            {
                int p=v.Pixels[i];
                v.Pixels[i]=(Math.Max(0,(p>>16)-loss)<<16) |
                    (Math.Max(0,((p>>8)&255)-loss)<<8) | (p&255);
            }
        }
        static void Sunset()
        {
            int cases=0;
            foreach(int loss in new int[]{5,14,52,72,95,104,121,138,150})
            foreach(int cx in new int[]{184,370})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(cx-94,320,193,1868,47,12,4);
                for(int j=332;j<356;j++)
                for(int i=cx-82;i<cx+68;i++) v.Pixels[j*v.W+i]=0x16e900;
                Darken(loss);
                Track a;
                if(!v.Cast(out a) || Math.Abs(a.X-cx)>1 || Math.Abs(v.Power(a)-150.0/164)>0.015)
                    throw new Exception("sunset cast "+loss);
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(a.X-15,a.Top+33,395,497,3,8,5);
                Darken(Math.Min(155,loss+36));
                int x,y;
                if(!v.Bite(a,out x,out y)) throw new Exception("sunset bite "+loss);
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=0x4285b1;
                Sample(a.X-166,a.Top-134,31,1870,73,49,4,0.8);
                Darken(Math.Min(155,loss+65));
                if(!v.CatchCard(a)) throw new Exception("sunset catch "+loss);
                cases++;
            }
            Console.WriteLine("subtractive sunset and moving light {0} cases",cases);
        }
        static void Rain()
        {
            // Synthetic drops, not a claim about how the game renders rain.
            Random rng=new Random(413);
            int seen=0;
            for(int f=0;f<48;f++)
            {
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=0x578199;
                for(int i=0;i<500;i++)
                {
                    int x=rng.Next(v.W-6), y=rng.Next(v.H-18);
                    for(int j=0;j<18;j++) v.Pixels[(y+j)*v.W+x+j/4]=0xa7d8ed;
                }
                Track t=new Track{X=224,Top=305,Scale=1}, other;
                int bx,by;
                if(v.Cast(out other) || v.Bite(t,out bx,out by)) throw new Exception("false rain detection");
                Sample(130,300,193,1868,47,12,4);
                // One possible transform reproducing the observed rainy rim
                // RGB (134,94,55). Only this triplet was measured in-game.
                Tint(0.5,53,24,33);
                // A moving streak obscures a small part of one edge.
                for(int j=0;j<14;j++) v.Pixels[(300+j)*v.W+145+3*f+j/4]=0x8babcc;
                if(!v.Cast(out t) || t.Light.Rim!=0x865e37) throw new Exception("rain meter "+f);
                Sample(t.X-15,t.Top+33,395,497,3,8,5);
                if(!v.Bite(t,out bx,out by)) throw new Exception("untinted marker on rainy background");
                if(++seen==48) Console.WriteLine("rain-like noise, moving streak and raw marker {0} cases",seen);
            }
        }
        // Reproduce the observed dark rainy rim 403333, shadow 00004d
        // and inner edge 1e0f33. Other brightness levels are synthetic.
        static void LateTint(int red)
        {
            int green=(int)Math.Round(11+red*0.62);
            for(int j=0;j<v.Pixels.Length;j++)
            {
                int p=v.Pixels[j];
                int r=Math.Max(0,red+(int)(0.8*((p>>16)-220)));
                int g=Math.Max(0,green+(int)(0.8*(((p>>8)&255)-123)));
                int b=51+(int)Math.Round(0.70*((p&255)-5));
                v.Pixels[j]=(r<<16)|(g<<8)|b;
            }
        }
        static void LateNight()
        {
            int cases=0;
            foreach(bool wet in new[]{false,true})
            foreach(int red in new[]{84,64,49,36,24,14})
            foreach(int zoom in new[]{3,4,5,6})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(120,320,193,1868,47,12,zoom);
                RectangleFill(120+3*zoom,320+3*zoom,30*zoom,6*zoom,0x1bef00);
                if(wet) LateTint(red); else Darken(220-red);
                Track t;
                if(!v.Cast(out t) || Math.Abs(v.Power(t)-30.0/41)>0.025)
                    throw new Exception("late cast wet="+wet+" r="+red+" zoom="+zoom+" fill="+v.Power(t));
                if(wet && red==64 && (v.ProbeRim!=0x403333 || v.ProbeDark!=0x00004d || v.ProbeInner!=0x1e0f33))
                    throw new Exception("night probe mismatch");
                int x,y;
                int next=Math.Max(10,red-22);
                foreach(int h in new[]{6,8})
                {
                    Array.Clear(v.Pixels,0,v.Pixels.Length);
                    Sample(t.X-(int)(15*t.Scale),t.Top+(int)(33*t.Scale),395,497,3,h,5*t.Scale);
                    if(wet) LateTint(next); else Darken(220-next);
                    int score=v.BiteScore(t,out x,out y);
                    if(h==8?score<21:score>=21)
                        throw new Exception("late bite wet="+wet+" red="+red+" zoom="+zoom+" h="+h+" score="+score);
                }
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=0x4285b1;
                Sample(t.X-(int)(166*t.Scale),t.Top-(int)(134*t.Scale),31,1870,73,49,4*t.Scale,0.8);
                if(wet) LateTint(next); else Darken(220-next);
                if(!v.CatchCard(t)) throw new Exception("late card wet="+wet+" red="+red+" zoom="+zoom);
                cases++;
            }
            Console.WriteLine("late-night meter, bite, missing dot and catch card {0} cases",cases);
        }
        static void NightPier()
        {
            // Construct the outlines only. No player screenshot is needed.
            foreach(double s in new[]{0.75,0.9,1.0,1.1,1.25,1.5})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Func<int,int> px=n=>(int)Math.Round(s*n);
                int cx=265,y=174;
                Track t=new Track{X=cx+px(32),Top=y+px(121),Scale=s,
                    Light=Lighting.FromEdges(0xad2900,0)};
                RectangleFill(cx-px(146),y,px(292),px(180),0x000056);
                RectangleFill(cx-px(142),y+px(4),px(284),px(168),0x4035e1);
                RectangleFill(cx+px(48),y+px(4),px(94),px(168),0xb4abe1);
                if(v.CatchCard(t)) throw new Exception("plain blue dialog");
                RectangleFill(cx-px(114),y+px(72),px(16),px(68),0x000006);
                if(v.CatchCard(t)) throw new Exception("single fish rail");
                RectangleFill(cx-px(42),y+px(72),px(16),px(68),0x000006);
                if(!v.CatchCard(t) || !v.NightCard) throw new Exception("night pier "+s);
                RectangleFill(cx+px(140),y+px(50),px(10),px(100),0xb4abe1);
                if(v.CatchCard(t)) throw new Exception("missing side of dialog");
            }
            Console.WriteLine("night pier, mixed light, plain dialog and missing rail OK");
        }
        static void EnergyMeter()
        {
            int cases=0;
            foreach(double s in new[]{0.75,0.8,0.9,1.0,1.1,1.25,1.5,2.0})
            foreach(int height in new[]{164,256})
            foreach(double level in new[]{0,0.08,0.2,0.5,0.75,1})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Func<int,int> px=n=>(int)Math.Round(s*n);
                int cx=v.W-px(32),bottom=v.H-px(16),end=bottom-px(8),top=end-px(height);
                int h=end-top,fill=(int)Math.Round(level*h);
                RectangleFill(cx-px(24),top,px(48),h,0x5b2b2a);
                RectangleFill(cx-px(20),top,px(40),h,0xdc7b05);
                RectangleFill(cx-px(16),top,px(32),h,0xb14e05);
                RectangleFill(cx-px(12),top,px(24),h,0xffd789);
                RectangleFill(cx-px(12),end-fill,px(24),fill,
                    level<0.3?0xf73200:level>0.6?0x28ef00:0xfffd00);
                RectangleFill(cx-px(16),bottom-px(4),px(32),px(4),0x5b2b2a);
                if(v.Energy().HasValue) throw new Exception("bar without E");
                RectangleFill(cx-px(10),top-px(42),px(20),px(26),0x5b2b2a);
                for(int j=0;j<3;j++)
                    RectangleFill(cx-px(6),top-px(40-8*j),px(12),px(4),0xfbf900);
                double? read=v.Energy();
                if(!read.HasValue || Math.Abs(read.Value-level)>0.015)
                    throw new Exception("energy "+s+" "+height+" "+level+" got "+read);
                RectangleFill(cx+px(12),top,px(12),h,0x101010);
                if(v.Energy().HasValue) throw new Exception("occluded meter");
                cases++;
            }
            Console.WriteLine("energy, variable HUD scale, extended height, occlusion and no E: "+cases);
        }
        static void RainCoast()
        {
            int cases=0, rescued=0;
            foreach(double s in new[]{0.75,0.9,1,1.1,1.25,1.5})
            foreach(int red in new[]{68,57,38,1})
            foreach(int background in new[]{0x091836,0x4c6192})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(280-(int)(94*s),320,193,1868,47,12,4*s);
                LateTint(red);
                Track t;
                if(!v.Cast(out t) || !t.Light.RainTint) throw new Exception("rainy coast cast "+red);
                int top=t.Top-(int)(134*t.Scale), left=t.X-(int)(166*t.Scale);
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=background;
                Sample(left,top,31,1870,73,49,4*t.Scale,0.8);
                LateTint(red);
                // Simulate a second light over one part of the translucent
                // catch card. The log supplies the rim, not the card pixels.
                for(int y=top;y<top+90*s;y++)
                for(int x=0;x<v.W;x++)
                {
                    int k=y*v.W+x,p=v.Pixels[k];
                    v.Pixels[k]=(Math.Min(255,(p>>16)+58)<<16)|(p&65535);
                }
                if(!v.CatchCard(t)) throw new Exception("rainy coast card "+red+" "+s+" "+background);
                if(v.RainCard) rescued++;
                RectangleFill(left,top+(int)(60*s),(int)(146*s),(int)(90*s),0x737ab1);
                if(v.CatchCard(t)) throw new Exception("rainy coast missing frame");
                cases++;
            }
            if(rescued<cases/2) throw new Exception("rain fallback not exercised");
            Console.WriteLine("rainy coast card and no-frame negatives {0}, fallback {1}",cases,rescued);
        }
        static void CaveTint(int mode)
        {
            // Synthetic colour casts, including a horizontal light gradient.
            // The failed casts in Test11 did not supply a usable palette.
            for(int i=0;i<v.Pixels.Length;i++)
            {
                int p=v.Pixels[i];
                if(p==0) continue;
                int loss=mode==2?(i%v.W)/5:0;
                int r=Math.Max(0,(p>>16)-(mode==0?171:mode==1?120:65)-loss);
                int g=Math.Max(0,((p>>8)&255)-(mode==0?72:mode==1?19:55)-loss/2);
                int b=Math.Min(255,(p&255)+(mode==1?147:25));
                v.Pixels[i]=(r<<16)|(g<<8)|b;
            }
        }
        static void Mine20()
        {
            int n=0;
            foreach(double s in new[]{0.75,0.90,1,1.1,1.25,1.5})
            foreach(int background in new[]{0x4285b1,0x403628,0x242639})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                int left=280-(int)(94*s);
                Sample(left,320,193,1868,47,12,4*s);
                RectangleFill(left+(int)Math.Ceiling(12*s),320+(int)Math.Ceiling(12*s),
                    (int)(140*s),(int)(24*s),0x26ff00);
                MineShade(84);
                Track t; int x,y;
                if(!v.Cast(out t) || t.Light.Rim!=0x882700 || Math.Abs(v.Power(t)-140.0/164)>0.025)
                    throw new Exception("mine20 cast "+s+" "+v.Power(t));
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(t.X-(int)(15*s),t.Top+(int)(33*s),395,497,3,8,5*s);
                MineShade(84);
                if(!v.Bite(t,out x,out y)) throw new Exception("mine20 bite "+s);
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=background;
                if(v.CatchCard(t)) throw new Exception("mine20 false card");
                Sample(t.X-(int)(166*t.Scale),t.Top-(int)(134*t.Scale),31,1870,73,49,4*t.Scale,0.8);
                MineShade(84);
                if(!v.CatchCard(t)) throw new Exception("mine20 missed card "+s+" background "+background);
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=background;
                int leftCard=t.X-(int)(166*t.Scale), topCard=t.Top-(int)(134*t.Scale);
                Sample(leftCard,topCard,31,1870,73,49,4*t.Scale,0.8);
                int paperX=t.X-(int)(142*s);
                RectangleFill(paperX,topCard+(int)(5*s),(int)(240*s),(int)(11*s),0xf6eadd);
                RectangleFill(paperX,topCard+(int)(152*s),(int)(240*s),(int)(21*s),0xa8a2d2);
                RectangleFill(paperX,topCard+(int)(175*s),(int)(240*s),(int)(6*s),0x222144);
                if(!v.CatchCard(t)) throw new Exception("mine20 gradient "+s);
                RectangleFill(leftCard,topCard+(int)(60*s),(int)(145*s),(int)(90*s),0xaaa5d6);
                if(v.CatchCard(t)) throw new Exception("gradient without wooden frame");
                n++;
            }
            Console.WriteLine("mine 20 observed rim, estimated blue loss, bite and catch card {0} cases",n);
        }
        static void MineShade(int loss)
        {
            Darken(loss);
            for(int j=0;j<v.Pixels.Length;j++)
                v.Pixels[j]=(v.Pixels[j]&0xffff00)|Math.Max(0,(v.Pixels[j]&255)-loss);
        }
        static void CaveChecks()
        {
            int cases=0;
            foreach(double s in new[]{0.75,0.90,1,1.1,1.25,1.5,2})
            foreach(int mode in new[]{0,1,2})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                int left=93,top=315;
                Sample(left,top,193,1868,47,12,4*s);
                RectangleFill(left+(int)Math.Ceiling(12*s),top+(int)Math.Ceiling(12*s),
                    (int)(133*s),(int)(24*s),0x2aff00);
                CaveTint(mode);
                Track t; int x,y;
                if(!v.Cast(out t) || !t.Light.Geometric || Math.Abs(t.X-left-94*s)>2 ||
                    Math.Abs(t.Top-top-4*s)>2 || Math.Abs(v.Power(t)-133.0/164)>0.03)
                    throw new Exception("cave meter "+s+" mode="+mode+" x="+t.X+" y="+t.Top+" fill="+v.Power(t));
                Vision crop=new Vision(v.W,200);
                int skipped=top+(int)Math.Round(8*s);
                Array.Copy(v.Pixels,skipped*v.W,crop.Pixels,0,crop.Pixels.Length);
                Track partial;
                if(!crop.Cast(out partial) || Math.Abs(partial.Top+skipped-t.Top)>2 ||
                    Math.Abs(crop.Power(partial)-133.0/164)>0.03)
                    throw new Exception("clipped cave meter "+s+" mode="+mode);
                RectangleFill(left,top,(int)Math.Ceiling(12*s),(int)Math.Ceiling(48*s),0);
                Track other;
                if(v.Cast(out other)) throw new Exception("missing cave cap "+s);
                foreach(int offset in new[]{0,10,18})
                {
                    Array.Clear(v.Pixels,0,v.Pixels.Length);
                    Sample(t.X-(int)(15*s),t.Top+(int)((33-offset)*s),395,497,3,8,(5-offset*0.02)*s);
                    CaveTint(mode);
                    if(!v.Bite(t,out x,out y) || Math.Abs(x-t.X+7*s)>6*s)
                        throw new Exception("cave marker "+s+" mode="+mode+" offset="+offset);
                    Array.Clear(v.Pixels,0,v.Pixels.Length);
                    Sample(t.X-(int)(15*s),t.Top+(int)((33-offset)*s),395,497,3,6,5*s);
                    Sample(t.X+(int)(40*s),t.Top+(int)((33-offset)*s),395,497,3,8,5*s);
                    CaveTint(mode);
                    if(v.Bite(t,out x,out y)) throw new Exception("missing dot or neighbour in cave");
                    cases++;
                }
            }
            Console.WriteLine("cave geometry, tint, light gradient, nearby player and missing dot {0} cases",cases);
        }
        static void Treasure()
        {
            int cases=0, failed=0;
            foreach(double s in new double[]{0.75,1,1.25,1.5})
            foreach(int pos in new int[]{140,260,340,400})
            foreach(int dy in new int[]{-100,-84,-35,0,35,84,100})
            foreach(double alpha in new double[]{0.25,1})
            {
                int cx=50+(int)(86*s), top=47+(int)(12*s);
                int left=cx-(int)(18*s), by=top+(int)(pos*s);
                int chest=pos+60+dy, fish=pos+(dy>0?26:94);
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(50,47,644,1999,38,150,4*s);
                Sample(left,by,682,2078,9,2,4*s,alpha);
                Sample(left,by+(int)(8*s),682,2081,9,1,4*s,alpha,(int)(104*s));
                Sample(left,by+(int)(112*s),682,2085,9,2,4*s,alpha);
                Sample(cx-(int)(20*s),top+(int)((chest-24)*s),638,1865,20,24,2*s);
                Sample(cx-(int)(20*s),top+(int)((fish-20)*s),614,1840,20,20,2*s);
                Track t; Reading r=new Reading(); cases++;
                if(!v.Locate(out t) || !v.Read(t,out r) || Math.Abs(r.Chest-chest)>6 ||
                   Math.Abs(r.Center-pos-60)>10 || Math.Abs(r.Fish-fish)>6)
                {
                    if(++failed<7) Console.WriteLine("chest s={0} pos={1} dy={2} chest={3} bar={4} height={5} fish={6}",s,pos,dy,r.Chest,r.Center,r.Height,r.Fish);
                }
            }
            Console.WriteLine("chest scenes {0}, failed {1}",cases,failed);
            if(failed>0) throw new Exception("treasure scenes");
            Guide guide=new Guide();
            Reading obs=new Reading{Center=306,Height=120,Fish=300,Chest=363};
            for(int i=0;i<40;i++) guide.Step(obs,1+i*0.03);
            if(guide.ChestBias!=0) throw new Exception("chest disabled");
            guide.AllowChest=true;
            guide.Step(obs,2.2);
            if(guide.ChestBias<1 || guide.ChestBias>24) throw new Exception("safe nearby chest");
            obs.Chest=420;
            for(int i=1;i<=8;i++) guide.Step(obs,2.2+i*0.03);
            if(guide.ChestBias!=0) throw new Exception("far chest");
            obs.Chest=363;
            for(int i=9;i<=16;i++) guide.Step(obs,2.2+i*0.03);
            if(guide.ChestBias==0) throw new Exception("chest reacquisition");
            obs.Fish=278; guide.Step(obs,2.71);
            if(guide.ChestBias!=0) throw new Exception("fast fish");
            obs.Fish=300;
            for(int i=0;i<60;i++) guide.Step(obs,2.74+i*0.03);
            if(guide.ChestBias!=0) throw new Exception("fast fish lockout");
            obs.Height=200; obs.Center=346;
            guide.Step(obs,4.54);
            if(guide.Filtered.Height!=120 || Math.Abs(guide.Filtered.Center-306)>3) throw new Exception("false lower edge");
            obs.Center=266; guide.Step(obs,4.57);
            if(guide.Filtered.Height!=120 || Math.Abs(guide.Filtered.Center-306)>3) throw new Exception("false upper edge");
            foreach(int goal in new int[]{363,249,440})
            {
                guide.Reset();
                double y=306,velocity=0;
                bool[] command=new bool[360];
                int covered=0;
                for(int i=0;i<command.Length;i++)
                {
                    obs=new Reading { Fish=300,Center=Math.Round(y),Height=120,Chest=i>60?goal:0 };
                    command[i]=guide.Step(obs,i/60.0);
                    if(Math.Abs(y-306)>46) throw new Exception("left fish for chest");
                    if(i>60 && Math.Abs(y-goal)<=40) covered++;
                    if(i<5) continue;
                    velocity+=command[i-5]?-0.15:0.15;
                    y+=velocity;
                }
                if(goal==440?covered>0:covered<230) throw new Exception("shared coverage "+goal+" "+covered);
            }
            Console.WriteLine("chest policy and contaminated edges OK");
            ActiveTreasure();
            ActiveOverlap();
            SettledRun();
            ReturnAfterRun();
        }
        static void RectangleFill(int x,int y,int w,int h,int color)
        {
            for(int j=0;j<h;j++) for(int i=0;i<w;i++) v.Pixels[(y+j)*v.W+x+i]=color;
        }
        static void ProgressChecks()
        {
            int cases=0;
            foreach(double s in new double[]{0.75,0.9,1,1.1,1.25,1.5})
            foreach(double fish in new double[]{0.04,0.25,0.49,0.5,0.68,0.81,0.99})
            foreach(int fill in new int[]{0,4,15,28,38})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(50,47,644,1999,38,150,4*s);
                int cx=50+(int)(86*s),top=47+(int)(12*s);
                int left=cx-(int)(18*s), by=top+(int)(320*s);
                Sample(left,by,682,2078,9,2,4*s,0.7);
                Sample(left,by+(int)(8*s),682,2081,9,1,4*s,0.7,(int)(104*s));
                Sample(left,by+(int)(112*s),682,2085,9,2,4*s,0.7);
                Sample(cx-(int)(20*s),top+(int)(180*s),638,1865,20,24,2*s);
                Sample(cx-(int)(20*s),top+(int)(360*s),614,1840,20,20,2*s);
                // Geometry relative to the outer UI, independent of Locate().
                int tint=(Math.Min(255,(int)(510*(1-fish)))<<16)|(Math.Min(255,(int)(510*fish))<<8);
                int gx=50+(int)(128*s),gy=47+(int)((8+(int)(580*(1-fish)))*s);
                RectangleFill(gx,gy,(int)(16*s),(int)((int)(580*fish)*s),tint);
                int bx=50+(int)(68*s), by2=47+(int)(192*s);
                RectangleFill(bx,by2,(int)(fill*s),(int)(8*s),0xffa500);
                Track t; Reading r=new Reading();
                if(!v.Locate(out t) || !v.Read(t,out r) || !r.FishProgress.HasValue ||
                    Math.Abs(r.FishProgress.Value-fish)>0.01 ||
                    (fill==0?r.ChestProgress.HasValue:Math.Abs((r.ChestProgress??-1)-fill/40.0)>0.045))
                    throw new Exception("gauge "+s+" "+fish+"/"+fill+" got "+r.FishProgress+"/"+r.ChestProgress+" anchor "+t.X+","+t.Top+" chest "+r.Chest);
                if(fish==0.81 && fill==38)
                {
                    int d=(int)Math.Ceiling(40*t.Scale), above=(int)Math.Ceiling(8*t.Scale);
                    foreach(bool clipped in new[]{false,true})
                    {
                        var crop=new Vision(d+(int)Math.Ceiling((clipped?40:64)*t.Scale),above+(int)Math.Ceiling(598*t.Scale));
                        for(int j=0;j<crop.H;j++)
                            Array.Copy(v.Pixels,(t.Top-above+j)*v.W+t.X-d,crop.Pixels,j*crop.W,crop.W);
                        var local=new Track{X=d,Top=above,Scale=t.Scale};
                        if(!crop.Read(local,out r) || r.FishProgress.HasValue==clipped || !r.ChestProgress.HasValue)
                            throw new Exception("clipped gauge "+s+" "+clipped);
                    }
                    RectangleFill(gx,gy,(int)(16*s),(int)(457*s),0x60df16);
                    RectangleFill(gx,gy+(int)(457*s),(int)(16*s),(int)(16*s),0x333333);
                    RectangleFill(gx,gy+(int)(468*s),(int)(16*s),(int)(2*s),0xdc7b05);
                    RectangleFill(gx,gy+(int)(114*s),(int)(16*s),(int)(3*s),0x666666);
                    if(!v.Read(t,out r) || Math.Abs((r.FishProgress??-1)-fish)>0.01)
                        throw new Exception("covered gauge "+s);
                }
                RectangleFill(gx,gy,(int)(16*s),(int)((int)(580*fish)*s),fish>0.5?0xff0000:0x00ff00);
                RectangleFill(bx,by2,(int)(40*s),(int)(8*s),0x777777);
                RectangleFill(bx,by2,(int)(37*s),1,0xffa500);
                if(!v.Read(t,out r) || r.FishProgress.HasValue || r.ChestProgress.HasValue)
                    throw new Exception("accepted wrong tint or stray orange");
                cases++;
            }
            Console.WriteLine("progress meters, wrong tint and stray orange {0} scenes",cases);
            foreach(string mode in new[]{"low","finish","lost","blocked","budget","dart"})
            {
                var g=new Guide{AllowChest=true,SeekChest=true,UseKalman=true};
                int first=-1;
                for(int i=0;i<420;i++)
                {
                    var r=new Reading{Fish=400,Center=406,Height=128,Chest=150,FishProgress=0.80};
                    if(mode=="blocked") r.FishProgress=0.48;
                    if(first>=0)
                    {
                        int j=i-first;
                        r.Center=150; r.ChestProgress=Math.Min(0.95,j/125.0);
                        if(mode=="finish" && j>=120) {r.ChestProgress=null; r.Chest=0;}
                        if(mode=="low" && j>=105) r.FishProgress=0.40;
                        if(mode=="lost" && j>=105) r.FishProgress=null;
                        if(mode=="dart" && j>=105) r.Fish=365;
                    }
                    g.Step(r,i/60.0);
                    if(g.Seeking && first<0) first=i;
                    if(first>=0 && i-first==103 && !g.Seeking) throw new Exception("abandoned fill "+mode+" "+g.ReturnReason);
                    if(first>=0 && !g.Seeking) break;
                }
                string reason=mode=="low"?"low-fish":mode=="finish"?"fill-ended":mode=="lost"?"gauge-lost":mode;
                if(mode=="blocked"?first>=0:first<0 || first>95 || g.ReturnReason!=reason)
                    throw new Exception("measured trip "+mode+" "+first+" "+g.ReturnReason);
            }
            Console.WriteLine("measured reserve, near-full chest, stale gauge, low fish, dart and timeout OK");
        }
        static void ActiveTreasure()
        {
            foreach(int controller in new int[]{0,1})
            foreach(int box in new int[]{80,210,295,470})
            foreach(int lag in new int[]{3,5,7})
            {
                Guide g=new Guide{AllowChest=true,SeekChest=true,UseKalman=(controller&1)!=0};
                double fish=box<300?412:143, y=fish+6, vBar=0;
                int excursions=0, covered=0, masked=0;
                bool[] keys=new bool[720];
                for(int i=0;i<keys.Length;i++)
                {
                    bool before=g.Seeking;
                    Reading r=new Reading{Fish=fish,Center=Math.Round(y),Height=136,Chest=i>120?box:0};
                    // A confirmed chest hides part of the leading green edge.
                    bool mask=before && Math.Abs(y-box)<78 && masked<3;
                    if(mask)
                    {
                        r.Center+=Math.Sign(y-box)*12;
                        r.Height-=24; masked++;
                    }
                    keys[i]=g.Step(r,i/60.0);
                    if(mask && !g.Seeking) throw new Exception("chest masking forced early return");
                    if(g.Seeking && !before)
                    {
                        excursions++;
                        if(i<180 || i>=270) throw new Exception("treasure timing "+i);
                    }
                    if(Math.Abs(y-box)<54) covered++;
                    if(i<lag) continue;
                    vBar+=(keys[i-lag]?-1:1)*(Math.Abs(y-fish-6)<54?0.15:0.25);
                    y+=vBar;
                    if(y<68 || y>500) { y=Math.Max(68,Math.Min(500,y)); vBar*=-2.0/3; }
                }
                if(excursions!=1 || masked!=3 || covered<75 || Math.Abs(y-fish-6)>30 || g.Seeking)
                    throw new Exception("active treasure "+box+" lag "+lag+" covered "+covered+" end "+y+" "+g.ReturnReason);
            }
            foreach(bool kf in new bool[]{false,true})
            foreach(string mode in new string[]{"fast","dart","lost","bad-bar"})
            {
                Guide g=new Guide{AllowChest=true,SeekChest=true,UseKalman=kf};
                bool tried=false;
                for(int i=0;i<400;i++)
                {
                    var r=new Reading { Fish=400,Center=406,Height=128,Chest=150 };
                    if(mode=="fast" && i==50 || mode=="dart" && i==290) r.Fish=370;
                    if(mode=="lost" && i>=290) r.Chest=0;
                    if(mode=="bad-bar" && i>=290) r.Height=200;
                    g.Step(r,i/60.0);
                    tried|=g.Seeking;
                    if(g.Seeking && (mode=="fast" || i>=301)) throw new Exception("failed abort "+mode);
                }
                if(tried!=(mode!="fast")) throw new Exception("treasure gating "+mode);
            }
            Console.WriteLine("active treasure, return, fast fish, sudden dart and target loss OK");
        }
        static void ActiveOverlap()
        {
            foreach(int dir in new[]{-1,1})
            foreach(int lag in new[]{3,5,7})
            {
                var g=new Guide{UseKalman=true,AllowChest=true,SeekChest=true};
                double y=306,v=0,box=306+dir*108;
                int shared=0,contact=0;
                bool[] keys=new bool[200];
                for(int i=0;i<keys.Length;i++)
                {
                    // A 6px alternating change in the visible icon used to reset confirmation.
                    var r=new Reading{Fish=300,Center=Math.Round(y),Height=168,
                        Chest=i>=30?box+(i%2==0?3:-3):0,FishProgress=0.52};
                    keys[i]=g.Step(r,i/60.0);
                    if(g.ChestDecision=="share" && dir*g.ChestBias>25) shared++;
                    if(g.Seeking || Math.Abs(y-306)>70) throw new Exception("left fish during overlap");
                    if(Math.Abs(y-box)<74) contact++;
                    if(i<lag) continue;
                    v+=keys[i-lag]?-0.15:0.15;
                    y+=v;
                }
                if(shared<150 || contact<100) throw new Exception("failed joint coverage "+shared+" "+contact);
            }
            var guard=new Guide{AllowChest=true,SeekChest=true,UseKalman=true};
            for(int i=0;i<150;i++)
            {
                var r=new Reading{Fish=300,Center=306,Height=168,
                    FishProgress=0.72,Chest=i%2==0?480:510};
                guard.Step(r,i*0.02);
                if(guard.Seeking || guard.ChestBias!=0) throw new Exception("unstable icon");
            }
            if(guard.ChestDecision!="icon") throw new Exception("icon diagnostic");
            Console.WriteLine("active overlap, icon jitter, unstable target and delayed controls OK");
        }
        static void SettledRun()
        {
            foreach(bool kf in new bool[]{false,true})
            foreach(string mode in new[]{"dart","lost","low","late","missing","repeat","jump","very-fast",
                "passive","unsettled","short","gap","early","far-low"})
            {
                var g=new Guide{UseKalman=kf,AllowChest=true,SeekChest=mode!="passive"};
                bool secondRun=mode=="repeat" || mode=="short" || mode=="gap";
                bool shouldTry=mode=="dart" || mode=="lost" || mode=="jump" || mode=="very-fast" || secondRun || mode=="early";
                int trip=-1;
                for(int i=0;i<250;i++)
                {
                    // After the opening run some fish dart again at 1.52-1.80s.
                    double y=460-Math.Min(i,25)*(mode=="very-fast"?6.4:4);
                    if(secondRun && i>75) y-=Math.Min(i-75,15)*4;
                    if(mode=="jump" && i==99) y-=25;
                    if(mode=="unsettled") y+=Math.Abs(i%40-20)*2;
                    if(mode=="gap" && i>=115 && i<120) continue;
                    var r=new Reading{Fish=y,Center=y+6,Height=mode=="short"?112:168,Chest=i>=100?520:0};
                    if(mode=="far-low" && i>=100) r.Chest=40;
                    if(mode!="missing") r.FishProgress=mode=="low"?0.57:mode=="late"?0.95:
                        mode=="early"?0.60:mode=="far-low"?0.64:0.70;
                    if(trip>=0)
                    {
                        if(i==trip+1 && mode=="dart") r.Fish-=25;
                        if(i<=trip+6 && mode=="lost") r.FishProgress=null;
                        if(i==trip+1 && mode!="dart" && mode!="lost") r.FishProgress=mode=="early"?0.40:0.46;
                    }
                    g.Step(r,i*0.020);
                    if(g.Seeking && trip<0)
                    {
                        int earliest=mode=="gap"?150:mode=="short"?130:mode=="repeat"?120:mode=="jump"?130:103;
                        if(!g.RecoveredRun || i<earliest || i>earliest+15 || !shouldTry)
                            throw new Exception("unsafe recovery "+mode+" at "+i);
                        trip=i;
                    }
                    if(trip>=0 && i>=trip+(mode=="lost"?6:1) && g.Seeking)
                        throw new Exception("late return or second trip "+mode);
                }
                string reason=mode=="dart"?"dart":mode=="lost"?"gauge-lost":"low-fish";
                if(shouldTry && (trip<0 || g.ReturnReason!=reason))
                    throw new Exception("expected one guarded trip "+mode);
            }
            Console.WriteLine("settled fish, repeat darts, gaps, short bars and early return guards OK");
        }
        // Closed-loop check: start like the 212px bar in the 22:18 trace,
        // then move the simulated bar only by the controller's delayed input.
        static void ReturnAfterRun()
        {
            foreach(int lag in new[]{3,5,7})
            foreach(bool bolt in new[]{false,true})
            {
                var g=new Guide{UseKalman=true,AllowChest=true,SeekChest=true};
                bool[] keys=new bool[450];
                double y=462,v=0,level=0.33;
                int first=-1,back=-1,cover=0;
                for(int i=0;i<keys.Length;i++)
                {
                    int elapsed=first<0?0:i-first;
                    double fish=503-Math.Min(i,36)*6;
                    if(bolt) fish-=Math.Min(26,Math.Max(0,elapsed-85))*6;
                    bool inside=Math.Abs(y-fish-6)<=92;
                    level=Math.Min(1,level+(inside?0.002:-0.0025));
                    if(level<=0) throw new Exception("simulated fish lost");
                    if(i>=159 && Math.Abs(y-523)<96) cover++;
                    var r=new Reading{Fish=fish,Center=Math.Round(y),Height=212,
                        Chest=i>=159?523:0,FishProgress=level};
                    keys[i]=g.Step(r,i/60.0);
                    if(g.Seeking && first<0) first=i;
                    if(first>=0 && !g.Seeking && back<0) back=i;
                    if(back>=0 && g.Seeking) throw new Exception("second trip");
                    if(i<lag) continue;
                    v+=(keys[i-lag]?-1:1)*(inside?0.15:0.25);
                    y+=v;
                    if(y<106 || y>462) { y=Math.Max(106,Math.Min(462,y)); v*=-2.0/3; }
                }
                if(first<0 || !g.RecoveredRun || back<0 || cover<1 || !bolt && cover<75 ||
                    bolt && (g.ReturnReason!="dart" || back-first>90) || Math.Abs(y-(bolt?137:293))>40)
                    throw new Exception("return after run: "+lag+" "+bolt+" "+first+" "+back+" "+cover+" "+y);
            }
            Console.WriteLine("delayed bar after hard run: chest contact and fish recovery OK");
        }
        static void PierChecks()
        {
            var pier=new Vision(1920,1017);
            int[] stamp=null;
            for(int phase=0;phase<3;phase++)
            {
                for(int row=0;row<12;row++)
                for(int col=0;col<20;col++)
                {
                    bool dock=row>=3 && row<9 && col>=7 && col<13;
                    int x=(col+3)*pier.W/26,y=(row+3)*pier.H/18;
                    for(int j=-1;j<=1;j++)
                    for(int i=-1;i<=1;i++)
                    {
                        int wave=((phase+i+j)&1)==0?0x0068b0:0x009ddd;
                        pier.Pixels[(y+j*5)*pier.W+x+i*5]=dock?(phase==2?0xfdb862:0x693610):wave;
                    }
                }
                if(phase==0) stamp=pier.Scene();
                else if(pier.Similar(stamp)!=(phase==1)) throw new Exception("pier phase "+phase);
            }
            if(pier.Similar(null)) throw new Exception("no scene reference");
            Console.WriteLine("animated water, changed pier centre and missing reference OK");
        }
        static void TurnChecks()
        {
            foreach(int sign in new[]{-1,1})
            foreach(int height in new[]{120,176})
            foreach(int chest in new[]{0,180})
            {
                var guide=new Guide{UseKalman=true};
                var r=new Reading{Height=height,Chest=chest};
                int inward=0;
                // Supply a dart, a delayed bar, then a fixed observed centre.
                for(int i=0;i<90;i++)
                {
                    r.Fish=278+sign*Math.Min(160,i*8);
                    r.Center=284+sign*Math.Min(160,Math.Max(0,(i-14)*5));
                    bool up=guide.Step(r,1+i/60.0);
                    if(i>60 && up==(sign>0)) inward++;
                }
                if((inward>19)!=(height==176 && chest==0)) throw new Exception("turn reserve");
                guide.Reset();
                var fresh=new Guide{UseKalman=true};
                for(int i=0;i<30;i++)
                    if(guide.Step(r,3+i/60.0)!=fresh.Step(r,3+i/60.0))
                        throw new Exception("turn state carried over");
            }
            Console.WriteLine("both dart directions, short bar, treasure and reset OK");
        }
        static void KalmanChecks()
        {
            var kf=new FishKalman();
            kf.Start(300);
            double y=300, velocity=0;
            for(int i=0;i<140;i++)
            {
                double dt=i%2==0?0.017:0.032;
                y+=(i<70?1:-1)*120*dt;
                velocity=kf.Update(y,dt);
                if(double.IsNaN(velocity) || Math.Abs(velocity)>520) throw new Exception("KF finite bound");
                if(i==69 && velocity<60 || i==78 && velocity>-60) throw new Exception("KF reversal");
            }
            kf.Start(520);
            if(kf.Update(520,0.029)!=0) throw new Exception("KF restart");
            var g=new Guide{UseKalman=true};
            var r=new Reading{Fish=140,Center=380,Height=104};
            g.Step(r,1); r.Fish=400; g.Step(r,1.035);
            r.Fish=512; r.Center=516;
            if(g.Step(r,1.3)) throw new Exception("KF stale velocity");
            Console.WriteLine("KF uneven frame intervals, reversal, reset and stale observation OK");
        }
        public static void Run(byte[] bytes,int w)
        {
            var blank=new Vision(1920,1017);
            blank.Pixels[0]=0xffffff;
            blank.Pixels[508*1920+960]=unchecked((int)0xff000000);
            if(!blank.BlackFrame()) throw new Exception("alpha-only black frame");
            blank.Pixels[508*1920+960]=0x010001;
            if(blank.BlackFrame()) throw new Exception("dark but valid frame");
            Console.WriteLine("1920x1017 black surface and dark scene OK");
            width=w; data=bytes;
            int n=0, missed=0, wrong=0;
            double worst=0;
            Track t;
            int x,y;
            if(v.Locate(out t)||v.Cast(out t)||v.Bite(t,out x,out y)) throw new Exception("empty screen");
            Mine20();
            Array.Clear(v.Pixels,0,v.Pixels.Length);
            int[] stamp=v.Scene();
            if(!v.Similar(stamp)) throw new Exception("same scene");
            for(int i=0;i<v.Pixels.Length;i++) v.Pixels[i]=0xffffff;
            if(v.Similar(stamp)) throw new Exception("changed scene");
            int hits=0;
            foreach(double zoom in new double[]{0.75,0.90,1.0,1.1,1.25,1.5})
            {
                t=new Track{X=260,Top=140,Scale=zoom};
                for(int frame=0;frame<45;frame++)
                {
                    Array.Clear(v.Pixels,0,v.Pixels.Length);
                    int left=t.X-(int)(15*zoom)+(frame%3-1);
                    int top=t.Top+(int)((33-0.5*frame)*zoom);
                    Sample(left,top,395,497,3,8,(5-frame*0.01)*zoom);
                    if(v.BiteScore(t,out x,out y)>=21) hits++;
                }
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(252,180,395,497,3,6,5*zoom);
                if(v.Bite(t,out x,out y)) throw new Exception("missing dot");
            }
            Console.WriteLine("rising bite marker {0}/270",hits);
            if(hits<265) throw new Exception("rising bite marker");
            foreach(double u in new double[]{3.6,4,4.8,5,5.5,6.25,7.5})
            {
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(26,140,193,1868,47,12,Math.Max(3,u*0.8));
                if(!v.Cast(out t)) throw new Exception("cast "+u);
                if(v.Power(t)>0.02) throw new Exception("empty meter");
                v.Pixels[(t.Top+(int)Math.Round(18*t.Scale))*v.W+t.X+(int)Math.Round(58*t.Scale)]=0x22ee00;
                if(v.Power(t)>0.02) throw new Exception("stray green pixel");
                foreach(double fraction in new double[]{0.05,0.40,0.86,0.92,0.99,1})
                {
                    int start=t.X-(int)Math.Round(82*t.Scale);
                    for(int j=10;j<=27;j++)
                    for(int i=0;i<(int)(fraction*164*t.Scale);i++)
                        v.Pixels[(t.Top+(int)Math.Round(j*t.Scale))*v.W+start+i]=
                            ((int)(255*(1-fraction))<<16)+((int)(255*fraction)<<8);
                    if(Math.Abs(v.Power(t)-fraction)>0.015) throw new Exception("meter width "+u+" "+fraction);
                }
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(360,200,395,497,3,8,u);
                if(v.Bite(t,out x,out y)) throw new Exception("other player "+u);
                Sample(t.X-12,200,395,497,3,8,u);
                if(!v.Bite(t,out x,out y)) throw new Exception("bite "+u);
                t.X=280; t.Top=300;
                if(v.CatchCard(t)) throw new Exception("false catch card");
                for(int j=0;j<v.Pixels.Length;j++) v.Pixels[j]=0x4285b1;
                Sample(t.X-(int)(166*t.Scale),t.Top-(int)(134*t.Scale),31,1870,73,49,4*t.Scale,0.8);
                if(!v.CatchCard(t)) throw new Exception("catch card "+u);
            }
            Evening();
            Sunset();
            LateNight();
            NightPier();
            EnergyMeter();
            RainCoast();
            Rain();
            CaveChecks();
            Treasure();
            ProgressChecks();
            PierChecks();
            TurnChecks();
            KalmanChecks();
            foreach(double s in new double[]{0.75,0.8,0.9,1,1.05,1.1,1.25,1.5})
            foreach(int pos in new int[]{0,45,136,335,400,442,472})
            foreach(int fish in new int[]{24,155,355,510,568})
            foreach(int boss in new int[]{0,1})
            foreach(double alpha in new double[]{0.25,0.51,1})
            {
                int bar=96;
                int cx=50+(int)(86*s), top=47+(int)(12*s);
                int left=cx-(int)(18*s);
                int by=top+(int)(pos*s);
                Array.Clear(v.Pixels,0,v.Pixels.Length);
                Sample(50,47,644,1999,38,150,4*s);
                Sample(left,by,682,2078,9,2,4*s,alpha);
                Sample(left,by+(int)(8*s),682,2081,9,1,4*s,alpha,(int)((bar-16)*s));
                Sample(left,by+(int)((bar-8)*s),682,2085,9,2,4*s,alpha);
                Sample(cx-(int)(20*s),top+(int)((fish-20)*s),614+20*boss,1840,20,20,2*s);
                n++;
                Reading r;
                if(!v.Locate(out t)||!v.Read(t,out r))
                {
                    if(++missed<=5) Console.WriteLine("miss s={0} pos={1} f={2} a={3} t={4}",s,pos,fish,alpha,t.Scale);
                    continue;
                }
                double err=Math.Max(Math.Abs(r.Fish-fish),Math.Abs(r.Center-pos-bar/2));
                if(r.Chest>0) throw new Exception("false chest");
                if(err>10 && ++wrong<=5) Console.WriteLine("error s={0} pos={1} f={2} a={3} read={4:F1}/{5:F1}",s,pos,fish,alpha,r.Fish,r.Center);
                worst=Math.Max(err,worst);
            }
            Console.WriteLine("frames={0} missed={1} errors>10px={2} max={3:F1}px",n,missed,wrong,worst);
            if(missed+wrong>0) throw new Exception("tracking");
            foreach(bool useKF in new bool[]{false,true})
            for(int mode=0;mode<3;mode++)
            {
                Guide guide=new Guide{UseKalman=useKF};
                double pos=472, speed=0;
                int inside=0;
                for(int i=0;i<600;i++)
                {
                    double target=mode==0?568:mode==1?Math.Max(100,552-i*1.6):332+210*Math.Cos(i*0.02);
                    Reading r=new Reading { Center=Math.Round(pos)+48, Fish=target, Height=96 };
                    bool up=guide.Step(r,i/60.0);
                    bool ok=(target>=pos+8 && target<=pos+76) || (pos>=468 && target>=476);
                    if(ok) inside++;
                    if(up && (pos==0||pos==472)) speed=0;
                    speed+=(up?-1:1)*(ok?0.15:0.25);
                    pos+=speed;
                    if(pos<0||pos>472) { pos=Math.Max(0,Math.Min(pos,472)); speed*=-0.6667; }
                }
                Console.WriteLine("motion {0} KF={2}: {1}/600 frames inside",mode,inside,useKF);
                if(inside<540) throw new Exception("controller");
            }
        }
    }
}
