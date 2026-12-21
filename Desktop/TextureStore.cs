using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace UnitySceneExporter;

internal sealed class TextureStore(string directory)
{
    Dictionary<long,List<string>>? byLength;
    // Match by actual PNG bytes even if an earlier export used a different asset name.
    public string Save(Map map, bool prefix=false,bool opaque=false)
    {
        using var buffer=new MemoryStream();
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(map.Decode(false,opaque:opaque)));
        encoder.Save(buffer);
        var bytes=buffer.ToArray();
        Directory.CreateDirectory(directory);
        string name=(prefix && !map.Name.StartsWith("T_")?"T_":"")+Exporter.Safe(map.Name)+(opaque?"_Opaque":"");
        var dir=new DirectoryInfo(directory);
        string temp=Path.Combine(directory,Guid.NewGuid()+".tmp");
        try
        {
            byLength??=dir.EnumerateFiles("*.png").GroupBy(f=>f.Length)
                .ToDictionary(g=>g.Key,g=>g.Select(f=>f.FullName).ToList());
            if(!byLength.TryGetValue(bytes.Length,out var candidates)) byLength[bytes.Length]=candidates=[];
            foreach(var file in candidates)
                if(File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes)) return file;
            File.WriteAllBytes(temp,bytes);
            for(int i=1;;i++)
            {
                string dest=Path.Combine(dir.FullName,name+(i==1?"":"_"+i)+".png");
                if(File.Exists(dest))
                {
                    if(new FileInfo(dest).Length==bytes.Length && File.ReadAllBytes(dest).AsSpan().SequenceEqual(bytes)) return dest;
                    continue;
                }
                try { File.Move(temp,dest); candidates.Add(dest); return dest; }
                catch(IOException) when(File.Exists(dest)) { i--; }
            }
        }
        finally { File.Delete(temp); }
    }
}
