using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace UnitySceneExporter;

public partial class MainWindow : Window
{
    readonly SceneView View=new();
    PerspectiveCamera camera=>View.Camera;
    readonly Dictionary<Node,TreeViewItem> rows = new();
    readonly MediaPlayer player = new();
    readonly string cache = Directory.CreateTempSubdirectory("SceneAudio").FullName;
    SceneCache sceneCache=new();
    SceneData? scene;
    Node? selected;
    string folder = "", blender = "";
    Preferences preferences = Preferences.Load();

    void ApplyPreferences()
    {
        Ui.Apply(Resources,preferences);
        Rig.IsChecked=preferences.ExportRig;
        BindRest.IsChecked=preferences.BindPose;
        Clips.IsChecked=preferences.ExportAnimations;
        preferences.ApplyTheme(this);
        blender = string.IsNullOrWhiteSpace(preferences.BlenderPath) ? Exporter.Blender() ?? "" : preferences.BlenderPath;
        View.FogDistance=(float)Math.Clamp(preferences.FogDistance,0,500);
        View.ConfigureGraphics(preferences.Samples,preferences.Anisotropy);
        View.CullBackFaces = preferences.CullBackFaces;
        camera.FieldOfView = preferences.FieldOfView;
        if (selected != null) Inspect(selected);
        View.Invalidate();
    }

    void OpenSettings(object? sender, RoutedEventArgs? e)
    {
        if(page=="Settings") return;
        var previous=page;
        var editor=new SettingsWindow(preferences);
        editor.Done+=value=>{
            if(value!=null)
            {
                preferences=value;
                ApplyPreferences();
                BuildTreeMenu();
                Queue.Items.Refresh();
                RefreshMarks();
                if(scene!=null) Filter(this,null);
                if(library!=null) SearchGlobal(this,new());
                Status.Text=Ui.English?"Settings saved":"Настройки сохранены";
                NavigationLabels();
            }
            Go(previous);
        };
        SettingsPage.Content=editor;
        Go("Settings");
    }
    double yaw=.65, pitch=.3, distance=10;
    Point3D center;
    Point last;
    bool busy;
    bool fly=true;
    double speed=5;
    readonly System.Diagnostics.Stopwatch clock=new();
    bool dragPending;
    void StartFrames(Key key=Key.None)
    {
        if(key is not (Key.None or Key.W or Key.A or Key.S or Key.D or Key.Q or Key.E) || clock.IsRunning) return;
        clock.Restart();
        CompositionTarget.Rendering+=Tick;
    }
    void StopFrames()
    {
        CompositionTarget.Rendering-=Tick;
        clock.Reset();
        dragPending=false;
    }

    void ResizeInspector(object sender,System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        => RightStack.Width=Math.Clamp(RightStack.ActualWidth-e.HorizontalChange,240,Math.Max(240,ActualWidth-570));

    void ToggleNavigation(object sender,RoutedEventArgs e)
    {
        fly=!fly;
        NavigationLabels();
        View.Focus();
    }
    void NavigationLabels()
    {
        Navigation.Content=fly?(Ui.English?"Fly":"Полёт"):(Ui.English?"Orbit":"Орбита");
        Hint.Text=fly?(Ui.English?"RMB look   ·   WASD fly   ·   Q/E height   ·   Shift boost   ·   Wheel speed":"ПКМ  обзор   ·   WASD  полёт   ·   Q/E  высота   ·   Shift  быстрее   ·   Колесо  скорость")
            :(Ui.English?"LMB select   ·   RMB rotate   ·   MMB pan   ·   Wheel zoom":"ЛКМ  выбор   ·   ПКМ  вращение   ·   СКМ  сдвиг   ·   Колесо  масштаб");
    }

    void Tick(object? sender,EventArgs e)
    {
        double seconds=Math.Min(clock.Elapsed.TotalSeconds,.05);
        clock.Restart();
        if (!Viewer.IsVisible || !Workspace.IsVisible || !Host.IsVisible || !IsActive || scene==null) { StopFrames(); return; }
        bool redraw=dragPending;
        dragPending=false;
        bool moving=fly && Keyboard.FocusedElement is not TextBox && !Mode.IsDropDownOpen && !Scenes.IsDropDownOpen && !Catalog.IsDropDownOpen && AdvanceFlight(seconds);
        if(redraw || moving) View.Refresh();
        if(!moving && !dragPending) StopFrames();
    }

    bool AdvanceFlight(double seconds)
    {
        int Axis(Key positive,Key negative)=>(Keyboard.IsKeyDown(positive)?1:0)-(Keyboard.IsKeyDown(negative)?1:0);
        var right=Vector3D.CrossProduct(camera.UpDirection,camera.LookDirection);
        right.Normalize();
        var motion=camera.LookDirection*Axis(Key.W,Key.S)+right*Axis(Key.D,Key.A)+camera.UpDirection*Axis(Key.E,Key.Q);
        if (motion.LengthSquared==0) return false;
        motion.Normalize();
        center+=motion*speed*seconds*((Keyboard.Modifiers&ModifierKeys.Shift)!=0?4:1);
        camera.Position=center-camera.LookDirection*distance;
        return true;
    }

    public MainWindow(string? path)
    {
        InitializeComponent();
        ApplyPreferences();
        foreach(var option in new[]{Rig,BindRest,Clips})
            option.Click+=(_,_)=>{
                preferences=preferences with {ExportRig=Rig.IsChecked==true,
                    BindPose=BindRest.IsChecked==true,ExportAnimations=Clips.IsChecked==true};
                try { preferences.Save(); }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { Status.Text=ex.Message; }
            };
        PreviewKeyDown += (_,e)=> { if(e.Key==Key.OemComma && Keyboard.Modifiers==ModifierKeys.Control) { e.Handled=true; OpenSettings(this,null); } };
        Host.Child=View;
        Mode.ItemsSource=Enum.GetValues<Shading>();
        Mode.SelectedIndex=0;
        InitCompass();
        SetupWorkspace();
        View.MouseDown+=Down;
        View.MouseMove+=MoveView;
        View.MouseWheel+=Zoom;
        View.MouseUp+=(_,_)=>View.Capture=false;
        View.KeyDown+=(_,e)=>{
            StartFrames(KeyInterop.KeyFromVirtualKey((int)e.KeyCode));
            if(Shortcut(KeyInterop.KeyFromVirtualKey((int)e.KeyCode))) { e.SuppressKeyPress=true; return; }
            if(e.Control && e.KeyCode==Forms.Keys.Oemcomma) { e.SuppressKeyPress=true; OpenSettings(this,null); return; }
            if (selected==null || page=="Assets") return;
            if (e.KeyCode==Forms.Keys.F) Frame(selected.Walk());

        };
        PreviewKeyDown+=(_,e)=>StartFrames(e.Key);
        PreviewKeyUp+=(_,e)=>StartFrames(e.Key);
        View.KeyUp+=(_,e)=>StartFrames(KeyInterop.KeyFromVirtualKey((int)e.KeyCode));
        SeekBar.PreviewMouseDown+=(_,_)=>PauseMotion();
        Closed+=(_,_)=> { PauseMotion(); StopFrames(); View.Dispose(); };
        SizeChanged+=(_,_)=>RightStack.MaxWidth=Math.Max(240,ActualWidth-570);
        PreviewKeyDown += (_,e)=> { if (Viewer.IsVisible && Keyboard.Modifiers==ModifierKeys.None && e.Key==Key.F && Keyboard.FocusedElement is not TextBox && selected!=null) Frame(selected.Walk()); };
        player.MediaFailed += (_,e)=>Status.Text=e.ErrorException.Message;
        Closed += (_,_)=> { player.Close(); try { Directory.Delete(cache,true); } catch (IOException) {} };
        Loaded += (_,_)=> { if (!string.IsNullOrWhiteSpace(path)) Open(Path.GetFullPath(path)); else Status.Text=(Ui.English?"Open a *_Data folder and select a scene.":"Откройте папку *_Data и выберите сцену."); };
    }

    void Choose(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFolderDialog { Title=(Ui.English?"Choose a game *_Data folder":"Выберите каталог игры *_Data") };
        if (Scenes.IsEnabled && dialog.ShowDialog()==true) Open(dialog.FolderName);
    }

    sealed record Level(string File,string? Title)
    {
        public override string ToString()=>Title==null?File:$"{File} · {Title}";
    }

    readonly Dictionary<Node,Node> parents=new();
    readonly HashSet<string> loaded=new();
    static string[] SceneNames(string folder)
    {
        try
        {
            using var file=new AssetFile(Path.Combine(folder,"globalgamemanagers"));
            var entry=file.Entries.Values.First(e=>e.Type==141);
            using var reader=file.Object(entry);
            var titles=new string[AssetFile.Count(reader,100000)];
            for(int i=0;i<titles.Length;i++)
                titles[i]=Path.GetFileNameWithoutExtension(AssetFile.String(reader));
            return titles;
        }
        catch(Exception ex) when(ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException or IndexOutOfRangeException)
        {
            return [];
        }
    }

    readonly HashSet<string> warnedVersions=new();

    void HideVersionWarning(object sender,RoutedEventArgs e)=>VersionBanner.Visibility=Visibility.Collapsed;

    void WarnVersion(string version)
    {
        if(AssetFile.KnownLayout(version) || !warnedVersions.Add(version)) return;
        string label=string.IsNullOrWhiteSpace(version)?"Unity":"Unity "+version;
        VersionMessage.Text=Ui.English
            ? $"{label} · Untested version. Loading in experimental mode. Some objects may be missing or displayed incorrectly."
            : $"{label} · Эта версия не протестирована. Открываем в экспериментальном режиме. Некоторые объекты могут отсутствовать или отображаться неверно.";
        DismissVersion.ToolTip=Ui.English?"Dismiss for this game":"Скрыть до следующего открытия игры";
        VersionBanner.Visibility=Visibility.Visible;
    }

    void CheckGameVersion(string path,string? level)
    {
        warnedVersions.Clear();
        VersionBanner.Visibility=Visibility.Collapsed;
        var files=new[]{Path.Combine(path,"globalgamemanagers"),level==null?null:Path.Combine(path,level)}
            .Concat(Directory.EnumerateFiles(path,"*.assets"));
        foreach(var file in files)
        {
            if(file==null || !File.Exists(file)) continue;
            try { WarnVersion(AssetFile.ReadVersion(file)); return; }
            catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { System.Diagnostics.Debug.WriteLine(ex.Message); }
        }
    }

    void Open(string path,bool globalOnly=false)
    {
        if(!Scenes.IsEnabled) return;
        try
        {
            var names=Directory.EnumerateFiles(path,"level*").Select(Path.GetFileName)
                .Where(n=>n!=null && int.TryParse(n.AsSpan(5),out _)).OrderBy(n=>int.Parse(n![5..])).ToList();
            if(names.Count==0 && !Directory.EnumerateFiles(path,"*.assets").Any())
                throw new InvalidDataException(Ui.English?"No levels or assets found.":"Нет уровней или файлов .assets.");
            // Detach the old selection even when the new game uses identical level names.
            Scenes.SelectedIndex=-1;
            Go("Scene");
            Additive.IsChecked=false;
            CheckGameVersion(path,names.FirstOrDefault());
            var titles=SceneNames(path);
            ResetGlobal();
            folder=path;
            Game.Text=Path.GetFileName(path);
            Scenes.ItemsSource=names.Select(n=>new Level(n!,titles.ElementAtOrDefault(int.Parse(n![5..])))).ToArray();
            if(globalOnly || names.Count==0)
            {
                StopMotion();
                player.Close();
                ClearViewport();
                selected=null;
                View.Selection=null;
                Details.Children.Clear();
                Actions.IsEnabled=false;
                Status.Text=Ui.English?"Global · select an asset":"Global · выберите ресурс";
                Go("Global");
                return;
            }
            Scenes.SelectedIndex=Math.Max(0,names.IndexOf(history.FirstOrDefault(h=>h.Path==path)?.Level));
        }
        catch (Exception ex) { Status.Text=ex.Message; }
    }

    void ClearViewport()
    {
        sceneCache=new SceneCache(preferences.PreviewSize);
        scene=null;
        levelInfo.Clear();
        currentAsset=null;
        Instances.ItemsSource=null;
        loaded.Clear();
        RefreshMarks();
        parents.Clear();
        Assets.ItemsSource=null;
        IndexAssets();
        Tree.Items.Clear();
        rows.Clear();
        View.SetScene(null);
    }

    async void LoadScene(object sender,SelectionChangedEventArgs e)
    {
        if (Scenes.SelectedItem is not Level level) return;
        await DisplayLevel(level);
    }
    async Task DisplayLevel(Level level,Hit? prefab=null)
    {
        StopMotion();
        Go("Scene");
        Progress.Visibility=Visibility.Visible;
        bool append=prefab==null && Additive.IsChecked==true && scene!=null;
        if(append && loaded.Contains(level.File)) { Progress.Visibility=Visibility.Collapsed; return; }
        Browse.IsEnabled=Scenes.IsEnabled=Additive.IsEnabled=false;
        player.Close();
        Actions.IsEnabled=false;
        Status.Text=(Ui.English?"Loading ":"Загрузка ")+level+"…";
        try
        {
            if(!append) ClearViewport();
            selected=null;
            View.Selection=null;
            Details.Children.Clear();
            Search.Clear();
            if(!append) Ui.ClearHints();
            var data=await Task.Run(()=>SceneData.Load(prefab?.File??Path.Combine(folder,level.File),sceneCache,prefab?.Id,
                version=>Dispatcher.InvokeAsync(()=>WarnVersion(version))));
            if(View.IsDisposed) return;
            scene??=new SceneData { Version=data.Version };
            var container=new Node { Name=level.ToString(),World=Matrix4x4.Identity };
            container.Children.AddRange(data.Roots);
            scene.Roots.Add(container);
            Status.Text=(Ui.English?"Preparing geometry and lights · ":"Подготовка геометрии и света · ")+level;
            try { await View.AppendAsync(scene,container); }
            catch
            {
                scene.Roots.Remove(container);
                if(!View.IsDisposed) View.RemoveLevel(scene,container);
                throw;
            }
            if(View.IsDisposed) return;
            scene.Meshes+=data.Meshes;
            scene.MeshErrors+=data.MeshErrors;
            if(data.MeshErrors>0) scene.FirstMeshError=data.FirstMeshError;
            loaded.Add(level.File);
            levelInfo[container]=(level.File,data.Meshes,data.MeshErrors,data.FirstMeshError);
            if(prefab==null) Remember(level);
            RefreshMarks();
            foreach(var node in container.Walk())
                foreach(var child in node.Children) parents[child]=node;
            UseBaked.IsEnabled=parents.Keys.Any(n=>n.Baked!=null);
            IndexAssets();
            Filter(this,null);

            if(!append || scene.Meshes==data.Meshes) Fit(this,new());
            if(prefab!=null && parents.Keys.FirstOrDefault(n=>n.Id==prefab.Id) is Node target)
            {
                RevealNode(target);
                Frame(target.Walk());
            }
            Status.Text=(Ui.English?$"Unity {scene.Version}    ·    {parents.Count:N0} objects    ·    {scene.Meshes:N0} meshes    ·    Lights {View.ActiveLights}/{catalogs[5].Count}    ·    Skipped {scene.MeshErrors}    {scene.FirstMeshError}":$"Unity {scene.Version}    ·    {parents.Count:N0} объектов    ·    {scene.Meshes:N0} мешей    ·    Свет {View.ActiveLights}/{catalogs[5].Count}    ·    Пропущено {scene.MeshErrors}    {scene.FirstMeshError}");
        }
        catch (Exception ex)
        {
            sceneCache.Retain(scene?.Roots??[]);
            // Allow selecting the failed level again without switching games.
            if(prefab==null && !loaded.Contains(level.File)) Scenes.SelectedIndex=-1;
            Status.Text=(Ui.English?"Could not load ":"Не удалось загрузить ")+level.File+" · "+ex.Message;
        }
        finally { if(!busy) Progress.Visibility=Visibility.Collapsed; Browse.IsEnabled=Scenes.IsEnabled=Additive.IsEnabled=true; StatsButton.IsEnabled=levelInfo.Count>0; }
    }

    sealed class AssetRow(string name,Node owner,object? resource=null):System.ComponentModel.INotifyPropertyChanged
    {
        public string Name { get; }=name;
        public Node Owner { get; }=owner;
        public object? Resource { get; }=resource;
        public string? PlacementPath { get; init; }
        public string Display=>Ui.Display(PlacementPath==null?Name:Owner.Name);
        public string TileHint=>PlacementPath==null?Display:$"{Name}\n{PlacementPath}  #{Owner.Id}";
        public ImageSource? Thumb {get;set;}
        public string Symbol=>Resource switch { Clip _=>"♫",SceneLight=>"☼",_=>"" };
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public void SetImage(ImageSource? value) { Thumb=value; PropertyChanged?.Invoke(this,new(nameof(Thumb))); }
        public int Triangles=>Owner.Geometry?.Parts.Sum(p=>p.Length/3)??0;
        public long Size=>Resource switch { Map map=>map.Size,Clip c=>c.Size,Surface m=>m.Maps.Sum(t=>(long)t.Size),_=>Owner.Geometry?.Vertices.Length??0 };
        public string Info=>PlacementPath!=null?$"#{Owner.Id} · {Name}":Resource switch { Map m=>(Ui.English?$"{m.Width} × {m.Height} · {Size/1024:N0} KB":$"{m.Width} × {m.Height} · {Size/1024:N0} КБ"),Clip _=>(Ui.English?$"{Size/1024:N0} KB":$"{Size/1024:N0} КБ"), Surface m=>(Ui.English?$"Maps {m.Maps.Count}":$"Карт {m.Maps.Count}"), SceneLight=>Owner.Name,_=>(Ui.English?$"{Triangles:N0} tris":$"{Triangles:N0} треуг.") };
        public override string ToString()=>Name;
    }
    readonly List<AssetRow>[] catalogs=[[],[],[],[],[],[]];
    readonly List<AssetRow> placements=[];
    IEnumerable<AssetRow> CatalogRows(int index)=>index==1 && MeshMode.SelectedIndex==1 ? placements : catalogs[index];

    void ChangeMeshMode(object sender,SelectionChangedEventArgs e)
    {
        if(Assets==null || Catalog.SelectedIndex!=1) return;
        var previous=Assets.SelectedItems.Cast<AssetRow>().Select(a=>a.Owner).ToHashSet();
        Filter(this,null);
        if(previous.Count==0) return;
        var geometry=previous.Select(n=>n.Geometry).ToHashSet();
        var matches=Assets.Items.Cast<AssetRow>().Where(a=>MeshMode.SelectedIndex==1?
            previous.Contains(a.Owner):geometry.Contains(a.Owner.Geometry)).ToList();
        foreach(var row in matches) Assets.SelectedItems.Add(row);
        if(matches.Count>0) Assets.ScrollIntoView(matches[0]);
    }

    void IndexAssets()
    {
        ClearTiles();
        placements.Clear();
        StatsButton.IsEnabled=levelInfo.Count>0;
        foreach(var list in catalogs) list.Clear();
        var seen=new HashSet<object>();
        foreach(var node in parents.Keys)
        {
            if(node.Geometry is Geometry g)
            {
                if(seen.Add(g)) catalogs[1].Add(new AssetRow(g.Name,node));
                placements.Add(new AssetRow(g.Name,node){PlacementPath=NodePath(node)});
            }
            if(node.Light is SceneLight lamp) catalogs[5].Add(new AssetRow($"{lamp.Kind} · {node.Name}",node,lamp));
            if(node.Audio is Clip clip && seen.Add(clip))
                catalogs[4].Add(new AssetRow(clip.Name,node,clip));
            foreach(var surface in node.Materials)
            {
                if(!seen.Add(surface)) continue;
                catalogs[2].Add(new AssetRow(surface.Name,node,surface));
                foreach(var map in surface.Maps)
                    if(seen.Add((map.Path,map.Start))) catalogs[3].Add(new AssetRow(map.Name,node,map));
            }
        }
        placements.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.PlacementPath,b.PlacementPath));
        foreach(var list in catalogs) list.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name));
        SyncDrawer();
    }

    void CatalogChanged(object sender,SelectionChangedEventArgs e)
    {
        if(Tree==null) return;
        ConfigureRange();
        Batch.Visibility=Catalog.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
        Assets.Visibility=Catalog.SelectedIndex==0?Visibility.Collapsed:Visibility.Visible;
        Tree.Visibility=Catalog.SelectedIndex==0?Visibility.Visible:Visibility.Collapsed;
        Search.Clear();
        Filter(this,null);
    }

    void AssetSelected(object sender,SelectionChangedEventArgs e)
    {
        var row=e.AddedItems.Count>0?e.AddedItems[0] as AssetRow:Assets.SelectedItem as AssetRow;
        if(page=="Assets" && Gallery.IsVisible) SelectTile(row);
        else PreviewAsset(row);
    }

    void Filter(object sender,TextChangedEventArgs? e)
    {
        if (scene==null) return;
        if(Catalog.SelectedIndex>0)
        {
            MeshMode.Visibility=Catalog.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
            var matches=CatalogRows(Catalog.SelectedIndex).Where(a=>MatchesRange(a) && (Stars.IsChecked!=true || stars.Contains(StarKey(a))) &&
                (Ui.MatchName(a.Name,Search.Text) || (a.PlacementPath!=null && (a.PlacementPath.Contains(Search.Text,StringComparison.OrdinalIgnoreCase) || $"#{a.Owner.Id}"==Search.Text))));
            Tiles(true);
            Assets.ItemsSource=(SortSize.IsChecked==true?matches.OrderByDescending(a=>a.Size):matches).ToArray();
            GalleryCount.Text=$"{((ComboBoxItem)Catalog.SelectedItem).Content}  ·  {Assets.Items.Count:N0}";
            if(Assets.Items.Count>0) Assets.ScrollIntoView(Assets.Items[0]);
            ScheduleTiles();
            return;
        }
        Tree.Items.Clear();
        rows.Clear();
        void Add(Node node,ItemsControl parent)
        {
            var item=new TreeViewItem { Header=Ui.Display(node.ToString()), ToolTip=Ui.Display(node.Name), Tag=node };
            if(View.IsHidden(node)) item.Foreground=(Brush)Resources["Secondary"];
            rows[node]=item;
            parent.Items.Add(item);
            if (Search.Text.Length==0 && node.Children.Count>0)
            {
                item.Items.Add("…");
                item.Expanded+=(_,args)=>{
                    if(args.OriginalSource!=item || item.Items[0] is not string) return;
                    item.Items.Clear();
                    foreach(var child in node.Children) Add(child,item);
                };
                if(!parents.ContainsKey(node)) item.IsExpanded=true;
            }
        }
        if (Search.Text.Length==0) foreach (var root in scene.Roots) Add(root,Tree);
        else foreach (var n in scene.Roots.SelectMany(r=>r.Walk()))
            if (Ui.MatchName(n.ToString(),Search.Text) ||
                (n.Components.Contains(82) && "AudioSource".Contains(Search.Text,StringComparison.OrdinalIgnoreCase))) Add(n,Tree);
    }

    void SelectItem(object sender,RoutedPropertyChangedEventArgs<object> e)
    {
        if (Tree.SelectedItem is TreeViewItem {Tag:Node node}) Inspect(node);
    }

    void Inspect(Node node)
    {
        selected=node;
        RefreshVisibility();
        View.Selection=node;
        View.Invalidate();
        InspectorScroll.ScrollToTop();
        Details.Children.Clear();
        Actions.IsEnabled=!busy;
        InspectorClips.Visibility=node.Walk().Any(n=>n.Skeleton.Length>0)?Visibility.Visible:Visibility.Collapsed;
        MeshButton.IsEnabled=node.Geometry!=null;
        StackPanel group=Details;
        void Section(string title)
        {
            group=new StackPanel { Margin=new Thickness(10,4,0,8) };
            Details.Children.Add(new Expander { Header=title,Content=group,IsExpanded=true,Foreground=(Brush)Resources["Ink"],Margin=new Thickness(0,8,0,0) });
        }
        void Link(string name,int index,object? resource=null)
        {
            var button=new Button { Content=new TextBlock { Text=name } };
            button.Click+=(_,_)=>FindAsset(node,index,resource);
            group.Children.Add(button);
        }
        void Label(string text,bool bold=false) => group.Children.Add(new TextBlock {
            Text=text, Margin=new Thickness(0,bold?12:3,4,3), FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            Foreground=(Brush)Resources[bold?"Ink":"Secondary"], TextWrapping=TextWrapping.Wrap });
        Label(Ui.Display(node.Name),true);
        if(levelInfo.TryGetValue(node,out var info))
        {
            Label(Ui.English?$"Meshes: {info.Meshes:N0} · Skipped: {info.Errors}":$"Мешей: {info.Meshes:N0} · Пропущено: {info.Errors}");
            Label(Ui.English
                ? $"All loaded levels · GPU textures: {View.SceneTextures:N0} (~{View.TextureMiB:N1} MiB including mipmaps)"
                : $"Все уровни · Текстур на GPU: {View.SceneTextures:N0} (≈{View.TextureMiB:N1} МиБ с mip-уровнями)");
            var unload=new Button { Content=Ui.English?"Unload level":"Выгрузить уровень" };
            unload.Click+=(_,_)=>UnloadLevel(node);
            group.Children.Add(unload);
        }
        Section("Transform");
        var bounds=View.BoundsOf(node.Walk());
        if (!bounds.IsEmpty) Label((Ui.English?$"XYZ dimensions · {bounds.SizeX:F3} × {bounds.SizeY:F3} × {bounds.SizeZ:F3} units":$"Габариты XYZ · {bounds.SizeX:F3} × {bounds.SizeY:F3} × {bounds.SizeZ:F3} ед."));
        Label($"GameObject #{node.Id}\nPosition   {node.Position:G4}\nRotation   {node.Rotation:G4}\nScale   {node.Scale:G4}");
        if (node.Geometry is Geometry g)
        {
            Section("Mesh Filter"); Link(g.Name,1);
            if(g.Shapes.Length>0)
                Label($"Blend Shapes · {g.Shapes.Length}\n"+string.Join("\n",g.Shapes.Select(s=>$"{s.Name} · {s.Weight:G4}%")));
            if(node.BakedMap is Map lm)
                Label($"Lightmap · {lm.Name} · {lm.Width} × {lm.Height}"+(node.Baked==null?" (!)":""));
            Label((Ui.English?$"{node.Source}  ·  #{node.Mesh.Id}\n{g.Vertices.Length:N0} vertices  ·  {g.Parts.Sum(p=>p.Length)/3:N0} tris · {g.Parts.Length} submeshes":$"{node.Source}  ·  #{node.Mesh.Id}\n{g.Vertices.Length:N0} вершин  ·  {g.Parts.Sum(p=>p.Length)/3:N0} треуг. · {g.Parts.Length} подмешей"));
        }
        if (node.Light is SceneLight light)
        {
            Section($"Light · {light.Kind}");
            Label(light.Enabled && node.ActiveInHierarchy ? (Ui.English?"Enabled":"Включён") : (Ui.English?"Disabled":"Выключен"));
            Label((Ui.English?$"RGB {light.Color:G3}\nIntensity {light.Intensity:G4}":$"RGB {light.Color:G3}\nИнтенсивность {light.Intensity:G4}"));
            if(light.Kind!=LightKind.Directional) Label((Ui.English?$"Range {light.Range:G4}":$"Радиус {light.Range:G4}"));
            if(light.Kind==LightKind.Spot) Label((Ui.English?$"Cone {light.InnerAngle:G4}° – {light.Angle:G4}°":$"Конус {light.InnerAngle:G4}° – {light.Angle:G4}°"));
        }
        if (node.Components.Contains(137))
        {
            int mapped=Joints(node).Count(b=>b.Human!=null);
            if(mapped>0) Label(Ui.English?$"Humanoid β · {mapped} mapped joints":$"Humanoid β · костей с привязкой {mapped}");
            Label((Ui.English?$"Skinned mesh · bones {node.Bones.Length} · rig bones {node.Skeleton.Length}":$"Skinned mesh · костей {node.Bones.Length} · доступно для рига {node.Skeleton.Length}"));
        }
        if (node.Components.Contains(82))
        {
            Section("AudioSource");
            Label(node.Audio?.Name??(Ui.English?"No clip assigned":"Нет назначенного клипа"));
            if (node.Audio is Clip clip)
            {
                var play=new Button { Content=(Ui.English?"Play":"Прослушать") };
                play.Click+=(_,_)=>Play(clip);
                group.Children.Add(play);
                var stop=new Button { Content=(Ui.English?"Stop":"Стоп") };
                stop.Click+=(_,_)=>player.Stop();
                group.Children.Add(stop);
            }
        }
        foreach (var m in node.Materials)
        {
            Section("Material"+(m.Transparent?" · Alpha":"")); Link(m.Name,2,m);
            if(m.Base!=null)
            {
                var opaque=new CheckBox { Content=Ui.English?"Ignore texture alpha":"Игнорировать альфа-канал",
                    IsChecked=m.IgnoreAlpha,Margin=new Thickness(0,5,0,3),
                    ToolTip=Ui.English?"All uses of this material in the preview and future exports for this session."
                        :"Для всех объектов с этим материалом в просмотре и при новом экспорте до перезагрузки сцены." };
                opaque.Click+=(_,_)=>{ m.IgnoreAlpha=opaque.IsChecked==true; View.Invalidate(); };
                group.Children.Add(opaque);
            }
            if (m.Preview!=null) group.Children.Add(new Image {Source=m.Preview,Height=130,Margin=new Thickness(0,8,0,8)});
            foreach (var map in m.Maps)
            {
                Link(map.Slot+" · "+map.Name,3,map);
                Label($"{map.Width} × {map.Height}  ·  Unity #{map.Format}\nScale {map.Scale}  Offset {map.Offset}");
            }
            group.Children.Add(new Expander { Header=(Ui.English?"Material properties":"Параметры материала"), Foreground=(Brush)Resources["Secondary"],
                Content=new TextBlock {Text=string.Join("\n",m.Settings),TextWrapping=TextWrapping.Wrap,Foreground=(Brush)Resources["Secondary"]} });
        }
    }

    static (byte[] bytes,string extension) AudioBytes(Clip clip)
    {
            using var stream=File.OpenRead(clip.Path);
            stream.Position=clip.Offset;
            if (clip.Size<=0 || clip.Size>268435456) throw new InvalidDataException((Ui.English?"Invalid clip size.":"Некорректный размер клипа."));
            var bytes=new byte[clip.Size];
            stream.ReadExactly(bytes);
            var sample=Fmod5Sharp.FsbLoader.LoadFsbFromByteArray(bytes).Samples.First();
            if (!sample.RebuildAsStandardFileFormat(out var audio,out var extension)) throw new InvalidDataException((Ui.English?"Codec unavailable.":"Недоступный кодек."));
            return (audio,extension);
    }

    void Play(Clip clip)
    {
        try
        {
            var (audio,extension)=AudioBytes(clip);
            string path=Path.Combine(cache,Guid.NewGuid().ToString("N")+"."+extension.TrimStart('.'));
            File.WriteAllBytes(path,audio);
            player.Open(new Uri(path));
            player.Play();
        }
        catch (Exception ex) { Status.Text=ex.Message; }
    }

    void ToggleMaps(object sender,RoutedEventArgs e)
    {
        View.MaterialMaps=UseMaps.IsChecked==true;
        View.BakedLighting=UseBaked.IsChecked==true;
        View.Invalidate();
    }

    void Lighting(object sender,RoutedEventArgs e)
    {
        if(Mode.SelectedItem is not Shading shading) return;
        View.Mode=shading;
        FaceKey.Visibility=shading==Shading.FaceOrientation?Visibility.Visible:Visibility.Collapsed;
        Hint.Visibility=shading==Shading.FaceOrientation?Visibility.Collapsed:Visibility.Visible;
        MaterialPanel.Visibility=shading is Shading.Scene or Shading.Lit?Visibility.Visible:Visibility.Collapsed;
        UseBaked.Visibility=shading==Shading.Scene?Visibility.Visible:Visibility.Collapsed;
        ExposurePanel.Visibility=View.Mode==Shading.Scene?Visibility.Visible:Visibility.Collapsed;
        View.Invalidate();
    }

    void ExposureChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        View.Exposure=(float)e.NewValue;
        View.Invalidate();
    }

    void ToggleInactive(object sender,RoutedEventArgs e)
    {
        View.HideInactive=ActiveOnly.IsChecked==true;
        RefreshVisibility();
        View.Invalidate();
    }

    void RefreshVisibility()
    {
        VisibilityButton.Content=selected!=null && View.IsHidden(selected)?(Ui.English?"Show":"Показать"):(Ui.English?"Hide":"Скрыть");
        foreach(var (node,item) in rows)
            item.Foreground=(Brush)Resources[View.IsHidden(node)?"Secondary":"Ink"];
    }
    void ToggleBranch(Node node)
    {
        if(View.IsHidden(node)) View.ShowBranch(node); else View.Hide(node);
        RefreshVisibility();
    }
    void HideItem(object sender,RoutedEventArgs e) { if(selected!=null) ToggleBranch(selected); }
    void Solo(object sender,RoutedEventArgs e)
    {
        if(selected==null) return;
        View.Isolate(selected);
        RefreshVisibility();
    }
    void RestoreItems(object sender,RoutedEventArgs e)
    {
        ActiveOnly.IsChecked=false;
        View.HideInactive=false;
        View.Restore();
        RefreshVisibility();
    }
    void Fit(object sender,RoutedEventArgs e) { if (scene!=null) Frame(scene.Roots.SelectMany(n=>n.Walk())); }
    void FocusSelection(object sender,RoutedEventArgs e) { if (selected!=null) Frame(selected.Walk()); }
    void Frame(IEnumerable<Node> nodes)
    {
        var bounds=View.BoundsOf(nodes);
        if (bounds.IsEmpty)
        {
            var p=selected?.World.Translation??Vector3.Zero;
            center=new Point3D(p.X,p.Y,p.Z);
            distance=5;
        }
        else
        {
            center=new Point3D(bounds.X+bounds.SizeX/2,bounds.Y+bounds.SizeY/2,bounds.Z+bounds.SizeZ/2);
            distance=Math.Max(.1,Math.Max(bounds.SizeX,Math.Max(bounds.SizeY,bounds.SizeZ))*1.6);
        }
        UpdateCamera();
    }

    Vector3D CameraDirection=>new Vector3D(Math.Sin(yaw)*Math.Cos(pitch),Math.Sin(pitch),Math.Cos(yaw)*Math.Cos(pitch));

    void UpdateCamera(bool dragging=false)
    {
        var direction=CameraDirection;
        camera.Position=center+direction*distance;
        camera.LookDirection=-direction;
        UpdateCompass(direction);
        Axes.Text=$"X {-direction.X:F1}   Y {-direction.Y:F1}   Z {-direction.Z:F1}";
        camera.UpDirection=new Vector3D(0,1,0);
        if(dragging) { dragPending=true; StartFrames(); }
        else View.Invalidate();
    }

    void Down(object? sender,Forms.MouseEventArgs e)
    {
        View.Focus();
        last=new Point(e.X,e.Y);
        if (e.Button!=Forms.MouseButtons.Left) { View.Capture=true; return; }
        if(page=="Assets") return;
        if (View.Pick(e.X,e.Y) is Node n)
        {
            RevealNode(n);
            if(e.Clicks==2) Frame(n.Walk());
        }
    }

    void RevealNode(Node n)
    {
        Go("Scene");
        {
            if (!rows.ContainsKey(n)) Search.Clear();
            if(!rows.ContainsKey(n))
            {
                var chain=new Stack<Node>();
                for(var current=n;parents.TryGetValue(current,out var ancestor);current=ancestor)
                    chain.Push(ancestor);
                foreach(var parentNode in chain)
                    if(rows.TryGetValue(parentNode,out var row)) row.IsExpanded=true;
            }
            if (!rows.TryGetValue(n,out var item)) return;
            for (var parent=item.Parent as TreeViewItem;parent!=null;parent=parent.Parent as TreeViewItem) parent.IsExpanded=true;
            item.IsSelected=true;
            item.BringIntoView();
            Inspect(n);

        }
    }

    void MoveView(object? sender,Forms.MouseEventArgs e)
    {
        var p=new Point(e.X,e.Y);
        var delta=p-last;
        last=p;
        if (e.Button==Forms.MouseButtons.Right)
        {
            yaw+=delta.X*.008;
            pitch=Math.Clamp(pitch+delta.Y*.008,-1.55,1.55);
            if(fly) center=camera.Position-CameraDirection*distance;
        }
        else if (e.Button==Forms.MouseButtons.Middle)
        {
            var right=Vector3D.CrossProduct(camera.UpDirection,camera.LookDirection);
            right.Normalize();
            center+=(-right*delta.X+Vector3D.CrossProduct(camera.LookDirection,right)*delta.Y)*distance/Math.Max(1,View.Width);
        }
        else return;
        UpdateCamera(dragging:true);
    }
    void Zoom(object? sender,Forms.MouseEventArgs e)
    {
        if (fly)
        {
            speed=Math.Clamp(speed*Math.Exp(e.Delta*.0015),.05,500);
            Navigation.Content=(Ui.English?$"Fly · {speed:G3} m/s":$"Полёт · {speed:G3} м/с");
            return;
        }
        distance=Math.Clamp(distance*Math.Exp(-e.Delta*.0013),.03,20000);
        UpdateCamera();
    }

}
