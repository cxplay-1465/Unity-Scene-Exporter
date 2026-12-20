using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

internal sealed record UnrealOptions(bool Prefixes,bool Hull,bool LightUV);
internal static class Exporter
{
    public static string? Blender()
    {
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Blender Foundation");
        string steam=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam","steamapps","common","Blender","blender.exe");
        if (File.Exists(steam)) return steam;
        return Directory.Exists(root)?Directory.EnumerateFiles(root,"blender.exe",SearchOption.AllDirectories).LastOrDefault():null;
    }

    public static IEnumerable<int> Parts(Node n)
    {
        int length=n.Geometry?.Parts.Length??0;
        return n.PartCount>0?Enumerable.Range(n.FirstPart,n.PartCount).Where(i=>i<length):Enumerable.Range(0,length);
    }

    internal static string Safe(string name)
    {
        string value=string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim(' ','.');
        return value.Length==0?"Object":value;
    }

    public static string Save(Node root,bool branch,string directory,string blender,bool rig=false,int format=0,bool maps=true,bool lights=true,UnrealOptions? unreal=null)
    {
        Directory.CreateDirectory(directory);
        string name=Safe(root.Name);
        if(unreal!=null)
        {
            format=1;
            lights=false;
            var selection=branch?root.Walk():new[]{root};
            if(!selection.Any(n=>n.Geometry!=null)) throw new InvalidDataException("Unreal FBX requires a mesh.");
            if(unreal.Prefixes)
            {
                string prefix=rig && selection.Any(n=>n.Skeleton.Length>0)?"SK_":"SM_";
                if(name.StartsWith("SM_") || name.StartsWith("SK_")) name=name[3..];
                name=prefix+name;
            }
        }
        string output=Path.Combine(directory,name);
        for (int i=2;File.Exists(output+".fbx") || File.Exists(output+".blend") || Directory.Exists(output+"_Textures");i++)
            output=Path.Combine(directory,name+"_"+i);
        var temp=Directory.CreateTempSubdirectory("UnityExport");
        var textures=new Dictionary<(string,long),string>();
        string Texture(Map? map)
        {
            if (!maps || map==null) return "";
            var key=(map.Path,map.Start);
            if (textures.TryGetValue(key,out var path)) return path;
            path=Path.Combine(temp.FullName,(unreal?.Prefixes==true && !map.Name.StartsWith("T_")?"T_":"")+Safe(map.Name)+"_"+textures.Count+".png");
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(map.Decode(false)));
            using var stream=File.Create(path);
            png.Save(stream);
            return textures[key]=path;
        }

        var nodes=new List<object>();
        // Object identity keeps separate scenes and duplicate bone names independent.
        var ids=new Dictionary<Node,int>();
        int Id(Node joint)
        {
            if (!ids.TryGetValue(joint,out int id)) ids[joint]=id=ids.Count;
            return id;
        }
        object[] Skeleton(Node mesh)
        {
            if (!rig || mesh.Skeleton.Length==0 || !Matrix4x4.Invert(mesh.World,out var inverse)) return [];
            var joints=new HashSet<Node>();
            foreach (var weighted in mesh.Skeleton)
                for(Node? joint=weighted;joint!=null && joints.Add(joint);joint=joint.BoneParent) {}
            return joints.Select(joint=>{
                var local=joint.World*inverse;
                if(!Matrix4x4.Decompose(local,out _,out var rotation,out _)) rotation=Quaternion.Identity;
                return (object)new {id=Id(joint),name=joint.Name,parent=joint.BoneParent==null?-1:Id(joint.BoneParent),
                    position=local.Translation,rotation};
            }).ToArray();
        }
        void Add(Node n,int parent)
        {
            var g=n.Geometry;
            int index=nodes.Count;
            var vertices=g?.Vertices??[];
            if (n.PartCount>0 && Matrix4x4.Invert(n.World,out var inverse))
                vertices=vertices.Select(v=>Vector3.Transform(v,inverse)).ToArray();
            var parts=Parts(n).Select(i=>{
                var m=n.Materials.ElementAtOrDefault(i-n.FirstPart);
                return new {indices=g!.Parts[i],name=m?.Name??"Default",texture=Texture(m?.Base),
                    scale=m?.Base?.Scale??Vector2.One,offset=m?.Base?.Offset??Vector2.Zero,
                    color=new {r=1,g=1,b=1,a=1}};
            }).ToArray();
            var bones=Skeleton(n);
            var weights=bones.Length>0 && g!=null
                ? g.Influences.Select(row=>row.Where(w=>w.Weight>0 && w.Bone>=0 && w.Bone<n.Skeleton.Length)
                    .Select(w=>new {bone=Id(n.Skeleton[w.Bone]),weight=w.Weight}).ToArray()).ToArray()
                : null;
            nodes.Add(new {name=n.Name,parent,bones,weights,shapes=g?.Shapes,light=lights?n.Light:null,skipJoint=n.IsBone && g==null && parent>=0,position=parent<0?Vector3.Zero:n.Position,
                rotation=branch?n.Rotation:Quaternion.Identity,scale=branch?n.Scale:Vector3.One,
                vertices,uv=g?.UV??[],uv2=unreal!=null?n.BatchUV2??g?.UV2??[]:Array.Empty<Vector2>(),normals=unreal!=null?n.BatchNormals??g?.Normals??[]:Array.Empty<Vector3>(),parts});
            if (branch) foreach (var child in n.Children) Add(child,index);
        }
        try
        {
            Add(root,-1);
            string json=Path.Combine(temp.FullName,"scene.json");
            using (var stream=File.Create(json))
                JsonSerializer.Serialize(stream,new {nodes,format,unreal},new JsonSerializerOptions { IncludeFields=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase });
            var start=new ProcessStartInfo(blender) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
            foreach (var arg in new[]{"--background","--factory-startup","--python-exit-code","1","--python",Path.Combine(AppContext.BaseDirectory,"export.py"),"--",json,output})
                start.ArgumentList.Add(arg);
            using var process=Process.Start(start)!;
            var stdout=process.StandardOutput.ReadToEndAsync();
            var stderr=process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            if (process.ExitCode!=0 || (format!=2 && !File.Exists(output+".fbx")) || (format!=1 && !File.Exists(output+".blend")))
                throw new IOException("Blender: "+stderr.Result+stdout.Result);
            return output+(format==1?".fbx":format==2?".blend":".fbx + .blend");
        }
        finally { temp.Delete(true); }
    }
}
