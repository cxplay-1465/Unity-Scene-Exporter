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

namespace UnitySceneExporter;

public partial class MainWindow : Window
{
    readonly PerspectiveCamera camera = new() { FieldOfView=65, NearPlaneDistance=.015, FarPlaneDistance=50000 };
    readonly Dictionary<Model3D,Node> owners = new();
    readonly Dictionary<Node,TreeViewItem> rows = new();
    readonly MediaPlayer player = new();
    readonly string cache = Directory.CreateTempSubdirectory("SceneAudio").FullName;
    SceneData? scene;
    Node? selected;
    string folder = "", blender = Exporter.Blender() ?? "";
    double yaw=.65, pitch=.3, distance=10;
    Point3D center;
    Point last;
    bool lit, busy;
    bool fly=true;
    double speed=5;
    readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
    readonly List<GeometryModel3D> alpha=new();
    readonly Model3DGroup transparent=new();
    readonly System.Windows.Threading.DispatcherTimer sortTimer=new() { Interval=TimeSpan.FromMilliseconds(100) };
    bool sortPending;

    void ResizeInspector(object sender,System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        => Inspector.Width=Math.Clamp(Inspector.ActualWidth-e.HorizontalChange,240,Math.Max(240,ActualWidth-570));

    void ToggleNavigation(object sender,RoutedEventArgs e)
    {
        fly=!fly;
        Navigation.Content=fly?"Полёт":"Орбита";
        Hint.Text=fly?"ПКМ  обзор   ·   WASD  полёт   ·   Q/E  высота   ·   Shift  быстрее   ·   Колесо  скорость"
            :"ЛКМ  выбор   ·   ПКМ  вращение   ·   СКМ  сдвиг   ·   Колесо  масштаб";
        Canvas3D.Focus();
    }

    void Tick(object? sender,EventArgs e)
    {
        double seconds=Math.Min(clock.Elapsed.TotalSeconds,.08);
        clock.Restart();
        if (!fly || !IsActive || scene==null || Search.IsKeyboardFocusWithin || Scenes.IsDropDownOpen) return;
        int Axis(Key positive,Key negative)=>(Keyboard.IsKeyDown(positive)?1:0)-(Keyboard.IsKeyDown(negative)?1:0);
        var right=Vector3D.CrossProduct(camera.LookDirection,camera.UpDirection);
        right.Normalize();
        var motion=camera.LookDirection*Axis(Key.W,Key.S)+right*Axis(Key.D,Key.A)+camera.UpDirection*Axis(Key.E,Key.Q);
        if (motion.LengthSquared==0) return;
        motion.Normalize();
        center+=motion*speed*seconds*((Keyboard.Modifiers&ModifierKeys.Shift)!=0?4:1);
        UpdateCamera();
    }

    void SortTransparent()
    {
        sortPending=false;
        if (alpha.Count==0) return;
        double Depth(GeometryModel3D model)
        {
            var b=model.Bounds;
            var middle=new Point3D(b.X+b.SizeX/2,b.Y+b.SizeY/2,b.Z+b.SizeZ/2);
            return Vector3D.DotProduct(middle-camera.Position,camera.LookDirection);
        }
        transparent.Children.Clear();
        foreach (var model in alpha.OrderByDescending(Depth)) transparent.Children.Add(model);
    }

    public MainWindow(string? path)
    {
        InitializeComponent();
        View.Camera=camera;
        CompositionTarget.Rendering+=Tick;
        sortTimer.Tick+=(_,_)=> { if (sortPending) SortTransparent(); };
        sortTimer.Start();
        Closed+=(_,_)=> { CompositionTarget.Rendering-=Tick; sortTimer.Stop(); };
        SizeChanged+=(_,_)=>Inspector.MaxWidth=Math.Max(240,ActualWidth-570);
        PreviewKeyDown += (_,e)=> { if (e.Key==Key.F && !Search.IsKeyboardFocused && selected!=null) Frame(selected.Walk()); };
        player.MediaFailed += (_,e)=>Status.Text=e.ErrorException.Message;
        Closed += (_,_)=> { player.Close(); try { Directory.Delete(cache,true); } catch (IOException) {} };
        Loaded += (_,_)=> { if (!string.IsNullOrWhiteSpace(path)) Open(Path.GetFullPath(path)); else Status.Text="Откройте папку *_Data и выберите сцену."; };
    }

    void Choose(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFolderDialog { Title="Выберите каталог игры *_Data" };
        if (dialog.ShowDialog()==true) Open(dialog.FolderName);
    }

    void Open(string path)
    {
        try
        {
            var names=Directory.EnumerateFiles(path,"level*").Select(Path.GetFileName)
                .Where(n=>n!=null && int.TryParse(n.AsSpan(5),out _)).OrderBy(n=>int.Parse(n![5..])).ToList();
            if (names.Count==0) throw new InvalidDataException("В папке нет файлов levelN.");
            folder=path;
            Game.Text=Path.GetFileName(path);
            Scenes.ItemsSource=names;
            Scenes.SelectedIndex=0;
        }
        catch (Exception ex) { Status.Text=ex.Message; }
    }

    async void LoadScene(object sender,SelectionChangedEventArgs e)
    {
        if (Scenes.SelectedItem is not string level) return;
        Browse.IsEnabled=Scenes.IsEnabled=false;
        player.Close();
        Actions.IsEnabled=false;
        selected=null;
        scene=null;
        Search.Clear();
        Tree.Items.Clear();
        rows.Clear();
        Details.Children.Clear();
        owners.Clear();
        alpha.Clear();
        transparent.Children.Clear();
        Visual.Content=null;
        Status.Text="Загрузка "+level+"…";
        try
        {
            scene=await Task.Run(()=>SceneData.Load(Path.Combine(folder,level)));
            Filter(this,null);
            Render();
            Fit(this,e);
            Status.Text=$"Unity {scene.Version}    ·    {rows.Count:N0} объектов    ·    {scene.Meshes:N0} мешей    ·    Пропущено {scene.MeshErrors}    {scene.FirstMeshError}";
        }
        catch (Exception ex) { Status.Text=ex.Message; }
        finally { Browse.IsEnabled=Scenes.IsEnabled=true; }
    }

    void Filter(object sender,TextChangedEventArgs? e)
    {
        if (scene==null) return;
        Tree.Items.Clear();
        rows.Clear();
        void Add(Node node,ItemsControl parent)
        {
            var item=new TreeViewItem { Header=node.ToString(), Tag=node };
            rows[node]=item;
            parent.Items.Add(item);
            if (Search.Text.Length==0)
                foreach (var child in node.Children) Add(child,item);
        }
        if (Search.Text.Length==0) foreach (var root in scene.Roots) Add(root,Tree);
        else foreach (var n in scene.Roots.SelectMany(r=>r.Walk()))
            if (n.ToString().Contains(Search.Text,StringComparison.OrdinalIgnoreCase) ||
                (n.Components.Contains(82) && "AudioSource".Contains(Search.Text,StringComparison.OrdinalIgnoreCase))) Add(n,Tree);
    }

    void SelectItem(object sender,RoutedPropertyChangedEventArgs<object> e)
    {
        if (Tree.SelectedItem is TreeViewItem {Tag:Node node}) Inspect(node);
    }

    void Inspect(Node node)
    {
        selected=node;
        InspectorScroll.ScrollToTop();
        Details.Children.Clear();
        Actions.IsEnabled=!busy;
        MeshButton.IsEnabled=node.Geometry!=null;
        void Label(string text,bool bold=false) => Details.Children.Add(new TextBlock {
            Text=text, Margin=new Thickness(0,bold?12:3,4,3), FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            Foreground=bold?Brushes.White:Brushes.LightSteelBlue, TextWrapping=TextWrapping.Wrap });
        Label(node.Name,true);
        Label($"GameObject #{node.Id}\nPosition   {node.Position:G4}\nRotation   {node.Rotation:G4}\nScale   {node.Scale:G4}");
        if (node.Geometry is Geometry g)
        {
            Label(g.Name,true);
            Label($"{node.Source}  ·  #{node.Mesh.Id}\n{g.Vertices.Length:N0} вершин  ·  {g.Parts.Length} подмешей");
        }
        if (node.Components.Contains(137))
            Label($"Skinned mesh · костей {node.Bones.Length} · экспорт статической геометрии");
        if (node.Components.Contains(82))
        {
            Label("AudioSource",true);
            Label(node.Audio?.Name??"Нет назначенного клипа");
            if (node.Audio is Clip clip)
            {
                var play=new Button { Content="Прослушать" };
                play.Click+=(_,_)=>Play(clip);
                Details.Children.Add(play);
                var stop=new Button { Content="Стоп" };
                stop.Click+=(_,_)=>player.Stop();
                Details.Children.Add(stop);
            }
        }
        foreach (var m in node.Materials)
        {
            Label(m.Name+(m.Transparent?"  ·  Alpha":""),true);
            if (m.Preview!=null) Details.Children.Add(new Image {Source=m.Preview,Height=130,Margin=new Thickness(0,8,0,8)});
            foreach (var map in m.Maps)
                Label($"{map.Slot}  ·  {map.Name}\n{map.Width} × {map.Height}  ·  Unity #{map.Format}\nScale {map.Scale}  Offset {map.Offset}");
            Details.Children.Add(new Expander { Header="Параметры материала", Foreground=Brushes.LightSteelBlue,
                Content=new TextBlock {Text=string.Join("\n",m.Settings),TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSteelBlue} });
        }
    }

    void Play(Clip clip)
    {
        try
        {
            using var stream=File.OpenRead(clip.Path);
            stream.Position=clip.Offset;
            if (clip.Size<=0 || clip.Size>268435456) throw new InvalidDataException("Некорректный размер клипа.");
            var bytes=new byte[clip.Size];
            stream.ReadExactly(bytes);
            var sample=Fmod5Sharp.FsbLoader.LoadFsbFromByteArray(bytes).Samples.First();
            if (!sample.RebuildAsStandardFileFormat(out var audio,out var extension)) throw new InvalidDataException("Недоступный кодек.");
            string path=Path.Combine(cache,Guid.NewGuid().ToString("N")+"."+extension.TrimStart('.'));
            File.WriteAllBytes(path,audio);
            player.Open(new Uri(path));
            player.Play();
        }
        catch (Exception ex) { Status.Text=ex.Message; }
    }

    void Render()
    {
        if (scene==null) return;
        owners.Clear();
        alpha.Clear();
        transparent.Children.Clear();
        var group=new Model3DGroup();
        group.Children.Add(new AmbientLight(lit?Color.FromRgb(115,115,115):Colors.White));
        if (lit) group.Children.Add(new DirectionalLight(Colors.White,new Vector3D(-1,-2,-1)));
        var materials=new Dictionary<Surface,Material>();
        var fallback=new Surface();
        var geometry=new Dictionary<(Geometry,int),MeshGeometry3D>();
        foreach (var n in scene.Roots.SelectMany(root=>root.Walk()))
        {
            if (!n.Visible || n.Geometry is not Geometry g) continue;
            var w=n.PartCount>0?Matrix4x4.Identity:n.World;
            var transform=new MatrixTransform3D(new Matrix3D(w.M11,w.M12,w.M13,0,w.M21,w.M22,w.M23,0,w.M31,w.M32,w.M33,0,w.M41,w.M42,w.M43,1));
            foreach (int i in Exporter.Parts(n))
            {
                if (g.Parts[i].Length==0) continue;
                if (!geometry.TryGetValue((g,i),out var mesh))
                {
                    mesh=new MeshGeometry3D {
                        Positions=new Point3DCollection(g.Vertices.Select(v=>new Point3D(v.X,v.Y,v.Z))),
                        TextureCoordinates=new PointCollection(g.UV.Select(v=>new Point(v.X,1-v.Y))),
                        TriangleIndices=new Int32Collection(g.Parts[i]) };
                    mesh.Freeze();
                    geometry[(g,i)]=mesh;
                }
                var surface=n.Materials.ElementAtOrDefault(i-n.FirstPart)??fallback;
                if (!materials.TryGetValue(surface,out var mat))
                {
                    Brush brush=Brushes.LightSlateGray;
                    if (surface.Preview!=null && surface.Base is Map map)
                    {
                        var scale=map.Scale;
                        if (scale.X==0 || scale.Y==0) scale=Vector2.One;
                        brush=new ImageBrush(surface.Preview) { TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
                            Viewport=new Rect(-map.Offset.X/scale.X,(map.Offset.Y+scale.Y-1)/scale.Y,Math.Abs(1/scale.X),Math.Abs(1/scale.Y)) };
                    }
                    mat=new DiffuseMaterial(brush);
                    mat.Freeze();
                    materials[surface]=mat;
                }
                var model=new GeometryModel3D(mesh,mat) { BackMaterial=mat,Transform=transform };
                owners[model]=n;
                model.Freeze();
                if (surface.Transparent) alpha.Add(model);
                else group.Children.Add(model);
            }
        }
        group.Freeze();
        SortTransparent();
        var composite=new Model3DGroup();
        composite.Children.Add(group);
        composite.Children.Add(transparent);
        Visual.Content=composite;
    }

    void Lighting(object sender,RoutedEventArgs e)
    {
        lit=!lit;
        Mode.Content=lit?"Lit":"Unlit";
        Render();
    }

    void Fit(object sender,RoutedEventArgs e) { if (scene!=null) Frame(scene.Roots.SelectMany(n=>n.Walk())); }
    void FocusSelection(object sender,RoutedEventArgs e) { if (selected!=null) Frame(selected.Walk()); }
    void Frame(IEnumerable<Node> nodes)
    {
        var set=nodes.ToHashSet();
        var bounds=Rect3D.Empty;
        foreach (var pair in owners) if (set.Contains(pair.Value)) bounds.Union(pair.Key.Bounds);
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

    void UpdateCamera()
    {
        var direction=new Vector3D(Math.Sin(yaw)*Math.Cos(pitch),Math.Sin(pitch),Math.Cos(yaw)*Math.Cos(pitch));
        camera.Position=center+direction*distance;
        camera.LookDirection=-direction;
        camera.UpDirection=new Vector3D(0,1,0);
        sortPending=true;
    }

    void Down(object sender,MouseButtonEventArgs e)
    {
        Canvas3D.Focus();
        last=e.GetPosition(View);
        if (e.ChangedButton!=MouseButton.Left) { Mouse.Capture((IInputElement)sender); return; }
        if (VisualTreeHelper.HitTest(View,last) is RayMeshGeometry3DHitTestResult hit && owners.TryGetValue(hit.ModelHit,out var n))
        {
            if (!rows.ContainsKey(n)) Search.Clear();
            if (!rows.TryGetValue(n,out var item)) return;
            for (var parent=item.Parent as TreeViewItem;parent!=null;parent=parent.Parent as TreeViewItem) parent.IsExpanded=true;
            item.IsSelected=true;
            item.BringIntoView();
            Inspect(n);
            if (e.ClickCount==2) Frame(n.Walk());
        }
    }

    void Up(object sender,MouseButtonEventArgs e) => Mouse.Capture(null);
    void MoveView(object sender,MouseEventArgs e)
    {
        var p=e.GetPosition(View);
        var delta=p-last;
        last=p;
        if (e.RightButton==MouseButtonState.Pressed)
        {
            var eye=camera.Position;
            yaw-=delta.X*.008;
            pitch=Math.Clamp(pitch+delta.Y*.008,-1.55,1.55);
            if (fly)
            {
                UpdateCamera();
                center=eye+camera.LookDirection*distance;
            }
        }
        else if (e.MiddleButton==MouseButtonState.Pressed)
        {
            var right=Vector3D.CrossProduct(camera.LookDirection,camera.UpDirection);
            right.Normalize();
            center+=(-right*delta.X+Vector3D.CrossProduct(right,camera.LookDirection)*delta.Y)*distance/Math.Max(1,View.ActualWidth);
        }
        else return;
        UpdateCamera();
    }
    void Zoom(object sender,MouseWheelEventArgs e)
    {
        if (fly)
        {
            speed=Math.Clamp(speed*Math.Exp(e.Delta*.0015),.05,500);
            Navigation.Content=$"Полёт · {speed:G3} м/с";
            return;
        }
        distance=Math.Clamp(distance*Math.Exp(-e.Delta*.0013),.03,20000);
        UpdateCamera();
    }

    async void Export(object sender,RoutedEventArgs e)
    {
        if (selected==null || busy) return;
        if (!File.Exists(blender))
        {
            var dialog=new OpenFileDialog { Filter="Blender|blender.exe" };
            if (dialog.ShowDialog()!=true) return;
            blender=dialog.FileName;
        }
        var node=selected;
        bool branch=sender!=MeshButton;
        var target=Path.Combine(AppContext.BaseDirectory,"Exported",Path.GetFileName(folder),"Meshes");
        busy=true;
        Actions.IsEnabled=false;
        Status.Text="Экспорт "+node.Name+"…";
        try { Status.Text=await Task.Run(()=>Exporter.Save(node,branch,target,blender)); }
        catch (Exception ex) { Status.Text=ex.Message; }
        finally { busy=false; Actions.IsEnabled=selected!=null; }
    }
}
