using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

internal sealed record AnimationSource(string Path,long Start,uint Size,bool RotationsOnly=false,bool AllowPartial=false,string? Name=null,bool ShapesOnly=false);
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

    public static string Save(Node root,bool branch,string directory,string blender,bool rig=false,int format=0,bool maps=true,bool lights=true,UnrealOptions? unreal=null,bool bindPose=true,bool animations=true,string? textureRoot=null,AnimationSource[]? selectedClips=null,bool flipNormals=false)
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
        var store=new TextureStore(textureRoot??Path.Combine(directory,"Exports"));
        var textures=new Dictionary<(string,long,bool),string>();
        string Texture(Map? map,bool opaque)
        {
            if (!maps || map==null) return "";
            var key=(map.Path,map.Start,opaque);
            if (textures.TryGetValue(key,out var path)) return path;
            return textures[key]=store.Save(map,unreal?.Prefixes==true,opaque);
        }

        var nodes=new List<object>();
        // Object identity keeps separate scenes and duplicate bone names independent.
        var ids=new Dictionary<Node,int>();
        int Id(Node joint)
        {
            if (!ids.TryGetValue(joint,out int id)) ids[joint]=id=ids.Count;
            return id;
        }
        var sources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static float[] Matrix(Matrix4x4 m)=>[m.M11,m.M12,m.M13,m.M21,m.M22,m.M23,m.M31,m.M32,m.M33,m.M41,m.M42,m.M43];
        object[] Skeleton(Node mesh,out bool useBind)
        {
            useBind=false;
            if (!rig || mesh.Skeleton.Length==0 || !Matrix4x4.Invert(mesh.World,out var inverse)) return [];
            var rest=new Dictionary<Node,Matrix4x4>();
            if(bindPose && mesh.BindGeometry is Geometry raw)
                for(int i=0;i<mesh.Skeleton.Length;i++)
                    if(Matrix4x4.Invert(Matrix4x4.Transpose(raw.Bind[i]),out var m) && float.IsFinite(m.GetDeterminant()))
                        rest[mesh.Skeleton[i]]=m;
            if(!mesh.Skeleton.All(rest.ContainsKey)) rest.Clear();
            useBind=rest.Count>0;
            if(animations && mesh.LevelPath!=null) sources.Add(mesh.LevelPath);
            var joints=new HashSet<Node>();
            foreach (var weighted in mesh.Skeleton)
                for(Node? joint=weighted;joint!=null && joints.Add(joint);joint=joint.BoneParent) {}
            return joints.Select(joint=>{
                var local=joint.World*inverse;
                return (object)new {id=Id(joint),name=joint.Name,parent=joint.BoneParent==null?-1:Id(joint.BoneParent),
                    scene=Matrix(local),rest=Matrix(rest.GetValueOrDefault(joint,local)),
                    joint.Position,joint.Rotation,joint.Scale,joint.Human};
            }).ToArray();
        }
        void Add(Node n,int parent)
        {
            var bones=Skeleton(n,out bool useBind);
            var g=useBind?n.BindGeometry:n.Geometry;
            int index=nodes.Count;
            var vertices=g?.Vertices??[];
            if (n.PartCount>0 && Matrix4x4.Invert(n.World,out var inverse))
                vertices=vertices.Select(v=>Vector3.Transform(v,inverse)).ToArray();
            var parts=Parts(n).Select(i=>{
                var m=n.Materials.ElementAtOrDefault(i-n.FirstPart);
                return new {indices=g!.Parts[i],name=m?.Name??"Default",texture=Texture(m?.Base,m?.IgnoreAlpha==true),ignoreAlpha=m?.IgnoreAlpha==true,
                    scale=m?.Base?.Scale??Vector2.One,offset=m?.Base?.Offset??Vector2.Zero,
                    color=new {r=1,g=1,b=1,a=1}};
            }).ToArray();
            var weights=bones.Length>0 && g!=null
                ? g.Influences.Select(row=>row.Where(w=>w.Weight>0 && w.Bone>=0 && w.Bone<n.Skeleton.Length)
                    .Select(w=>new {bone=Id(n.Skeleton[w.Bone]),weight=w.Weight}).ToArray()).ToArray()
                : null;
            nodes.Add(new {name=n.Name,parent,bones,nativeClips=bones.Length>0 && animations && selectedClips==null?n.NativeClips:null,skinSize=n.Skeleton.Length,weights,shapePaths=n.ShapePaths,shapes=g?.Shapes,light=lights?n.Light:null,skipJoint=n.IsBone && g==null && parent>=0,position=parent<0?Vector3.Zero:n.Position,
                rotation=branch?n.Rotation:Quaternion.Identity,scale=branch?n.Scale:Vector3.One,
                vertices,uv=g?.UV??[],uv2=unreal!=null?n.BatchUV2??g?.UV2??[]:Array.Empty<Vector2>(),normals=n.BatchNormals??g?.Normals??Array.Empty<Vector3>(),parts});
            if (branch) foreach (var child in n.Children) Add(child,index);
        }
        try
        {
            Add(root,-1);
            string json=Path.Combine(temp.FullName,"scene.json");
            using (var stream=File.Create(json))
                JsonSerializer.Serialize(stream,new {nodes,format,unreal,flipNormals,bindPose,animations,manual=selectedClips!=null,clips=selectedClips?.Cast<object>()??ClipSources(sources)},new JsonSerializerOptions { IncludeFields=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase });
            var start=new ProcessStartInfo(blender) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
            foreach (var arg in new[]{"--background","--factory-startup","--python-exit-code","1","--python",Path.Combine(AppContext.BaseDirectory,"export.py"),"--",json,output})
                start.ArgumentList.Add(arg);
            using var process=Process.Start(start)!;
            var stdout=process.StandardOutput.ReadToEndAsync();
            var stderr=process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            if (process.ExitCode!=0 || (format!=2 && !File.Exists(output+".fbx")) || (format!=1 && !File.Exists(output+".blend")))
                throw new IOException("Blender: "+stderr.Result+stdout.Result);
            string report=Path.Combine(temp.FullName,"actions.txt");
            return output+(format==1?".fbx":format==2?".blend":".fbx + .blend")+(File.Exists(report)?" · "+File.ReadAllText(report):"");
        }
        finally { temp.Delete(true); }
    }

    static IEnumerable<object> ClipSources(HashSet<string> levels)
    {
        var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var level in levels)
        {
            var dir=Path.GetDirectoryName(Path.GetFullPath(level))!;
            files.Add(level);
            foreach(var asset in Directory.EnumerateFiles(dir,"*.assets")) files.Add(asset);
            files.Add(Path.Combine(dir,"resources.assets"));
            using var scene=new AssetFile(level);
            foreach(var file in scene.External.Where(f=>f.EndsWith(".assets",StringComparison.OrdinalIgnoreCase)))
                files.Add(Path.Combine(dir,Path.GetFileName(file)));
        }
        foreach(var path in files.Where(File.Exists))
        {
            AssetFile asset;
            try { asset=new AssetFile(path); }
            catch(Exception e) when(e is IOException or InvalidDataException or NotSupportedException) { continue; }
            using(asset)
                foreach(var (id,e) in asset.Entries)
                    if(e.Type==74 && e.Size is >=1400 and <=MotionClip.MaxBytes)
                        yield return new {path,e.Start,e.Size,key=Path.GetFileName(path).ToUpperInvariant()+"#"+id};
        }
    }
}
