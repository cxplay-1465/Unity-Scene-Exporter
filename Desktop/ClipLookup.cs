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
    static uint PathId(string path)
    {
        uint crc=uint.MaxValue;
        foreach(byte b in Encoding.UTF8.GetBytes(path))
        {
            crc^=b;
            for(int i=0;i<8;i++) crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);
        }
        return ~crc;
    }

    static Dictionary<uint,Node?> RigPaths(Node owner)
    {
        var paths=new Dictionary<uint,Node?>();
        var joints=new HashSet<Node>();
        foreach(var bone in owner.Skeleton)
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
    static (uint Path,uint Attribute)[] ReadBindings(BinaryReader r,Entry e)
    {
        if(e.Size<1400 || e.Size>67108864) return [];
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
        for(int i=0;i<count;i++)
        {
            uint path=r.ReadUInt32(), attr=r.ReadUInt32();
            stream.Position+=12;
            uint type=r.ReadUInt32();
            stream.Position+=4;
            if(type==95) return [];
            if(type==4 && attr is 1 or 2 or 3) tracks.Add((path,attr));
        }
        return tracks.ToArray();
    }

    static bool MatchesRig(Hit clip,Dictionary<uint,Node?> paths)
    {
        if(clip.Bindings==null) return false;
        var found=new HashSet<Node>();
        bool rotation=false;
        foreach(var (path,attr) in clip.Bindings)
            if(paths.TryGetValue(path,out var bone) && bone!=null)
            {
                found.Add(bone);
                rotation|=attr==2;
            }
        return rotation && found.Count>=Math.Max(2,Math.Ceiling(paths.Values.OfType<Node>().Distinct().Count()*.8));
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
