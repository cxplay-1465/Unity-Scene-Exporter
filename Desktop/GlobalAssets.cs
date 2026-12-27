using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Numerics;

namespace UnitySceneExporter;

public partial class MainWindow
{
    // Selection and thumbnail caches need stable identity when rig scores or lazy metadata change.
    sealed class Hit(string file,long id,Entry entry,string kind,string name)
    {
        public string File { get; }=file;
        public long Id { get; }=id;
        public Entry Entry { get; }=entry;
        public string Kind { get; }=kind;
        public string Name { get; }=name;
        public (uint Path,uint Attribute)[]? Bindings;
        public HashSet<(string File,long Id)>? ControllerRefs;
        public (uint Path,uint Channel)[] Shapes=[];
        public int Matched,Total,MatchedShapes;
        public bool Rotates;
        bool? humanoid;
        public bool Humanoid=>humanoid??=Bindings?.Any(x=>x.Attribute==95)==true;
        public bool Compatible=>Rotates && Matched>=2 && Matched*5>=Total*4;
        public int? AvatarBones;
        string ShapeLabel=>Total>0?$"Blend Shapes {MatchedShapes}/{Shapes.Length}":$"Blend Shapes · {Shapes.Length}";
        public string Caption=>Shapes.Length==0?Summary:
            (Bindings is not {Length:>0} || Total==0?ShapeLabel:ShapeLabel+" · "+Summary);
        string Summary=>AvatarBones is >0?$"Humanoid β · {AvatarBones}":Candidate?(Ui.English?"Prefab · name match":"Префаб · по имени"):Director!=null?$"{Director.Type} · {Director.Links.Length}":(Humanoid?"Humanoid β · ":"")+(Total==0?Kind:
            Bindings is not {Length:>0} ? (Ui.English?"Unsupported":"Нет поддержки"):
            $"{(Compatible?"":"⚠ ")}{100*Matched/Total}% · {Matched}/{Total}");
        public DirectorInfo? Director;
        public bool Candidate;
        public long Renderer;
        public string Hint=>Display+"\n"+Kind+" · "+Source+(Kind=="AnimationClip"?"\n"+Caption:"");
        public string Badge=>Kind switch {
            "PlayableDirector"=>"▤","AudioClip"=>"♫","AnimationClip"=>"▶","Avatar"=>"♙","Prefab"=>"◇",
            "AnimatorController"=>"↔","SkinnedMesh"=>"◇","Mesh"=>"⬡","Material"=>"●",_=>"▧"};
        public string Display=>Ui.Display(Name);
        public string Source=>(Ui.English?$"{Path.GetFileName(File)} · #{Id} · {Entry.Size:N0} B":$"{Path.GetFileName(File)} · #{Id} · {Entry.Size:N0} Б");
    }
    List<Hit>? library;
    int skipped;
    CancellationTokenSource? scanning;
    object? resource;
    readonly Dictionary<AnimationSource,AnimationSource> chosenClips=new();
    void GlobalFolder(object sender,RoutedEventArgs e)
    {
        if(!Scenes.IsEnabled) return;
        var dialog=new Microsoft.Win32.OpenFolderDialog();
        if(dialog.ShowDialog()==true) Open(dialog.FolderName,true);
    }
    static AnimationSource SourceFor(Hit hit)=>new(hit.File,hit.Entry.Start,hit.Entry.Size,Name:hit.Name);
    AnimationSource CurrentSource(Hit hit)=>SourceFor(hit) with {
        ShapesOnly=ShapesOnly.IsChecked==true,
        RotationsOnly=ShapesOnly.IsChecked!=true && RotationOnly.IsChecked==true,
        AllowPartial=RigOnly.IsChecked==true && IncludePartial.IsChecked==true && hit.Rotates && hit.Matched>=2 && !hit.Compatible
    };
    void ChangeRotationMode(object sender,RoutedEventArgs e)
    {
        RotationOnly.IsEnabled=ShapesOnly.IsChecked!=true;
        if(Results.SelectedItem is Hit hit && chosenClips.ContainsKey(SourceFor(hit)))
        {
            chosenClips[SourceFor(hit)]=CurrentSource(hit);
            UpdateClipButtons();
        }
    }
    void ClearClips(object sender,RoutedEventArgs e)
    {
        chosenClips.Clear();
        UpdateClipButtons();
    }
    void UpdateClipButtons()
    {
        ClipReset.Visibility=chosenClips.Count==0?Visibility.Collapsed:Visibility.Visible;
        ClipReset.Content=(Ui.English?"Clear clip filter":"Сбросить выбор клипов")+$" ({chosenClips.Count})";
        ClipReset.ToolTip=library==null?null:string.Join("\n",library.Where(h=>h.Kind=="AnimationClip" && chosenClips.ContainsKey(SourceFor(h))).Select(h=>h.Name+(chosenClips[SourceFor(h)].ShapesOnly?" · Blend Shapes":chosenClips[SourceFor(h)].RotationsOnly?" · ↻":"")));
        ClipSummary.Text=chosenClips.Count==0?"":(Ui.English?"Game library · selected clips":"Вся игра · выбрано клипов")+$" · {chosenClips.Count}";
        if(Results.SelectedItem is Hit {Kind:"AnimationClip"} hit)
            SaveResource.Content=chosenClips.ContainsKey(SourceFor(hit))?
                (Ui.English?"Remove from selection":"Убрать из выбранных"):
                (Ui.English?"Select for rig export":"Выбрать для экспорта рига");
    }
    void ResetGlobal()
    {
        globalRendering?.Cancel();
        globalThumbs.Clear();
        globalThumbOrder.Clear();
        RigOnly.IsChecked=false;
        ClearClips(this,new());
        scanning?.Cancel();
        scanning=null;
        library=null;
        ControllerFilter.ItemsSource=null;
        TrackFilter.SelectedIndex=0;
        IncludePartial.IsChecked=false;
        GlobalType.SelectedIndex=0;
        Results.ItemsSource=null;
        Query.Clear();
        IndexStatus.Text="";
    }
    static List<Hit> IndexGame(string dir,CancellationToken token,out int errors)
    {
        errors=0;
        var list=new List<Hit>();
        foreach(var path in Directory.EnumerateFiles(dir).Concat(Directory.Exists(Path.Combine(dir,"Resources"))?
            Directory.EnumerateFiles(Path.Combine(dir,"Resources")):Array.Empty<string>()))
        {
            string file=Path.GetFileName(path);
            if(!file.EndsWith(".assets",StringComparison.OrdinalIgnoreCase) && file!="unity default resources" &&
               file!="unity_builtin_extra" && !(file.StartsWith("level") && int.TryParse(file.AsSpan(5),out _))) continue;
            try
            {
                using var owner=new AssetFile(path);
                using var references=new UnitySceneExporter.Resources(dir,owner);
                PrefabIndex? index=null;
                var candidates=new Dictionary<long,Hit>();
                if(file.EndsWith(".assets",StringComparison.OrdinalIgnoreCase))
                {
                    index=new PrefabIndex(owner,token);
                    foreach(var root in index.Roots)
                    {
                        var hit=new Hit(path,root.Id,owner.Entries[root.Id],"Prefab",root.Name){Renderer=index.FirstRenderer(root)};
                        list.Add(hit);
                        if(root.Name.Contains("cutscene",StringComparison.OrdinalIgnoreCase) ||
                            root.Name.Contains("cinematic",StringComparison.OrdinalIgnoreCase))
                            candidates[root.Id]=hit;
                    }
                    foreach(var skin in index.Skins)
                        list.Add(new(path,skin.Id,owner.Entries[skin.Id],"SkinnedMesh",skin.Name){Renderer=skin.Renderer});
                }
                using var reader=new BinaryReader(File.OpenRead(path));
                foreach(var (id,entry) in owner.Entries)
                {
                    token.ThrowIfCancellationRequested();
                    if(entry.Type==320)
                    {
                        try
                        {
                            var info=ReadDirector(owner,entry,references);
                            if(index!=null && candidates.Count>0) candidates.Remove(index.RootOf(info.Owner.Id));
                            list.Add(new(path,id,entry,"PlayableDirector",info.Name.Length>0?info.Name:info.Owner.Name){Director=info});
                        }
                        catch(Exception ex) when(ex is IOException or InvalidDataException or KeyNotFoundException or ArgumentOutOfRangeException) { errors++; }
                        continue;
                    }
                    var kind=entry.Type switch {43=>"Mesh",21=>"Material",28=>"Texture2D",83=>"AudioClip",74=>"AnimationClip",91=>"AnimatorController",90=>"Avatar",_=>null};
                    if(kind==null) continue;
                    reader.BaseStream.Position=entry.Start;
                    int length=entry.Size>=4?reader.ReadInt32():-1;
                    if(length<0 || length>65536 || length+4>entry.Size) { errors++; continue; }
                    var name=System.Text.Encoding.UTF8.GetString(reader.ReadBytes(length));
                    var hit=new Hit(path,id,entry,kind,name.Length==0?$"{kind} #{id}":name);
                    if(entry.Type==74) hit.Bindings=ReadBindings(reader,entry,out hit.Shapes);
                    if(entry.Type==91) hit.ControllerRefs=ControllerClips(owner,entry);
                    if(entry.Type==90)
                    {
                        try
                        {
                            using var avatar=owner.Object(entry);
                            hit.AvatarBones=HumanJoint.Read(avatar).Count;
                        }
                        catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException)
                        { errors++; }
                    }
                    list.Add(hit);
                }
                foreach(var candidate in candidates.Values) candidate.Candidate=true;
            }
            catch(Exception ex) when(ex is not OperationCanceledException) { errors++; }
        }
        list.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name));
        return list;
    }
    async void StartGlobal()
    {
        if(folder=="") { IndexStatus.Text=(Ui.English?"Open a *_Data folder first.":"Сначала откройте папку *_Data."); return; }
        if(library!=null || scanning!=null) return;
        IndexStatus.Text=(Ui.English?"Indexing assets…":"Поиск ресурсов…");
        var dir=folder;
        using var source=new CancellationTokenSource();
        scanning=source;
        try
        {
            int errors=0;
            var hits=await Task.Run(()=>IndexGame(dir,source.Token,out errors));
            if(source.IsCancellationRequested) return;
            skipped=errors;
            PopulateControllers(hits);
            library=hits;
            SearchGlobal(this,new());
        }
        catch(OperationCanceledException) {}
        catch(Exception ex) { IndexStatus.Text=ex.Message; }
        finally { if(scanning==source) scanning=null; }
    }
    void SearchGlobal(object sender,RoutedEventArgs e)
    {
        if(library==null) return;
        var kind=GlobalType.SelectedItem==DirectorCategory?"PlayableDirector":(GlobalType.SelectedItem as ComboBoxItem)?.Content as string;
        if(GlobalType.SelectedItem!=ClipCategory) RigOnly.IsChecked=false;
        bool clips=GlobalType.SelectedItem==ClipCategory;
        ClipTools.Visibility=clips?Visibility.Visible:Visibility.Collapsed;
        bool filter=RigOnly.IsChecked==true;
        IncludePartial.IsEnabled=filter;
        var rig=clips?Character():null;
        var refs=clips?(ControllerFilter.SelectedItem as ControllerOption)?.Clips:null;
        foreach(var h in library.Where(h=>h.Kind=="AnimationClip"))
        {
            h.MatchedShapes=rig?.ShapeMatches(h)??0;
            h.Total=rig?.Coverage(h)??0;
            (h.Matched,h.Rotates)=rig?.Score(h)??default;
        }
        var q=Query.Text.Trim();
        var rows=library.Where(h=>(GlobalType.SelectedIndex==0 || h.Kind==kind || (kind=="PlayableDirector" && h.Candidate)) &&
            (!clips || TrackFilter.SelectedIndex switch {
                1=>h.Shapes.Length>0 && (!filter || h.MatchedShapes>0),
                2=>h.Humanoid,
                3=>!h.Humanoid && h.Bindings is {Length:>0},
                _=>true }) &&
            (!filter || (rig!=null && (h.Compatible || h.MatchedShapes>0 || IncludePartial.IsChecked==true))) &&
            (refs==null || refs.Contains((Path.GetFileName(h.File).ToUpperInvariant(),h.Id))) &&
            (Ui.MatchName(h.Name,q) || h.Director?.Matches(q)==true || Path.GetFileName(h.File).Contains(q,StringComparison.OrdinalIgnoreCase))).ToArray();
        if(kind=="PlayableDirector") rows=rows.OrderBy(h=>h.Candidate).ToArray();
        if(filter && clips) rows=rows.OrderByDescending(h=>TrackFilter.SelectedIndex==1?h.MatchedShapes:h.Matched).ToArray();
        Results.ItemsSource=rows;
        ScheduleGlobalTiles();
        if(filter && rig==null) { IndexStatus.Text=Ui.English?"Select a rigged mesh or its parent in Scene.":"Выберите меш с ригом или его родителя в Scene."; return; }
        IndexStatus.Text=(Ui.English?$"Found {rows.Length:N0} of {library.Count:N0} · errors {skipped}":$"Найдено {rows.Length:N0} из {library.Count:N0} · ошибок {skipped}");
        if(kind=="PlayableDirector")
        {
            int possible=rows.Count(h=>h.Candidate);
            IndexStatus.Text+=$" · PlayableDirector {rows.Length-possible} · "+(Ui.English?"By name ":"По имени ")+possible;
        }
        if(rig!=null) IndexStatus.Text+=$" · {rig.Main.Name}";
        if(clips && TrackFilter.SelectedIndex==2 && rows.Length==0)
            IndexStatus.Text+=!library.Any(h=>h.Humanoid)
                ?(Ui.English?" · No muscle tracks detected":" · Мышечные дорожки не обнаружены")
                :filter && rig?.HumanBones==0
                    ?(Ui.English?" · No Avatar mapping on this rig":" · У рига нет привязки Avatar")
                    :(Ui.English?" · Check controller and search filters":" · Проверьте контроллер и фильтры");
    }

    static object? ReadHit(Hit hit)
    {
        using var file=new AssetFile(hit.File);
        return ReadHit(hit,file);
    }
    static object? ReadHit(Hit hit,AssetFile file)
    {
        string dir=Path.GetDirectoryName(hit.File)!;
        using var assets=new UnitySceneExporter.Resources(dir,file);
        var reference=new Reference(0,hit.Id);
        if(hit.Kind=="Material") return assets.Material(reference);
        if(hit.Kind=="AudioClip") return assets.Audio(reference);
        if(hit.Renderer!=0)
        {
            var component=file.Entries[hit.Renderer];
            using var cr=file.Object(component);
            Reference mesh;
            var node=new Node {Name=hit.Name,World=Matrix4x4.Identity};
            if(component.Type==33)
            {
                cr.BaseStream.Position=12;
                mesh=AssetFile.Pointer(cr);
            }
            else
            {
                cr.BaseStream.Position=file.MaterialsOffset;
                var refs=new Reference[AssetFile.Count(cr,4096)];
                for(int i=0;i<refs.Length;i++) refs[i]=AssetFile.Pointer(cr);
                cr.BaseStream.Position+=4;
                mesh=SceneData.SkinReference(file,assets,cr);
                node.Materials=refs.Select(assets.Material).ToArray();
            }
            if(mesh.Id==0) return null;
            var owner=assets.Owner(file,mesh);
            using var data=owner.Object(owner.Entries[mesh.Id]);
            node.Geometry=SceneData.ReadMesh(data,dir,owner);
            return node;
        }
        using var reader=file.Object(hit.Entry);
        if(hit.Kind=="Texture2D") return assets.ReadTexture(file,hit.Entry,reader,AssetFile.String(reader),"",Vector2.One,Vector2.Zero);
        return new Node { Name=hit.Name,World=Matrix4x4.Identity,Geometry=SceneData.ReadMesh(reader,dir,file) };
    }
    async void ShowResource(object sender,SelectionChangedEventArgs e)
    {
        player.Stop();
        resource=null;
        CopyDirector.Visibility=Visibility.Collapsed;
        DirectorTracks.ItemsSource=null;
        DirectorTracks.Visibility=Visibility.Collapsed;
        ResourceImage.Visibility=Visibility.Visible;
        SaveResource.IsEnabled=true;
        ResourceImage.Source=null;
        RotationOnly.Visibility=Watch.Visibility=SaveResource.Visibility=Listen.Visibility=Visibility.Collapsed;
        ResourceInfo.Text="";
        RotationOnly.IsChecked=false;
        RotationOnly.IsEnabled=true;
        ShapesOnly.Visibility=Visibility.Collapsed;
        ShapesOnly.IsChecked=false;
        InfoScroll.ScrollToTop();
        if(Results.SelectedItem is not Hit hit) return;
        ResourceInfo.Text=hit.Display+"\n"+hit.Source;
        if(hit.Candidate) ResourceInfo.Text+=Ui.English?"\nPossible cutscene by prefab name only. No indexed director in this hierarchy.":"\nВозможная катсцена по имени префаба. В этой ветке не найден PlayableDirector.";
        if(hit.Director!=null)
        {
            ResourceImage.Visibility=Visibility.Collapsed;
            ShowDirector(hit.Director);
            return;
        }
        if(hit.Kind is "Prefab" or "SkinnedMesh")
        {
            if(globalThumbs.TryGetValue(hit,out var thumb)) ResourceImage.Source=thumb;
            SaveResource.Content=Ui.English?"Open in 3D · replace scene":"Открыть в 3D · заменить сцену";
            SaveResource.Visibility=Visibility.Visible;
            return;
        }
        if(hit.Kind=="AnimationClip")
        {
            if(Character() is RigGroup group)
            {
                var match=group.Score(hit);
                var total=group.Coverage(hit);
                bool bones=match.Rotation && match.Count>=2 && (match.Count*5>=total*4 ||
                    (RigOnly.IsChecked==true && IncludePartial.IsChecked==true));
                int matchedShapes=group.ShapeMatches(hit);
                if(bones || matchedShapes>0) Watch.Visibility=Visibility.Visible;
                chosenClips.TryGetValue(SourceFor(hit),out var mode);
                if(matchedShapes>0)
                {
                    ShapesOnly.Visibility=Visibility.Visible;
                    ShapesOnly.IsEnabled=bones;
                    ShapesOnly.IsChecked=!bones || mode?.ShapesOnly==true;
                }
                ResourceInfo.Text+="\n"+group.Main.Name;
                if(hit.Humanoid && total==0)
                    ResourceInfo.Text+=Ui.English?" · No mapped Avatar joints":" · Нет привязанных костей Avatar";
                else if(hit.Bindings is {Length:>0}) ResourceInfo.Text+=$" · {match.Count}/{total}";
                if(hit.Shapes.Length>0) ResourceInfo.Text+=$"\nBlend Shapes · {matchedShapes}/{hit.Shapes.Length}";
                if(group.Main.NativeClips is { Length: >0 } native)
                {
                    bool linked=native.Contains(Path.GetFileName(hit.File).ToUpperInvariant()+"#"+hit.Id);
                    ResourceInfo.Text+=linked
                        ? (Ui.English?"\nReferenced by this rig's controller.":"\nКлип найден в контроллере этого рига.")
                        : (Ui.English?"\nOutside this rig's controller. Even a full bone match can produce a distorted pose.":"\nКлипа нет в контроллере этого рига. Даже при совпадении всех костей поза может исказиться.");
                }
                RotationOnly.Visibility=bones && !hit.Humanoid?Visibility.Visible:Visibility.Collapsed;
                RotationOnly.IsEnabled=ShapesOnly.IsChecked!=true;
                RotationOnly.IsChecked=mode?.RotationsOnly??(bones && !hit.Humanoid && match.Count*5<total*4);
                if(hit.Bindings is {Length:>0} && match.Count<total)
                    ResourceInfo.Text+=Ui.English?"\nPartial bone match. Check the controller before export.":"\nЧасть костей не совпала. Проверьте контроллер перед экспортом.";
            }
            else if(hit.Shapes.Length>0) ResourceInfo.Text+=$"\nBlend Shapes · {hit.Shapes.Length}";
            if(hit.Humanoid) ResourceInfo.Text+=Ui.English?"\nExperimental Humanoid · Avatar required · no IK or root motion":"\nHumanoid β · нужен Avatar · без IK и движения корня";
            var key=(Path.GetFileName(hit.File).ToUpperInvariant(),hit.Id);
            var controllers=ControllerFilter.Items.OfType<ControllerOption>()
                .Where(c=>c.Clips?.Contains(key)==true).Select(c=>c.Label).ToArray();
            if(controllers.Length>0) ResourceInfo.Text+="\n"+string.Join("\n",controllers);
            UpdateClipButtons();
            SaveResource.Visibility=Visibility.Visible;
            ResourceInfo.Text+=Ui.English?"\nSelect clips before queuing a rig. With no selection, export uses the native controller when available.":"\nВыберите клипы перед добавлением рига в очередь. Без выбора экспорт использует родной контроллер, если он найден.";
            return;
        }
        if(hit.Kind=="AnimatorController")
        {
            ResourceInfo.Text+=(Ui.English?"\nClip references: ":"\nСсылок на клипы: ")+hit.ControllerRefs?.Count;
            return;
        }
        if(hit.Kind=="Avatar")
        {
            ResourceInfo.Text+="\n"+(hit.AvatarBones switch {
                null=>Ui.English?"Unrecognized Avatar layout":"Не удалось прочитать структуру Avatar",
                0=>Ui.English?"No Humanoid joint mappings detected":"Привязки костей Humanoid не найдены",
                _=>Ui.English?$"Humanoid β · {hit.AvatarBones} mapped joints":$"Humanoid β · костей с привязкой {hit.AvatarBones}"
            });
            return;
        }
        try
        {
            var (value,image)=await Task.Run(()=>{
                var obj=ReadHit(hit);
                var img=obj switch { Map map=>map.Decode(true),Surface m=>m.Preview,Node n=>Thumbnail(new(hit.Name,n),CancellationToken.None),_=>null };
                return (obj,img);
            });
            if(!ReferenceEquals(Results.SelectedItem,hit)) return;
            resource=value;
            ResourceImage.Source=image;
            ResourceInfo.Text+="\n"+(value switch {
                Node n=>(Ui.English?$"{n.Geometry!.Vertices.Length:N0} vertices · {n.Geometry.Parts.Sum(p=>p.Length)/3:N0} triangles":$"{n.Geometry!.Vertices.Length:N0} вершин · {n.Geometry.Parts.Sum(p=>p.Length)/3:N0} треугольников"),
                Map m=>$"{m.Width} × {m.Height} · Unity #{m.Format}",
                Surface s=>string.Join("\n",s.Maps.Select(m=>m.Slot+" · "+m.Name)),
                Clip c=>(Ui.English?$"{c.Size:N0} B":$"{c.Size:N0} Б"),_=>(Ui.English?"Clip metadata only":"Только сведения о клипе") });
            if(value is Node or Map or UnitySceneExporter.Clip)
            {
                SaveResource.Content=value is Node?(Ui.English?"Queue mesh without materials":"Добавить меш без материалов в очередь"):value is Map?(Ui.English?"Save PNG":"Сохранить PNG"):(Ui.English?"Save audio":"Сохранить аудио");
                SaveResource.Visibility=Visibility.Visible;
            }
            if(value is Clip) Listen.Visibility=Visibility.Visible;
        }
        catch(Exception ex) { if(ReferenceEquals(Results.SelectedItem,hit)) ResourceInfo.Text+="\n"+ex.Message; }
    }
    void ListenGlobal(object sender,RoutedEventArgs e) { if(resource is Clip c) Play(c); }
    async void SaveGlobal(object sender,RoutedEventArgs e)
    {
        if(Results.SelectedItem is Hit {Kind:"AnimationClip"} clip)
        {
            var key=SourceFor(clip);
            if(!chosenClips.Remove(key)) chosenClips[key]=CurrentSource(clip);
            UpdateClipButtons();
            return;
        }
        if(Results.SelectedItem is Hit {Director:DirectorInfo director} cut)
        {
            if(!Scenes.IsEnabled || !SaveResource.IsEnabled) return;
            var target=(DirectorTracks.SelectedItem as TrackLink)?.Target??director.Owner;
            Additive.IsChecked=false;
            Scenes.SelectedIndex=-1;
            await DisplayLevel(new Level(Path.GetFileName(target.File),cut.Name),
                new Hit(target.File,target.Id,default,"Prefab",target.Name));
            return;
        }
        if(Results.SelectedItem is Hit {Kind:"Prefab" or "SkinnedMesh"} prefab)
        {
            if(!Scenes.IsEnabled) return;
            Additive.IsChecked=false;
            Scenes.SelectedIndex=-1;
            await DisplayLevel(new Level(Path.GetFileName(prefab.File),prefab.Name),prefab);
            return;
        }
        if(resource is Node n) { AddJob(n,false); return; }
        if(Results.SelectedItem is not Hit hit || resource==null) return;
        var obj=resource;
        var dir=obj is Map?Path.Combine(preferences.Output,"Exports"):Path.Combine(preferences.Output,Path.GetFileName(folder),hit.Kind);
        try
        {
            Status.Text=await Task.Run(()=>{
                byte[] bytes;
                string ext;
                if(obj is Clip c) (bytes,ext)=AudioBytes(c);
                else return new TextureStore(dir).Save((Map)obj);
                Directory.CreateDirectory(dir);
                string name=Exporter.Safe(hit.Name);
                string suffix="."+Exporter.Safe(ext);
                string path=Path.Combine(dir,name+suffix);
                for(int i=2;File.Exists(path);i++) path=Path.Combine(dir,name+"_"+i+suffix);
                using var stream=new FileStream(path,FileMode.CreateNew);
                stream.Write(bytes);
                return path;
            });
        }
        catch(Exception ex) { Status.Text=ex.Message; }
    }
}
