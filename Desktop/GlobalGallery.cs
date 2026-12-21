using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

public partial class MainWindow
{
    readonly Dictionary<Hit,BitmapSource?> globalThumbs=new();
    readonly Queue<Hit> globalThumbOrder=new();
    readonly HashSet<Image> globalImages=[];
    CancellationTokenSource? globalRendering;
    void EnterTile(object sender,RoutedEventArgs e)
    {
        var image=(Image)sender;
        globalImages.Add(image);
        if(image.DataContext is Hit hit && globalThumbs.TryGetValue(hit,out var thumb)) image.Source=thumb;
        else ScheduleGlobalTiles();
    }
    void LeaveTile(object sender,RoutedEventArgs e)
    {
        var image=(Image)sender;
        globalImages.Remove(image);
        image.Source=null;
    }
    void GlobalVisibility(object sender,DependencyPropertyChangedEventArgs e)=>ScheduleGlobalTiles();

    async void ScheduleGlobalTiles()
    {
        globalRendering?.Cancel();
        if(!Results.IsVisible) return;
        using var source=new CancellationTokenSource();
        globalRendering=source;
        var token=source.Token;
        try
        {
            await Task.Delay(85,token);
            var pending=globalImages.Where(i=>i.IsLoaded && i.DataContext is Hit h &&
                (h.Renderer!=0 || h.Kind is "Mesh" or "Texture2D" or "Material") &&
                !globalThumbs.ContainsKey(h)).GroupBy(i=>((Hit)i.DataContext).File).ToArray();
            foreach(var group in pending)
            {
                try
                {
                    using var file=await Task.Run(()=>new AssetFile(group.Key),token);
                    foreach(var image in group)
                    {
                        token.ThrowIfCancellationRequested();
                        if(!image.IsLoaded || image.DataContext is not Hit hit || hit.File!=group.Key) continue;
                        var thumb=await Task.Run(()=>{
                            try
                            {
                                var resource=ReadHit(hit,file);
                                token.ThrowIfCancellationRequested();
                                return resource switch {
                                    Node n=>Thumbnail(new(hit.Name,n),token),
                                    Map or Surface=>Thumbnail(new(hit.Name,new Node(),resource),token),
                                    _=>null };
                            }
                            catch(Exception ex) when(ex is not OperationCanceledException)
                            { System.Diagnostics.Debug.WriteLine(ex.Message); return null; }
                        },token);
                        token.ThrowIfCancellationRequested();
                        if(globalThumbOrder.Count>=192) globalThumbs.Remove(globalThumbOrder.Dequeue());
                        globalThumbOrder.Enqueue(hit);
                        globalThumbs[hit]=thumb;
                        if(ReferenceEquals(image.DataContext,hit)) image.Source=thumb;
                        if(ReferenceEquals(Results.SelectedItem,hit) && hit.Renderer!=0) ResourceImage.Source=thumb;
                    }
                }
                catch(Exception ex) when(ex is not OperationCanceledException)
                { System.Diagnostics.Debug.WriteLine(ex.Message); }
            }
        }
        catch(OperationCanceledException) {}
        finally { if(globalRendering==source) globalRendering=null; }
    }

    void OpenGlobalTile(object sender,MouseButtonEventArgs e)
    {
        if(Results.SelectedItem is Hit {Kind:"Prefab" or "SkinnedMesh" or "PlayableDirector"})
            SaveGlobal(sender,e);
        else if(Watch.Visibility==Visibility.Visible) PreviewMotion(sender,e);
        else if(resource is Clip) ListenGlobal(sender,e);
    }
}
