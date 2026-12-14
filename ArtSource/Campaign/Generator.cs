// Ashen Front campaign relief. Offline, no project or editor dependencies.
// PowerShell 7.7 from this directory:
// Add-Type -Path ./Generator.cs -CompilerOptions '/optimize+' -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives,System.Private.Windows.Core,System.Private.Windows.GdiPlus,System.Threading.Tasks.Parallel,System.Runtime.InteropServices
// [CampaignAtlas]::Render((Join-Path $PWD 'Atlas.png'))
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using static System.Math;

public sealed class CampaignAtlas
{
    // Coordinates here are measured in atlas pixels from the top left.
    const int W = 1024, H = 1152, Size = W*H;
    readonly float[] bed = new float[Size], lava = new float[Size], ash = new float[Size];
    readonly float[] shore = new float[Size], survey = new float[Size], silt = new float[Size];

    static double Clamp(double v) => Max(0, Min(1, v));
    static double Smooth(double lo, double hi, double v)
    {
        v = Clamp((v-lo)/(hi-lo));
        return v*v*(3-2*v);
    }
    static double Mix(double a, double b, double t) => a+(b-a)*t;
    static double Sq(double x) => x*x;
    static double Bell(double x) => Exp(-x*x);
    static double Hill(double x, double y, double a, double b, double rx, double ry, double tilt = 0)
    {
        x -= a;
        y -= b;
        double u = x+y*tilt, v = y-x*tilt;
        return Exp(-(Sq(u/rx)+Sq(v/ry))/(1+tilt*tilt));
    }

    static uint Hash(int x, int y)
    {
        unchecked
        {
            uint p = (uint)x*0x9E3779B1u + (uint)y*0x85EBCA6Bu + 36859;
            p = (p^(p>>16))*0x7FEB352Du;
            p = (p^(p>>15))*0x846CA68Bu;
            return p^(p>>16);
        }
    }
    static double RandomValue(int x, int y) => Hash(x,y)/2147483648.0-1;
    static double Gradient(int i, int j, double x, double y)
    {
        uint n = Hash(i,j);
        double a = (n & 1) == 0 ? x : -x;
        double b = (n & 2) == 0 ? y : -y;
        return (n & 4) == 0 ? .92388*a+.38268*b : .38268*a+.92388*b;
    }
    static double Noise(double x, double y)
    {
        int i = (int)Floor(x), j = (int)Floor(y);
        x -= i;
        y -= j;
        double u = x*x*x*(10+x*(6*x-15)), v = y*y*y*(10+y*(6*y-15));
        return 1.62*Mix(Mix(Gradient(i,j,x,y), Gradient(i+1,j,x-1,y),u),
                        Mix(Gradient(i,j+1,x,y-1), Gradient(i+1,j+1,x-1,y-1),u),v);
    }
    static double Fractal(double x, double y, int levels, double persistence = .53)
    {
        double result = 0, weight = 1;
        for (int i = 0; i < levels; ++i)
        {
            result += weight*Noise(x,y);
            double u = 1.76*x+1.087*y+86;
            y = 1.76*y-1.087*x+25;
            x = u;
            weight *= persistence;
        }
        return result;
    }
    static double Ridges(double x, double y)
    {
        double result = 0, weight = 1, mask = 1;
        for (int i = 0; i < 6; ++i)
        {
            double crest = Sq(1-Abs(Noise(x,y)));
            result += mask * weight * crest;
            mask = Clamp(crest*1.62);
            double u = 1.94*x+.77*y+55;
            y = 1.94*y-.77*x+11;
            x = u;
            weight *= .53;
        }
        return result;
    }

    // Western fjords and eastern escarpment, before coastline displacement.
    static readonly int[,] Borders = {
        {-160,  9,745},{-20,129,786},{100,232,892},{218,54,945},
        {307,108,917},{370,208,821},{419,280,803},{493,51,765},
        {613, 22,991},{744,211,922},{791,173,986},{855,109,918},
        {938,120,928},{968,262,844},{1015,311,705},{1070,380,672},{1185,244,578},{1340,190,690}
    };
    static double Coast(double x, double y)
    {
        int i = 1;
        while (i < Borders.GetLength(0)-1 && y > Borders[i,0]) i++;
        double t = (y-Borders[i-1,0])/(Borders[i,0]-Borders[i-1,0]);
        double west = Mix(Borders[i-1,1],Borders[i,1],t);
        double east = Mix(Borders[i-1,2],Borders[i,2],t);
        return Min(x-west,east-x);
    }

    static double Basin(double x, double y, double cx, double cy, double radius, double depth, double rim)
    {
        double r = (Sq(x-cx)+Sq(y-cy))/Sq(radius);
        if (r > 4) return 0;
        r = Sqrt(r);
        return rim*Bell((r-1.01)/(r < 1.01 ? .115 : .28))-depth*Smooth(.99,.38,r);
    }

    void Elevation(int row)
    {
        for (int col = 0; col < W; ++col)
        {
            int p = row*W+col;
            double x = col, y = row;
            double dx = Fractal(x/139,y/139,6), dy = Fractal(x/130+53,y/130+4,6);
            double tx = Fractal(x/23+11,y/23,5,.59), ty = Fractal(x/25,y/25-22,5,.59);
            double u = x+46*dx+5*tx, v = y+44*dy+5*ty;
            double grain = Fractal(x/7,y/7,3);
            double coast = Coast(x+64*dx+18*tx, y+42*dy+12*ty)
                         + 38*Fractal(u/172-52,v/85+11,7,.58) + grain*6;
            double folds = Fractal(u/92+7,v/122,5);
            double escarpment = .32+.68*Smooth(-.65,.65,folds);
            double h = 7*Smooth(-180,64,coast)-4.2+10*Smooth(-4,9,coast)*escarpment
                     + 8*Smooth(0,100,coast) + 9*folds + 3*dy + tx*1.9 + grain*.8;
            h = Mix(-11+3*folds,h,Smooth(-48,2,coast));

            double ridge = Ridges((u+v*.62)/135,(v-u*.62)/288);
            double chains = .83*Hill(u,v,352,110,87,285,.33)
                          + .91*Hill(u,v,233,318,230,56,-.36)
                          + 1.05*Hill(u,v,811,180,83,247,-.4)
                          + .76*Hill(u,v,695,504,71,313,.38)
                          + .85*Hill(u,v,360,674,62,285,-.58)
                          + .71*Hill(u,v,218,784,162,91,.25)
                          + 1.15*Hill(u,v,609,991,74,225,.52)
                          + .6*Hill(u,v,360,1092,110,192,-.6);
            double rock = Smooth(-11,32,coast);
            double spine = 2.7 + 24*Min(1.2,chains);
            h += rock * (spine*ridge + 5.6*chains - 2.1);
            // Fractured mesas in the ochre southeast.
            double basalt = Hill(u,v,774,796,212,183);
            double table = Fractal((u+.58*v)/138,v/120+84,5);
            h += rock * basalt * (15*Smooth(-.01,.09,table)+8*Smooth(.29,.35,table)+8*table);

            double a = x+dx*11+tx*6, b = y+dy*12+ty*6;
            double range = Sqrt(Sq(a-526)+Sq((b-584)*1.11));
            // Fractured impact rim, breached on the eastern side.
            double lip = (.36+.64*Smooth(-.34,.26,folds))*(1-.72*Hill(x,y,609,569,43,48));
            h += lip*(33+ridge*8)*Bell((range-119)/23) - 37*Smooth(114,49,range);
            h += Basin(a,b,414,327,43,12,13) + Basin(a,b,454,289,19,9,6)
               + Basin(a,b,644,834,54,17,17) + Basin(a,b,312,934,30,10,9)
               + Basin(a,b,230,542,29,13,9) + Basin(a,b,199,519,14,7,6)
               + Basin(a,b,721,683,24,8,7);

            if (y < 455 && x > 290)
            {
                double r = Sqrt(Sq(a-611)+Sq((b-201)*1.16));
                double caldera = Bell((r-66)/(r < 66 ? 14 : 53));
                double basin = Smooth(66,41,r);
                h = Mix(h, 13+4*folds+grain*1.5,basin) + (40+13*ridge+8*tx)*caldera;
                double fissure = a-611 + (b-210)*.42 + 17*dy + 7*tx;
                double flow = Bell(fissure/5)*Smooth(207,247,b)*Smooth(391,325,b);
                h -= flow*(7+12*caldera);
                double hot = (1-Smooth(33,42,r+9*ty))*(.24+.38*tx+.34*grain+.27*dy);
                hot += 1.3*Bell((r-40+6*ty)/2.8)*Smooth(-.41,.24,tx+ty);
                hot += .55*Bell((r-15+6*tx)/3.6);
                hot += flow*(.86+.67*tx+grain*.51);
                double crack = a-585+(b-280)*.95+14*ty;
                hot += Bell(crack/2.4)*Smooth(260,283,b)*Smooth(362,309,b);
                lava[p] = (float)Clamp(hot);
                ash[p] = (float)Clamp(.92*Bell(r/147)+.2*dx);
            }
            bed[p] = (float)h;
        }
    }

    // Single-threaded droplet transport keeps the erosion pass deterministic.
    // Material is removed over a brush footprint and deposited bilinearly.
    void Erode()
    {
        var random = new Random(39367);
        for (int i = 0; i < 580000; ++i)
        {
            double x = 2+random.NextDouble()*(W-4), y = 2+random.NextDouble()*(H-4);
            double vx = 0, vy = 0, load = 0, energy = 1, mass = 1;
            for (int step = 0; step < 55; ++step)
            {
                int p = (int)y*W+(int)x;
                if (bed[p] <= 0) break;
                double u = x-(int)x, v = y-(int)y;
                double a = bed[p], b = bed[p+1], c = bed[p+W], d = bed[p+W+1];
                double height = Mix(Mix(a,b,u),Mix(c,d,u),v);
                vx = .45*vx - .55*Mix(b-a,d-c,v);
                vy = .45*vy - .55*Mix(c-a,d-b,u);
                double length = Sqrt(vx*vx+vy*vy);
                if (length < .00001) break;
                x += (vx /= length);
                y += (vy /= length);
                if (x < 2 || y < 2 || x >= W-2 || y >= H-2) break;
                int next = (int)y*W+(int)x;
                double delta = height-Mix(Mix(bed[next],bed[next+1],x-(int)x),
                                          Mix(bed[next+W],bed[next+W+1],x-(int)x),y-(int)y);
                double capacity = Max(.015,delta)*mass*Sqrt(energy)*2.3;
                if (delta < 0 || load > capacity)
                {
                    double amount = delta < 0 ? Min(-delta,load) : .24*(load-capacity);
                    bed[p] += (float)(amount*(1-u)*(1-v));
                    bed[p+1] += (float)(amount*u*(1-v));
                    bed[p+W] += (float)(amount*(1-u)*v);
                    bed[p+W+1] += (float)(amount*u*v);
                    load -= amount;
                    silt[p] += (float)amount;
                }
                else
                {
                    double amount = Min(.78*delta,.21*(capacity-load));
                    float unit = (float)(amount/16);
                    bed[p] -= unit*4;
                    bed[p+1] -= unit*2;
                    bed[p-1] -= unit*2;
                    bed[p+W] -= unit*2;
                    bed[p-W] -= unit*2;
                    bed[p-W+1] -= unit;
                    bed[p-W-1] -= unit;
                    bed[p+W+1] -= unit;
                    bed[p+W-1] -= unit;
                    load += amount;
                }
                energy = Max(.08,energy+delta*1.3);
                mass *= .96;
            }
        }
    }

    static int Index(int x, int y) => Max(0,Min(H-1,y))*W+Max(0,Min(W-1,x));
    static double Sample(float[] field,int x,int y) => field[Index(x,y)];

    // Smooth just the survey contours and the radiance of the vents.
    static float[] Blur(float[] input, int radius)
    {
        var temp = new float[Size];
        var result = new float[Size];
        int width = radius*2+1;
        for (int y = 0; y < H; ++y)
        {
            double v = 0;
            for (int x = -radius; x < W; ++x)
            {
                v += Sample(input,x+radius,y);
                if (x < 0) continue;
                temp[y*W+x] = (float)(v/width);
                v -= Sample(input,x-radius,y);
            }
        }
        for (int x = 0; x < W; ++x)
        {
            double v = 0;
            for (int y = -radius; y < H; ++y)
            {
                v += Sample(temp,x,y+radius);
                if (y < 0) continue;
                result[y*W+x] = (float)(v/width);
                v -= Sample(temp,x,y-radius);
            }
        }
        return result;
    }

    // Two signed-distance sweeps for shelf depth and shore breakers.
    void MeasureCoast(int sign)
    {
        for (int i = 0; i < H; ++i)
        for (int j = 0; j < W; ++j)
        {
            int y = sign > 0 ? i : H-1-i, x = sign > 0 ? j : W-1-j;
            int p = y*W+x;
            if (sign > 0) shore[p] = 1e5f;
            for (int k = -1; k <= 2; ++k)
            {
                if (i == 0 && k != 2) continue;
                int q = k == 2 ? Index(x-sign,y) : Index(x+k,y-sign);
                float dist = k == 0 || k == 2 ? 1 : 1.41421356f;
                if ((bed[p] > 0) != (bed[q] > 0))
                    shore[p] = Min(shore[p],dist*Abs(bed[p]/(bed[p]-bed[q])));
                else shore[p] = Min(shore[p],shore[q]+dist);
            }
        }
    }
    static readonly int[] OcclusionSteps = {2,5,10,19,33,57,90};
    double Occlusion(int x,int y,double h)
    {
        double total = 0;
        for (int j = -1; j <= 1; ++j)
        for (int i = -1; i <= 1; ++i)
        {
            if (i == 0 && j == 0) continue;
            double slope = 0;
            foreach (int d in OcclusionSteps)
                slope = Max(slope,(Sample(bed,x+i*d,y+j*d)-h)/d);
            if (i*j != 0) slope *= .707106;
            total += slope/Sqrt(1+slope*slope);
        }
        return total*.125;
    }
    // Interpolate the second coordinate of the ray to avoid bands in shadows
    // across the sea, where the surface has no normals to break them up.
    double Shadow(int x,int y,double h)
    {
        double slope = 0;
        int limit = Min(166,x);
        for (int d = 1; d <= limit; ++d)
        {
            double v = y-d*.54;
            if (v < 0) break;
            int p = (int)v*W+x-d;
            double height = Mix(bed[p],bed[p+W],v-(int)v);
            slope = Max(slope,(height-h-.33)/d);
            if (slope > .81) return 1;
        }
        return Smooth(.38,.81,slope);
    }

    void Cast(int row, float[] shade)
    {
        for (int x = 0; x < W; ++x)
        {
            int p = row*W+x;
            shade[p] = (float)Shadow(x,row,Max(bed[p],0));
        }
    }
    static double Contour(double v,double interval,double gradient)
    {
        double delta = Abs(v-interval*Round(v/interval));
        return Smooth(.94,.20,delta/Max(.008,gradient));
    }
    static byte Byte(double x) => (byte)Max(0,Min(255,x+.5));

    void Paint(int y, byte[] pixels, float[] nearHeat, float[] halo,float[] shade)
    {
        for (int x = 0; x < W; ++x)
        {
            int p = y*W+x;
            double h = bed[p], dist = shore[p], r, g, b;
            double noise = RandomValue(x,y);
            double detail = Fractal(x/7.7,y/8.5,3);
            double pigment = Fractal(x/95+31,y/77,6,.56);
            double shadow = shade[p];
            double ao = Occlusion(x,y,Max(h,0));
            if (h <= 0)
            {
                double ripple = Fractal(x*.035,y*.27+detail*.65,3);
                double water = 1-Smooth(0,135,dist-7*pigment);
                double shoal = Exp(-dist/18);
                double foam = (1-Smooth(.25,2.3,dist))*(.65+.32*detail+.26*pigment);
                double line = Contour(dist+pigment*.62,11,1)*water;
                double drift = 4*pigment+3*detail+5*ripple+2*noise + line*8;
                r = 10 + water*6 + drift*.71 + 15*shoal;
                g = 21 + water*14 + drift + 29*shoal;
                b = 30 + water*16 + drift*1.06 + 32*shoal;
                double vigour = 1-shadow*.42-ao*.33;
                r = vigour*r + 83*foam;
                g = vigour*g + 96*foam;
                b = vigour*b + 89*foam;
            }
            else
            {
                double west = Sample(bed,x-1,y), east = Sample(bed,x+1,y);
                double north = Sample(bed,x,y-1), south = Sample(bed,x,y+1);
                double nx = (east-west)*.5, ny = (south-north)*.5;
                double slope = Sqrt(nx*nx+ny*ny), normal = Sqrt(1+slope*slope);
                double light = Clamp((nx+.54*ny+.53)/(1.254*normal));
                double edge = Max(-.55,Min(.55,(4*h-east-west-north-south)*.55));
                double cast = (1-.89*shadow)*light;
                double ambient = 1-.72*ao;
                double dry = Clamp(.37+.52*pigment+.41*Noise(x/320,y/265)+.18*detail
                                +.32*Hill(x,y,742,843,186,199) - .46*Smooth(18,60,h));
                double dune = Smooth(.03,.88,silt[p])*.12;
                double salt = Smooth(39,79,h)*.31;
                double dust = .95+.09*pigment+.061*detail+dune+salt-.32*ash[p];
                double penumbra = 1-.12*shadow;
                double warmth = .68*dry+.22;
                double sun = cast*(.82+.18*ambient)*(1+.25*edge);
                double streak = detail*2.1+noise*2.5+edge*9;
                r = ambient*penumbra*(30+warmth*12)+sun*(81+warmth*26);
                g = ambient*penumbra*(38+warmth*5) +sun*(80+warmth*5);
                b = ambient*penumbra*(48-warmth*4) +sun*(77-warmth*21);
                double surveySlope = .5*Sqrt(Sq(Sample(survey,x+1,y)-Sample(survey,x-1,y))
                                            +Sq(Sample(survey,x,y+1)-Sample(survey,x,y-1)));
                double contour = (Contour(survey[p],5.2,surveySlope)*12
                                 +Contour(survey[p],20.8,surveySlope)*7)
                                 *(1-Smooth(1.3,3.6,surveySlope))*(1-.8*ash[p]);
                double rim = (1-Smooth(.1,1.22,dist))*36*(.8+.2*light);
                r = r*dust + streak + 8*dry + contour + rim;
                g = g*dust + streak + contour*.94 + rim*.91;
                b = b*dust + streak - 8*dry + contour*.72+rim*.75;

                double fire = lava[p];
                double glow = nearHeat[p]+halo[p]*.78;
                double scar = ash[p]*(.35+.26*detail+.31*pigment);
                r = Mix(r+glow*98+scar*36,255,Smooth(.01,.55,fire));
                g = Mix(g+glow*16,70+fire*101,Smooth(.06,.74,fire));
                b = Mix(b-6*scar,9+fire*41,Smooth(.04,.51,fire));
            }
            double edgeFalloff = 1-.34*Smooth(.43,1.78,Sq((x-512)/512.0)+Sq((y-576)/576.0));
            double fade = edgeFalloff*(.986+.017*pigment);
            pixels[p*3+2] = Byte(r*fade);
            pixels[p*3+1] = Byte(g*fade);
            pixels[p*3] = Byte(b*fade);
        }
    }

    static readonly double[,] Targets = {
        {.5,.095},{.235,.218},{.77,.23},{.5,.345},{.17,.45},{.82,.46},
        {.38,.583},{.67,.63},{.205,.755},{.78,.79},{.49,.91}
    };
    public static string Render(string path)
    {
        var panel = new CampaignAtlas();
        Parallel.For(0,H,panel.Elevation);
        panel.Erode();
        panel.MeasureCoast(1);
        panel.MeasureCoast(-1);
        string distances = "";
        for (int i = 0; i < Targets.GetLength(0); ++i)
        {
            int p = Index((int)(Targets[i,0]*W),(int)((1-Targets[i,1])*H));
            double signed = panel.shore[p] * Sign(panel.bed[p]);
            if (signed < 1) throw new InvalidOperationException("Target is offshore: " + (i+1));
            distances += " " + (int)signed;
        }
        Array.Copy(Blur(Blur(panel.bed,3),3),panel.survey,Size);
        var nearHeat = Blur(Blur(panel.lava,5),5);
        var halo = Blur(Blur(panel.lava,26),26);
        var cast = new float[Size];
        Parallel.For(0,H,row => panel.Cast(row,cast));
        var shade = Blur(cast,1);
        var pixels = new byte[Size*3];
        Parallel.For(0,H,row => panel.Paint(row,pixels,nearHeat,halo,shade));
        using (var image = new Bitmap(W,H,PixelFormat.Format24bppRgb))
        {
            var area = new Rectangle(0,0,W,H);
            var raw = image.LockBits(area,ImageLockMode.WriteOnly,PixelFormat.Format24bppRgb);
            try
            {
                if (raw.Stride != W*3) throw new InvalidOperationException("Unexpected atlas stride.");
                Marshal.Copy(pixels,0,raw.Scan0,pixels.Length);
            }
            finally { image.UnlockBits(raw); }
            image.Save(path,ImageFormat.Png);
        }
        return "Land clearance in pixels, south to north:" + distances;
    }
}
