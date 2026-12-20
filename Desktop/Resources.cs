using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AssetRipper.TextureDecoder.Bc;
using AssetRipper.TextureDecoder.Rgb.Formats;
using static UnitySceneExporter.AssetFile;

namespace UnitySceneExporter;

internal record Clip(string Name, string Path, long Offset, long Size);
internal record Map(string Slot, string Name, int Width, int Height, int Format, Vector2 Scale, Vector2 Offset,
    string Path, long Start, int Size)
{
    public BitmapSource Decode(bool preview)
    {
        int w = Width, h = Height;
        long start = Start;
        int remaining = Size;
        if (w < 1 || h < 1 || w > 16384 || h > 16384) throw new InvalidDataException("Invalid dimensions");
        int Bytes() => Format switch
        {
            1 => w*h,
            10 => ((w+3)/4)*((h+3)/4)*8,
            12 or 25 => ((w+3)/4)*((h+3)/4)*16,
            4 or 14 => w*h*4,
            _ => throw new NotSupportedException($"Texture format {Format}")
        };
        while (preview && Math.Max(w,h)>1024 && remaining >= Bytes()*1.25)
        {
            int length = Bytes();
            remaining -= length;
            start += length;
            w = Math.Max(1,w/2);
            h = Math.Max(1,h/2);
        }
        if (Bytes()>remaining || Bytes()>268435456) throw new InvalidDataException("Invalid mip size");
        using var stream = File.OpenRead(Path);
        stream.Position = start;
        byte[] raw = new byte[Bytes()];
        stream.ReadExactly(raw);
        byte[] bgra;
        switch (Format)
        {
            case 1:
                bgra = new byte[w*h*4];
                for (int i=0;i<raw.Length;i++)
                {
                    bgra[4*i]=bgra[4*i+1]=bgra[4*i+2]=255;
                    bgra[4*i+3]=raw[i];
                }
                break;
            case 10: Bc1.Decompress<ColorBGRA<byte>,byte>(raw,w,h,out bgra); break;
            case 12: Bc3.Decompress<ColorBGRA<byte>,byte>(raw,w,h,out bgra); break;
            case 25: Bc7.Decompress<ColorBGRA<byte>,byte>(raw,w,h,out bgra); break;
            default:
                bgra = raw;
                if (Format==4)
                    for (int i=0;i<raw.Length;i+=4) (raw[i],raw[i+2])=(raw[i+2],raw[i]);
                break;
        }
        var image = BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bgra,w*4);
        var flipped = new TransformedBitmap(image,new ScaleTransform(1,-1));
        flipped.Freeze();
        return flipped;
    }
}

internal class Surface
{
    public string Name = "Default";
    public List<Map> Maps = new();
    public List<string> Settings = new();
    public Map? Base => Maps.FirstOrDefault(m=>m.Slot is "_BaseMap" or "_MainTex" or "_BaseColorMap") ?? Maps.FirstOrDefault();
    public BitmapSource? Preview;
    public bool Transparent;
}

internal sealed class Resources(string directory, AssetFile scene, Dictionary<(string,long),BitmapSource>? shared=null) : IDisposable
{
    readonly Dictionary<string,AssetFile> files = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Reference,Surface> materials = new();
    readonly Dictionary<(string,long),BitmapSource> images = shared??new();

    public AssetFile Owner(AssetFile source,Reference reference)
    {
        if (reference.File==0) return source;
        string name = source.External[reference.File-1];
        if (!files.TryGetValue(name,out var asset))
        {
            string path = Path.Combine(directory,name);
            if (!File.Exists(path)) path = Path.Combine(directory,"Resources",name);
            files[name] = asset = new AssetFile(path);
        }
        return asset;
    }

    public Clip? Audio(Reference reference)
    {
        if (reference.Id==0) return null;
        var owner = Owner(scene,reference);
        using var r = owner.Object(owner.Entries[reference.Id]);
        string name = AssetFile.String(r);
        r.BaseStream.Position += 32;
        string path = Path.GetFileName(AssetFile.String(r));
        return new Clip(name,Path.Combine(directory,path),r.ReadInt64(),r.ReadInt64());
    }

    internal Map ReadTexture(AssetFile asset,Entry entry,BinaryReader t,string name,string slot,Vector2 scale,Vector2 offset)
    {
        t.BaseStream.Position += asset.Unity6 ? 4 : 8;
        int width=t.ReadInt32(), height=t.ReadInt32();
        t.BaseStream.Position += 8;
        int format=t.ReadInt32();
        t.BaseStream.Position += 60;
        SkipArray(t,1);
        Align(t);
        int size=t.ReadInt32();
        long start=entry.Start+t.BaseStream.Position;
        string path=asset.FilePath;
        if (size==0)
        {
            start=t.ReadInt64();
            size=t.ReadInt32();
            path=Path.Combine(directory,Path.GetFileName(AssetFile.String(t)));
        }
        return new(slot,name,width,height,format,scale,offset,path,start,size);
    }

    internal static bool NeedsBlend(byte[] bgra, Surface surface)
    {
        // Compressed opaque atlases can decode a few alpha levels below 255.
        // Custom shaders may still use real transparency even with Standard defaults.
        bool opaque=surface.Settings.Contains("_ZWrite = 1") &&
            surface.Settings.Contains("_Mode = 0") && !surface.Settings.Contains("_Surface = 1");
        int threshold=opaque?250:255;
        for(int i=3;i<bgra.Length;i+=4)
            if(bgra[i]<threshold) return true;
        return false;
    }

    public Surface Material(Reference reference)
    {
        if (materials.TryGetValue(reference,out var surface)) return surface;
        materials[reference] = surface = new Surface();
        if (reference.Id==0) return surface;
        try
        {
            var owner = Owner(scene,reference);
            using var r = owner.Object(owner.Entries[reference.Id]);
            surface.Name = AssetFile.String(r);
            Pointer(r);
            void Strings(int n)
            {
                int count = Count(r,4096);
                for (int i=0;i<count*n;i++) AssetFile.String(r);
            }
            Strings(1);
            Strings(1);
            r.BaseStream.Position += 12;
            Strings(2);
            Strings(1);
            int maps = Count(r,1024);
            for (int i=0;i<maps;i++)
            {
                string slot = AssetFile.String(r);
                var texture = Pointer(r);
                Vector2 scale = new(r.ReadSingle(),r.ReadSingle());
                Vector2 offset = new(r.ReadSingle(),r.ReadSingle());
                if (texture.Id==0) continue;
                try
                {
                    var asset = Owner(owner,texture);
                    var entry = asset.Entries[texture.Id];
                    using var t = asset.Object(entry);
                    string name = AssetFile.String(t);
                    if (entry.Type!=28) { surface.Settings.Add($"{slot} = {name}"); continue; }
                    surface.Maps.Add(ReadTexture(asset,entry,t,name,slot,scale,offset));
                }
                catch (Exception e) { surface.Settings.Add(slot+" · "+e.Message); }
            }
            for (int group=0;group<3;group++)
            {
                int count=Count(r,4096);
                for (int i=0;i<count;i++)
                {
                    string key=AssetFile.String(r);
                    string value=group switch
                    {
                        0=>r.ReadInt32().ToString(),
                        1=>r.ReadSingle().ToString("G5"),
                        _=>$"{r.ReadSingle():G4}, {r.ReadSingle():G4}, {r.ReadSingle():G4}, {r.ReadSingle():G4}"
                    };
                    surface.Settings.Add($"{key} = {value}");
                }
            }
        }
        catch (Exception e) { surface.Settings.Add(e.Message); }
        if (surface.Base is Map map)
        {
            try
            {
                if (!images.TryGetValue((map.Path,map.Start),out var image))
                    images[(map.Path,map.Start)] = image = map.Decode(true);
                surface.Preview=image;
                var pixels=new byte[image.PixelWidth*image.PixelHeight*4];
                image.CopyPixels(pixels,image.PixelWidth*4,0);
                surface.Transparent=NeedsBlend(pixels,surface);
            }
            catch (Exception e) { surface.Settings.Add(e.Message); }
        }
        return surface;
    }

    public void Dispose()
    {
        foreach (var file in files.Values) file.Dispose();
    }
}
