using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace UnitySceneExporter;

public partial class MainWindow
{
    // Path identifiers used by Unity Generic bindings are UTF-8 CRC32 values.
    internal static uint PathId(string path)
    {
        uint crc=uint.MaxValue;
        foreach(byte b in Encoding.UTF8.GetBytes(path))
        {
            crc^=b;
            for(int i=0;i<8;i++) crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);
        }
        return ~crc;
    }

    static Dictionary<uint,Node?> RigPaths(Node owner)=>RigPaths([owner]);
    static Dictionary<uint,Node?> RigPaths(IEnumerable<Node> owners)
    {
        var paths=new Dictionary<uint,Node?>();
        var joints=new HashSet<Node>();
        foreach(var bone in owners.SelectMany(n=>n.Skeleton))
            for(Node? n=bone;n!=null && joints.Add(n);n=n.BoneParent) {}
        foreach(var joint in joints)
        {
            string path="";
            for(Node? n=joint;n!=null;n=n.BoneParent)
            {
                path=path.Length==0?n.Name:n.Name+"/"+path;
                uint id=PathId(path);
                if(!paths.TryAdd(id,joint) && paths[id]!=joint) paths[id]=null;
            }
        }
        return paths;
    }

    // Read only the binding table. Blender validates the curve payload at export.
    static (uint Path,uint Attribute)[] ReadBindings(BinaryReader r,Entry e,out (uint Path,uint Channel)[] shapes)
    {
        shapes=[];
        if(e.Size<1400 || e.Size>MotionClip.MaxBytes) return [];
        var stream=r.BaseStream;
        stream.Position=e.Start;
        int length=r.ReadInt32();
        if(length<0 || length>4096) return [];
        long start=e.Start+((length+7)&~3), end=e.Start+e.Size;
        if(start+1332>=end) return [];
        stream.Position=start;
        if(r.ReadByte()!=0) return [];
        stream.Position=start+4;
        for(int i=0;i<7;i++) if(r.ReadUInt32()!=0) return [];
        stream.Position=start+64;
        long pos=start+r.ReadUInt32()-320;
        if(pos<=start+1332 || pos+4>end) return [];
        stream.Position=pos;
        int count=r.ReadInt32();
        if(count<=0 || count>16384 || pos+4+28L*count>end) return [];
        var tracks=new List<(uint,uint)>();
        var morphs=new HashSet<(uint,uint)>();
        for(int i=0;i<count;i++)
        {
            uint path=r.ReadUInt32(), attr=r.ReadUInt32();
            stream.Position+=12;
            uint type=r.ReadUInt32();
            int custom=r.ReadByte();
            stream.Position+=3;
            if(type==137 && custom==20) morphs.Add((path,attr));
            if(type==95 && custom==8 && attr is >=42 and <=136) tracks.Add((attr,95));
            if(type==4 && attr is 1 or 2 or 3 or 4) tracks.Add((path,attr));
        }
        shapes=morphs.ToArray();
        return tracks.ToArray();
    }

    sealed class RigGroup(Node main,Node[] parts)
    {
        public Node Main=>main;
        public Node[] Parts=>parts;
        readonly Dictionary<uint,Node?> paths=RigPaths(main);
        readonly HashSet<Node> joints=Joints(main);
        // A shape channel name alone is not unique. Unity also binds it to a renderer path.
        readonly HashSet<(uint Path,uint Channel)> channels=parts
            .Where(n=>n.BindGeometry!=null)
            .SelectMany(n=>n.ShapePaths.SelectMany(path=>n.BindGeometry!.Shapes
                .Where(s=>s.Weight>0).Select(s=>(path,s.Channel)))).ToHashSet();
        public int ShapeMatches(Hit clip)=>clip.Shapes.Count(channels.Contains);
        public int Total=>joints.Count;
        public int HumanBones=>joints.Count(j=>j.Human!=null);
        public int Coverage(Hit clip)=>clip.Humanoid?HumanBones:Total;
        public (int Count,bool Rotation) Score(Hit clip)
        {
            if(clip.Bindings==null) return default;
            if(clip.Humanoid)
            {
                var muscleIds=clip.Bindings.Where(x=>x.Attribute==95).Select(x=>(int)x.Path).ToHashSet();
                int count=joints.Count(j=>j.Human?.Channels.Any(muscleIds.Contains)==true);
                return (count,count>0);
            }
            var found=new HashSet<Node>();
            bool rotation=false;
            foreach(var (path,attr) in clip.Bindings)
                if(paths.TryGetValue(path,out var bone) && bone!=null)
                {
                    found.Add(bone);
                    rotation|=attr is 2 or 4;
                }
            return (found.Count,rotation);
        }
    }

    static HashSet<Node> Joints(Node mesh)
    {
        var joints=new HashSet<Node>();
        foreach(var bone in mesh.Skeleton)
            for(Node? n=bone;n!=null && joints.Add(n);n=n.BoneParent) {}
        return joints;
    }

    RigGroup? Character()
    {
        if(selected==null) return null;
        var main=selected.Walk().Where(n=>n.Skeleton.Length>0).MaxBy(n=>n.Skeleton.Length);
        if(main==null) return null;
        // A selected eye, jaw or body can be one of several renderers on a single armature.
        var joints=Joints(main);
        var scope=selected;
        if(selected==main)
        {
            var top=main.Skeleton[0];
            while(top.BoneParent!=null) top=top.BoneParent;
            if(parents.TryGetValue(top,out var parent) && parent.Walk().Contains(main)) scope=parent;
            else if(parents.TryGetValue(main,out var siblingRoot)) scope=siblingRoot;
        }
        var parts=scope.Walk().Where(n=>n.Skeleton.Length>0 && Joints(n).Overlaps(joints)).ToArray();
        return new RigGroup(parts.MaxBy(n=>n.Skeleton.Length)??main,parts);
    }

    sealed record ControllerOption(string Label,HashSet<(string File,long Id)>? Clips,(string File,long Id)? Key=null)
    {
        public override string ToString()=>Label;
    }

    internal static HashSet<(string File,long Id)> ControllerClips(AssetFile owner,Entry entry)
    {
        var result=new HashSet<(string,long)>();
        if(entry.Size<32 || entry.Size>16777216) return result;
        using var r=owner.Object(entry);
        // Player controllers end with a PPtr<AnimationClip> array and a 16-byte trailer.
        long end=r.BaseStream.Length-16;
        for(int count=1;count<=65536 && end-12L*count>=4;count++)
        {
            r.BaseStream.Position=end-12L*count-4;
            int candidate=r.ReadInt32();
            var ptr=AssetFile.Pointer(r);
            if(ptr.File<0 || ptr.File>owner.External.Count) break;
            if(ptr.Id!=0)
            {
                if(ptr.File==0 && (!owner.Entries.TryGetValue(ptr.Id,out var asset) || asset.Type!=74)) break;
                string file=ptr.File==0?Path.GetFileName(owner.FilePath):owner.External[ptr.File-1];
                result.Add((file.ToUpperInvariant(),ptr.Id));
            }
            if(candidate==count) return result;
        }
        return [];
    }

    void PopulateControllers(List<Hit> hits)
    {
        var options=new List<ControllerOption>{new(Ui.English?"All controllers":"Все контроллеры",null)};
        foreach(var h in hits.Where(h=>h.ControllerRefs?.Count>0))
            options.Add(new($"{h.Name} · {Path.GetFileName(h.File)} #{h.Id}",h.ControllerRefs,(Path.GetFileName(h.File).ToUpperInvariant(),h.Id)));
        ControllerFilter.ItemsSource=options;
        SelectController();
    }

    void SelectController()
    {
        if(ControllerFilter.Items.Count==0) return;
        if(Character()?.Main.Controller is {} key && ControllerFilter.Items.OfType<ControllerOption>()
            .FirstOrDefault(c=>c.Key==key) is {} match)
        {
            ControllerFilter.SelectedItem=match;
            return;
        }
        ControllerFilter.SelectedIndex=0;
    }

    void InspectClips(object sender,RoutedEventArgs e)
    {
        Go("Global");
        SelectController();
        TrackFilter.SelectedIndex=0;
        IncludePartial.IsChecked=false;
        RigOnly.IsChecked=true;
        FilterRig(sender,e);
    }

    void FilterRig(object sender,RoutedEventArgs e)
    {
        if(RigOnly.IsChecked==true)
        {
            GlobalType.SelectedItem=ClipCategory;
            Query.Clear();
        }
        SearchGlobal(sender,e);
    }
}
