using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace UnitySceneExporter;

public partial class MainWindow
{
    int tileWidth=166,tileHeight=182;
    void ResizeTiles(object sender,SelectionChangedEventArgs e)
    {
        if(Assets!=null) ApplyTileSize();
    }
    void ApplyTileSize()
    {
        (tileWidth,tileHeight)=TileScale.SelectedIndex switch {0=>(124,148),2=>(230,230),_=>(166,182)};
        Resources["TileWidth"]=(double)tileWidth;
        Resources["TileHeight"]=(double)tileHeight;
        Resources["ImageHeight"]=(double)tileHeight-68;
        if(Assets.SelectedItem!=null) Assets.ScrollIntoView(Assets.SelectedItem);
        ScheduleTiles();
    }
    bool changingRange;
    void ConfigureRange()
    {
        changingRange=true;
        InstancePanel.Visibility=Visibility.Collapsed;
        Instances.ItemsSource=null;
        RangeFilter.ItemsSource=Catalog.SelectedIndex switch {
            1=>new[]{(Ui.English?"All meshes":"Все меши"),(Ui.English?"Up to 999 triangles":"До 999 треугольников"),"1 000 – 9 999",(Ui.English?"10,000 or more":"10 000 и больше")},
            3=>new[]{(Ui.English?"Any long edge":"Любая длинная сторона"),(Ui.English?"Up to 512 px":"До 512 px"),"513 – 1 024 px","1 025 – 2 048 px",(Ui.English?"Over 2,048 px":"Больше 2 048 px")},
            _=>Array.Empty<string>()
        };
        RangeFilter.Visibility=RangeFilter.Items.Count>0?Visibility.Visible:Visibility.Collapsed;
        if(RangeFilter.Items.Count>0) RangeFilter.SelectedIndex=0;
        changingRange=false;
    }
    void RangeChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!changingRange && Assets!=null) Filter(this,null);
    }
    bool MatchesRange(AssetRow row)
    {
        int range=RangeFilter.SelectedIndex;
        if(range<=0) return true;
        if(row.Resource is Map m)
            return range==(Math.Max(m.Width,m.Height) switch {<=512=>1,<=1024=>2,<=2048=>3,_=>4});
        return range==(row.Triangles switch {<1000=>1,<10000=>2,_=>3});
    }

    sealed record Placement(string Title,Node Node)
    {
        public override string ToString()=>Title;
    }
    void ListInstances(AssetRow? row)
    {
        InstancePanel.Visibility=Visibility.Collapsed;
        Instances.ItemsSource=null;
        if(Catalog.SelectedIndex!=1 || row?.Owner.Geometry is not Geometry mesh) return;
        var entries=parents.Keys.Where(n=>n.Geometry==mesh)
            .Select(n=>new Placement($"{n.Name} #{n.Id} · {NodePath(n)}",n)).ToArray();
        Instances.ItemsSource=entries;
        Instances.SelectedIndex=Math.Max(0,Array.FindIndex(entries,p=>p.Node==row.Owner));
        InstanceCount.Text=(Ui.English?$"Instances · {entries.Length}":$"Экземпляры · {entries.Length}");
        InstancePanel.Visibility=Visibility.Visible;
    }
    void JumpInstance(object sender,RoutedEventArgs e)
    {
        if(Instances.SelectedItem is Placement p) Visit(p.Node);
    }
    void Visit(Node n)
    {
        Search.Clear();
        RevealNode(n);
        Frame(n.Walk());
        if(View.IsHidden(n)) Status.Text=(Ui.English?"Object hidden · H to show":"Объект скрыт · H для показа");
    }

    sealed record Bookmark(string Folder,string Level,string Title,long? ObjectId,
        double X,double Y,double Z,double Yaw,double Pitch,double Distance,bool Fly,double Speed)
    {
        public override string ToString()=>$"{(ObjectId.HasValue?(Ui.English?"Object":"Объект"):(Ui.English?"Camera":"Камера"))} · {Title} ({Level})";
    }
    List<Bookmark> bookmarks=[];
    void RefreshMarks()
    {
        Marks.ItemsSource=bookmarks.Where(b=>string.Equals(b.Folder,folder,StringComparison.OrdinalIgnoreCase)
            && loaded.Contains(b.Level)).ToArray();
        Marks.SelectedIndex=Marks.Items.Count-1;
    }
    string LevelOf(Node node)
    {
        while(parents.TryGetValue(node,out var parent)) node=parent;
        return node.Name.Split(' ')[0];
    }
    void AddCamera(object sender,RoutedEventArgs e)=>AddMark(null);
    void AddObject(object sender,RoutedEventArgs e)
    {
        if(selected==null || !parents.ContainsKey(selected)) { Status.Text=(Ui.English?"Select an object in the hierarchy.":"Выберите объект в иерархии."); return; }
        AddMark(selected);
    }
    void AddMark(Node? n)
    {
        string level=n!=null?LevelOf(n):(Scenes.SelectedItem as Level)?.File??"";
        if(!loaded.Contains(level) || !Scenes.IsEnabled) { Status.Text=(Ui.English?"Wait for the level to load.":"Дождитесь открытия уровня."); return; }
        var title=MarkTitle.Text.Trim();
        if(title=="") title=n?.Name??(Ui.English?$"View {Marks.Items.Count+1}":$"Вид {Marks.Items.Count+1}");
        bookmarks.Add(new(folder,level,title,n?.Id,center.X,center.Y,center.Z,yaw,pitch,distance,fly,speed));
        MarkTitle.Clear();
        RefreshMarks();
        SaveLibrary();
    }
    void DeleteMark(object sender,RoutedEventArgs e)
    {
        if(Marks.SelectedItem is not Bookmark b) return;
        bookmarks.Remove(b);
        RefreshMarks();
        SaveLibrary();
    }
    void JumpMark(object sender,RoutedEventArgs e)
    {
        if(Marks.SelectedItem is not Bookmark b || !Scenes.IsEnabled) return;
        if(b.ObjectId is long id)
        {
            var n=parents.Keys.FirstOrDefault(x=>x.Id==id && LevelOf(x)==b.Level);
            if(n!=null) Visit(n);
            else Status.Text=(Ui.English?"Object not found in this version of the level.":"Объект не найден в текущей версии уровня.");
            return;
        }
        if(fly!=b.Fly) ToggleNavigation(this,new());
        center=new(b.X,b.Y,b.Z);
        yaw=b.Yaw; pitch=b.Pitch; distance=b.Distance; speed=b.Speed;
        if(fly) Navigation.Content=(Ui.English?$"Fly · {speed:G3} m/s":$"Полёт · {speed:G3} м/с");
        UpdateCamera();
        View.Focus();
    }
}
