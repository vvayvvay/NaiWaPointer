using System;
using System.Runtime.InteropServices;

// Read only Windows resources. Drawing and comparison happen in a memory bitmap.
public static class CursorInkProbe {
    [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr m,IntPtr id);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr icon,int width,int height,int step,IntPtr brush,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int w,int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("gdi32.dll")] static extern bool PatBlt(IntPtr dc,int x,int y,int w,int h,int rop);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    public static int Check(int role){
        IntPtr cursor=LoadCursor(IntPtr.Zero,(IntPtr)role);
        IntPtr win=GetDC(IntPtr.Zero), dc=CreateCompatibleDC(win);
        IntPtr bmp=CreateCompatibleBitmap(win,64,64), prev=SelectObject(dc,bmp);
        try{
            int n=0;
            foreach(int bg in new int[]{0,0xffffff}){
                if(!PatBlt(dc,0,0,64,64,bg==0?0x42:0xff0062)||!DrawIconEx(dc,0,0,cursor,64,64,0,IntPtr.Zero,3))
                    throw new Exception("Cursor drawing failed");
                for(int y=0;y<64;y++)for(int x=0;x<64;x++)if(GetPixel(dc,x,y)!=bg)n++;
            }
            return n;
        }
        finally{SelectObject(dc,prev); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero,win);}
    }
}
