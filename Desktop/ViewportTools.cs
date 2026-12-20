using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace UnitySceneExporter;

public partial class MainWindow
{
    readonly Line[] rays=new Line[3];
    readonly TextBlock[] labels=new TextBlock[3];
    void InitCompass()
    {
        Brush[] colors=[Brushes.IndianRed,Brushes.MediumSeaGreen,Brushes.DodgerBlue];
        for(int i=0;i<3;i++)
        {
            int axis=i;
            var ray=rays[i]=new Line { X1=32,Y1=28,Stroke=colors[i],StrokeThickness=2 };
            var label=labels[i]=new TextBlock {Text="XYZ"[i].ToString(),Foreground=colors[i],
                FontWeight=FontWeights.Bold,Width=18,Height=18,TextAlignment=TextAlignment.Center,
                Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand};
            label.MouseLeftButtonDown+=(_,e)=>{
                var position=camera.Position;
                var d=camera.LookDirection;
                switch(axis)
                {
                    case 0: yaw=d.X<-.99?-Math.PI/2:Math.PI/2; pitch=0; break;
                    case 1: pitch=d.Y<-.99?-1.5707:1.5707; yaw=Math.PI; break;
                    default: yaw=d.Z<-.99?Math.PI:0; pitch=0; break;
                }
                UpdateCamera();
                if(fly) { center+=position-camera.Position; UpdateCamera(); }
                View.Focus();
                e.Handled=true;
            };
            Compass.Children.Add(ray);
            Compass.Children.Add(label);
        }
        UpdateCamera();
    }
    void UpdateCompass(Vector3D direction)
    {
        var right=Vector3D.CrossProduct(new Vector3D(0,1,0),-direction);
        right.Normalize();
        var up=Vector3D.CrossProduct(-direction,right);
        for(int i=0;i<3;i++)
        {
            var axis=i==0?new Vector3D(1,0,0):i==1?new Vector3D(0,1,0):new Vector3D(0,0,1);
            double x=Vector3D.DotProduct(axis,right),y=-Vector3D.DotProduct(axis,up);
            rays[i].X2=32+14*x; rays[i].Y2=28+14*y;
            Canvas.SetLeft(labels[i],23+20*x);
            Canvas.SetTop(labels[i],19+20*y);
            Panel.SetZIndex(labels[i],Vector3D.DotProduct(axis,direction)>0?2:1);
        }
    }

    void Screenshot(object sender,RoutedEventArgs e)
    {
        if(scene==null || !Host.IsVisible) { Status.Text=Ui.English?"Open a 3D view first.":"Откройте 3D-вид."; return; }
        var menu=new ContextMenu {PlacementTarget=CaptureButton};
        foreach(int width in System.Linq.Enumerable.Distinct(new[]{View.Width,1920,3840}))
        {
            var item=new MenuItem{Header=width+" px"};
            item.Click+=async (_,_)=>await SavePng(width);
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
    async Task SavePng(int width)
    {
        var dialog=new SaveFileDialog {Filter="PNG|*.png",FileName=$"Scene_{DateTime.Now:yyyyMMdd_HHmmss}.png"};
        if(dialog.ShowDialog(this)!=true) return;
        CaptureButton.IsEnabled=false;
        try
        {
            var path=dialog.FileName;
            var shot=View.Snapshot(Math.Clamp(width,1,7680));
            await Task.Run(()=>{
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(shot));
                using var file=File.Create(path);
                encoder.Save(file);
            });
            Status.Text=$"{shot.PixelWidth} × {shot.PixelHeight} · {path}";
        }
        catch(Exception ex) { Status.Text=ex.Message; }
        finally { CaptureButton.IsEnabled=true; }
    }
}
