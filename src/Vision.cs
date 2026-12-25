using System;

namespace Pond
{
    public struct Track
    {
        public int X, Top;
        public double Scale;
        public Lighting Light;
    }

    // Estimate per-channel contrast and offset from two known border colours.
    // Default lighting leaves pixels unchanged, including unlit UI layers.
    public struct Lighting
    {
        public int Rim;
        public bool Geometric;
        int lossR,lossG,lossB;
        public static Lighting FromEdges(int rim,int dark)
        {
            // Approximate independent colour loss for the catch card. The
            // meter geometry and marker shape do not depend on this fit.
            int dr=220-(rim>>16),dg=123-((rim>>8)&255),db=42-(dark&255);
            // Both blue samples clip to zero in the mine. The darker one
            // only gives a lower bound. Use the other two channels if they
            // agree and neither of them has clipped on the bright border.
            if((rim&255)==0 && (dark&255)==0 && ((rim>>8)&255)>0 &&
                dr>=42 && Math.Abs(dr-dg)<=4) db=(dr+dg)/2;
            return new Lighting { Geometric=true,Rim=rim,lossR=dr,lossG=dg,lossB=db };
        }
        double r,g,b;
        // Evening can subtract a near-constant amount from red and green.
        // Once shadows clip to black, inverting their contrast is unstable.
        const int MaxDusk=210;
        int dusk;
        bool wetNight;
        public bool RainTint { get { return wetNight || (Rim!=0 && (Rim&255)>=40 && (Rim&255)<=65); } }
        static int Channel(int value) { return Math.Min(255,Math.Max(0,value)); }
        int Expected(int color)
        {
            if(Geometric)
                return (Channel((color>>16)-lossR)<<16) |
                    (Channel(((color>>8)&255)-lossG)<<8) | Channel((color&255)-lossB);
            if(wetNight)
            {
                // At night the shadow clips to zero. Anchor the forward
                // transform to the observed rim and inner edge instead.
                return (Channel((Rim>>16)+(int)(((color>>16)-220)*r))<<16) |
                    (Channel(((Rim>>8)&255)+(int)((((color>>8)&255)-123)*g))<<8) |
                    Channel((Rim&255)+(int)(((color&255)-5)*b));
            }
            if(dusk==0) return color;
            return (Math.Max(0,(color>>16)-dusk)<<16) |
                (Math.Max(0,((color>>8)&255)-dusk)<<8) | (color&255);
        }
        public bool Later(int amount,out Lighting result)
        {
            result=new Lighting();
            if(wetNight)
            {
                result=this;
                result.Rim=(Math.Max(0,(Rim>>16)-amount)<<16) |
                    (Math.Max(0,((Rim>>8)&255)-(int)(amount*0.62))<<8) | (Rim&255);
                return result.Rim!=Rim;
            }
            if(Rim==0 || (dusk==0 && Rim!=0xdc7b05)) return false;
            result.dusk=Math.Min(MaxDusk,dusk+amount);
            result.Rim=result.Expected(0xdc7b05);
            return result.dusk>dusk;
        }
        public bool Matches(int p,int color,int d)
        {
            int q=Expected(color);
            if(dusk==0 && !wetNight && !Geometric) p=Restore(p);
            if(wetNight && d>20) d=21;
            return Math.Abs((p&255)-(q&255))<=d && Math.Abs(((p>>8)&255)-((q>>8)&255))<=d &&
                Math.Abs((p>>16)-(q>>16))<=d;
        }
        public bool Fit(int rim,int dark,int inner)
        {
            dusk=220-(rim>>16);
            if(dusk>=1 && dusk<=MaxDusk && Matches(rim,0xdc7b05,5) && Matches(dark,0x5b2b2a,7))
            { Rim=rim; return true; }
            dusk=0;
            int dr=(rim>>16)-(dark>>16), dg=((rim>>8)&255)-((dark>>8)&255);
            int db=(dark&255)-(rim&255);
            int red=rim>>16, green=(rim>>8)&255;
            if(red<=98 && green<=80 && (rim&255)>=41 && (rim&255)<=59 &&
                (dark>>16)<=5 && ((dark>>8)&255)<=12 && db>=20 && db<=34 &&
                Math.Abs((inner&255)-(rim&255))<=4 && Math.Abs(green-11-red*0.62)<=10 &&
                Math.Abs((inner>>16)-Math.Max(0,red-34))<=6 &&
                Math.Abs(((inner>>8)&255)-Math.Max(0,green-36))<=6)
            {
                wetNight=true; Rim=rim;
                r=red>40?(red-(inner>>16))/43.0:0.8;
                g=green>42?(green-((inner>>8)&255))/45.0:0.8;
                b=db/37.0;
                return true;
            }
            if(dr<32 || dr>150 || dg<18 || dg>100 || db<7 || db>54 ||
                Math.Abs(dr/129.0-dg/80.0)>0.30 || Math.Abs(dg/80.0-db/37.0)>0.45) return false;
            Rim=rim;
            r=129.0/dr; g=80.0/dg; b=37.0/db;
            return true;
        }
        static int Clamp(double x) { return Math.Max(0,Math.Min(255,(int)(x+0.5))); }
        public int Restore(int p)
        {
            if(wetNight) return (Clamp(220+((p>>16)-(Rim>>16))/r)<<16) |
                (Clamp(123+(((p>>8)&255)-((Rim>>8)&255))/g)<<8) |
                Clamp(5+((p&255)-(Rim&255))/b);
            if(dusk>0) return (Math.Min(255,(p>>16)+dusk)<<16) |
                (Math.Min(255,((p>>8)&255)+dusk)<<8) | (p&255);
            if(Rim==0 || Rim==0xdc7b05) return p;
            return (Clamp(220+((p>>16)-(Rim>>16))*r)<<16)
                | (Clamp(123+(((p>>8)&255)-((Rim>>8)&255))*g)<<8)
                | Clamp(5+((p&255)-(Rim&255))*b);
        }
    }

    public struct Reading
    {
        public double Fish, Center, Height, Chest;
        // A missing fill is ambiguous (hidden, empty, or already collected).
        public double? FishProgress, ChestProgress;
    }

    // Packed 0xRRGGBB, coordinates relative to the current capture.
    public class Vision
    {
        public int W, H;
        public int[] Pixels;
        public Vision(int w, int h) { W = w; H = h; Pixels = new int[w*h]; }
        int At(int x, int y) { return Pixels[y*W+x] & 0xffffff; }
        // Some drivers return a successful copy containing only black pixels.
        // Ignore alpha and the edges where our status badge may be visible.
        public bool BlackFrame()
        {
            for(int row=2;row<=14;row++)
            for(int col=2;col<=22;col++)
                if(At(col*W/24,row*H/16)!=0) return false;
            return true;
        }
        static bool Near(int p, int color, int d)
        {
            return Math.Abs((p & 255)-(color & 255)) <= d
                && Math.Abs(((p>>8)&255)-((color>>8)&255)) <= d
                && Math.Abs(((p>>16)&255)-(color>>16)) <= d;
        }
        static bool Gold(int p) { return Near(p,0xe8ae4e,12); }
        static int Round(double v) { return (int)Math.Round(v); }

        // Find the HUD's base, then verify both rails and the yellow E.
        // The meter can grow in height and its scale need not match the cast.
        public double? Energy()
        {
            int left=Math.Max(0,W-220);
            for(int bottom=H;bottom>Math.Max(0,H-160);bottom--)
            for(int x=W-1;x>=left;x--)
            {
                if(!Near(At(x,bottom-1),0x5b2b2a,14)) continue;
                int right=x+1;
                while(x>=left && Near(At(x,bottom-1),0x5b2b2a,14)) x--;
                int width=right-x-1;
                if(width<20 || width>68) continue;
                double s=width/32.0;
                int cx=x+1+width/2, row=bottom-Round(32*s);
                if(row<0 || cx-Round(25*s)<0 || cx+Round(25*s)>=W) continue;
                if(!EnergyRails(cx,row,s)) continue;
                int end=bottom-Round(8*s), top=end, fill=0, empty=0;
                while(top>0 && end-top<520*s)
                {
                    int p=At(cx,top-1);
                    int r=p>>16,g=(p>>8)&255,b=p&255;
                    if(r>=210 && g>=147 && b>=78 && b<=173) empty++;
                    else if(b<70 && Math.Max(r,g)>=155 && empty<=2) fill++;
                    else break;
                    top--;
                }
                if(end-top<90*s || top<Round(48*s) ||
                    !EnergyRails(cx,top+Round(24*s),s) ||
                    !EnergyRails(cx,(top+end)/2,s)) continue;
                int letter=0;
                for(int i=0;i<5;i++)
                {
                    int p=At(cx-Round(2*s),top-Round((38-4*i)*s));
                    if(i%2==0 ? (p>>16)>200 && ((p>>8)&255)>180 && (p&255)<60 :
                        Near(p,0x5b2b2a,24)) letter++;
                }
                if(letter>=4) return (double)fill/(end-top);
            }
            return null;
        }
        bool EnergyRails(int cx,int row,double s)
        {
            int edge=Round(22*s), gold=Round(18*s);
            return Near(At(cx-edge,row),0x5b2b2a,20) && Near(At(cx+edge,row),0x5b2b2a,20) &&
                Near(At(cx-gold,row),0xdc7b05,24) && Near(At(cx+gold,row),0xdc7b05,24);
        }

        // Read the entire coloured fill, not the colour of one late tick mark.
        // The unfilled wooden scale is brown/tan, the fill runs from red to green.
        public double Power(Track meter)
        {
            double s=meter.Scale;
            int left=meter.X-Round(82*s), width=Round(164*s);
            int mid=meter.Top+Round(18*s), d=Round(6*s);
            if(width<1 || left<0 || left+width>W || mid-d<0 || mid+d>=H) return 0;
            if(meter.Light.Geometric)
            {
                // The fill is flat across all six rows. The exposed wooden
                // strip has a darker top edge and a different blue channel.
                int end=0,miss=0, refY=meter.Top+Round(38*s);
                if(refY>=H) return 0;
                for(int i=0;i<width;i++)
                {
                    int x=left+i, p=At(x,mid);
                    int rim=At(x,refY);
                    bool solid=Near(p,At(x,mid-d),12) && Near(p,At(x,mid+d),12);
                    if(solid && (p&255)<=(rim&255)+16) { end=i+1; miss=0; }
                    else if(++miss>2) break;
                }
                return (double)end/width;
            }
            int filled=0, gap=0;
            for(int i=0;i<width;i++)
            {
                int votes=0;
                for(int row=-1;row<=1;row++)
                {
                    int p=meter.Light.Restore(At(left+i,mid+row*d));
                    if((p&255)<48 && (p>>16)+((p>>8)&255)>=200) votes++;
                }
                if(votes>=2) { filled=i+1; gap=0; }
                else if(++gap>2) break;
            }
            return (double)filled/width;
        }

        // Waves can change most of the individual blue pixels at a pier.
        // Average only within water-coloured patches. Keep the original
        // sample on land, HUDs, and where the patch crosses a sharp edge.
        static bool Blue(int p)
        {
            int b=p&255;
            return b>(p>>16)+60 && b>((p>>8)&255);
        }
        int ScenePoint(int x,int y,int step)
        {
            int p=At(x,y);
            if(!Blue(p) || x<step || y<step || x+step>=W || y+step>=H) return p;
            int r=0,g=0,b=0,n=0;
            for(int j=-1;j<=1;j++)
            for(int i=-1;i<=1;i++)
            {
                int q=At(x+i*step,y+j*step);
                if(!Blue(q)) continue;
                r+=q>>16; g+=(q>>8)&255; b+=q&255; n++;
            }
            return n<7?p:((r/n)<<16)|((g/n)<<8)|(b/n);
        }
        // Only a sparse set of color samples survives between casts. A menu,
        // map transition or camera change should interrupt the batch.
        public int[] Scene()
        {
            int[] stamp=new int[20*12];
            int step=Math.Max(2,Math.Min(9,H/200));
            for(int j=0;j<12;j++)
            for(int i=0;i<20;i++)
                stamp[j*20+i]=ScenePoint((i+3)*W/26,(j+3)*H/18,step);
            return stamp;
        }
        public bool Similar(int[] stamp)
        {
            int matches,mid;
            return Similar(stamp,out matches,out mid);
        }
        public bool Similar(int[] stamp,out int matches,out int mid)
        {
            matches=mid=0;
            if(stamp==null || stamp.Length!=240) return false;
            int[] current=Scene();
            for(int k=0;k<current.Length;k++)
            {
                if(!Near(current[k],stamp[k],30)) continue;
                matches++;
                if(k%20>=5 && k%20<15 && k/20>=3 && k/20<9) mid++;
            }
            return matches>=178 && mid>=35;
        }

        // The cast power meter is drawn for the local player. Its two orange
        // borders stay visible while the fill changes from red to green.
        public int ProbeRim, ProbeDark, ProbeInner;
        bool MeterRow(int cx,int y,double u,int rim,out Track anchor)
        {
            anchor=new Track();
            int step=Round(u), bottom=y+Round(9*u);
            if(y<step || bottom+step>=H) return false;
            Lighting light=new Lighting();
            int count=0;
            for(int i=-15;i<=15;i+=5)
            {
                int col=cx+Round(i*u);
                if(!Near(At(col,y),rim,3) || !Near(At(col,bottom),rim,3)) continue;
                int dark=At(col,y-step);
                if(!Near(At(col,bottom+step),dark,4)) continue;
                int inner=At(col,y+step);
                if(i==0 && dark!=rim && inner!=rim && Near(At(col,bottom-step),inner,4))
                { ProbeRim=rim; ProbeDark=dark; ProbeInner=inner; }
                Lighting fit=new Lighting();
                if(!fit.Fit(rim,dark,inner) || !fit.Matches(inner,0xb14e05,18) ||
                    !fit.Matches(At(col,bottom-step),0xb14e05,18)) continue;
                light=fit; count++;
            }
            if(count<5) return false;
            anchor=new Track { X=cx, Top=y, Scale=u/4, Light=light };
            return true;
        }
        public bool Cast(out Track anchor)
        {
            ProbeRim=ProbeDark=ProbeInner=0;
            anchor=new Track();
            for(int y=1;y<H-2;y+=2)
            for(int x=1;x<W-115;x++)
            {
                int rim=At(x,y), r=rim>>16, g=(rim>>8)&255;
                int blue=rim&255;
                bool night=(r>=10 && g<=5 && blue<=10) ||
                    (r<=98 && g<=80 && blue>=41 && blue<=59 && Math.Abs(g-11-r*0.62)<=10);
                if((!night && (r<55 || r<g+12)) || blue>135 || At(x+115,y)!=rim) continue;
                int l=x;
                while(l>0 && At(l-1,y)==rim) l--;
                while(x<W && At(x,y)==rim) x++;
                double u=(x-l)/41.0;
                if(u<2.85 || u>8.1) continue;
                int cx=(x+l)/2;
                if(MeterRow(cx,y,u,rim,out anchor) ||
                    MeterRow(cx,y-Round(9*u),u,rim,out anchor)) return true;
            }
            return ShapeCast(out anchor);
        }

        // A cave can tint channels independently or across the width of
        // the meter. Locate one long stripe, then verify the two end caps
        // and mirrored outlines using only local contrasts.
        static bool Brighter(int p,int q)
        {
            int dr=(p>>16)-(q>>16), dg=((p>>8)&255)-((q>>8)&255);
            return dr>=-6 && dg>=-6 && dr+dg>=18;
        }
        bool ShapeCast(out Track anchor)
        {
            anchor=new Track();
            for(int x=32;x<W-32;x+=28)
            for(int y=1;y<H-2;y++)
            {
                int rim=At(x,y);
                if(!Brighter(rim,At(x,y-1)) || !Near(rim,At(x,y+1),7) ||
                    !Near(rim,At(x-24,y),32) || !Near(rim,At(x+24,y),32)) continue;
                int l=x,r=x;
                while(l>0 && x-l<333 && Near(At(l-1,y),At(l,y),7)) l--;
                while(r+1<W && r-l<333 && Near(At(r+1,y),At(r,y),7)) r++;
                double u=(r-l+1)/41.0;
                if(u<2.85 || u>8.1) continue;
                int cx=(l+r+1)/2;
                if(Math.Abs(cx-x)>14*u || cx-Round(23*u)<0 || cx+Round(23*u)>=W) continue;
                if(MeterOutline(cx,y,u,false,out anchor)) return true;
                int inferred=y-Round(9*u);
                if(inferred<Round(u) && inferred>=-2*u &&
                    MeterOutline(cx,inferred,u,true,out anchor)) return true;
            }
            return false;
        }
        bool MeterOutline(int cx,int y,double u,bool clipped,out Track anchor)
        {
            anchor=new Track();
            int top=y+Round(0.5*u), bottom=y+Round(9.5*u);
            int mid=y+Round(5*u), step=Round(u), cap=Round(22*u);
            if((!clipped && top<step) || mid-step<0 || bottom+step>=H ||
                cx-cap-step<0 || cx+cap+step>=W) return false;
            // A clipped top is allowed only at the screen edge. In that
            // case verify both end caps at three heights instead of one.
            int rows=clipped?1:0;
            for(int k=-rows;k<=rows;k++)
                if(!BrightBand(cx-cap,mid+k*step,step) || !BrightBand(cx+cap,mid+k*step,step)) return false;
            int hits=0;
            for(int j=-16;j<=16;j+=4)
            {
                int col=cx+Round(j*u);
                int b=At(col,bottom);
                if(!Brighter(b,At(col,bottom-step)) || !Brighter(b,At(col,bottom+step))) continue;
                if(!clipped)
                {
                    int a=At(col,top);
                    if(!Brighter(a,At(col,top-step)) || !Brighter(a,At(col,top+step)) ||
                       !Near(a,b,34) || !Near(At(col,top-step),At(col,bottom+step),34)) continue;
                }
                hits++;
            }
            if(hits<(clipped?9:7)) return false;
            ProbeRim=At(cx,bottom); ProbeDark=At(cx,bottom+step); ProbeInner=At(cx,bottom-step);
            anchor=new Track{X=cx,Top=y,Scale=u/4,Light=Lighting.FromEdges(ProbeRim,ProbeDark)};
            return true;
        }
        bool BrightBand(int x,int y,int step)
        {
            return Brighter(At(x,y),At(x-step,y)) && Brighter(At(x,y),At(x+step,y));
        }

        // The yellow core has a brighter middle, brown sides, a gap and a dot.
        public bool Bite(Track cast, out int bx, out int by)
        {
            return BiteScore(cast,out bx,out by)>=21;
        }
        public bool ShapeBite { get; private set; }
        public int BiteScore(Track cast, out int bx, out int by)
        {
            ShapeBite=false;
            int score=BiteScore(cast,new Lighting(),out bx,out by);
            if(score>=25 || cast.Light.Rim==0) return score;
            // Light can change between the cast and the bite. Restrict a
            // second, darker pass to the same small area above the player.
            Lighting light=cast.Light;
            for(int pass=0;pass<2;pass++)
            {
                if(pass==1 && !cast.Light.Later(38,out light)) break;
                if(light.Rim==0xdc7b05) continue;
                int x,y;
                int adjusted=BiteScore(cast,light,out x,out y);
                if(adjusted>score) { bx=x; by=y; score=adjusted; }
                if(score>=25) break;
            }
            if(score<21)
            {
                int x,y;
                if(MarkerShape(cast,out x,out y))
                { bx=x; by=y; ShapeBite=true; return 26; }
            }
            return score;
        }
        // Only test the small area directly above the local casting point.
        // Two matching frames are required by the event loop for this path.
        bool MarkerShape(Track cast,out int bx,out int by)
        {
            bx=by=0;
            double s=cast.Scale;
            if(s<0.70 || s>2.1) return false;
            int start=cast.Top+Round(15*s), end=cast.Top+Round(57*s);
            for(int y=Math.Max(1,start);y<=Math.Min(end,H-2);y++)
            for(int x=Math.Max(1,cast.X-Round(18*s));x<=Math.Min(W-2,cast.X+Round(4*s));x++)
            {
                int core=At(x,y), band=At(x,y-1);
                if(((core>>8)&255)-((band>>8)&255)<15 || !Near(core,At(x,y+1),8)) continue;
                for(double u=3.65*s;u<=5.55*s;u+=0.25)
                {
                    int d=Round(u);
                    if(x-d<0 || x+d>=W || y<2*u || y+6*u>=H) continue;
                    int outline=At(x,y+Round(3.5*u));
                    if(!Brighter(band,outline) || !Near(At(x,y+Round(4.5*u)),band,15)) continue;
                    int edges=0,body=0;
                    for(int i=-2;i<6;i++)
                    {
                        int row=y+(int)Math.Floor((i+0.5)*u);
                        bool dark=i==-2 || i==3 || i==5;
                        if(Near(At(x,row),dark?outline:i==0||i==1?core:band,14)) body++;
                        if(dark) continue;
                        if(Near(At(x-d,row),outline,15)) edges++;
                        if(Near(At(x+d,row),outline,15)) edges++;
                    }
                    if(body==8 && edges>=9) { bx=x; by=y; return true; }
                }
            }
            return false;
        }
        int BiteScore(Track cast,Lighting light,out int bx,out int by)
        {
            bx=by=0;
            if(cast.Scale<=0) return 0;
            int best=0;
            int range=Round(36*cast.Scale);
            for (int y=Math.Max(5,cast.Top); y<Math.Min(H-10,cast.Top+Round(126*cast.Scale)); y+=2)
            for (int x=Math.Max(5,cast.X-range); x<Math.Min(W-5,cast.X+range); x+=2)
            {
                if (!light.Matches(At(x,y),0xfbf900,32)) continue;
                int l=x, r=x, a=y, b=y;
                while(l>0 && x-l<14 && light.Matches(At(l-1,y),0xfbf900,32)) l--;
                while(r+1<W && r-x<14 && light.Matches(At(r+1,y),0xfbf900,32)) r++;
                x=r;
                int size=r-l+1, cx=(l+r)/2;
                if(size<2 || size>13) continue;
                while(a>0 && y-a<26 && light.Matches(At(cx,a-1),0xfbf900,32)) a--;
                while(b+1<H && b-y<26 && light.Matches(At(cx,b+1),0xfbf900,32)) b++;
                if(y>a+1 || Math.Abs(size-5*cast.Scale)>2.6 || b-a+1<4) continue;
                // The marker shrinks as it rises. Fit several pitches to the yellow
                // core instead of extrapolating the dot from two rounded edges.
                for(double unit=3.6*cast.Scale;unit<=5.5*cast.Scale;unit+=0.25)
                {
                    int side=Round(unit);
                    if(Math.Abs(size-unit)>2 || Math.Abs(b-a+1-2*unit)>2.5 ||
                       cx-side<0 || cx+side>=W || a<2*unit || a+6*unit>=H) continue;
                    if(!light.Matches(At(cx,a+(int)(4.5*unit)),0xf7ba00,36)) continue;
                    int score=0;
                    for(int i=-2; i<6; i++)
                    {
                        int yy=a+(int)Math.Floor((i+0.5)*unit);
                        int c=i==0||i==1 ? 0xfbf900 : i==-1||i==2||i==4 ? 0xf7ba00 : 0x5b2b2a;
                        if(light.Matches(At(cx,yy),c,35)) score+=2;
                        if(i==-1 || i==0 || i==1 || i==2 || i==4)
                        {
                            if(light.Matches(At(cx-side,yy),0x5b2b2a,35)) score++;
                            if(light.Matches(At(cx+side,yy),0x5b2b2a,35)) score++;
                        }
                    }
                    if(score>best) { bx=cx; by=a; best=score; }
                    if(best==26) return best;
                }
            }
            return best;
        }

        // The translucent catch card is aligned to the cast meter. Never
        // acknowledge a generic dialog or an inventory/treasure screen.
        public bool RainCard { get; private set; }
        public bool NightCard { get; private set; }
        public bool CatchCard(Track cast)
        {
            RainCard=NightCard=false;
            Lighting later;
            if(CatchCard(cast,new Lighting()) ||
                (cast.Light.Rim!=0 && cast.Light.Rim!=0xdc7b05 && CatchCard(cast,cast.Light)) ||
                (cast.Light.Later(38,out later) && CatchCard(cast,later)) ||
                (cast.Light.Later(76,out later) && CatchCard(cast,later)) ||
                (cast.Light.Geometric && CatchCard(cast,new Lighting(),true))) return true;
            RainCard=cast.Light.RainTint && CatchCard(cast,cast.Light,true,true);
            if(RainCard) return true;
            NightCard=NightFrame(cast);
            return NightCard;
        }
        // At a lit pier the cast meter and the two halves of the card can
        // receive very different tints. Verify the four edges and inset frame
        // by local contrast without borrowing the cast's lighting estimate.
        bool NightFrame(Track cast)
        {
            double s=cast.Scale;
            if(s<0.7 || s>2.1) return false;
            int cx=cast.X-Round(20*s), top=cast.Top-Round(134*s);
            if(cx-Round(164*s)<0 || cx+Round(164*s)>=W) return false;
            for(int dy=-16;dy<=16;dy++)
            {
                int y=top+Round(dy*s);
                if(y<0 || y+Round(178*s)>=H) continue;
                int edges=0;
                for(int i=-6;i<=6;i++)
                {
                    int x=cx+Round(i*18*s);
                    if(WetEdge(At(x,y+Round(2*s)),At(x,y+Round(9*s))) &&
                        WetEdge(At(x,y+Round(178*s)),At(x,y+Round(166*s)))) edges++;
                }
                if(edges<10) continue;
                for(int dx=-16;dx<=16;dx++)
                {
                    int c=cx+Round(dx*s), sides=0,rails=0;
                    for(int i=0;i<10;i++)
                    {
                        int row=y+Round((90+4*i)*s);
                        if(WetEdge(At(c-Round(144*s),row),At(c-Round(137*s),row)) &&
                           WetEdge(At(c+Round(144*s),row),At(c+Round(137*s),row))) sides++;
                        int l=At(c-Round(110*s),row), r=At(c-Round(38*s),row);
                        if(Near(l,r,42) && WetEdge(l,At(c-Round(130*s),row)) &&
                            WetEdge(r,At(c-Round(18*s),row))) rails++;
                    }
                    if(sides>=8 && rails>=8) return true;
                }
            }
            return false;
        }
        // Mine lighting varies across a single card. Check both boundary
        // transitions independently, keeping the paired wooden fish frame.
        static bool CardEdge(int outside,int paper)
        {
            int r=paper>>16,g=(paper>>8)&255,b=paper&255;
            return r>=112 && g>=108 && b>=116 && Math.Abs(r-g)<39 && Math.Abs(b-g)<92 &&
                r+g-(outside>>16)-((outside>>8)&255)>=94;
        }
        static bool Wood(int p)
        {
            int r=p>>16,g=(p>>8)&255,b=p&255;
            return r>=68 && r<=222 && g<128 && b<88 && r-g>=32 && r-b>=50;
        }
        // At the seashore, red and green can both clip to black on the frame.
        // Blue still distinguishes the paper from its outline and wooden rails.
        static bool WetEdge(int outline,int paper)
        {
            int db=(paper&255)-(outline&255);
            int dr=(paper>>16)-(outline>>16);
            int dg=((paper>>8)&255)-((outline>>8)&255);
            return (paper&255)>=104 && db>=28 && dr>=-6 && dg>=12 && dr+dg+db>=76;
        }
        bool CatchCard(Track cast,Lighting light,bool gradient=false,bool rain=false)
        {
            double s=cast.Scale;
            if(s<0.7 || s>2.1) return false;
            int cx=cast.X-Round(20*s), top=cast.Top-Round(134*s);
            if(cx-Round(148*s)<0 || cx+Round(148*s)>=W ||
                top<0 || top+Round(194*s)>=H) return false;
            for(int dy=-9;dy<=9;dy++)
            {
                int y=top+Round(dy*s);
                if(y<0) continue;
                int hits=0;
                for(int i=-6;i<=6;i++)
                {
                    int x=cx+Round(i*18*s);
                    if(rain)
                    {
                        if(WetEdge(At(x,y+Round(2*s)),At(x,y+Round(9*s))) &&
                           WetEdge(At(x,y+Round(178*s)),At(x,y+Round(166*s)))) hits++;
                        continue;
                    }
                    if(gradient)
                    {
                        if(CardEdge(At(x,y+Round(2*s)),At(x,y+Round(9*s))) &&
                           CardEdge(At(x,y+Round(178*s)),At(x,y+Round(166*s)))) hits++;
                        continue;
                    }
                    if(light.Matches(At(x,y+Round(2*s)),0x685f58,33) &&
                       light.Matches(At(x,y+Round(8*s)),0xe4ddce,34) &&
                       light.Matches(At(x,y+Round(166*s)),0xe4ddce,34) &&
                       light.Matches(At(x,y+Round(178*s)),0x534f4a,34)) hits++;
                }
                if(hits<(rain?10:9)) continue;
                int rim=0;
                for(int i=18;i<35;i++)
                {
                    int row=y+Round(4*i*s);
                    if(rain)
                    {
                        int left=At(cx-Round(110*s),row), right=At(cx-Round(38*s),row);
                        if(Near(left,right,38) &&
                            WetEdge(left,At(cx-Round(130*s),row)) &&
                            WetEdge(right,At(cx-Round(18*s),row))) rim++;
                        continue;
                    }
                    if(gradient)
                    {
                        if(Wood(At(cx-Round(110*s),row)) && Wood(At(cx-Round(38*s),row))) rim++;
                        continue;
                    }
                    if(light.Matches(At(cx-Round(108*s),row),0x853e19,36) &&
                       light.Matches(At(cx-Round(40*s),row),0x853e19,36)) rim++;
                }
                if(rim>=(rain?12:10)) return true;
            }
            return false;
        }

        // Locate both parallel gold rails and measure the repeating joints.
        public bool Locate(out Track track)
        {
            track=new Track();
            for(int y=11; y<H; y+=23)
            for(int x=0; x<W-40; x++)
            {
                if(!Gold(At(x,y))) continue;
                int l=x;
                while(x<W && Gold(At(x,y))) x++;
                if(x-l<2 || x-l>10) continue;
                int left=(l+x-1)/2;
                for(int rx=left+39; rx<Math.Min(left+122,W); rx++)
                {
                    if(!Gold(At(rx,y))) continue;
                    int start=rx;
                    while(rx<W && Gold(At(rx,y))) rx++;
                    int right=(start+rx-1)/2;
                    double unit=(right-left)/14.0;
                    if(Math.Abs(unit-(rx-start))>1.3 || Math.Abs(unit-(x-l))>1.3) continue;
                    int d=Round(2*unit);
                    if(!Near(At(left+d,y),0x8f502c,16) || !Near(At(right-d,y),0x8f502c,16)) continue;
                    int top=y, bottom=y;
                    while(top>0 && Gold(At(left,top-1))) top--;
                    while(bottom+1<H && Gold(At(left,bottom+1))) bottom++;
                    if(bottom-top<17*unit) continue;
                    // Follow the left rail in both directions, skipping the short joins.
                    int gap=Round(unit*4.5);
                    while(top>gap && Gold(At(left,top-gap)) && Gold(At(right,top-gap)))
                    {
                        top-=gap;
                        while(top>0 && Gold(At(left,top-1))) top--;
                    }
                    while(bottom+gap<H && Gold(At(left,bottom+gap)) && Gold(At(right,bottom+gap)))
                    {
                        bottom+=gap;
                        while(bottom+1<H && Gold(At(left,bottom+1))) bottom++;
                    }
                    double s=(bottom-top+1)/572.0;
                    if(s<0.69 || s>2.15 || Math.Abs(s*4-unit)>0.18) continue;
                    Track candidate=new Track { X=(left+right+1)/2, Top=top+Round(4*s), Scale=s };
                    if(!Valid(candidate)) continue;
                    track=candidate;
                    return true;
                }
            }
            return false;
        }

        public bool Valid(Track t)
        {
            int d=Round(28*t.Scale), count=0;
            if(t.Scale<0.69 || t.Scale>2.15 || t.X-d<0 || t.X+d>=W ||
                t.Top<0 || t.Top+Round(568*t.Scale)>H) return false;
            for(int i=0; i<6; i++)
            {
                int y=t.Top+Round((38+96*i)*t.Scale);
                if(Gold(At(t.X-d,y)) && Gold(At(t.X+d,y))) count++;
            }
            return count>=5;
        }

        static bool FishPixel(int p)
        {
            return Near(p,0x026097,12) || Near(p,0x088caf,12) || Near(p,0x000240,12)
                || Near(p,0x4fc6e4,12) || Near(p,0x17c696,12) || Near(p,0x29ff3d,12)
                || Near(p,0x000331,12) || Near(p,0x322c7c,12) || Near(p,0x41489b,12)
                || Near(p,0x505dc3,10) || Near(p,0x68eacf,12) || Near(p,0x65bdd4,12);
        }
        static bool ChestMetal(int p)
        {
            return Near(p,0x79b5c4,5) || Near(p,0x5a8c9f,5);
        }
        static bool ChestRed(int p)
        {
            return Near(p,0x911303,9) || Near(p,0xb93322,9) || Near(p,0xd04432,9);
        }
        // Unlit bars pulse at 25-75% opacity. Compare against the gradient
        // rather than assuming the full-bright green is always visible.
        static bool BarPixel(int p, double y)
        {
            int r=p>>16, g=(p>>8)&255, b=p&255;
            if (Near(p,0x6c9968,3) || Near(p,0x56875c,3) || Near(p,0x89af41,3) || p==0x5389b1) return false;
            return g>110 && g>r+30 && g-b>10-y*0.10 && b<207 && r>48;
        }
        // Measure a continuous band, allowing a gap at the foot or a few
        // covered rows. Log scalar probes when geometry and tint disagree.
        public int GaugeFoot, GaugeColor;
        public double GaugeSpan;
        double? FishFill(Track t)
        {
            GaugeFoot=GaugeColor=0; GaugeSpan=-1;
            double s=t.Scale;
            int x=t.X+Round(50*s), d=Round(4*s);
            int bottom=t.Top+Round(576*s), top=t.Top-Round(4*s);
            if(x-d<0 || x+d>=W || top<0 || bottom>H) return null;
            GaugeFoot=At(x,bottom-Round(5*s));
            int first=-1, edge=-1, hits=0, gap=Round(5*s), foot=bottom-Round(22*s);
            for(int y=bottom-1;y>=top;y--)
            {
                if(first<0 && y<foot) break;
                if(edge>=0 && edge-y>gap+1)
                {
                    if(hits>=3*s || y<foot) break;
                    first=edge=-1; hits=0;
                }
                int l=At(x-d,y), m=At(x,y), r=At(x+d,y);
                int p=Near(m,l,12)||Near(m,r,12)?m:Near(l,r,12)?l:-1;
                if(p<0 || (p&255)>54 || Math.Max(p>>16,(p>>8)&255)<185) continue;
                // Ignore an isolated, saturated border at the foot.
                if(first<0 || (hits<3*s && y>=foot && !Near(p,GaugeColor,18)))
                { first=y; hits=0; GaugeColor=p; }
                if(!Near(p,GaugeColor,18)) continue;
                edge=y; hits++;
            }
            if(first<0) return null;
            double level=(bottom-edge)/(580*s);
            GaugeSpan=level*100;
            int red=GaugeColor>>16,green=(GaugeColor>>8)&255;
            double tint=0.5+0.5*(green-red)/Math.Max(red,green);
            if(hits<8*s || hits<0.90*(first-edge+1) || Math.Abs(level-tint)>0.15) return null;
            return Math.Min(1,level);
        }

        // The orange strip is drawn just above the chest. Require a
        // left-anchored run on several rows, allowing for sprite shake.
        double? ChestFill(Track t,double chest)
        {
            double s=t.Scale;
            int x=t.X-Round(18*s), width=Round(40*s);
            int first=t.Top+Round((chest-34)*s), last=t.Top+Round((chest-6)*s);
            if(x-3<0 || x+width+3>=W || first<0 || last>=H) return null;
            int lines=0, prev=0;
            for(int y=first;y<=last;y++)
            {
                int left=x-2;
                while(left<=x+2 && !Near(At(left,y),0xffa500,10)) left++;
                if(left>x+2 || Near(At(left-1,y),0xffa500,10)) { lines=0; continue; }
                int n=0;
                while(n<=width && Near(At(left+n,y),0xffa500,10)) n++;
                if(n<2 || n>width) { lines=0; continue; }
                lines=Math.Abs(prev-n)<=1?lines+1:1;
                prev=n;
                if(lines>=Math.Max(3,Round(4*s))) return (double)n/width;
            }
            return null;
        }

        public bool Read(Track t, out Reading result)
        {
            result=new Reading();
            if(!Valid(t)) return false;
            double s=t.Scale;
            int start=-1, end=-1, bestStart=-1, bestEnd=-1, greenCount=0, bestCount=0;
            int fishTop=-1, fishBottom=-1, total=0;
            int redTop=-1, redBottom=-1, redCount=0, metalCount=0;
            int radius=Round(15*s), last=Round(568*s);
            for(int i=0;i<Math.Min(H-t.Top,last+Round(24*s));i++)
            {
                int f=0, g=0, red=0;
                for(int x=t.X-radius; x<t.X+radius; x++)
                {
                    int p=At(x,t.Top+i);
                    if(FishPixel(p)) f++;
                    else if(ChestMetal(p)) metalCount++;
                    else if(ChestRed(p)) red++;
                    else if(BarPixel(p,i/s)) g++;
                }
                if(red>=3*s)
                {
                    if(redTop<0) redTop=i;
                    redBottom=i; redCount+=red;
                }
                if(f>=3*s)
                {
                    if(fishTop<0) fishTop=i;
                    fishBottom=i;
                    total+=f;
                }
                if(i>=last || g<5*s) continue;
                bool acrossChest=redTop>=0 && redTop>=end-2*s && redBottom<=i && redCount>=80*s*s;
                if(start<0 || i-end>(acrossChest?54:44)*s) { start=i; greenCount=0; }
                end=i;
                if(++greenCount>bestCount) { bestStart=start; bestEnd=end; bestCount=greenCount; }
            }
            double height=(bestEnd-bestStart+1)/s+4;
            if(total<140*s*s || fishBottom-fishTop>48*s || fishBottom-fishTop<18*s ||
                bestCount<22*s || height<46 || height>380) return false;
            result=new Reading { Fish=(fishTop+fishBottom+1)/(2*s), Center=(bestStart+bestEnd+1)/(2*s)+2, Height=height };
            result.FishProgress=FishFill(t);
            if(redCount>=100*s*s && metalCount>=15*s*s && redBottom-redTop>=18*s && redBottom-redTop<=48*s)
            {
                result.Chest=(redTop+redBottom+1)/(2*s)+3;
                result.ChestProgress=ChestFill(t,result.Chest);
            }
            return true;
        }
    }
}
