using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Controls;

namespace RxMedia {
    internal static class FrameFit {
        [StructLayout(LayoutKind.Sequential)] struct RectPx {public int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)] struct MonitorData {public int size; public RectPx monitor,work;public int flags;}
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorData data);
#if TEST
        public static Rect? Simulated;
#endif
        public static Rect Area(Window w){
#if TEST
            if(Simulated.HasValue)return Simulated.Value;
#endif
            var target=w.Owner??w;
            var handle=new WindowInteropHelper(target).Handle;
            var data=new MonitorData{size=Marshal.SizeOf(typeof(MonitorData))};
            var source=HwndSource.FromHwnd(handle);
            if(source==null||source.CompositionTarget==null||!GetMonitorInfo(MonitorFromWindow(handle,2),ref data))
                return SystemParameters.WorkArea;
            var a=data.work;var scale=source.CompositionTarget.TransformFromDevice;
            return new Rect(scale.Transform(new Point(a.Left,a.Top)),scale.Transform(new Point(a.Right,a.Bottom)));
        }
        public static Rect Bound(Rect work,Rect rect,bool dialog,bool initial){
            double space=dialog?20:14;
            double width=Math.Min(rect.Width,Math.Max(1,work.Width-2*space));
            double height=Math.Min(rect.Height,Math.Max(1,work.Height-2*space));
            if(dialog)height=Math.Min(height,720);
            double x=initial?work.Left+(work.Width-width)/2:rect.X;
            double y=initial?work.Top+(work.Height-height)/2:rect.Y;
            return new Rect(Math.Round(Math.Max(work.Left+space,Math.Min(x,work.Right-width-space))),
                Math.Round(Math.Max(work.Top+space,Math.Min(y,work.Bottom-height-space))),Math.Floor(width),Math.Floor(height));
        }
        public static void Apply(Window w,bool opening=false){
            if(w.WindowState!=WindowState.Normal)return;
            var area=Area(w);bool modal=w.Owner!=null;
            double left=double.IsNaN(w.Left)?0:w.Left,top=double.IsNaN(w.Top)?0:w.Top;
            var source=PresentationSource.FromVisual(w);
            double dpi=source==null?1:source.CompositionTarget.TransformToDevice.M11;
            double width=w.Width,height=w.Height;
            if(opening){
                if(modal){
                    height=Math.Min(height,dpi>=1.45?638:720);
                    left=w.Owner.Left+(w.Owner.ActualWidth-width)/2;
                    top=w.Owner.Top+(w.Owner.ActualHeight-height)/2;
                    if(double.IsNaN(left)||double.IsNaN(top)||w.Owner.WindowState!=WindowState.Normal){left=area.Left+(area.Width-width)/2;top=area.Top+(area.Height-height)/2;}
                }else if(dpi>=1.45){width=Math.Min(width,1100);height=Math.Min(height,650);}
            }
            if(modal){
                w.MaxHeight=Math.Max(100,Math.Min(720,area.Height-40));
                w.MaxWidth=Math.Max(200,area.Width-40);
            }else{
                w.MinHeight=Math.Min(490,Math.Max(100,area.Height-28));w.MinWidth=Math.Min(836,Math.Max(200,area.Width-28));
            }
            var fixedRect=Bound(area,new Rect(left,top,width,height),modal,opening&&!modal);
            w.Width=fixedRect.Width;w.Height=fixedRect.Height;
#if TEST
            // Off-screen test hosts intentionally sit outside the desktop.
            if(w.Left < -4500 || modal && w.Owner.Left < -4500)return;
#endif
            w.Left=fixedRect.Left;w.Top=fixedRect.Top;
        }
        public static void Track(Window w){
            w.SourceInitialized+=(s,e)=>{
                Apply(w,true);
                var source=HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
                if(source==null)return;
                source.AddHook(delegate(IntPtr h,int message,IntPtr a,IntPtr b,ref bool handled){
                    if(message==0x007e||message==0x02e0||message==0x0232)
                        w.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{if(w.IsVisible)Apply(w);}));
                    return IntPtr.Zero;
                });
            };
            w.StateChanged+=(s,e)=>{if(w.WindowState==WindowState.Normal)w.Dispatcher.BeginInvoke(new Action(()=>{if(w.IsVisible)Apply(w);}));};
        }
    }
    public partial class Desk {
        static T A11y<T>(T field,string name,string id=null) where T:FrameworkElement{
            AutomationProperties.SetName(field,name);
            if(id!=null)AutomationProperties.SetAutomationId(field,id);
            return field;
        }
    }
}
