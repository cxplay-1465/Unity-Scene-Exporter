using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace UnitySceneExporter;

public partial class MainWindow
{
    sealed record SceneTarget(string File,long Id,string Name);
    sealed record TrackLink(string Name,string Component,SceneTarget? Target)
    {
        public override string ToString()=>Name+" → "+(Target==null?
            (Component.Length>0?Component:Ui.English?"No saved target":"Цель не сохранена"):
            $"{Target.Name}  ·  {Component}  #{Target.Id}");
    }
    sealed record DirectorInfo(SceneTarget Owner,string Type,string Name,long AssetId,TrackLink[] Links)
    {
        public bool Matches(string q)=>Ui.MatchName(Owner.Name,q) ||
            Links.Any(l=>Ui.MatchName(l.Name,q) || Ui.MatchName(l.Component,q) ||
                (l.Target!=null && Ui.MatchName(l.Target.Name,q)));
    }

    static DirectorInfo ReadDirector(AssetFile file,Entry entry,UnitySceneExporter.Resources assets)
    {
        using var r=file.Object(entry);
        SceneTarget GameObject(AssetFile source,Reference ptr)
        {
            var owner=assets.Owner(source,ptr);
            var e=owner.Entries[ptr.Id];
            if(e.Type!=1) throw new InvalidDataException("Expected GameObject");
            using var obj=owner.Object(e);
            obj.BaseStream.Position=8+12L*AssetFile.Count(obj,10000);
            return new(owner.FilePath,ptr.Id,AssetFile.String(obj));
        }
        (string Type,string Name) Label(Reference ptr)
        {
            if(ptr.Id==0) return ("","");
            var owner=assets.Owner(file,ptr);
            var e=owner.Entries[ptr.Id];
            if(e.Type!=114) return ($"Class {e.Type}","");
            using var data=owner.Object(e);
            data.BaseStream.Position=16;
            var script=AssetFile.Pointer(data);
            string name=AssetFile.String(data);
            string type="MonoBehaviour";
            try
            {
                var scripts=assets.Owner(owner,script);
                if(scripts.Entries.TryGetValue(script.Id,out var s) && s.Type==115)
                {
                    using var reference=scripts.Object(s);
                    type=AssetFile.String(reference);
                }
            }
            catch(Exception ex) when(Missing(ex)) {}
            return (type,name);
        }
        static bool Missing(Exception ex)=>ex is IOException or InvalidDataException or KeyNotFoundException or ArgumentOutOfRangeException;
        var host=GameObject(file,AssetFile.Pointer(r));
        r.BaseStream.Position=16;
        var asset=AssetFile.Pointer(r);
        string kind="",title="";
        try { (kind,title)=Label(asset); }
        catch(Exception ex) when(Missing(ex)) { kind="?"; }
        // PlayableDirector stores scene bindings as pairs of track and target PPtrs.
        r.BaseStream.Position=48;
        int count=AssetFile.Count(r,16384);
        if(24L*count>entry.Size-52L) throw new InvalidDataException("Truncated director bindings");
        var links=new List<TrackLink>();
        for(int i=0;i<count;i++)
        {
            var track=AssetFile.Pointer(r);
            var target=AssetFile.Pointer(r);
            string label=$"#{track.Id}",component="";
            SceneTarget? obj=null;
            try
            {
                var (type,name)=Label(track);
                if(name.Length>0) label=name;
                if(type.Length>0 && type!=name) label+=" · "+type;
            }
            catch(Exception ex) when(Missing(ex)) {}
            if(target.Id!=0)
            {
                component=$"? #{target.Id}";
                try
                {
                    var owner=assets.Owner(file,target);
                    var e=owner.Entries[target.Id];
                    component=e.Type switch {1=>"GameObject",4=>"Transform",20=>"Camera",82=>"AudioSource",
                        95=>"Animator",108=>"Light",114=>Label(target).Type,320=>"PlayableDirector",_=>$"Class {e.Type}"};
                    if(e.Type==1) obj=GameObject(file,target);
                    else if(e.Type is 4 or 20 or 82 or 95 or 108 or 114 or 320)
                    {
                        using var data=owner.Object(e);
                        obj=GameObject(owner,AssetFile.Pointer(data));
                    }
                }
                catch(Exception ex) when(Missing(ex)) { component=$"? #{target.Id}"; }
            }
            links.Add(new(label,component,obj));
        }
        return new(host,kind,title,asset.Id,links.ToArray());
    }

    void CopyBindings(object sender,RoutedEventArgs e)
    {
        if(Results.SelectedItem is Hit {Director:DirectorInfo info})
            Copy(ResourceInfo.Text+"\n"+string.Join("\n",info.Links.Select(l=>l.ToString())));
    }

    void ShowDirector(DirectorInfo info)
    {
        ResourceInfo.Text+=$"\nPlayableDirector · {info.Owner.Name} #{info.Owner.Id}\n"+
            (info.AssetId==0?(Ui.English?"No assigned asset":"Ресурс не назначен"):$"{info.Type} #{info.AssetId}")+
            (Ui.English?$"\nBindings · {info.Links.Length}":$"\nПривязки · {info.Links.Length}");
        CopyDirector.Visibility=Visibility.Visible;
        DirectorTracks.ItemsSource=info.Links.Prepend(new TrackLink("PlayableDirector","GameObject",info.Owner)).ToArray();
        DirectorTracks.SelectedIndex=0;
        DirectorTracks.Visibility=info.Links.Length>0?Visibility.Visible:Visibility.Collapsed;
        SaveResource.Visibility=Visibility.Visible;
        TrackChanged(this,null);
    }

    void TrackChanged(object sender,SelectionChangedEventArgs? e)
    {
        if(Results.SelectedItem is not Hit {Director:not null}) return;
        var link=DirectorTracks.SelectedItem as TrackLink;
        SaveResource.IsEnabled=link==null || link.Target!=null;
        SaveResource.Content=DirectorTracks.SelectedIndex<=0?(Ui.English?"Open director · replace scene":"Открыть постановку · заменить сцену"):
            (Ui.English?"Open target · replace scene":"Открыть объект · заменить сцену");
    }
}
