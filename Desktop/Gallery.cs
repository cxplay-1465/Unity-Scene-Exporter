using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

public partial class MainWindow
{
    readonly Queue<AssetRow> thumbnails=new();
    CancellationTokenSource? rendering;
    double scrollY,viewportWidth;
    void ClearTiles()
    {
        rendering?.Cancel();
        while(thumbnails.TryDequeue(out var row)) row.SetImage(null);
    }
    void Tiles(bool show)
    {
        Toolbar.Visibility=show || compact?Visibility.Collapsed:Visibility.Visible;
        Gallery.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Viewer.Visibility=show?Visibility.Collapsed:Visibility.Visible;
        BackTiles.Visibility=!show && page=="Assets"?Visibility.Visible:Visibility.Collapsed;
        if(show)
        {
            player.Stop();
            MapPreview.Source=null;
            MapPreview.Visibility=Visibility.Collapsed;
            Host.Visibility=Visibility.Visible;
            View.PreviewNode=null;
            ScheduleTiles();
        }
        else rendering?.Cancel();
    }
    void BackGallery(object sender,RoutedEventArgs e)
    {
        Tiles(true);
        Assets.Focus();
    }
    void OpenTile(object sender,RoutedEventArgs e)
    {
        if(currentAsset==null) return;
        Tiles(false);
        PreviewAsset(currentAsset);
        if(Host.IsVisible) View.Focus();
        e.Handled=true;
    }
    void TileKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter) OpenTile(sender,e);
    }
    void SelectTile(AssetRow? row)
    {
        currentAsset=row;
        ListInstances(row);
        FindOwner.IsEnabled=Star.IsEnabled=row!=null;
        if(row==null)
        {
            Details.Children.Clear();
            Actions.IsEnabled=false;
            return;
        }
        Inspect(row.Owner);
        Star.Content=stars.Contains(StarKey(row))?(Ui.English?"★ Remove favorite":"★ Убрать из избранного"):(Ui.English?"☆ Add favorite":"☆ В избранное");
    }
    void Scrolled(object sender,ScrollChangedEventArgs e)
    {
        scrollY=e.VerticalOffset;
        viewportWidth=e.ViewportWidth;
        ScheduleTiles();
    }
    async void ScheduleTiles()
    {
        rendering?.Cancel();
        if(!Gallery.IsVisible) return;
        using var source=new CancellationTokenSource();
        rendering=source;
        var token=source.Token;
        try
        {
            await Task.Delay(65,token);
            int cols=Math.Max(1,(int)((viewportWidth>0?viewportWidth:Assets.ActualWidth)/tileWidth));
            int first=Math.Max(0,(int)(scrollY/tileHeight)-1)*cols;
            int last=Math.Min(Assets.Items.Count,(int)Math.Ceiling((scrollY+Assets.ActualHeight)/tileHeight+1)*cols);
            for(int i=first;i<last;i++)
            {
                var row=(AssetRow)Assets.Items[i];
                if(row.Thumb!=null || row.Resource is UnitySceneExporter.Clip or SceneLight) continue;
                try
                {
                    var image=await Task.Run(()=>Thumbnail(row,token),token);
                    token.ThrowIfCancellationRequested();
                    if(image==null) continue;
                    row.SetImage(image);
                    thumbnails.Enqueue(row);
                    if(thumbnails.Count>256) thumbnails.Dequeue().SetImage(null);
                }
                catch(Exception ex) when(ex is not OperationCanceledException)
                {
                    System.Diagnostics.Debug.WriteLine(ex.Message);
                }
            }
        }
        catch(OperationCanceledException) {}
        finally { if(rendering==source) rendering=null; }
    }

    static BitmapSource? Thumbnail(AssetRow row,CancellationToken token)
    {
        const int W=192,H=144;
        if(row.Resource!=null)
        {
            var image=row.Resource switch { Map map=>map.Decode(true), Surface m=>m.Preview,_=>null };
            if(image==null || Math.Max(image.PixelWidth,image.PixelHeight)<=W) return image;
            double scale=(double)W/Math.Max(image.PixelWidth,image.PixelHeight);
            var small=new TransformedBitmap(image,new ScaleTransform(scale,scale));
            small.Freeze();
            return small;
        }
        var n=row.Owner;
        if(n.Geometry is not Geometry g) return null;
        // Orthographic three-quarter view with a local depth buffer.
        var rotation=Matrix4x4.CreateRotationY(.61f)*Matrix4x4.CreateRotationX(.36f);
        var points=new Dictionary<int,Vector3>();
        var low=new Vector3(float.MaxValue);
        var high=new Vector3(float.MinValue);
        var parts=Exporter.Parts(n).ToArray();
        foreach(int p in parts)
        foreach(int index in g.Parts[p])
        {
            if(points.ContainsKey(index)) continue;
            token.ThrowIfCancellationRequested();
            var v=Vector3.Transform(g.Vertices[index],rotation);
            points[index]=v;
            low=Vector3.Min(low,v);
            high=Vector3.Max(high,v);
        }
        if(points.Count==0) return null;
        var mid=(low+high)*.5f;
        float zoom=.91f/Math.Max(1e-8f,Math.Max((high.X-low.X)/W,(high.Y-low.Y)/H));
        foreach(var pair in points)
            points[pair.Key]=(pair.Value-mid)*new Vector3(zoom,-zoom,zoom)+new Vector3(W/2,H/2,0);
        var pixels=new byte[W*H*4];
        var depth=new float[W*H];
        Array.Fill(depth,float.NegativeInfinity);
        foreach(int p in parts)
        {
            var mat=n.Materials.ElementAtOrDefault(p-n.FirstPart);
            var img=mat?.Preview;
            int w=img?.PixelWidth??1,h=img?.PixelHeight??1;
            byte[] tex=img==null?[213,198,181,255]:new byte[w*h*4];
            img?.CopyPixels(tex,w*4,0);
            Vector2 UV(int i)=>i<g.UV.Length?g.UV[i]*(mat?.Base?.Scale??Vector2.One)+(mat?.Base?.Offset??Vector2.Zero):Vector2.Zero;
            var ids=g.Parts[p];
            for(int j=0;j+2<ids.Length;j+=3)
            {
                token.ThrowIfCancellationRequested();
                int ia=ids[j],ib=ids[j+1],ic=ids[j+2];
                var a=points[ia]; var b=points[ib]; var c=points[ic];
                var u=b-a; var v=c-a;
                var normal=Vector3.Cross(u,v);
                if(Math.Abs(normal.Z)<1e-6f) continue;
                float light=.48f+.62f*Math.Abs(Vector3.Dot(Vector3.Normalize(normal),new Vector3(-.35f,-.55f,.76f)));
                var start=Vector3.Max(Vector3.Zero,Vector3.Min(a,Vector3.Min(b,c)));
                var end=Vector3.Min(new Vector3(W-1,H-1,0),Vector3.Max(a,Vector3.Max(b,c)));
                var uv=UV(ia); var du=UV(ib)-uv; var dv=UV(ic)-uv;
                for(int y=(int)start.Y;y<=end.Y;y++)
                for(int x=(int)start.X;x<=end.X;x++)
                {
                    float s=((x-a.X)*v.Y-(y-a.Y)*v.X)/normal.Z;
                    float t=((y-a.Y)*u.X-(x-a.X)*u.Y)/normal.Z;
                    if(s<0 || t<0 || s+t>1) continue;
                    int k=y*W+x;
                    float z=a.Z+s*u.Z+t*v.Z;
                    if(z<=depth[k]) continue;
                    var st=uv+s*du+t*dv;
                    int tx=(int)((st.X-MathF.Floor(st.X))*w)%w;
                    int ty=(int)((-st.Y-MathF.Floor(-st.Y))*h)%h;
                    int offset=(ty*w+tx)*4;
                    if(tex[offset+3]<8) continue;
                    depth[k]=z;
                    for(int ch=0;ch<3;ch++) pixels[k*4+ch]=(byte)Math.Min(255,tex[offset+ch]*light);
                    pixels[k*4+3]=255;
                }
            }
        }
        var result=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,pixels,W*4);
        result.Freeze();
        return result;
    }
}
