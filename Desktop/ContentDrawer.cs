using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace UnitySceneExporter;

public partial class MainWindow
{
    bool drawerOpen;
    CancellationTokenSource? drawerRender;

    void SyncDrawer()
    {
        DrawerButton.Visibility=page=="Scene"?Visibility.Visible:Visibility.Collapsed;
        DrawerButton.IsEnabled=scene!=null;
        Drawer.Visibility=drawerOpen && page=="Scene" && scene!=null && !compact
            ?Visibility.Visible:Visibility.Collapsed;
        RefreshDrawer(this,new());
    }

    void ToggleDrawer(object sender,RoutedEventArgs e)
    {
        if(scene==null) return;
        drawerOpen=!drawerOpen;
        SyncDrawer();
        if(drawerOpen) { DrawerSearch.Focus(); DrawerSearch.SelectAll(); }
        else View.Focus();
    }

    void RefreshDrawer(object sender,RoutedEventArgs e)
    {
        if(DrawerItems==null) return;
        drawerRender?.Cancel();
        if(Drawer.Visibility!=Visibility.Visible || DrawerKind.SelectedIndex<0)
        { DrawerItems.ItemsSource=null; return; }
        string query=DrawerSearch.Text.Trim();
        DrawerItems.ItemsSource=catalogs[DrawerKind.SelectedIndex+1]
            .Where(a=>Ui.MatchName(a.Name,query)).ToArray();
        if(DrawerItems.Items.Count>0) DrawerItems.ScrollIntoView(DrawerItems.Items[0]);
        LoadDrawerImages();
    }

    ScrollViewer? drawerScroll;
    void DrawerScroll(object sender,ScrollChangedEventArgs e)
    {
        drawerScroll=e.OriginalSource as ScrollViewer;
        LoadDrawerImages();
    }
    void SlideDrawer(object sender,MouseWheelEventArgs e)
    {
        if(drawerScroll==null) return;
        if(e.Delta>0) drawerScroll.LineLeft(); else drawerScroll.LineRight();
        e.Handled=true;
    }
    async void LoadDrawerImages()
    {
        drawerRender?.Cancel();
        if(!Drawer.IsVisible || DrawerItems.Items.Count==0) return;
        using var source=new CancellationTokenSource();
        drawerRender=source;
        var token=source.Token;
        try
        {
            await Task.Delay(60,token);
            int first=(int)(drawerScroll?.HorizontalOffset??0);
            for(int i=first;i<Math.Min(DrawerItems.Items.Count,first+2+(int)(DrawerItems.ActualWidth/128));i++)
            {
                if(DrawerItems.ItemContainerGenerator.ContainerFromIndex(i)==null) continue;

                var item=(AssetRow)DrawerItems.Items[i];
                if(item.Thumb!=null || item.Resource is UnitySceneExporter.Clip or SceneLight) continue;
                var image=await Task.Run(()=>Thumbnail(item,token),token);
                token.ThrowIfCancellationRequested();
                if(image==null) continue;
                item.SetImage(image);
                thumbnails.Enqueue(item);
                if(thumbnails.Count>256) thumbnails.Dequeue().SetImage(null);
            }
        }
        catch(OperationCanceledException) {}
        catch(Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
        finally { if(drawerRender==source) drawerRender=null; }
    }

    void DrawerKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter) LocateDrawer(sender,e);
    }
    void LocateDrawer(object sender,RoutedEventArgs e)
    {
        if(DrawerItems.SelectedItem is not AssetRow row) return;
        Search.Clear();
        RevealNode(row.Owner);
        Frame(row.Owner.Walk());
        e.Handled=true;
    }
    void ExpandDrawer(object sender,RoutedEventArgs e)
    {
        if(DrawerItems.SelectedItem is AssetRow row) FindAsset(row.Owner,DrawerKind.SelectedIndex+1,row.Resource);
        else if(Scenes.IsEnabled)
        {
            Go("Assets");
            Catalog.SelectedIndex=DrawerKind.SelectedIndex+1;
            Search.Text=DrawerSearch.Text;
        }
    }
}
