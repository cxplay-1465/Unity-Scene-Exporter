using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace UnitySceneExporter;

public partial class MainWindow
{
    string page="Home";
    record RecentGame(string Path,string Level,string Title,string Version,int Count);
    List<RecentGame> history=[];
    HashSet<string> stars=[];
    static string Library=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnitySceneExporter","library.json");
    record LibraryData(List<RecentGame> Games,HashSet<string> Stars,double Left,double Right,double W=1400,double H=860,bool Maximized=false,List<Bookmark>? Bookmarks=null,int TileSize=1);
    void SaveLibrary()
    {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Library)!);
            File.WriteAllText(Library,JsonSerializer.Serialize(new LibraryData(history,stars,AssetSlot.Width,RightStack.Width,Width,Height,(fullscreen?oldState:WindowState)==WindowState.Maximized,bookmarks,TileScale.SelectedIndex)));
        } catch(Exception ex) { Status.Text=ex.Message; }
    }
    void Remember(Level level)
    {
        history.RemoveAll(x=>x.Path==folder);
        history.Insert(0,new(folder,level.File,level.ToString(),scene!.Version,Scenes.Items.Count));
        history=history.Take(12).ToList();
        SaveLibrary();
    }
    void SetupWorkspace()
    {
        try {
            if(File.Exists(Library) && JsonSerializer.Deserialize<LibraryData>(File.ReadAllText(Library)) is { Games:not null, Stars:not null } d)
            {
                Width=Math.Max(MinWidth,Math.Min(SystemParameters.WorkArea.Width,d.W));
                Height=Math.Max(MinHeight,Math.Min(SystemParameters.WorkArea.Height,d.H));
                if(d.Maximized) WindowState=WindowState.Maximized;
                bookmarks=d.Bookmarks??[];
                TileScale.SelectedIndex=Math.Clamp(d.TileSize,0,2);
                history=d.Games;
                stars=d.Stars;
                AssetSlot.Width=Math.Clamp(d.Left,190,420);
                RightStack.Width=Math.Clamp(d.Right,240,600);
            }
        } catch(Exception ex) { Status.Text=ex.Message; }
        ApplyTileSize();
        Closing+=(_,e)=>{ if(busy) { e.Cancel=true; Status.Text=(Ui.English?"Wait for the export to finish.":"Дождитесь завершения экспорта."); } else SaveLibrary(); };
        PreviewKeyDown+=(_,e)=>{ if(!e.Handled && Shortcut(e.Key==Key.System?e.SystemKey:e.Key)) e.Handled=true; };
        Tree.PreviewMouseRightButtonDown+=(_,e)=>{
            var obj=e.OriginalSource as DependencyObject;
            while(obj is Visual && obj is not TreeViewItem) obj=VisualTreeHelper.GetParent(obj);
            if(obj is TreeViewItem item) item.IsSelected=true;
        };
        BuildTreeMenu();
        Go("Home");
    }
    void BuildTreeMenu()
    {
        Tree.ContextMenu=new ContextMenu();
        void Item(string title,Action<Node> action)
        {
            var item=new MenuItem {Header=title};
            item.Click+=(_,_)=>{ if(selected!=null) action(selected); };
            Tree.ContextMenu.Items.Add(item);
        }
        Item((Ui.English?"Frame     F":"В фокус     F"),n=>Frame(n.Walk()));
        Item((Ui.English?"Isolate     /":"Изолировать     /"),_=>Solo(this,new()));
        Item((Ui.English?"Hide branch":"Скрыть ветку"),n=>{ View.Hide(n); RefreshVisibility(); });
        Item((Ui.English?"Show branch":"Показать ветку"),n=>{ View.ShowBranch(n); RefreshVisibility(); });
        Item((Ui.English?"Show all     Alt+H":"Показать всё     Alt+H"),_=>RestoreItems(this,new()));
        Item((Ui.English?"Parent":"Родитель"),n=>{if(parents.TryGetValue(n,out var p)) RevealNode(p);});
        Item((Ui.English?"First child":"Первый дочерний объект"),n=>{if(n.Children.Count>0) RevealNode(n.Children[0]);});
        Item((Ui.English?"Find mesh in Assets":"Найти меш в Assets"),n=>FindAsset(n,1,null));
        Item((Ui.English?"Copy name":"Копировать имя"),n=>Copy(n.Name));
        Item((Ui.English?"Copy path":"Копировать путь"),n=>Copy(NodePath(n)));
        Item((Ui.English?"Copy transform":"Копировать Transform"),n=>Copy($"{n.Position} {n.Rotation} {n.Scale}"));
        Item((Ui.English?"Queue branch":"В очередь · ветка"),n=>AddJob(n,true));
        Item((Ui.English?"Export…":"Экспорт…"),_=>Go("Export"));
    }
    static void Copy(string value)
    {
        try { Clipboard.SetText(value); } catch(System.Runtime.InteropServices.COMException) {}
    }
    string NodePath(Node n)
    {
        var path=n.Name;
        while(parents.TryGetValue(n,out var p)) { path=p.Name+"/"+path; n=p; }
        return path;
    }
    bool compact,fullscreen;
    WindowState oldState;
    bool Shortcut(Key key)
    {
        var mods=Keyboard.Modifiers;
        if(page=="Scene" && !compact && (key==Key.Space && mods==ModifierKeys.Control || key==Key.Escape && Drawer.IsVisible))
        { ToggleDrawer(this,new()); return true; }
        if(key==Key.F11)
        {
            if(!fullscreen) oldState=WindowState;
            WindowState=WindowState.Normal;
            fullscreen=!fullscreen;
            WindowStyle=fullscreen?WindowStyle.None:WindowStyle.SingleBorderWindow;
            WindowState=fullscreen?WindowState.Maximized:oldState;
            return true;
        }
        if(key==Key.O && mods==ModifierKeys.Control && Browse.IsEnabled) { Choose(this,new()); return true; }
        if(!Workspace.IsVisible || (!compact && Keyboard.FocusedElement is TextBox)) return false;
        if(page=="Assets" && !compact && key==Key.Escape && Viewer.IsVisible) { Tiles(true); return true; }
        if(key==Key.Tab || (key==Key.Escape && compact)) { Compact(!compact); return true; }
        if(key==Key.F && mods==ModifierKeys.Control) { Search.Focus(); Search.SelectAll(); return true; }
        if(page=="Scene" && key==Key.H && mods==ModifierKeys.Alt) { RestoreItems(this,new()); return true; }
        if(selected==null || (page=="Assets" && currentAsset==null)) return false;
        if(key==Key.C && mods==ModifierKeys.Control) { Copy(selected.Name); return true; }
        if(key==Key.E && mods.HasFlag(ModifierKeys.Control) && !busy)
        {
            if(AddJob(selected,mods.HasFlag(ModifierKeys.Shift))) { Go("Export"); RunQueue(Queue.Items[Queue.Items.Count-1],new()); }
            return true;
        }
        if(page=="Scene")
        {
            if(key==Key.H) { if(mods==ModifierKeys.Shift) Solo(this,new()); else ToggleBranch(selected); return true; }
            if(key is Key.Divide or Key.OemQuestion) { Solo(this,new()); return true; }
        }
        return false;
    }
    void ExpandView(object sender,RoutedEventArgs e)=>Compact(true);
    void QueueAssets(object sender,RoutedEventArgs e)
    {
        foreach(AssetRow row in Assets.SelectedItems) AddJob(row.Owner,false);
    }
    void Compact(bool value)
    {
        compact=value;
        foreach(var el in new UIElement[]{TopBar,Sidebar,Inspector,LeftGrip,RightGrip,Toolbar,Footer,StatusBar})
            el.Visibility=value?Visibility.Collapsed:Visibility.Visible;
        SyncPanels();
        if(Gallery.IsVisible) Toolbar.Visibility=Visibility.Collapsed;
        if(value && Host.IsVisible) View.Focus();
    }
    void ResizeLeft(object sender,System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        =>AssetSlot.Width=Math.Clamp(AssetSlot.ActualWidth+e.HorizontalChange,190,Math.Clamp(ActualWidth-RightStack.ActualWidth-300,190,460));
    void Navigate(object sender,RoutedEventArgs e)=>Go((string)((Button)sender).Tag);
    void ShowExport(object sender,RoutedEventArgs e)
    {
        if(preferences.ExportAction is not (InspectorAction.Queue or InspectorAction.Export))
        { Go("Export"); return; }
        if(selected==null || busy) return;
        bool branch=page!="Assets" && (selected.Geometry==null || selected.Children.Count>0);
        if(preferences.ExportAction==InspectorAction.Queue) AddJob(selected,branch);
        else if(CreateJob(selected,branch) is Job job) RunQueue(job,e);
    }
    (double yaw,double pitch,double distance,Point3D center,bool fly,double speed,string nav,string hint) saved;
    void Go(string target)
    {
        if(target=="Assets" && (!Scenes.IsEnabled || scene==null)) { Status.Text=(Ui.English?"Open a scene first.":"Сначала откройте сцену."); return; }
        if(target!="Scene" && motion!=null) StopMotion();
        if(compact) Compact(false);
        if(page=="Assets" && target!="Assets")
        {
            player.Stop();
            View.PreviewNode=null;
            (yaw,pitch,distance,center,fly,speed,Navigation.Content,Hint.Text)=saved;
            UpdateCamera();
            MapPreview.Source=null;
            MapPreview.Visibility=Visibility.Collapsed;
            Host.Visibility=Visibility.Visible;
        }
        bool assets=target=="Assets";
        if(assets && page!="Assets")
        {
            saved=(yaw,pitch,distance,center,fly,speed,(string)Navigation.Content,Hint.Text);
            if(fly) ToggleNavigation(this,new());
            Star.IsEnabled=FindOwner.IsEnabled=false;
            currentAsset=null;
        }
        if(page=="Global" && target!="Global") player.Stop();
        page=target;
        GlobalPage.Visibility=target=="Global"?Visibility.Visible:Visibility.Collapsed;
        if(target=="Global") { StartGlobal(); if(GlobalType.SelectedItem==ClipCategory) SearchGlobal(this,new()); }
        Visibility Show(bool v)=>v?Visibility.Visible:Visibility.Collapsed;
        HomePage.Visibility=Show(page=="Home");
        Workspace.Visibility=Show(assets || page=="Scene");
        SyncPanels();
        ExportPage.Visibility=Show(page=="Export");
        SettingsPage.Visibility=Show(page=="Settings");
        foreach(Button b in Tabs.Children)
        {
            if((string)b.Tag==page) { b.SetResourceReference(BackgroundProperty,"PanelColor"); b.BorderThickness=new Thickness(0,2,0,0); }
            else { b.ClearValue(BackgroundProperty); b.BorderThickness=new Thickness(0); }
        }
        MarksPanel.Visibility=Show(!assets);
        if(!assets) InstancePanel.Visibility=Visibility.Collapsed;
        WorkspaceTitle.Text="";
        AssetTools.Visibility=Catalog.Visibility=Stars.Visibility=Star.Visibility=FindOwner.Visibility=Show(assets);
        Tiles(assets);
        if(!assets) Catalog.SelectedIndex=0;
        else if(Catalog.SelectedIndex==0) Catalog.SelectedIndex=1;
        if(assets && Assets.SelectedItem is AssetRow tile && currentAsset==null) SelectTile(tile);
        if(page=="Home")
        {
            Recent.Children.Clear();
            NoRecent.Visibility=Show(history.Count==0);
            foreach(var game in history.ToArray())
            {
                var panel=new DockPanel();
                var forget=new Button {Content="×",ToolTip=(Ui.English?"Remove from list":"Убрать из списка")};
                DockPanel.SetDock(forget,Dock.Right);
                forget.Click+=(_,_)=>{ history.Remove(game); SaveLibrary(); Go("Home"); };
                panel.Children.Add(forget);
                var button=new Button { Padding=new Thickness(10,12,10,12), Content=(Ui.English?$"{Path.GetFileName(game.Path)}   ·   Unity {game.Version}   ·   scenes {game.Count}\n{game.Title}":$"{Path.GetFileName(game.Path)}   ·   Unity {game.Version}   ·   сцен {game.Count}\n{game.Title}"), ToolTip=game.Path,IsEnabled=Scenes.IsEnabled };
                button.Click+=(_,_)=>Open(game.Path);
                panel.Children.Add(button);
                Recent.Children.Add(panel);
            }
        }
        if(page=="Export")
        {
            Candidate.Text=selected==null?(Ui.English?"Select an object in Scene":"Выберите объект на вкладке «Сцена»"):NodePath(selected);
            Destination.Text=ExportDirectory();
            BranchButton.IsEnabled=selected!=null;
            MeshButton.IsEnabled=selected?.Geometry!=null;
        }
        View.Invalidate();
    }
    string StarKey(AssetRow a)=>$"{folder}|{Catalog.SelectedIndex}|{a.Name}|{NodePath(a.Owner)}";
    void RefreshAssets(object sender,RoutedEventArgs e)=>Filter(this,null);
    AssetRow? currentAsset;
    void Favorite(object sender,RoutedEventArgs e)
    {
        if(currentAsset is not AssetRow row) return;
        var key=StarKey(row);
        if(!stars.Add(key)) stars.Remove(key);
        SaveLibrary();
        if(Stars.IsChecked==true) Filter(this,null);
        else Star.Content=stars.Contains(key)?(Ui.English?"★ Remove favorite":"★ Убрать из избранного"):(Ui.English?"☆ Add favorite":"☆ В избранное");
    }
    void FindScene(object sender,RoutedEventArgs e)
    {
        if(selected is Node n) { RevealNode(n); Frame(n.Walk()); }
    }
    void FindAsset(Node n,int index,object? resource)
    {
        var match=CatalogRows(index).FirstOrDefault(a=>index==1?(MeshMode.SelectedIndex==1?a.Owner==n:a.Owner.Geometry==n.Geometry):
            resource is Map m && a.Resource is Map other?m.Path==other.Path && m.Start==other.Start:a.Resource==resource);
        if(match==null) { Status.Text=(Ui.English?"Asset not found":"Ресурс не найден"); return; }
        Go("Assets");
        Stars.IsChecked=false;
        Catalog.SelectedIndex=index;
        if(RangeFilter.Items.Count>0) RangeFilter.SelectedIndex=0;
        Search.Clear();
        Filter(this,null);
        Assets.SelectedItem=match;
        Assets.ScrollIntoView(match);
    }
    void PreviewAsset(AssetRow? row)
    {
        currentAsset=row;
        View.PreviewNode=row?.Owner;
        MapPreview.Visibility=Visibility.Collapsed;
        MapPreview.Source=null;
        Host.Visibility=Visibility.Visible;
        View.Invalidate();
        FindOwner.IsEnabled=Star.IsEnabled=row!=null;
        if(row==null) return;
        Inspect(row.Owner);
        Star.Content=stars.Contains(StarKey(row))?(Ui.English?"★ Remove favorite":"★ Убрать из избранного"):(Ui.English?"☆ Add favorite":"☆ В избранное");
        Frame([row.Owner]);
        try {
            var image=row.Resource switch { Map map=>map.Decode(true), Surface m=>m.Preview,_=>null };
            if(image!=null)
            {
                MapPreview.Source=image;
                Host.Visibility=Visibility.Collapsed;
                MapPreview.Visibility=Visibility.Visible;
            }
        } catch(Exception ex) { Status.Text=ex.Message; }
    }
    int priorFormat;
    bool priorLights;
    string ExportDirectory()=>Path.Combine(preferences.Output,Path.GetFileName(folder),Profile.SelectedIndex==1?"Unreal":"", "Meshes");
    void ChangeProfile(object sender,SelectionChangedEventArgs e)
    {
        if(Format==null) return;
        bool ue=Profile.SelectedIndex==1;
        if(ue) { priorFormat=Format.SelectedIndex; priorLights=Lights.IsChecked==true; }
        Format.SelectedIndex=ue?1:priorFormat;
        Lights.IsChecked=!ue && priorLights;
        Format.IsEnabled=Lights.IsEnabled=!ue;
        UnrealTools.Visibility=ue?Visibility.Visible:Visibility.Collapsed;
        Destination.Text=ExportDirectory();
    }
    record Job(Node Root,bool Branch,string Target,bool Rig,int Format,bool Maps,bool Lights,UnrealOptions? Unreal,bool BindPose,bool Animations,string TextureRoot,AnimationSource[]? Selection,bool Flip)
    {
        public override string ToString()=>(Flip?(Ui.English?"Flip normals · ":"Переворот нормалей · "):"")+(Unreal==null?"":"UE · "+(Unreal.Hull?"UCX · ":"")+(Unreal.LightUV?"UV2 · ":""))+Root.Name+"   ·   "+(Branch?(Ui.English?"branch":"ветка"):(Ui.English?"mesh":"меш"))+"   ·   "+new[]{"FBX + BLEND","FBX","BLEND"}[Format]+(Rig?(BindPose?" · Bind Pose":" · Scene Pose")+(Animations?" + Actions"+(Selection==null?"":$" ({Selection.Length})"):""):"")+(Maps?(Ui.English?" · textures":" · текстуры"):"")+(Lights?(Ui.English?" · lights":" · свет"):"")+"   ·   "+Target;
    }
    void Enqueue(object sender,RoutedEventArgs e)
    {
        if(selected!=null) AddJob(selected,sender!=MeshButton);
    }
    bool AddJob(Node n,bool branch)
    {
        if(CreateJob(n,branch) is not Job job) return false;
        Queue.Items.Add(job);
        Status.Text=(Ui.English?"Queued ":"В очереди ")+Queue.Items.Count+" · "+n.Name;
        return true;
    }
    Job? CreateJob(Node n,bool branch)
    {
        if(!branch && n.Geometry==null) { Status.Text=(Ui.English?"Select a mesh.":"Выберите меш."); return null; }
        var ue=Profile.SelectedIndex==1?new UnrealOptions(Prefixes.IsChecked==true,Hull.IsChecked==true,LightUV.IsChecked==true):null;
        return new Job(n,branch,ExportDirectory(),Rig.IsChecked==true,Format.SelectedIndex,Textures.IsChecked==true,Lights.IsChecked==true,ue,BindRest.IsChecked==true,Clips.IsChecked==true,Path.Combine(preferences.Output,"Exports"),chosenClips.Count==0?null:chosenClips.Values.ToArray(),FlipFaces.IsChecked==true);
    }
    void RemoveJob(object sender,RoutedEventArgs e)
    {
        if(Queue.SelectedIndex>=0) Queue.Items.RemoveAt(Queue.SelectedIndex);
    }
    string? lastOutput;
    void Reveal(object sender,RoutedEventArgs e)
    {
        try {
            var dir=(Queue.SelectedItem as Job)?.Target??lastOutput??preferences.Output;
            Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true});
        } catch(Exception ex) { Status.Text=ex.Message; }
    }
    async void RunQueue(object sender,RoutedEventArgs e)
    {
        if(busy || (sender is not Job && Queue.Items.Count==0)) return;
        if(!File.Exists(blender))
        {
            var dialog=new Microsoft.Win32.OpenFileDialog { Filter="Blender|blender.exe" };
            if(dialog.ShowDialog()!=true) return;
            blender=dialog.FileName;
        }
        var executable=blender;
        busy=true;
        Remove.IsEnabled=Run.IsEnabled=false;
        Progress.Visibility=Visibility.Visible;
        ResultLog.Text="";
        Job[] jobs=sender is Job quick?[quick]:Queue.Items.Cast<Job>().ToArray();
        int i=0;
        string? failure=null;
        foreach(var job in jobs)
        {
            Status.Text=(Ui.English?$"Export {++i}/{jobs.Length} · {job.Root.Name}":$"Экспорт {++i}/{jobs.Length} · {job.Root.Name}");
            try {
                var result=await Task.Run(()=>Exporter.Save(job.Root,job.Branch,job.Target,executable,job.Rig,job.Format,job.Maps,job.Lights,job.Unreal,job.BindPose,job.Animations,job.TextureRoot,job.Selection,job.Flip));
                lastOutput=job.Target;
                ResultLog.Text+=result+"\n";
                for(int j=0;j<Queue.Items.Count;j++)
                    if(ReferenceEquals(Queue.Items[j],job)) { Queue.Items.RemoveAt(j); break; }
            } catch(Exception ex) { failure=job.Root.Name+" · "+ex.Message; ResultLog.Text+=failure+"\n"; }
        }
        busy=false;
        Remove.IsEnabled=Run.IsEnabled=true;
        Actions.IsEnabled=selected!=null;
        if(Scenes.IsEnabled) Progress.Visibility=Visibility.Collapsed;
        Status.Text=failure??(Ui.English?$"Export complete · remaining jobs {Queue.Items.Count}":$"Экспорт завершён · осталось в очереди {Queue.Items.Count}");
    }
}
