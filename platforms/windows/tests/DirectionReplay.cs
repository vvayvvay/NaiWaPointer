using System;
using System.Drawing;

namespace NaiWaPointer
{
    // Deterministic position traces, not synthetic input to the user's desktop.
    internal static class DirectionReplay
    {
        static void Report(string name, int[,] pattern, int sx, int sy, double dt)
        {
            Motion m=new Motion();
            int x=0, y=0, prior=-1, turns=0, worst=0, settled=0, breaks=0;
            double phase=0, maxPhaseStep=0;
            m.Advance(Point.Empty,0,1);
            for(int i=0;i<120;i++)
            {
                int k=i%pattern.GetLength(0);
                x+=sx*pattern[k,0]; y+=sy*pattern[k,1];
                Pose p=m.Advance(new Point(x,y),(i+1)*dt,1);
                int v=PoseLibrary.View(p);
                if(p.Action!=Act.Run)breaks++;
                if(prior>=0 && v!=prior){
                    turns++;
                    int diff=Math.Abs(v-prior);
                    worst=Math.Max(worst,Math.Min(diff,64-diff));
                    if(i>=10)settled++;
                }
                double delta=(p.Phase-phase+1)%1;
                maxPhaseStep=Math.Max(maxPhaseStep,delta);
                phase=p.Phase;
                prior=v;
            }
            Console.WriteLine("{0,-16} {1,2},{2,2} {3,3} swaps, {4,3} after warmup, {5,6:F2} deg max jump, {6} interruptions, max cycle advance {7:F3}",
                name,sx,sy,turns,settled,worst*360.0/64,breaks,maxPhaseStep);
        }
        static int Main()
        {
            foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1}){
                Report("axis-steps",new[,]{{1,0},{0,1}},x,y,.016);
                Report("diagonal",new[,]{{6,5},{5,6}},x,y,.016);
                Report("uneven",new[,]{{5,4},{4,6},{6,5},{4,4},{4,5},{6,5},{5,5},{4,5}},x,y,.016);
                Report("clean",new[,]{{5,5}},x,y,.016);
            }
            return 0;
        }
    }
}
