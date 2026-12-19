using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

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

    static string Safe(string name)
    {
        string value=string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim(' ','.');
        return value.Length==0?"Object":value;
    }

    public static string Save(Node root,bool branch,string directory,string blender)
    {
        Directory.CreateDirectory(directory);
        string name=Safe(root.Name);
        string output=Path.Combine(directory,name);
        for (int i=2;File.Exists(output+".fbx") || File.Exists(output+".blend") || Directory.Exists(output+"_Textures");i++)
            output=Path.Combine(directory,name+"_"+i);
        var temp=Directory.CreateTempSubdirectory("UnityExport");
        var textures=new Dictionary<(string,long),string>();
        string Texture(Map? map)
        {
            if (map==null) return "";
            var key=(map.Path,map.Start);
            if (textures.TryGetValue(key,out var path)) return path;
            path=Path.Combine(temp.FullName,Safe(map.Name)+"_"+textures.Count+".png");
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(map.Decode(false)));
            using var stream=File.Create(path);
            png.Save(stream);
            return textures[key]=path;
        }

        var nodes=new List<object>();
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
            nodes.Add(new {name=n.Name,parent,position=parent<0?Vector3.Zero:n.Position,
                rotation=branch?n.Rotation:Quaternion.Identity,scale=branch?n.Scale:Vector3.One,
                vertices,uv=g?.UV??[],normals=Array.Empty<Vector3>(),parts});
            if (branch) foreach (var child in n.Children) Add(child,index);
        }
        try
        {
            Add(root,-1);
            string json=Path.Combine(temp.FullName,"scene.json");
            using (var stream=File.Create(json))
                JsonSerializer.Serialize(stream,new {nodes},new JsonSerializerOptions { IncludeFields=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase });
            var start=new ProcessStartInfo(blender) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
            foreach (var arg in new[]{"--background","--factory-startup","--python-exit-code","1","--python",Path.Combine(AppContext.BaseDirectory,"export.py"),"--",json,output})
                start.ArgumentList.Add(arg);
            using var process=Process.Start(start)!;
            var stdout=process.StandardOutput.ReadToEndAsync();
            var stderr=process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            if (process.ExitCode!=0 || !File.Exists(output+".fbx") || !File.Exists(output+".blend"))
                throw new IOException("Blender: "+stderr.Result+stdout.Result);
            return output+".fbx + .blend";
        }
        finally { temp.Delete(true); }
    }
}
